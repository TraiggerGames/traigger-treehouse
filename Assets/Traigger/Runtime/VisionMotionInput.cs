using System;
using System.Runtime.InteropServices;
using UnityEngine;
namespace Traigger {
    // Recibe del host de Vision Pro la pose de la cabeza y de las manos (ARKit) y la convierte en controles del
    // personaje: inclinar, girar y asentir con tu cabeza; levantar los brazos con tus manos. Los ojos y la cara no
    // llegan: visionOS no da a las apps el seguimiento ocular ni las cámaras internas.
    public class VisionMotionInput : MonoBehaviour {
        [Serializable] class V3 {public float x,y,z;public Vector3 v=>new Vector3(x,y,-z);}
        [Serializable] class Q4 {public float x,y,z,w;}
        [Serializable] class Head {public V3 position;public Q4 rotation;}
        [Serializable] class Hand {public bool tracked,controller,precise;public V3 opticalWrist;public V3 wrist;public float pinch;public float sampleAge;public float[] curls;public V3 fwd,across,elbow,thumbTip,indexTip;}
        [Serializable] class BodyArm {public float raise=-1,bend,forward;public bool up;}
        [Serializable] class BodyLeg {public float spread=999,bend;}
        [Serializable] class Frame {public bool controls;public int actions;public float moveX,moveY;public float stickX,stickY;public bool body,body3D;public float roll=999,yaw=999,pitch=999,lean=999;public BodyArm armLeft,armRight;public BodyLeg legLeft,legRight;public string bodyStatus;public Head head;public Hand left,right;public int headSamples=-1;public float voice=-1,zcr=-1,low=-1,f0=-1;public string voiceStatus,sensors,speechText,speechStatus,emotion,emotionCue;public float emotionLevel=-1;public bool immersive;}
        Vector2 movement;
        int held,pressed;
        float lastControls=-100;
        public Vector2 Walk=>immersive&&gripMask==0&&Time.unscaledTime-lastControls<.2f?movement:Vector2.zero;
        public int TakeButtons(){
            int value=immersive&&gripMask==0&&Time.unscaledTime-lastControls<.2f?pressed:0;
            pressed=0;
            return value;
        }
        public Vector2 stick;public Vector3 leftWrist,rightWrist;
        // Hacia dónde apuntan los dedos, de meñique a índice, y un punto del antebrazo (solo manos, no mandos).
        public Vector3 leftFwd,rightFwd,leftAcross,rightAcross,leftElbow,rightElbow;public bool leftHasElbow,rightHasElbow;
        // Cuánto te has desplazado desde la calibración (m), en ejes del cuerpo: para inclinar el torso.
        public Vector3 headOffset;Vector3 headRest;
        // Tumbado o recostado: la postura al recentrar se toma entera (no solo el giro) como «de pie».
        public bool reclined,headReclined;
        // Ajustes independientes (Ajustar → Seguimiento · Cabeza / Cuerpo). Se guardan en el aparato.
        public float headTurn=1,headNod=1,headTilt=1;
        public bool bodyFollow=true;public float bodyFollowAngle=20,bodyFollowTime=1.2f,torsoLean=1;
        static readonly string[] Saved={"headTurn","headNod","headTilt","bodyFollow","bodyFollowAngle","bodyFollowTime","torsoLean"};
        void Awake(){foreach(var k in Saved){var key="traigger.ctl.vision."+k;if(!PlayerPrefs.HasKey(key))continue;var f=GetType().GetField(k);float v=PlayerPrefs.GetFloat(key);
            if(f.FieldType==typeof(bool))f.SetValue(this,v>.5f);else f.SetValue(this,v);}}
        public bool hasHead {get;private set;}
        public float yaw,pitch,roll;              // grados respecto a la postura de calibración
        // Giro estimado del cuerpo (Vision Pro no ve el torso): sigue despacio a la cabeza, y solo lo que pasa de 20°.
        // Las muñecas se miden respecto a él, así al girarte en la silla las manos no cruzan el cuerpo del personaje.
        public float torsoYaw;float torsoAt=-1;
        public float leftArm,rightArm;            // 0 = mano baja, 1 = mano a la altura de la cabeza
        public bool leftTracked,rightTracked,leftPinch,rightPinch;
        public float[] leftCurls=new float[5],rightCurls=new float[5];public float lastLeftHand=-100,lastRightHand=-100;
        // Mantener cada dedo por separado para que una oclusión breve no abra toda la mano.
        readonly float[] expires=new float[10], neutral=new float[10], sum=new float[10];
        public float shoulderHalf=.17f;
        // Cada mando tiene su propio eje y su propio punto de agarre.
        sealed class Grip {
            public bool live,ready;
            Quaternion zero,average;
            Vector3 offset,measured;
            int opticalCount;
            public float half=.17f;
            float width;
            Vector3 first;
            public bool Collect(Hand hand,Vector3 wrist,Vector3 forward,Vector3 across,Quaternion inv,int count,float side){
                if(!live||!hand.precise||wrist.z<.18f||side*wrist.x<.08f||side*wrist.x>.35f||
                   Vector3.Cross(forward,across).sqrMagnitude<.5f)return false;
                var pose=Quaternion.LookRotation(forward,across);
                if(count==0){
                    first=wrist;average=pose;width=0;measured=Vector3.zero;opticalCount=0;
                }else if(Vector3.Distance(first,wrist)>.045f||Quaternion.Angle(average,pose)>10)return false;
                average=Quaternion.Slerp(average,pose,1f/(count+1));
                width+=side*wrist.x;
                if(hand.opticalWrist!=null){
                    var delta=inv*(hand.opticalWrist.v-hand.wrist.v);
                    if(delta.magnitude<.16f){measured+=Quaternion.Inverse(pose)*delta;opticalCount++;}
                }
                return true;
            }
            public void Save(int count){
                zero=Quaternion.Inverse(average);
                half=Mathf.Clamp(width/count,.14f,.23f);
                // Sin mano visible estimar la muñeca 7 cm detrás del agarre.
                offset=opticalCount>=count/2?measured/opticalCount:zero*(Vector3.back*.07f);
                ready=true;
            }
            public void Apply(ref Vector3 wrist,ref Vector3 forward,ref Vector3 across){
                if(!live||!ready||Vector3.Cross(forward,across).sqrMagnitude<.5f)return;
                var pose=Quaternion.LookRotation(forward,across);
                wrist+=pose*offset;
                // El agarre neutro apunta al frente, con ambos pulgares arriba.
                var relative=pose*zero;
                forward=relative*Vector3.forward;
                across=relative*Vector3.up;
            }
        }
        Grip leftGrip=new Grip(),rightGrip=new Grip();
        int gripMask,gripSamples;
        float gripStart;
        string gripMessage="";
        public float Shoulder(bool left){
            var grip=left?leftGrip:rightGrip;
            return grip.live&&grip.ready?grip.half:shoulderHalf;
        }
        public void CalibrateControllers(int mask){
            gripMask=mask&3;gripSamples=0;start=0;
            gripStart=Time.unscaledTime+3;
            gripMessage="";
            if(gripMask==0){
                leftGrip=new Grip();rightGrip=new Grip();
                gripMessage="Ajustes de mandos borrados";
            }
        }
        public string ControllerReport(){
            float now=Time.unscaledTime;
            string State(Grip g)=>g.live&&now-lastArrival<.35f?(g.ready?"calibrado":"detectado"):"sin señal";
            if(gripMask!=0&&now>gripStart+9){gripMask=0;gripMessage="Reintenta con los mandos visibles y quietos";}
            string text=gripMask==0?gripMessage:now<gripStart?"Prepárate "+Mathf.CeilToInt(gripStart-now)+" s":"Mantén la postura "+gripSamples+"/18";
            return "Izq. "+State(leftGrip)+" · Der. "+State(rightGrip)+"  "+text;
        }
        void UpdateControllers(Frame f,Quaternion inv){
            leftGrip.live=leftTracked&&f.left.controller;
            rightGrip.live=rightTracked&&f.right.controller;
            float elapsed=Time.unscaledTime-gripStart;
            if(gripMask!=0&&elapsed>=0&&elapsed<=9){
                bool l=(gripMask&1)!=0,r=(gripMask&2)!=0;
                bool ok=(!l||leftGrip.Collect(f.left,leftWrist,leftFwd,leftAcross,inv,gripSamples,-1))
                     &&(!r||rightGrip.Collect(f.right,rightWrist,rightFwd,rightAcross,inv,gripSamples,1));
                gripSamples=ok?gripSamples+1:0;
                // Aplicar ambos a la vez únicamente tras una serie estable.
                if(gripSamples>=18){
                    if(l)leftGrip.Save(gripSamples);
                    if(r)rightGrip.Save(gripSamples);
                    gripMask=0;gripMessage="Calibración aplicada";
                }
            }
            leftGrip.Apply(ref leftWrist,ref leftFwd,ref leftAcross);
            rightGrip.Apply(ref rightWrist,ref rightFwd,ref rightAcross);
        }
        float start, widthSum;
        int samples;
        string result="";
        // Datos crudos para los gestos de mano (StudioController.HandGestures.cs): dedos y puntas en el espacio del casco.
        public struct GestureHand{public bool ok;public float at;public float[] curls;public Vector3 wrist,thumbTip,indexTip;}
        public GestureHand leftGesture,rightGesture;
        void ReadGestureHand(Hand h,ref GestureHand g){
            bool ok=h!=null&&h.tracked&&!h.controller&&h.sampleAge>=0&&h.sampleAge<.3f&&h.curls!=null&&h.curls.Length==5&&h.wrist!=null&&h.thumbTip!=null&&h.indexTip!=null;
            g.ok=ok;if(!ok)return;
            g.at=Time.unscaledTime;g.curls=(float[])h.curls.Clone();g.wrist=h.wrist.v;g.thumbTip=h.thumbTip.v;g.indexTip=h.indexTip.v;
        }
        bool ReadCurls(Hand h,float[] target){
            if(h==null||!h.tracked||!(h.sampleAge>=0&&h.sampleAge<.3f)||h.curls==null||h.curls.Length!=5)return false;
            int offset=target==leftCurls?0:5;
            bool valid=false;
            for(int i=0;i<5;i++){
                float value=h.curls[i];
                if(!(value>=0&&value<=1))continue;
                target[i]=value;
                expires[offset+i]=Time.unscaledTime+.3f-h.sampleAge;
                valid=true;
            }
            return valid;
        }
        // Normalizar cada dedo humano antes de juntar anular y meñique.
        float Flex(int i){
            float raw=i<5?leftCurls[i]:rightCurls[i-5];
            return Mathf.InverseLerp(neutral[i],.82f,raw);
        }
        bool Visible(bool left,int d){
            int i=(left?0:5)+d;
            return expires[i]>Time.unscaledTime||(d==3&&expires[i+1]>Time.unscaledTime);
        }
        public float Finger(bool left,int d){
            int i=(left?0:5)+d;
            float now=Time.unscaledTime;
            if(d==3&&expires[i+1]>now){
                if(expires[i]<=now)return Flex(i+1);
                return (Flex(i)+Flex(i+1))*.5f;
            }
            return expires[i]>now?Flex(i):0;
        }
        float testEnd,standingHeight,headHeight,legStart;
        bool legEnabled;
        public bool testingDigits=>Time.unscaledTime<testEnd;
        public void TestDigits(){testEnd=Time.unscaledTime+6;}
        public float TestCurl(int d){
            float t=6-(testEnd-Time.unscaledTime);
            return Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Clamp01(t<4?t-d:(t-4)*.5f)),2);
        }
        // El visor aporta altura, no posiciones independientes de pies y rodillas.
        public bool LegEstimateActive=>legEnabled&&immersive&&hasHead&&Time.unscaledTime-lastArrival<.35f;
        public float KneeEstimate=>85*Mathf.InverseLerp(.035f,.34f,standingHeight-headHeight);
        public void CalibrateLegs(bool enable){
            legEnabled=false;
            legStart=enable?Time.unscaledTime+3:0;
        }
        public string LegReport(){
            if(legsLive)return "Piernas del sensor externo";
            if(legStart>0)return Time.unscaledTime<legStart?"Postura de reposo en "+Mathf.CeilToInt(legStart-Time.unscaledTime)+" s":"Esperando posición del visor";
            return LegEstimateActive?"Rodillas estimadas "+Mathf.RoundToInt(KneeEstimate)+"°":"Estimación desactivada";
        }
        public void StartHandCalibration(){
            gripMask=0;start=Time.unscaledTime+3;
            result="";
            samples=0; widthSum=0;
            Array.Clear(sum,0,sum.Length);
        }
        void MeasureHands(){
            if(start==0||Time.unscaledTime<start||Time.unscaledTime>start+8||!leftTracked||!rightTracked)return;
            float width=(rightWrist.x-leftWrist.x)*.5f;
            if(width<.12f||width>.26f||leftWrist.z<.18f||rightWrist.z<.18f)return;
            for(int i=0;i<10;i++){
                float curl=(i<5?leftCurls:rightCurls)[i%5];
                // Basta ver uno de los dos dedos exteriores.
                if(expires[i]<Time.unscaledTime+.12f){
                    if(i%5<3||expires[i%5==3?i+1:i-1]<Time.unscaledTime+.12f)return;
                }else if(curl>.5f)return;
            }
            // Promediar varias lecturas antes de sustituir la calibración anterior.
            for(int i=0;i<10;i++)sum[i]+=expires[i]>=Time.unscaledTime+.12f?(i<5?leftCurls:rightCurls)[i%5]:neutral[i];
            widthSum+=width;
            if(++samples<12)return;
            shoulderHalf=Mathf.Clamp(widthSum/samples,.14f,.23f);
            for(int i=0;i<10;i++)neutral[i]=Mathf.Min(.32f,sum[i]/samples);
            start=0;
            result="Calibración aplicada";
        }
        public string HandReport(){
            float now=Time.unscaledTime;
            string line=testingDigits?"Prueba del rig":result;
            if(start>0)line=now<start?"Prepárate "+Mathf.CeilToInt(start-now):now>start+8?"Reintenta con ambas manos visibles":"Mantén las manos abiertas";
            for(int side=0;side<2;side++){
                line+=side==0?"  Izq.":"  Der.";
                for(int d=0;d<4;d++)line+=Visible(side==0,d)?" "+Mathf.RoundToInt(Finger(side==0,d)*100):" –";
            }
            return line;
        }
        public float lastArrival=-100;
        // Diagnóstico y estado del host (se muestran en el panel).
        public int messages,headSamplesReceived;public string sensorStatus="Sensores apagados (modo compartido)",voiceStatus="Esperando micrófono";public bool immersive;
        // Boca con la voz aislada por Apple: puerta de ruido que sólo abre con voz cercana y clara.
        public Vector2 elbowBend,armForward;
        public float lastBody=-100,bodyRoll,bodyYaw,bodyPitch,bodyArmLeft,bodyArmRight,bodyLean,bodyLegSpreadLeft,bodyLegSpreadRight,bodyKneeLeft,bodyKneeRight,lastLegs=-100;public bool bodyLeftTracked,bodyRightTracked,body3D;
        public string bodyStatus="Sin sensor de cuerpo";float pitchRest;bool pitchCalibrated;
        public bool bodyLive=>Time.unscaledTime-lastBody<.5f;
        public bool legsLive=>Time.unscaledTime-lastLegs<.5f;
        public float voiceOpen {get;private set;}public float voiceZcr,voiceLow,voicePitch;
        // Frases entendidas en el casco y la emoción que el modelo local les asigna (ver TraiggerSpeech.swift).
        public string speechText="",speechStatus="Sin reconocimiento de voz",wordEmotion,emotionCue;public float wordEmotionLevel,wordEmotionTime=-100;public float lastVoice=-100;
        [Range(.5f,4)]public float voiceSensitivity=1.5f;float floor=.002f,peak=.03f;
