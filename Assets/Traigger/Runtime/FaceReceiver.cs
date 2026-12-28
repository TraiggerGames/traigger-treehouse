using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
namespace Traigger {
    [Serializable] public class FaceFrame {
        public int version=1, sequence; public float headRoll,headYaw,headPitch;
        public float eyeBlinkLeft,eyeBlinkRight,jawOpen,mouthSmileLeft,mouthSmileRight,eyeLookX,eyeLookY;
        public float browInnerUp,browDownLeft,browDownRight,browOuterUpLeft,browOuterUpRight,eyeWideLeft,eyeWideRight,eyeSquintLeft,eyeSquintRight,cheekPuff,cheekSquintLeft,cheekSquintRight,mouthFrownLeft,mouthFrownRight,mouthLeft,mouthRight,mouthPressLeft,mouthPressRight,noseSneerLeft,noseSneerRight;
        public bool independentEyes;
        public float eyeLookLeftX,eyeLookLeftY,eyeLookRightX,eyeLookRightY;
        // Al mirar algo cercano (el propio iPhone) los ojos convergen solos y cada uno mide un poco distinto:
        // copiado tal cual, el personaje sale bizco. Ese margen se ignora; bizquear a propósito lo supera.
        // En vertical los dos ojos van siempre juntos. Devuelve lo que se suma al izquierdo y se resta al derecho.
        const float Vergence=.3f;
        public Vector2 EyeSplit(){
            float half=(eyeLookLeftX-eyeLookRightX)*.5f;
            return new Vector2(Mathf.Sign(half)*Mathf.Max(0,Mathf.Abs(half)-Vergence)/(1-Vergence),0);
        }
        // Punto intermedio entre dos muestras: cabeza, mirada, párpados y boca. El resto, de la más cercana.
        public static FaceFrame Blend(FaceFrame a,FaceFrame b,float k){
            var f=(FaceFrame)(k<.5f?a:b).MemberwiseClone();
            f.headYaw=Mathf.Lerp(a.headYaw,b.headYaw,k);f.headPitch=Mathf.Lerp(a.headPitch,b.headPitch,k);f.headRoll=Mathf.Lerp(a.headRoll,b.headRoll,k);
            f.eyeLookX=Mathf.Lerp(a.eyeLookX,b.eyeLookX,k);f.eyeLookY=Mathf.Lerp(a.eyeLookY,b.eyeLookY,k);
            f.eyeLookLeftX=Mathf.Lerp(a.eyeLookLeftX,b.eyeLookLeftX,k);f.eyeLookLeftY=Mathf.Lerp(a.eyeLookLeftY,b.eyeLookLeftY,k);
            f.eyeLookRightX=Mathf.Lerp(a.eyeLookRightX,b.eyeLookRightX,k);f.eyeLookRightY=Mathf.Lerp(a.eyeLookRightY,b.eyeLookRightY,k);
            f.eyeBlinkLeft=Mathf.Lerp(a.eyeBlinkLeft,b.eyeBlinkLeft,k);f.eyeBlinkRight=Mathf.Lerp(a.eyeBlinkRight,b.eyeBlinkRight,k);
            f.jawOpen=Mathf.Lerp(a.jawOpen,b.jawOpen,k);f.tongueOut=Mathf.Lerp(a.tongueOut,b.tongueOut,k);
            f.mouthSmileLeft=Mathf.Lerp(a.mouthSmileLeft,b.mouthSmileLeft,k);f.mouthSmileRight=Mathf.Lerp(a.mouthSmileRight,b.mouthSmileRight,k);
            f.mouthFunnel=Mathf.Lerp(a.mouthFunnel,b.mouthFunnel,k);f.mouthPucker=Mathf.Lerp(a.mouthPucker,b.mouthPucker,k);
            return f;
        }
        // El receptor respeta la decisión del iPhone aunque su propio micrófono oiga ruido.
        public bool mouthVerified;
        // Indicar al receptor que esta pose ya viene directamente del sensor.
        public bool directFace;
        public float tongueOut;
        // Canales de ARKit independientes. Las versiones anteriores los dejan a cero.
        public float mouthClose,jawLeft,jawRight,jawForward;
        public float mouthDimpleLeft,mouthDimpleRight,mouthRollLower,mouthRollUpper,mouthShrugLower,mouthShrugUpper;
        public float mouthLowerDownLeft,mouthLowerDownRight,mouthUpperUpLeft,mouthUpperUpRight,mouthStretchLeft,mouthStretchRight;
        public float mouthFunnel,mouthPucker; // labios en «o» / «u» (opcionales; 0 si no llegan)
    }
    // El hilo de red no toca objetos Unity. Update consume sólo el último datagrama.
    public class FaceReceiver : MonoBehaviour {
        public int port=49983; public bool listenOnLAN=false;
        public FaceFrame latest {get;private set;} public float lastArrival {get;private set;}=-100;
        public string status {get;private set;}="Desactivado";
        UdpClient socket; Thread worker; volatile bool running; readonly object gate=new object(); string pending;
        string networkError;
        static int received,repeated,skipped,dry;
        public static string TakePacing(){string s=$"{received} muestras, {repeated} fotogramas sin muestra nueva, {skipped} de más en un fotograma, retraso {shownDelay*1000:F0} ms, cortes {dry}";received=repeated=skipped=dry=0;return s;}
        void OnEnable() {
            try {
                socket=new UdpClient(new IPEndPoint(listenOnLAN?IPAddress.Any:IPAddress.Loopback,port));
                socket.Client.ReceiveTimeout=250; running=true; status="Escuchando UDP "+port;
                worker=new Thread(Receive){IsBackground=true}; worker.Start();
            } catch(Exception e){status=e.Message;}
        }
        void Receive() {
            while(running) try {
                var endpoint=new IPEndPoint(IPAddress.Any,0); byte[] bytes=socket.Receive(ref endpoint);
                if(bytes.Length>8192)continue;
                string value=System.Text.Encoding.UTF8.GetString(bytes);
                double at=Now;
                lock(gate){if(queue.Count>=30)queue.RemoveAt(0);queue.Add(new Packet{json=value,at=at});}
            }catch(SocketException e){if(e.SocketErrorCode!=SocketError.TimedOut&&running){lock(gate) networkError=e.Message;}}
            catch(ObjectDisposedException){break;}
        }
        void Update() {
            packets.Clear();
            lock(gate){packets.AddRange(queue);queue.Clear();if(networkError!=null){status=networkError;networkError=null;}}
            if(packets.Count==0)repeated++;else skipped+=packets.Count-1;received+=packets.Count;
            foreach(var packet in packets)try{
                var f=JsonUtility.FromJson<FaceFrame>(packet.json);
                if(f==null||f.version!=1||!Finite(f))continue;
                f.headRoll=Mathf.Clamp(f.headRoll,-45,45);f.headYaw=Mathf.Clamp(f.headYaw,-60,60);f.headPitch=Mathf.Clamp(f.headPitch,-45,45);
                Center(f);Stamp(f,packet.at);lastArrival=Time.unscaledTime;
            }catch(ArgumentException){status="Paquete JSON rechazado";}
            Play();
        }
        // La Wi-Fi entrega las muestras a golpes: un fotograma se queda sin ninguna y el siguiente recibe dos, y la cabeza
        // va a tirones. Se reparten en una línea de tiempo regular y se dibuja un poco por detrás, interpolando entre dos.
        struct Packet{public string json;public double at;}
        struct Sample{public FaceFrame face;public double at;}
        // El retraso se ajusta solo a lo irregular que llegue: ~20 ms por Wi-Fi, más si viene a ráfagas (enlace directo).
        double playDelay=.025;static double shownDelay;
        readonly System.Collections.Generic.List<Packet> queue=new System.Collections.Generic.List<Packet>(),packets=new System.Collections.Generic.List<Packet>();
        readonly System.Collections.Generic.List<Sample> samples=new System.Collections.Generic.List<Sample>();
        static readonly double Tick=1.0/System.Diagnostics.Stopwatch.Frequency;
        static double Now=>System.Diagnostics.Stopwatch.GetTimestamp()*Tick;
        double lastRaw,lastStamp,period=1/60.0;
        void Stamp(FaceFrame f,double at){
            double gap=at-lastRaw;lastRaw=at;
            if(gap>.15||samples.Count==0){samples.Clear();lastStamp=at;} // corte o primera muestra: empezar de nuevo
            else{
                period+=(gap-period)*.02;
                double expected=lastStamp+period,error=at-expected;
                // Un retraso suelto apenas mueve la línea de tiempo; un desfase grande se corrige de golpe.
                lastStamp=Math.Max(lastStamp+.001,Math.Abs(error)>.12?at:expected+error*.05);
            }
            // Cuánto más tarde de lo previsto llegó esta muestra: sube enseguida y baja despacio.
            double need=Math.Min(.09,Math.Max(.02,at-lastStamp+period+.004));
            playDelay+=(need-playDelay)*(need>playDelay?.25:.004);shownDelay=playDelay;
            samples.Add(new Sample{face=f,at=lastStamp});
        }
        void Play(){
            if(samples.Count==0)return;
            double t=Now-playDelay;
            while(samples.Count>2&&samples[1].at<=t)samples.RemoveAt(0);
            if(samples.Count==1){latest=samples[0].face;return;}
            var a=samples[0];var b=samples[1];if(t>b.at)dry++; // sin nada nuevo que dibujar: la cabeza se para
            float k=Mathf.Clamp01((float)((t-a.at)/Math.Max(.001,b.at-a.at)));
            latest=FaceFrame.Blend(a.face,b.face,k);
        }
        // Centro de cabeza y mirada de la cara que llega por la red, para calibrar desde aquí (el Mac) sin tocar el iPhone:
        // a donde miras al calibrar pasa a ser «al frente». Dura esta sesión. 0-2 cabeza; 3-8 mirada media, izquierda y derecha.
        readonly float[] center=new float[9],centerSum=new float[9],pose=new float[9];
        float centerFrom=-1,centerDoneAt=-100;int centerCount;bool centered;
        public bool Live=>latest!=null&&Time.unscaledTime-lastArrival<.5f;
        public string centerStatus=>centerFrom>=0?(Live?"Mira a la pantalla y quédate quieto…":"Esperando la cara del iPhone…"):
            Time.unscaledTime-centerDoneAt<3?"Posición calibrada":centered?"Calibrada en esta sesión":"Sin calibrar aquí";
        public void CalibrateCenter(){centerFrom=Time.unscaledTime+1;centerCount=0;}
        public void ClearCenter(){centerFrom=-1;centerDoneAt=-100;centered=false;Array.Clear(center,0,center.Length);}
        void Center(FaceFrame f){
            pose[0]=f.headYaw;pose[1]=f.headPitch;pose[2]=f.headRoll;pose[3]=f.eyeLookX;pose[4]=f.eyeLookY;
            pose[5]=f.eyeLookLeftX;pose[6]=f.eyeLookLeftY;pose[7]=f.eyeLookRightX;pose[8]=f.eyeLookRightY;
            float now=Time.unscaledTime;
            // Igual que en el iPhone (ARKitFaceSource.Center): con los ojos abiertos y la cabeza quieta .6 s.
            if(centerFrom>=0&&now>=centerFrom&&Mathf.Max(f.eyeBlinkLeft,f.eyeBlinkRight)<.5f){
                if(centerCount>0)for(int i=0;i<3;i++)if(Mathf.Abs(pose[i]-centerSum[i]/centerCount)>3){centerCount=0;centerFrom=now;break;}
                if(centerCount==0)Array.Clear(centerSum,0,centerSum.Length);
                for(int i=0;i<center.Length;i++)centerSum[i]+=pose[i];
                centerCount++;
                if(now-centerFrom>=.6f&&centerCount>=6){
                    for(int i=0;i<center.Length;i++)center[i]=Mathf.Clamp(centerSum[i]/centerCount,i<3?-40:-.7f,i<3?40:.7f);
                    centerFrom=-1;centerDoneAt=now;centered=true;
                }
            }
            if(!centered)return;
            ARKitFaceSource.Relative(pose,center[0],center[1],center[2]);
            f.headYaw=Mathf.Clamp(pose[0],-60,60);f.headPitch=Mathf.Clamp(pose[1],-45,45);f.headRoll=Mathf.Clamp(pose[2],-45,45);
            f.eyeLookX=Mathf.Clamp(pose[3]-center[3],-1,1);f.eyeLookY=Mathf.Clamp(pose[4]-center[4],-1,1);
            f.eyeLookLeftX=Mathf.Clamp(pose[5]-center[5],-1,1);f.eyeLookLeftY=Mathf.Clamp(pose[6]-center[6],-1,1);
            f.eyeLookRightX=Mathf.Clamp(pose[7]-center[7],-1,1);f.eyeLookRightY=Mathf.Clamp(pose[8]-center[8],-1,1);
        }
        public static bool Finite(FaceFrame f) {
            float[] values={f.headRoll,f.headYaw,f.headPitch,f.eyeBlinkLeft,f.eyeBlinkRight,f.jawOpen,f.mouthSmileLeft,f.mouthSmileRight,f.eyeLookX,f.eyeLookY,f.eyeLookLeftX,f.eyeLookLeftY,f.eyeLookRightX,f.eyeLookRightY,f.mouthFunnel,f.mouthPucker,f.tongueOut,f.browInnerUp,f.browDownLeft,f.browDownRight,f.browOuterUpLeft,f.browOuterUpRight,f.eyeWideLeft,f.eyeWideRight,f.eyeSquintLeft,f.eyeSquintRight,f.cheekPuff,f.cheekSquintLeft,f.cheekSquintRight,f.mouthFrownLeft,f.mouthFrownRight,f.mouthLeft,f.mouthRight,f.mouthPressLeft,f.mouthPressRight,f.noseSneerLeft,f.noseSneerRight,
                f.mouthClose,f.jawLeft,f.jawRight,f.jawForward,f.mouthDimpleLeft,f.mouthDimpleRight,f.mouthRollLower,f.mouthRollUpper,f.mouthShrugLower,f.mouthShrugUpper,f.mouthLowerDownLeft,f.mouthLowerDownRight,f.mouthUpperUpLeft,f.mouthUpperUpRight,f.mouthStretchLeft,f.mouthStretchRight};
            foreach(float v in values)if(float.IsNaN(v)||float.IsInfinity(v))return false;return true;
        }
        void OnDisable(){running=false;socket?.Close();worker?.Join(600);socket=null;worker=null;}
    }
}
