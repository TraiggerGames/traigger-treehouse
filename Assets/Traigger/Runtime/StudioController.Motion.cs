using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Traigger {
    // Mismo paquete en todas las plataformas. No viajan imágenes ni audio.
    public partial class StudioController {
        [Serializable] public class MotionPacket {
            public int version;
            public float[] joints;
            public FaceFrame face;
        }
        // 0 torso, 1..10 brazos y palmas, 11..15 profundidad, 16..23 piernas,
        // 24..33 dedos y 34..57 puntos normalizados del diagnóstico.
        public const int MotionSize=58;
        public readonly float[] motion=new float[MotionSize];
        public bool motionLive {get;private set;}
        public bool Previewing=>previewActive;
        public bool motionDebug;
        public bool frontMotion=true;
        // Cara y brazos: automático, local, red o manual. La mirada puede elegirse por separado.
        int faceInput,gazeInput;
        // En el Mac «Automática» prefiere la cámara del propio Mac; el iPhone/iPad hace de cámara externa de reserva.
        // (En iPad con capturadora es al revés: si otro aparato manda la cara, es porque aquí no hay Face ID completo.)
        static bool MacFirst=>Application.platform==RuntimePlatform.OSXPlayer||Application.platform==RuntimePlatform.OSXEditor;
        public int armInput{get;private set;}
        float manualX,manualY;
        FaceFrame networkEyes;
        void SetInput(string key,int value){
            int n=Mathf.Clamp(value,0,key=="gazeInput"?4:3);
            if(key=="faceInput")faceInput=n;
            if(key=="armInput")armInput=n;
            if(key=="gazeInput")gazeInput=n;
            PlayerPrefs.SetInt("traigger."+key,n);
        }
        public string motionStatus="Local";
        UdpClient motionSocket,oscSocket;
        IPEndPoint oscPeer;
        float oscAt;
        string MotionInfo()=>motionStatus+(oscSocket==null?"":" · OSC a "+oscPeer)+" · "+MotionLabel();
        IPEndPoint peer;
        string mode="local";
        float nextSend,receivedAt=-10;
        MotionPacket remote,webcam;
        float webcamAt=-10;
        void MacSample(string json){
            if(!tracking||string.IsNullOrEmpty(json)||json.Length>8192)return;
            var frame=JsonUtility.FromJson<MotionPacket>(json);
            if(ValidMotion(frame)){webcam=frame;webcamAt=Time.unscaledTime;}
        }
        readonly MotionPacket outgoing=new MotionPacket{version=1};
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int TraiggerUpperBody([System.Runtime.InteropServices.Out] float[] pose,int count);
#endif
        public static bool ValidMotion(MotionPacket p){
            if(p!=null&&p.joints!=null&&p.joints.Length==0)p.joints=null;
            if(p==null||p.version!=1||(p.joints==null&&p.face==null))return false;
            if(p.face!=null){
                if(!FaceReceiver.Finite(p.face))return false;
                p.face.headYaw=Mathf.Clamp(p.face.headYaw,-60,60);
                p.face.headPitch=Mathf.Clamp(p.face.headPitch,-45,45);
                p.face.headRoll=Mathf.Clamp(p.face.headRoll,-45,45);
            }
            if(p.joints==null)return true;
            if(p.joints.Length!=MotionSize)return false;
            foreach(float x in p.joints)if(float.IsNaN(x)||Mathf.Abs(x)>360)return false;
            for(int j=34;j<MotionSize;j++)if(p.joints[j]<0||p.joints[j]>1)return false;
            return true;
        }
        // Solo una dirección privada elegida expresamente. No se inicia la red al abrir la app.
        public static bool LocalAddress(string host,out IPAddress address){
            if(!IPAddress.TryParse(host,out address)||address.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=address.GetAddressBytes();
            return b[0]==10||b[0]==127||(b[0]==192&&b[1]==168)||(b[0]==172&&b[1]>=16&&b[1]<=31);
        }
        void MotionMode(string action,string host){
            // La recepción puede continuar mientras OSC reenvía la expresión al PC.
            if(action=="osc"||action=="local"){
                oscSocket?.Close();oscSocket=null;
                if(action=="osc"){
                    if(!LocalAddress(host,out var dest)){motionStatus="IPv4 local no válida";return;}
                    try{oscPeer=new IPEndPoint(dest,9000);oscSocket=new UdpClient();oscSocket.Client.Blocking=false;}
                    catch(SocketException e){motionStatus=e.Message;oscSocket?.Close();oscSocket=null;}
                    return;
                }
            }
            motionSocket?.Close();motionSocket=null;remote=null;receivedAt=-10;mode="local";motionStatus="Local";
            if(action=="local")return;
            if(!LocalAddress(host,out var ip)){motionStatus="Introduce una IPv4 de red local";return;}
            try{
                peer=new IPEndPoint(ip,49984);
                motionSocket=action=="receive"?new UdpClient(49984):new UdpClient();
                motionSocket.Client.Blocking=false;
                mode=action;motionStatus=(action=="receive"?"Escuchando a ":"Enviando a ")+peer;
            }catch(SocketException e){motionStatus=e.Message;motionSocket?.Close();motionSocket=null;}
        }
        // OSC usa cadenas alineadas a 4 bytes y números en orden de red.
        public static byte[] OscFloat(string name,float value){
            byte[] path=Encoding.ASCII.GetBytes("/avatar/parameters/TT"+name);
            int i=(path.Length+4)&~3;
            byte[] packet=new byte[i+8];Array.Copy(path,packet,path.Length);
            packet[i]=44;packet[i+1]=102;
            var bytes=BitConverter.GetBytes(Mathf.Clamp(value,-1,1));
            if(BitConverter.IsLittleEndian)Array.Reverse(bytes);
            Array.Copy(bytes,0,packet,i+4,4);return packet;
        }
        void SendPacket(byte[] packet)=>motionSocket.Send(packet,packet.Length,peer);
        void SendOsc(FaceFrame f){
            void SendPacket(byte[] data)=>oscSocket.Send(data,data.Length,oscPeer);
            SendPacket(OscFloat("Jaw",f.jawOpen));SendPacket(OscFloat("BlinkL",f.eyeBlinkLeft));
            SendPacket(OscFloat("BlinkR",f.eyeBlinkRight));SendPacket(OscFloat("Smile",(f.mouthSmileLeft+f.mouthSmileRight)*.5f));
            SendPacket(OscFloat("LookX",f.eyeLookX));SendPacket(OscFloat("LookY",f.eyeLookY));
        }
        // Los sensores de ARKit traseros y visionOS también pueden alimentar a otro equipo.
        readonly float[] sensorPose=new float[MotionSize];
        float[] SensorPacket(){
            if(!vision)return null;
            bool skeleton=vision.bodyLive,hands=Time.unscaledTime-vision.lastArrival<.35f;
            if(!skeleton&&!hands)return null;
            Array.Clear(sensorPose,0,MotionSize);
            for(int side=0;side<2;side++){
                bool left=side==0;
                int i=left?1:4;
                if(skeleton&&(left?vision.bodyLeftTracked:vision.bodyRightTracked)){
                    float bend=vision.elbowBend[side];
                    sensorPose[i]=(left?vision.bodyArmLeft:vision.bodyArmRight)-bend*.5f;
                    sensorPose[i+1]=sensorPose[i]+bend;sensorPose[i+2]=2;
                    if(vision.body3D){
                        sensorPose[11+side*2]=sensorPose[12+side*2]=Mathf.Clamp(vision.armForward[side]/.65f,-1,1);
                        sensorPose[15]=1;
                    }
                }else if(hands&&(left?vision.leftTracked:vision.rightTracked)){
                    sensorPose[i]=(left?vision.leftArm:vision.rightArm)*110;sensorPose[i+2]=1;
                }
                if(vision.legsLive){
                    int j=16+side*4;
                    sensorPose[j+1]=-(left?vision.bodyKneeLeft:vision.bodyKneeRight);
                    sensorPose[j+2]=left?vision.bodyLegSpreadLeft:vision.bodyLegSpreadRight;sensorPose[j+3]=1;
                }
                if(Time.unscaledTime-(left?vision.lastLeftHand:vision.lastRightHand)<.3f){
                    for(int d=0;d<4;d++)sensorPose[24+side*4+d]=vision.Finger(left,d);
                    sensorPose[32+side]=1;
                }
            }
            return sensorPose;
        }
        void UpdateMotion(ref FaceFrame face){
            motionLive=false;networkEyes=null;
            if(!tracking){remote=null;webcam=null;if(motionSocket!=null&&mode=="receive")MotionMode("local","");return;}
#if UNITY_IOS && !UNITY_EDITOR
            if(armInput<=1&&frontMotion&&cameraMode==0&&deviceFace&&deviceFace.isActiveAndEnabled)
                motionLive=TraiggerUpperBody(motion,MotionSize)!=0;
#elif UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // Mac: el cuerpo sale de la misma cámara que la cara, con Vision (no hace falta TrueDepth).
            if(armInput<=1&&frontMotion&&deviceFace&&deviceFace.isActiveAndEnabled)
                motionLive=ARKitFaceSource.ReadBody(motion,MotionSize);
#endif
            if(webcam!=null&&Time.unscaledTime-webcamAt<.35f){
                if(faceInput<=1&&webcam.face!=null&&face==null)face=webcam.face;
                if(armInput<=1&&webcam.joints!=null){Array.Copy(webcam.joints,motion,MotionSize);motionLive=true;}
            }
            if(motionSocket==null&&oscSocket==null)return;
            float now=Time.unscaledTime;
            try{
                if(mode=="receive"){
                    // Acotar el trabajo por fotograma y descartar datos antiguos.
                    for(int i=0;i<8&&motionSocket.Available>0;i++){
                        IPEndPoint from=null;var bytes=motionSocket.Receive(ref from);
                        if(!from.Address.Equals(peer.Address)||bytes.Length>8192)continue;
                        MotionPacket p;
                        try{p=JsonUtility.FromJson<MotionPacket>(Encoding.UTF8.GetString(bytes));}
                        catch(ArgumentException){continue;}
                        if(!ValidMotion(p))continue;
                        remote=p;receivedAt=now;
                    }
                    if(remote!=null&&now-receivedAt<.35f){
                        networkEyes=remote.face;
                        bool keepFace=(MacFirst&&faceInput==0||faceInput!=2&&deviceFace&&deviceFace.TrueDepthLive&&face==deviceFace.latest)&&face!=null,keepArms=MacFirst&&armInput==0&&motionLive;
                        if((faceInput==0||faceInput==2)&&remote.face!=null&&!keepFace)face=remote.face;
                        if((armInput==0||armInput==2)&&remote.joints!=null&&!keepArms){Array.Copy(remote.joints,motion,MotionSize);motionLive=true;}
                    }
                }else if(mode=="send"&&now>=nextSend){
                    nextSend=now+1f/30;
                    outgoing.face=face;outgoing.joints=motionLive?motion:SensorPacket();
                    if(face!=null||outgoing.joints!=null){
                        SendPacket(Encoding.UTF8.GetBytes(JsonUtility.ToJson(outgoing)));
                    }
                }
                if(oscSocket!=null&&face!=null&&now>=oscAt){oscAt=now+1f/30;SendOsc(face);}
            }catch(SocketException e){motionStatus=e.Message;}
        }
        // Vista esquemática de los puntos que ve Vision, sin copiar la imagen de la cámara.
        void DrawMotion(){
            if(!motionDebug||Event.current.type!=EventType.Repaint)return;
            var matrix=GUI.matrix;var color=GUI.color;
            float size=Mathf.Min(Screen.width,Screen.height)*.34f;
            GUI.Box(new Rect(8,40,size,size+28),MotionLabel());
            if(motionLive){
                Vector2 Point(int j)=>new Vector2(8+size*motion[34+2*j],68+size*(1-motion[35+2*j]));
                void Line(int a,int b){
                    if(motion[34+2*a]<=0||motion[34+2*b]<=0)return;
                    var start=Point(a);var d=Point(b)-start;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,start);
                    GUI.DrawTexture(new Rect(start.x,start.y,d.magnitude,3),Texture2D.whiteTexture);
                    GUI.matrix=matrix;
                }
                GUI.color=Color.cyan;
                Line(0,6);Line(3,9);
                for(int j=0;j<=6;j+=6){Line(j,j+1);Line(j+1,j+2);Line(j,j+3);Line(j+3,j+4);Line(j+4,j+5);}
            }
            GUI.color=color;
        }
        string MotionLabel()=>!motionLive?"Sin pose frontal":motion[3]==0&&motion[6]==0?"Sin brazos visibles":motion[15]==2?"Vision 3D + profundidad":motion[15]==1?"Vision 3D":"Vision 2D";
    }
}
