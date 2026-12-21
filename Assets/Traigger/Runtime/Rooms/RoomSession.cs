using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
namespace Traigger.Rooms {
    // Salas privadas por Internet sin servidor propio (prototipo). Un modo aparte del estudio: no usa la cámara virtual,
    // ni la grabación, ni la emisión.
    // · El anfitrión averigua su IP pública con STUN (servidor público que solo responde «tu dirección es X»), crea un
    //   secreto de 128 bits y genera la invitación traigger://room?h=IP:puerto&k=secreto.
    // · Topología en estrella: cada invitado habla solo con el anfitrión, que reenvía los paquetes tal cual (siguen
    //   cifrados y autenticados con la clave de la sala). Atraviesa el NAT porque el invitado escribe primero; si el
    //   router del anfitrión filtra, el invitado le pasa su «respuesta» (traigger://reply?h=...) y ambos perforan.
    // · Nada se envía sin cifrar (RoomCrypto). Los paquetes que no son de la sala se descartan.
    public class RoomSession : MonoBehaviour {
        public enum Kind:byte{Hello=1,Pose=2,Roster=3,Bye=4,Alert=5,Kick=6,Ping=7}
        [Serializable]public class HelloInfo{public string name="";public bool guarded;}
        [Serializable]public class RosterEntry{public uint id;public string name;public bool guarded;}
        [Serializable]class RosterList{public List<RosterEntry> peers=new List<RosterEntry>();}
        [Serializable]public class AlertInfo{public uint id;public string what;}
        public class Peer{public uint id;public string name="";public bool guarded;public IPEndPoint endpoint;public FaceFrame face;public float lastSeen;ulong lastSeq;
            public bool Fresh(ulong seq){if(seq<=lastSeq)return false;lastSeq=seq;return true;}}

        public static readonly string[] StunServers={"stun.l.google.com:19302","stun.cloudflare.com:3478"};
        public string displayName="Invitado";
        public bool IsHost{get;private set;} public bool Active=>socket!=null;
        public string Invite{get;private set;}="";      // lo que el anfitrión comparte
        public string Reply{get;private set;}="";       // lo que el invitado devuelve si no conecta
        public string Status{get;private set;}="Fuera de la sala";
        public IPEndPoint PublicEndpoint{get;private set;}
        public readonly Dictionary<uint,Peer> peers=new Dictionary<uint,Peer>();
        public event Action<AlertInfo> OnAlert;          // alguien grabó o hizo una captura
        public uint MyId{get;private set;}
        public bool LocalGuarded;                        // lo rellena RoomCaptureGuard
        public FaceFrame LocalFace;                      // la pose a enviar (la pone quien use la sala)

        UdpClient socket; Thread worker; volatile bool running; RoomCrypto crypto;
        readonly ConcurrentQueue<(byte[] data,IPEndPoint from)> inbox=new ConcurrentQueue<(byte[],IPEndPoint)>();
        readonly HashSet<uint> banned=new HashSet<uint>();
        IPEndPoint host; uint hostId; ulong seq; float nextPing, nextPose, punchUntil; IPEndPoint punchTarget;
        byte[] stunTx; float stunAt; int stunIndex;

