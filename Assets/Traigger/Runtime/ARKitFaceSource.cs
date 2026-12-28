using System.Runtime.InteropServices;
using UnityEngine;
namespace Traigger {
    // Seguimiento facial con la cámara frontal del propio iPhone/iPad (ARKit, cámara TrueDepth de Face ID).
    // El plugin nativo (Plugins/iOS/TraiggerFaceTracking.mm) da la pose de la cabeza respecto a la pantalla y los
    // coeficientes de ARKit; aquí se convierten al mismo FaceFrame que llega por la red, así el resto no cambia.
    // En el Mac sale de la cámara que elijas (integrada, USB o el iPhone por Continuidad) con Vision, sin TrueDepth
    // (Plugins/Apple/TraiggerMacTracking.swift); en el editor no hace nada y se usa FaceReceiver (UDP).
    // Leer primero el micro, después TrueDepth y finalmente animar en el mismo fotograma.
    [DefaultExecutionOrder(-100)]
    public class ARKitFaceSource : MonoBehaviour {
        public FaceFrame latest {get;private set;}
        public float lastArrival {get;private set;}=-100;
        // ARKit completo con la cámara TrueDepth (Face ID): puntos en 3D, todas las muecas y la lengua, también a oscuras.
        // Mientras llega, es la mejor fuente posible y manda sobre la red, Vision, MediaPipe y el micrófono.
        readonly MouthGate gate=new MouthGate();
        MicMouth localMic;
        public bool UsingARKit {get;private set;}
        public int MouthMode {get;private set;}
        float lastTalking=-10,lastTalkingJaw;
        public float SpeechBridge=>UsingARKit && localMic && localMic.active && localMic.isActiveAndEnabled ?
            MouthGate.BridgeSpeech(Time.unscaledTime-lastTalking,lastTalkingJaw,localMic.SpeechNow,localMic.open,MouthMode):0;
        public string MouthStatus=>TrueDepthLive?gate.Reason:SpeechBridge>0?"Recuperando cara · voz":"Esperando cara de ARKit";
        public void SetMouthMode(int mode){
            MouthMode=Mathf.Clamp(mode,0,MouthGate.Direct);
            PlayerPrefs.SetInt("traigger.mouthModeR9",MouthMode);
            gate.Reset();
        }
        public void CalibrateFace(){centerFrom=Time.unscaledTime+1f;centerCount=0;if(TrueDepthLive)gate.Calibrate(Time.unscaledTime,true);}
        public void ClearFaceCalibration(){gate.ClearNeutral();centerFrom=-1;System.Array.Clear(center,0,center.Length);}
        // Centro de cabeza y mirada: a donde miras al calibrar (p. ej. la pantalla del Mac con el iPhone a un lado)
        // pasa a ser «al frente». 0-2 giro, arriba/abajo e inclinación; 3-6 ojo izquierdo y derecho (x, y).
        readonly float[] center=new float[7],centerSum=new float[7],pose=new float[7];
        float centerFrom=-1;int centerCount;
        void Center(float[] v){
            pose[0]=v[0];pose[1]=v[1];pose[2]=v[2];
            pose[3]=v[9]-v[8];pose[4]=v[12]-v[14];pose[5]=v[10]-v[11];pose[6]=v[13]-v[15];
            float now=Time.unscaledTime;
            // Los ojos cerrados bajan la mirada: un parpadeo no cuenta para el centro.
            if(centerFrom>=0&&now>=centerFrom&&Mathf.Max(v[4],v[5])<.5f){
                // Se espera a que la cabeza esté quieta: entre pulsar el botón y mirar a la pantalla aún está girando.
                if(centerCount>0)for(int i=0;i<3;i++)if(Mathf.Abs(pose[i]-centerSum[i]/centerCount)>3){centerCount=0;centerFrom=now;break;}
                if(centerCount==0)System.Array.Clear(centerSum,0,centerSum.Length);
                for(int i=0;i<center.Length;i++)centerSum[i]+=pose[i];
                centerCount++;
                if(now-centerFrom>=.6f&&centerCount>=6){
                    for(int i=0;i<center.Length;i++)center[i]=Mathf.Clamp(centerSum[i]/centerCount,i<3?-40:-.6f,i<3?40:.6f);
                    centerFrom=-1;
                }
            }
            for(int i=3;i<center.Length;i++)pose[i]-=center[i];
            Relative(pose,center[0],center[1],center[2]);
        }
        // Giro de la cabeza visto desde la postura calibrada. Restar los ángulos uno a uno no vale: con el centro a un
        // lado, asentir se convierte en parte en inclinación y el personaje se tambalea.
        public static void Relative(float[] angles,float yaw,float pitch,float roll){
            if(yaw==0&&pitch==0&&roll==0)return;
            Axes(yaw,pitch,roll,out var cx,out var cy,out var cz);
            Axes(angles[0],angles[1],angles[2],out _,out var up,out var forward);
            angles[0]=Mathf.Atan2(Vector3.Dot(cx,forward),Vector3.Dot(cz,forward))*Mathf.Rad2Deg;
            angles[1]=Mathf.Asin(Mathf.Clamp(Vector3.Dot(cy,forward),-1,1))*Mathf.Rad2Deg;
            angles[2]=Mathf.Atan2(-Vector3.Dot(cx,up),Vector3.Dot(cy,up))*Mathf.Rad2Deg;
        }
        // Ejes de la cara a partir de los mismos ángulos que calcula TraiggerFaceTracking.mm.
        static void Axes(float yaw,float pitch,float roll,out Vector3 x,out Vector3 y,out Vector3 z){
            yaw*=Mathf.Deg2Rad;pitch*=Mathf.Deg2Rad;roll*=Mathf.Deg2Rad;
            z=new Vector3(Mathf.Sin(yaw)*Mathf.Cos(pitch),Mathf.Sin(pitch),Mathf.Cos(yaw)*Mathf.Cos(pitch));
            float s=Mathf.Sin(roll),c=Mathf.Cos(roll);
            y=new Vector3(-s,c,(s*z.x-c*z.y)/Mathf.Max(.1f,z.z)).normalized;
            x=Vector3.Cross(y,z);
        }
        public void CalibrateMouth(){if(TrueDepthLive)gate.Calibrate(Time.unscaledTime);}
        public bool trueDepth {get;private set;}
        public bool TrueDepthLive=>trueDepth&&latest!=null&&Time.unscaledTime-lastArrival<.5f;
        public string status {get;private set;}="Sólo en iPhone/iPad y Mac";
        [Tooltip("Como un espejo: si giras la cabeza a tu izquierda, el personaje la gira hacia la izquierda de la pantalla.")]
        public bool mirror=false;
        // Ajustes para calibrar en el dispositivo si algún eje sale al revés.
        public bool invertYaw,invertPitch,invertRoll,swapEyes;
        [Range(.5f,2f)]public float gazeGain=1.2f;
        readonly float[] values=new float[59];float mouthPeak=.35f,mouthRest=.08f;int sequence;
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int TraiggerFaceSupported();
        [DllImport("__Internal")] static extern int TraiggerFaceDepthLive();
        [DllImport("__Internal")] static extern int TraiggerFaceStart();
        [DllImport("__Internal")] static extern void TraiggerFaceStop();
        [DllImport("__Internal")] static extern int TraiggerFaceReadBatch([Out] float[] batch,int capacity,[Out] double[] times,int slots,out int skipped);
        readonly float[] batch=new float[59*4];
        readonly double[] times=new double[4];
        int recovered,skippedTotal,openCount;
        float peakRaw,peakVerified;
        double timeOrigin=double.NaN;
        [DllImport("__Internal")] static extern int TraiggerFaceInterrupted();
        [DllImport("__Internal")] static extern int TraiggerFaceSourceMode();
        [DllImport("__Internal")] static extern void TraiggerFaceDiagnostic(byte[] buffer,int count);
        readonly byte[] diagnostics=new byte[1024];
        string NativeDiagnostic(){TraiggerFaceDiagnostic(diagnostics,diagnostics.Length);int end=System.Array.IndexOf(diagnostics,(byte)0);return System.Text.Encoding.UTF8.GetString(diagnostics,0,end<0?diagnostics.Length:end);}
        void OnEnable(){
            localMic=GetComponent<MicMouth>();
            // Estrenar la captura directa una sola vez. Después se respeta la selección.
            MouthMode=Mathf.Clamp(PlayerPrefs.GetInt("traigger.mouthModeR9",MouthGate.Direct),0,MouthGate.Direct);
            gate.Reset();
            if(TraiggerFaceSupported()==0){status="Este dispositivo no admite seguimiento facial (requiere cámara TrueDepth o chip A12)";enabled=false;return;}
            status=TraiggerFaceStart()!=0?"Buscando la cara…":"No se pudo iniciar la cámara frontal";
        }
        void OnDisable(){lastTalking=-10;timeOrigin=double.NaN;TraiggerFaceStop();UsingARKit=trueDepth=false;latest=null;gate.Reset();}
        void OnApplicationPause(bool paused){if(paused)TraiggerFaceStop();else if(enabled)TraiggerFaceStart();}
        float diagAt,nextDiagnostic;int diagReads;
        void Update(){
            int state=TraiggerFaceReadBatch(batch,batch.Length,times,times.Length,out int skipped);
            skippedTotal+=skipped;
            if(state>0){
                diagReads+=state;
                System.Array.Copy(batch,(state-1)*values.Length,values,0,values.Length);
            }
            if(Time.unscaledTime-diagAt>3){Debug.Log($"Traigger: cara en Unity: {diagReads} muestras en 3 s, {recovered} intermedias, {skippedTotal} descartadas, boca {openCount} fotogramas abiertos, máximo bruto {peakRaw:F2}, filtrado {peakVerified:F2}, estado «{status}», giro {values[0]:0}°, rastreada {TrueDepthLive}");diagAt=Time.unscaledTime;diagReads=recovered=skippedTotal=openCount=0;peakRaw=peakVerified=0;}
            int sourceMode=TraiggerFaceSourceMode();
            UsingARKit=sourceMode==1;
            // Una cara congelada no debe conservar la boca abierta al perder el seguimiento.
            if(trueDepth&&(state<0||!UsingARKit||Time.unscaledTime-lastArrival>.16f||(state>0&&values[16]<.5f))){
                latest=null;trueDepth=false;gate.Reset();timeOrigin=double.NaN;
            }
            bool approximate=sourceMode==2;
            bool hybrid=sourceMode==4;
            if(sourceMode==3){status="ARKit en pausa · prioridad vídeo USB (activa Priorizar expresiones completas para probar ambos)";return;}
            bool interrupted=TraiggerFaceInterrupted()!=0;
            if(state<0){status="Permiso de cámara denegado: actívalo en Ajustes";return;}
            if(state==0){
                // Unity puede dibujar otra imagen antes de que llegue la siguiente captura.
                if(MouthMode!=MouthGate.Direct && trueDepth && latest!=null && gate.TakeReopening(Time.unscaledTime,out float nextJaw))
                    latest.jawOpen=nextJaw;
                if(Time.unscaledTime-lastArrival>.5f && Time.unscaledTime>=nextDiagnostic){status=NativeDiagnostic();nextDiagnostic=Time.unscaledTime+.5f;}
                return;
            }
            if(values[16]<.5f){status=hybrid?"MediaPipe híbrido · cara fuera de cámara":approximate?"Vision aproximado · cara fuera de cámara":"ARKit completo · cara fuera de cámara";return;}
            trueDepth=UsingARKit;
            lastArrival=Time.unscaledTime;
            if(trueDepth){
                bool mic=localMic&&localMic.isActiveAndEnabled&&localMic.active;
                bool voice=mic&&localMic.SpeechNow;
                // Mantener los intervalos reales entre muestras aunque Unity las lea juntas.
                // La cabeza y los ojos usan la pose más nueva. La boca conserva también
                // los cierres que separan dos sílabas dentro del mismo lote.
                double newest=times[state-1];
                if(double.IsNaN(timeOrigin))timeOrigin=newest-lastArrival;
                float verified=gate.StepBatch(batch,times,state,timeOrigin,values,voice,MouthMode,
                    mic?localMic.LaughLevel:0,ref recovered,ref skippedTotal);
                if(voice && verified>.05f){lastTalking=lastArrival;lastTalkingJaw=verified;}
                else if(verified==0)lastTalking=-10;
                peakRaw=Mathf.Max(peakRaw,values[3]);
                peakVerified=Mathf.Max(peakVerified,verified);
                if(verified>.04f)openCount++;
                gate.ApplyNeutral(values);
                latest=Convert(values);
                latest.jawOpen=verified;
                latest.tongueOut=gate.Tongue;
                latest.mouthVerified=true;
                latest.directFace=MouthMode==MouthGate.Direct;
            }else latest=Convert(values);
            status=hybrid?(values[39]>.1f?"MediaPipe · lengua estimada "+Mathf.RoundToInt(values[39]*100)+" %":"MediaPipe híbrido · cara, ojos y parpadeos"):approximate?"Seguimiento aproximado · Vision (sin todas las muecas)":interrupted?"ARKit interrumpido · "+NativeDiagnostic():TraiggerFaceDepthLive()!=0?"ARKit · profundidad TrueDepth recibida":"ARKit · cara sin muestra de profundidad";
        }
#elif UNITY_STANDALONE_OSX && !UNITY_EDITOR
        const string Lib="TraiggerMoviePlayer";
        [DllImport(Lib)] static extern void TraiggerMacTrackingStart();
        [DllImport(Lib)] static extern void TraiggerMacTrackingStop();
        [DllImport(Lib)] static extern int TraiggerMacTrackingReadFace(float[] values,int count);
        [DllImport(Lib)] static extern int TraiggerMacTrackingReadBody(float[] pose,int count);
        [DllImport(Lib)] static extern void TraiggerMacTrackingStatus(byte[] buffer,int count);
        [DllImport(Lib)] static extern int TraiggerMacTrackingDeviceCount();
        [DllImport(Lib)] static extern void TraiggerMacTrackingDeviceName(int index,byte[] buffer,int count);
        [DllImport(Lib)] static extern void TraiggerMacTrackingSelect(int index);
        [DllImport(Lib)] static extern int TraiggerMacTrackingSelected();
        readonly byte[] text=new byte[512];
        string Text(System.Action<byte[],int> fill){fill(text,text.Length);int end=System.Array.IndexOf(text,(byte)0);return System.Text.Encoding.UTF8.GetString(text,0,end<0?text.Length:end);}
        public static string[] CameraNames(){int n=TraiggerMacTrackingDeviceCount();var names=new string[n];var b=new byte[256];
            for(int i=0;i<n;i++){TraiggerMacTrackingDeviceName(i,b,b.Length);int e=System.Array.IndexOf(b,(byte)0);names[i]=System.Text.Encoding.UTF8.GetString(b,0,e<0?b.Length:e);}return names;}
        public static int SelectedCamera=>TraiggerMacTrackingSelected();
        public static void SelectCamera(int index){TraiggerMacTrackingSelect(index);}
        // Cuerpo (58 números, mismo formato que el iPhone) de la misma cámara; 0 si aún no hay nadie a la vista.
        public static bool ReadBody(float[] pose,int count)=>TraiggerMacTrackingReadBody(pose,count)!=0;
        void OnEnable(){status="Abriendo la cámara…";TraiggerMacTrackingStart();}
        void OnDisable(){TraiggerMacTrackingStop();}
        void Update(){
            int state=TraiggerMacTrackingReadFace(values,40);
            if(state<0){status=Text((b,n)=>TraiggerMacTrackingStatus(b,n));return;}
            if(state==0){if(Time.unscaledTime-lastArrival>.5f)status=Text((b,n)=>TraiggerMacTrackingStatus(b,n));return;}
            if(values[16]<.5f){status=Text((b,n)=>TraiggerMacTrackingStatus(b,n));return;}
            latest=Convert(values);lastArrival=Time.unscaledTime;
            status=Text((b,n)=>TraiggerMacTrackingStatus(b,n));
        }
#endif
        // Orden del búfer nativo: 0 giro, 1 arriba/abajo, 2 inclinación (grados, respecto a la pantalla),
        // 3 jawOpen, 4-5 eyeBlink izq/der, 6-7 mouthSmile izq/der, 8-11 eyeLook In/Out izq/der, 12-15 eyeLook Up/Down izq/der,
        // 16 cara visible, 17 mouthFunnel, 18 mouthPucker; 19–38: cejas, ojos, carrillos y muecas.
        // 39: tongueOut (lengua).
        // Los búferes antiguos siguen siendo válidos: los canales ausentes quedan a cero. Izquierda y derecha son las del usuario.
        public FaceFrame Convert(float[] v){
            if(v==null||v.Length<17)return null;
            Center(v);
            float yaw=pose[0],pitch=pose[1],roll=pose[2];
            // En espejo, girar a tu izquierda mira hacia la izquierda de la pantalla y la inclinación se refleja.
            if(mirror){yaw=-yaw;roll=-roll;}
            if(invertYaw)yaw=-yaw;if(invertPitch)pitch=-pitch;if(invertRoll)roll=-roll;
            float blinkL=v[4],blinkR=v[5];if(swapEyes){float t=blinkL;blinkL=blinkR;blinkR=t;}
            // Mirada horizontal hacia la izquierda del usuario: ojo izquierdo hacia fuera y ojo derecho hacia dentro.
            float lookUserLeft=(pose[3]+pose[5])*.5f,lookUp=(pose[4]+pose[6])*.5f;
            float gazeX=(mirror?-lookUserLeft:lookUserLeft)*gazeGain;
            float sign=mirror?-1:1;
            var gazeLeft=new Vector2(sign*pose[3],pose[4])*gazeGain;
            var gazeRight=new Vector2(sign*pose[5],pose[6])*gazeGain;
            if(swapEyes){var temp=gazeLeft;gazeLeft=gazeRight;gazeRight=temp;}
            float jaw=v[3];
            if(!trueDepth&&v.Length>43&&v[40]+v[41]+v[42]+v[43]>0){
                // Face ID: apertura = labios separados (mandíbula menos «labios juntos») más labio de arriba/abajo.
                // Se normaliza con tu propio máximo al hablar (sube al instante, baja en ~15 s) para que hablar
                // flojito también abra la boca; por debajo de 0,04 se considera cerrada.
                float lips=Mathf.Max(0,v[3]-v[40]*.9f)+.6f*(v[41]+v[42])*.5f+.25f*v[43];
                // El máximo se limita a 0,55 y baja en ~5 s: un bostezo o una carcajada no deja la boca «encogida».
                mouthPeak=Mathf.Min(.55f,Mathf.Max(lips,Mathf.MoveTowards(mouthPeak,.35f,Time.unscaledDeltaTime/5)));
                // Reposo adaptativo: baja rápido hacia el mínimo y sube muy despacio, para que la boca cerrada sea 0.
                mouthRest=lips<mouthRest?Mathf.MoveTowards(mouthRest,lips,Time.unscaledDeltaTime*.5f):Mathf.MoveTowards(mouthRest,Mathf.Min(lips,.25f),Time.unscaledDeltaTime*.01f);
                float rest=mouthRest+.05f;
                float open=Mathf.Clamp01(Mathf.Max((lips-rest)/Mathf.Max(.18f,mouthPeak-rest),(lips-rest)*2f));
                if(v[3]<.08f&&v[40]>.15f)open*=.3f;  // mandíbula quieta y labios juntos: cerrada
                jaw=Mathf.Max(jaw,Mathf.Pow(open,.8f));
            }
            // También se admiten fotogramas de Mac y MediaPipe con menos canales.
            float Channel(int i)=>i<v.Length?Mathf.Clamp01(v[i]):0;
            return new FaceFrame{version=1,sequence=++sequence,headYaw=Mathf.Clamp(yaw,-60,60),headPitch=Mathf.Clamp(pitch,-45,45),headRoll=Mathf.Clamp(roll,-45,45),
                independentEyes=true,eyeLookLeftX=Mathf.Clamp(gazeLeft.x,-1,1),eyeLookLeftY=Mathf.Clamp(gazeLeft.y,-1,1),eyeLookRightX=Mathf.Clamp(gazeRight.x,-1,1),eyeLookRightY=Mathf.Clamp(gazeRight.y,-1,1),
                jawOpen=jaw,eyeBlinkLeft=blinkL,eyeBlinkRight=blinkR,mouthSmileLeft=v[6],mouthSmileRight=v[7],
                eyeLookX=Mathf.Clamp(gazeX,-1,1),eyeLookY=Mathf.Clamp(lookUp*gazeGain,-1,1),
                mouthFunnel=v.Length>18?v[17]:0,mouthPucker=v.Length>18?v[18]:0,
                browInnerUp=v.Length>19?Mathf.Clamp01(v[19]):0,
                browDownLeft=v.Length>20?Mathf.Clamp01(v[20]):0,
                browDownRight=v.Length>21?Mathf.Clamp01(v[21]):0,
                browOuterUpLeft=v.Length>22?Mathf.Clamp01(v[22]):0,
                browOuterUpRight=v.Length>23?Mathf.Clamp01(v[23]):0,
                eyeWideLeft=v.Length>24?Mathf.Clamp01(v[24]):0,
                eyeWideRight=v.Length>25?Mathf.Clamp01(v[25]):0,
                eyeSquintLeft=v.Length>26?Mathf.Clamp01(v[26]):0,
                eyeSquintRight=v.Length>27?Mathf.Clamp01(v[27]):0,
                cheekPuff=v.Length>28?Mathf.Clamp01(v[28]):0,
                cheekSquintLeft=v.Length>29?Mathf.Clamp01(v[29]):0,
                cheekSquintRight=v.Length>30?Mathf.Clamp01(v[30]):0,
                mouthFrownLeft=v.Length>31?Mathf.Clamp01(v[31]):0,
                mouthFrownRight=v.Length>32?Mathf.Clamp01(v[32]):0,
                mouthLeft=v.Length>33?Mathf.Clamp01(v[33]):0,
                mouthRight=v.Length>34?Mathf.Clamp01(v[34]):0,
                mouthPressLeft=v.Length>35?Mathf.Clamp01(v[35]):0,
                mouthPressRight=v.Length>36?Mathf.Clamp01(v[36]):0,
                noseSneerLeft=v.Length>37?Mathf.Clamp01(v[37]):0,
                noseSneerRight=v.Length>38?Mathf.Clamp01(v[38]):0,
                mouthClose=Channel(40),
                jawLeft=Channel(44),
                jawRight=Channel(45),
                jawForward=Channel(46),
                mouthDimpleLeft=Channel(47),
                mouthDimpleRight=Channel(48),
                mouthRollLower=Channel(49),
                mouthRollUpper=Channel(50),
                mouthShrugLower=Channel(51),
                mouthShrugUpper=Channel(52),
                mouthLowerDownLeft=Channel(53),
                mouthLowerDownRight=Channel(54),
                mouthUpperUpLeft=Channel(55),
                mouthUpperUpRight=Channel(56),
                mouthStretchLeft=Channel(57),
                mouthStretchRight=Channel(58),
                tongueOut=v.Length>39?Mathf.Clamp01(v[39]):0};
        }
    }
}