#if UNITY_VISIONOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void TraiggerVisionRequest(string request);
#else
        static void TraiggerVisionRequest(string request){}
#endif
        public void SetSpeechLanguage(string code){TraiggerVisionRequest("speech:lang:"+code);}
        public void OpenRelaySettings(){TraiggerVisionRequest("relay:settings");}
        public void SetSensors(bool on){sensorStatus=on?"Abriendo espacio de sensores…":"Cerrando sensores…";TraiggerVisionRequest(on?"sensors:on":"sensors:off");}
        // La cabeza y el cuerpo tienen cada uno su postura de referencia y se recentran por separado.
        Quaternion reference=Quaternion.identity,headReference=Quaternion.identity;bool calibrated,headCalibrated;
        public void Recenter(){RecenterHead();RecenterBody();}
        public void RecenterHead(){headCalibrated=false;pitchCalibrated=false;}
        public void RecenterBody(){calibrated=false;torsoYaw=0;headOffset=Vector3.zero;}
        // ARKit usa mano derecha (z hacia el usuario); se convierte a la convención de Unity.
        public void OnNative(string json){
            Frame f;try{f=JsonUtility.FromJson<Frame>(json);}catch{return;}
            if(f==null)return;messages++;
            // Sólo consumir pulsaciones nuevas, aunque lleguen muchos mensajes por segundo.
            if(f.controls){
                lastControls=Time.unscaledTime;
                var raw=Vector2.ClampMagnitude(new Vector2(f.moveX,f.moveY),1);
                movement=raw.normalized*Mathf.InverseLerp(.18f,1,raw.magnitude);
                pressed|=f.actions&~held;
                held=f.actions;
            }
            if(ReadCurls(f.left,leftCurls))lastLeftHand=Time.unscaledTime;
            if(ReadCurls(f.right,rightCurls))lastRightHand=Time.unscaledTime;
            ReadGestureHand(f.left,ref leftGesture);ReadGestureHand(f.right,ref rightGesture);
            if(!string.IsNullOrEmpty(f.voiceStatus))voiceStatus=f.voiceStatus;
            if(!string.IsNullOrEmpty(f.speechStatus))speechStatus=f.speechStatus;
            if(!string.IsNullOrEmpty(f.speechText))speechText=f.speechText;
            if(!string.IsNullOrEmpty(f.emotion)){emotionCue=f.emotionCue;wordEmotion=f.emotion;wordEmotionLevel=Mathf.Clamp01(f.emotionLevel);wordEmotionTime=Time.unscaledTime;return;}
            if(!string.IsNullOrEmpty(f.speechText)||!string.IsNullOrEmpty(f.speechStatus))return;
            if(!string.IsNullOrEmpty(f.bodyStatus))bodyStatus=f.bodyStatus;
            // Cuerpo desde un iPhone o iPad en modo sensor (no hace falta el espacio inmersivo).
            if(f.body){
                lastBody=Time.unscaledTime;bodyStatus="Sensor de cuerpo conectado";body3D=f.body3D;
                // Inclinación del torso: solo el modo 3D (ARKit) la mide.
                bodyLean=f.lean<900?Mathf.Lerp(bodyLean,f.lean,.4f):Mathf.MoveTowards(bodyLean,0,Time.unscaledDeltaTime*20);
                if(f.roll<900){bodyRoll=Mathf.Lerp(bodyRoll,f.roll,.5f);bodyYaw=Mathf.Lerp(bodyYaw,f.yaw*35,.5f);bodyPitch=Mathf.Lerp(bodyPitch,(f.pitch-pitchRest)*-40,.5f);if(!pitchCalibrated){pitchRest=f.pitch;pitchCalibrated=true;}}
                bodyLeftTracked=f.armLeft!=null&&f.armLeft.raise>=0;bodyRightTracked=f.armRight!=null&&f.armRight.raise>=0;
                // Mantener por separado la flexión del codo y el avance en metros.
                elbowBend=new Vector2(bodyLeftTracked?Mathf.Clamp(f.armLeft.bend,0,135):0,bodyRightTracked?Mathf.Clamp(f.armRight.bend,0,135):0);
                armForward=new Vector2(bodyLeftTracked?Mathf.Clamp(f.armLeft.forward,-1,1):0,bodyRightTracked?Mathf.Clamp(f.armRight.forward,-1,1):0);
                if(bodyLeftTracked)bodyArmLeft=Mathf.Lerp(bodyArmLeft,f.armLeft.raise,.5f);
                if(bodyRightTracked)bodyArmRight=Mathf.Lerp(bodyArmRight,f.armRight.raise,.5f);
                // Piernas (solo cuerpo 3D): apertura del muslo y flexión de la rodilla, en grados.
                if(f.legLeft!=null&&f.legLeft.spread<900&&f.legRight!=null&&f.legRight.spread<900){
                    lastLegs=Time.unscaledTime;
                    bodyLegSpreadLeft=Mathf.Lerp(bodyLegSpreadLeft,f.legLeft.spread,.4f);bodyLegSpreadRight=Mathf.Lerp(bodyLegSpreadRight,f.legRight.spread,.4f);
                    bodyKneeLeft=Mathf.Lerp(bodyKneeLeft,f.legLeft.bend,.4f);bodyKneeRight=Mathf.Lerp(bodyKneeRight,f.legRight.bend,.4f);
                }
                return;
            }
            if(!string.IsNullOrEmpty(f.sensors)){sensorStatus=f.sensors;immersive=f.immersive;if(!immersive){held=pressed=0;movement=Vector2.zero;gripMask=0;leftGrip.live=rightGrip.live=false;CalibrateLegs(false);hasHead=false;leftTracked=rightTracked=false;}}
            if(f.voice>=0){Voice(f.voice);if(f.zcr>=0){voiceZcr=f.zcr;voiceLow=f.low;}if(f.f0>=0)voicePitch=f.f0;return;}
            if(f.headSamples>=0)headSamplesReceived=f.headSamples;
            if(f.head!=null&&f.head.position!=null&&f.head.rotation!=null&&(f.head.rotation.w!=0||f.head.rotation.x!=0)){
                lastArrival=Time.unscaledTime;
                var q=new Quaternion(-f.head.rotation.x,-f.head.rotation.y,f.head.rotation.z,f.head.rotation.w);
                if(!calibrated){
                    var up=q*Vector3.up;reclined=Vector3.Angle(up,Vector3.up)>35;
                    reference=reclined?q:Quaternion.Euler(0,q.eulerAngles.y,0);headRest=f.head.position.v;calibrated=true;}
                if(!headCalibrated){headReclined=Vector3.Angle(q*Vector3.up,Vector3.up)>35;headReference=headReclined?q:Quaternion.Euler(0,q.eulerAngles.y,0);headCalibrated=true;}
                var e=(Quaternion.Inverse(headReference)*q).eulerAngles;
                yaw=Mathf.DeltaAngle(0,e.y)*headTurn;pitch=-Mathf.DeltaAngle(0,e.x)*headNod;roll=-Mathf.DeltaAngle(0,e.z)*headTilt;hasHead=true;
                float bodyYawOfHead=Mathf.DeltaAngle(0,(Quaternion.Inverse(reference)*q).eulerAngles.y);
                float step=torsoAt<0?0:Mathf.Clamp(Time.unscaledTime-torsoAt,0,.2f);torsoAt=Time.unscaledTime;
                float follow=bodyFollow?Mathf.Sign(bodyYawOfHead)*Mathf.Max(0,Mathf.Abs(bodyYawOfHead)-bodyFollowAngle)*.85f:0;
                torsoYaw=Mathf.Lerp(torsoYaw,follow,1-Mathf.Exp(-step/Mathf.Max(.1f,bodyFollowTime)));
                var torsoFrame=reference*Quaternion.Euler(0,torsoYaw,0);
                Vector3 head=f.head.position.v;
                Arm(f.left,head,ref leftArm,ref leftTracked,ref leftPinch);Arm(f.right,head,ref rightArm,ref rightTracked,ref rightPinch);
                stick=Vector2.ClampMagnitude(new Vector2(f.stickX,f.stickY),1);
                // Las muñecas se miden desde el visor, en los ejes de la calibración.
                if(leftTracked)leftWrist=Quaternion.Inverse(torsoFrame)*(f.left.wrist.v-head);
                if(rightTracked)rightWrist=Quaternion.Inverse(torsoFrame)*(f.right.wrist.v-head);
                var inv=Quaternion.Inverse(torsoFrame);
                headOffset=Vector3.Lerp(headOffset,Quaternion.Inverse(reference)*(head-headRest),.3f);
                if(leftTracked)Orient(f.left,head,inv,ref leftFwd,ref leftAcross,ref leftElbow,ref leftHasElbow);
                if(rightTracked)Orient(f.right,head,inv,ref rightFwd,ref rightAcross,ref rightElbow,ref rightHasElbow);
                headHeight=head.y;
                if(legStart>0&&Time.unscaledTime>=legStart){
                    standingHeight=headHeight;
                    legEnabled=true;
                    legStart=0;
                }
                UpdateControllers(f,inv);
                if(!leftGrip.live&&!rightGrip.live)MeasureHands();
            }
        }
        void Voice(float rms){
            float dt=Mathf.Clamp(Time.unscaledTime-lastVoice,.001f,.1f);lastVoice=Time.unscaledTime;
            // Fondo: baja enseguida al silencio y sube muy despacio (no se "come" una frase larga). Basado en tiempo,
            // no en número de mensajes. Pico: tu volumen de voz, que decae despacio.
            floor=rms<floor?Mathf.Lerp(floor,rms,1-Mathf.Exp(-8*dt)):Mathf.Lerp(floor,rms,1-Mathf.Exp(-.05f*dt));
            peak=Mathf.Max(Mathf.Lerp(peak,Mathf.Max(floor*5,.01f),1-Mathf.Exp(-.1f*dt)),rms);
            // La voz del usuario ya llega aislada; además se exige estar claramente por encima del fondo.
            float gate=floor*2.5f+.002f;
            float level=Mathf.Clamp01((rms-gate)/Mathf.Max(.004f,(peak-gate)/voiceSensitivity));
            voiceOpen=level>voiceOpen?level:Mathf.MoveTowards(voiceOpen,level,dt*7);
        }
        void Update(){if(Time.unscaledTime-lastVoice>.3f)voiceOpen=Mathf.MoveTowards(voiceOpen,0,Time.unscaledDeltaTime*6);}
        static void Orient(Hand h,Vector3 head,Quaternion inv,ref Vector3 fwd,ref Vector3 across,ref Vector3 elbow,ref bool hasElbow){
            var a=h.fwd!=null?h.fwd.v:Vector3.zero;var b=h.across!=null?h.across.v:Vector3.zero;
            if(a.sqrMagnitude>1e-6f&&b.sqrMagnitude>1e-6f){fwd=(inv*a).normalized;across=(inv*b).normalized;}else fwd=Vector3.zero;
            hasElbow=h.elbow!=null&&h.elbow.v.sqrMagnitude>1e-6f;if(hasElbow)elbow=inv*(h.elbow.v-head);
        }
        static void Arm(Hand h,Vector3 head,ref float arm,ref bool tracked,ref bool pinch){
            tracked=h!=null&&h.tracked&&h.wrist!=null&&h.sampleAge>=0&&h.sampleAge<.3f;if(!tracked){return;}
            // Altura de la muñeca: 0,6 m por debajo de la cabeza = brazo bajado; a la altura de la cabeza = levantado.
            arm=Mathf.Clamp01(Mathf.InverseLerp(-.6f,0,h.wrist.v.y-head.y));pinch=h.pinch<.02f;
        }
    }
}