        // ── Crear y unirse ────────────────────────────────────────────────────────────────────────────────────────
        public void CreateRoom(){
            Leave();var secret=RoomCrypto.NewSecret();Open(secret);IsHost=true;
            Status="Buscando tu dirección pública…";StartStun();
            Invite=""; pendingSecret=secret;
        }
        byte[] pendingSecret;
        public bool JoinRoom(string link){
            if(!TryParse(link,"room",out var endpoint,out var secret)||secret==null){Status="Invitación no válida";return false;}
            Leave();Open(secret);IsHost=false;host=endpoint;
            Status="Conectando con "+endpoint+"…";StartStun();SendHello(host);return true;
        }
        // El anfitrión pega la respuesta del invitado: ambos se escriben a la vez para abrir el NAT.
        public bool AcceptReply(string link){
            if(!IsHost||!TryParse(link,"reply",out var endpoint,out _)){Status="Respuesta no válida";return false;}
            punchTarget=endpoint;punchUntil=Time.unscaledTime+15;Status="Abriendo paso hacia "+endpoint+"…";return true;
        }
        public void Kick(uint id){
            if(!IsHost||!peers.TryGetValue(id,out var p))return;
            Send(Kind.Kick,BitConverter.GetBytes(id),p.endpoint);banned.Add(id);peers.Remove(id);BroadcastRoster();
        }
        public void ReportCapture(string what){
            var a=new AlertInfo{id=MyId,what=what};Broadcast(Kind.Alert,Json(a));OnAlert?.Invoke(a);
        }
        public void Leave(){
            if(socket!=null){try{Broadcast(Kind.Bye,new byte[0]);}catch(Exception){}}
            running=false;try{socket?.Close();}catch(Exception){}socket=null;worker=null;
            crypto?.Dispose();crypto=null;peers.Clear();banned.Clear();host=null;Invite=Reply="";PublicEndpoint=null;Status="Fuera de la sala";
            while(inbox.TryDequeue(out _)){}
        }
        void OnDestroy()=>Leave();

        void Open(byte[] secret){
            crypto=new RoomCrypto(secret);MyId=RoomCrypto.NewId();seq=0;
            socket=new UdpClient(new IPEndPoint(IPAddress.Any,0));socket.Client.ReceiveTimeout=250;
            running=true;worker=new Thread(Receive){IsBackground=true};worker.Start();
        }
        void Receive(){
            while(running)try{
                var from=new IPEndPoint(IPAddress.Any,0);var bytes=socket.Receive(ref from);
                if(bytes.Length<=1400)inbox.Enqueue((bytes,from));
            }catch(SocketException){}catch(ObjectDisposedException){break;}catch(NullReferenceException){break;}
        }

        // ── Bucle ────────────────────────────────────────────────────────────────────────────────────────────────
        void Update(){
            if(!Active)return;
            float now=Time.unscaledTime;int budget=256;
            while(budget-->0&&inbox.TryDequeue(out var m))Handle(m.data,m.from,now);
            if(stunTx!=null&&now>stunAt)RetryStun();
            if(IsHost&&punchTarget!=null&&now<punchUntil&&now>nextPing){nextPing=now+.25f;Send(Kind.Ping,new byte[0],punchTarget);}
            if(!IsHost&&host!=null&&!peers.ContainsKey(hostId)&&now>nextPing){nextPing=now+.5f;SendHello(host);}
            if(LocalFace!=null&&now>nextPose){nextPose=now+1f/24;Broadcast(Kind.Pose,Json(LocalFace));}
            if(now>nextKeepAlive){nextKeepAlive=now+2;Broadcast(Kind.Ping,new byte[0]);Prune(now);}
        }
        float nextKeepAlive;
        void Prune(float now){
            var gone=new List<uint>();foreach(var p in peers.Values)if(now-p.lastSeen>10)gone.Add(p.id);
            foreach(var id in gone)peers.Remove(id);if(gone.Count>0&&IsHost)BroadcastRoster();
        }
        void Handle(byte[] data,IPEndPoint from,float now){
            if(stunTx!=null&&TryStun(data,from))return;
            var plain=crypto.Open(data,data.Length,out uint sender,out ulong s,out byte t);
            if(plain==null||sender==MyId||banned.Contains(sender))return;
            var kind=(Kind)t;
            if(IsHost){
                if(!peers.TryGetValue(sender,out var p)){
                    if(kind!=Kind.Hello)return;
                    p=peers[sender]=new Peer{id=sender,endpoint=from};
                }
                if(!p.Fresh(s))return;
                p.endpoint=from;p.lastSeen=now;
                if(kind==Kind.Hello){var h=Parse<HelloInfo>(plain);if(h!=null){p.name=Clean(h.name);p.guarded=h.guarded;}BroadcastRoster();Status=$"Sala abierta · {peers.Count} dentro";}
                // Reenviar a los demás sin descifrar de nuevo: el paquete ya va firmado por su autor.
                if(kind==Kind.Pose||kind==Kind.Alert||kind==Kind.Bye)foreach(var o in peers.Values)if(o.id!=sender)SendRaw(data,o.endpoint);
                if(kind==Kind.Bye){peers.Remove(sender);BroadcastRoster();return;}
                Apply(kind,p,plain);
            }else{
                if(!from.Equals(host))return;              // solo se acepta lo que llega por el anfitrión
                if(kind==Kind.Roster||kind==Kind.Kick)hostId=sender;
                if(!peers.TryGetValue(sender,out var p)){
                    if(sender!=hostId&&kind!=Kind.Pose)return;
                    p=peers[sender]=new Peer{id=sender,endpoint=host,name=sender==hostId?"Anfitrión":""};
                }
                if(!p.Fresh(s))return;p.lastSeen=now;
                if(sender==hostId&&kind==Kind.Kick){Leave();Status="El anfitrión te ha sacado de la sala";return;}
                if(sender==hostId&&kind==Kind.Roster){ApplyRoster(plain,now);Status=$"En la sala · {peers.Count} más";}
                if(kind==Kind.Bye){peers.Remove(sender);return;}
                Apply(kind,p,plain);
            }
        }
        void Apply(Kind kind,Peer p,byte[] plain){
            if(kind==Kind.Pose){var f=Parse<FaceFrame>(plain);if(f!=null&&f.version==1&&FaceReceiver.Finite(f))p.face=f;}
            else if(kind==Kind.Alert){var a=Parse<AlertInfo>(plain);if(a!=null){a.id=p.id;OnAlert?.Invoke(a);}}
        }
        void ApplyRoster(byte[] plain,float now){
            var list=Parse<RosterList>(plain);if(list==null)return;var keep=new HashSet<uint>{hostId};
            foreach(var e in list.peers){if(e.id==MyId)continue;keep.Add(e.id);
                if(!peers.TryGetValue(e.id,out var p))p=peers[e.id]=new Peer{id=e.id,endpoint=host,lastSeen=now};
                p.name=Clean(e.name);p.guarded=e.guarded;}
            var gone=new List<uint>();foreach(var id in peers.Keys)if(!keep.Contains(id))gone.Add(id);foreach(var id in gone)peers.Remove(id);
        }
        void BroadcastRoster(){
            var l=new RosterList();l.peers.Add(new RosterEntry{id=MyId,name=displayName,guarded=LocalGuarded});
            foreach(var p in peers.Values)l.peers.Add(new RosterEntry{id=p.id,name=p.name,guarded=p.guarded});
            Broadcast(Kind.Roster,Json(l));
        }
        void SendHello(IPEndPoint to)=>Send(Kind.Hello,Json(new HelloInfo{name=displayName,guarded=LocalGuarded}),to);
        void Broadcast(Kind k,byte[] payload){
            if(!Active)return;
            if(IsHost){var packet=crypto.Seal(MyId,++seq,(byte)k,payload);foreach(var p in peers.Values)SendRaw(packet,p.endpoint);}
            else if(host!=null)Send(k,payload,host);
        }
        void Send(Kind k,byte[] payload,IPEndPoint to){if(Active&&to!=null)SendRaw(crypto.Seal(MyId,++seq,(byte)k,payload),to);}
        void SendRaw(byte[] p,IPEndPoint to){try{socket.Send(p,p.Length,to);}catch(Exception){}}

        // ── STUN (RFC 5389, solo «Binding») ──────────────────────────────────────────────────────────────────────
        void StartStun(){stunIndex=0;stunTx=new byte[12];new System.Random().NextBytes(stunTx);stunAt=0;}
        void RetryStun(){
            if(stunIndex>=StunServers.Length*3){stunTx=null;Status="No se pudo averiguar la dirección pública";if(IsHost)MakeInvite(null);return;}
            var parts=StunServers[stunIndex%StunServers.Length].Split(':');stunIndex++;stunAt=Time.unscaledTime+1;
            var server=stunIndex;
            ThreadPool.QueueUserWorkItem(_=>{try{
                var addr=Array.Find(Dns.GetHostAddresses(parts[0]),a=>a.AddressFamily==AddressFamily.InterNetwork);
                if(addr==null||!running)return;
                var req=new byte[20];req[1]=1;req[4]=0x21;req[5]=0x12;req[6]=0xA4;req[7]=0x42;Buffer.BlockCopy(stunTx,0,req,8,12);
                socket.Send(req,20,new IPEndPoint(addr,int.Parse(parts[1])));
            }catch(Exception){}});
        }
        bool TryStun(byte[] d,IPEndPoint from){
            if(d.Length<20||d[0]!=1||d[1]!=1||d[4]!=0x21||d[5]!=0x12||d[6]!=0xA4||d[7]!=0x42)return false;
            for(int i=0;i<12;i++)if(d[8+i]!=stunTx[i])return true;
            for(int o=20;o+4<=d.Length;){
                int type=d[o]<<8|d[o+1],len=d[o+2]<<8|d[o+3];
                if((type==0x20||type==0x01)&&len>=8&&o+12<=d.Length&&d[o+5]==1){
                    int port=d[o+6]<<8|d[o+7];var ip=new byte[4];Buffer.BlockCopy(d,o+8,ip,0,4);
                    if(type==0x20){port^=0x2112;ip[0]^=0x21;ip[1]^=0x12;ip[2]^=0xA4;ip[3]^=0x42;}
                    PublicEndpoint=new IPEndPoint(new IPAddress(ip),port);stunTx=null;
                    if(IsHost)MakeInvite(PublicEndpoint);
                    else Reply="traigger://reply?h="+PublicEndpoint;
                    return true;
                }
                o+=4+((len+3)&~3);
            }
            return true;
        }
        void MakeInvite(IPEndPoint ep){
            if(pendingSecret==null)return;
            int port=((IPEndPoint)socket.Client.LocalEndPoint).Port;
            var target=ep??new IPEndPoint(LocalAddress(),port);
            Invite="traigger://room?h="+target+"&k="+RoomCrypto.ToBase64Url(pendingSecret);
            Status=ep==null?"Sala abierta solo en esta red":"Sala abierta · comparte la invitación";
        }
        static IPAddress LocalAddress(){try{using(var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,0)){s.Connect("192.0.2.1",9);return ((IPEndPoint)s.LocalEndPoint).Address;}}catch(Exception){return IPAddress.Loopback;}}

        // ── Utilidades ───────────────────────────────────────────────────────────────────────────────────────────
        public static bool TryParse(string link,string what,out IPEndPoint endpoint,out byte[] secret){
            endpoint=null;secret=null;if(string.IsNullOrEmpty(link))return false;link=link.Trim();
            string prefix="traigger://"+what+"?";if(!link.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return false;
            foreach(var part in link.Substring(prefix.Length).Split('&')){
                int eq=part.IndexOf('=');if(eq<0)continue;string k=part.Substring(0,eq),v=Uri.UnescapeDataString(part.Substring(eq+1));
                if(k=="h"){int c=v.LastIndexOf(':');if(c>0&&IPAddress.TryParse(v.Substring(0,c),out var ip)&&int.TryParse(v.Substring(c+1),out var port)&&port>0&&port<65536)endpoint=new IPEndPoint(ip,port);}
                else if(k=="k"){try{secret=RoomCrypto.FromBase64Url(v);if(secret.Length!=16)secret=null;}catch(FormatException){secret=null;}}
            }
            return endpoint!=null;
        }
        static string Clean(string s){if(string.IsNullOrEmpty(s))return "";s=s.Trim();return s.Length>32?s.Substring(0,32):s;}
        static byte[] Json(object o)=>System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(o));
        static T Parse<T>(byte[] b) where T:class{try{return JsonUtility.FromJson<T>(System.Text.Encoding.UTF8.GetString(b));}catch(ArgumentException){return null;}}
    }
}
