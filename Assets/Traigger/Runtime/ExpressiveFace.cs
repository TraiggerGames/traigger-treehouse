using UnityEngine;
namespace Traigger {
    // Personalidad para la cara medida con una cámara normal (Mac, sin TrueDepth). La cámara da poco detalle y con retraso:
    // los párpados medidos llegan a ~30 Hz con ~100 ms de demora y sin muecas finas. En vez de copiarlos tal cual, aquí se
    // reproduce cada pestañeo como una animación con la curva de uno real (cierra deprisa, abre más despacio), con variantes
    // de carácter, y se añade lo que la cámara no ve: ojos felices al sonreír, pupilas grandes y una ceja pícara.
    //  · Normal: ~220 ms. Lento y tierno (al sonreír, o a veces): cierra, se queda un instante y abre despacio.
    //  · Doble pestañeo, de vez en cuando. Si mantienes los ojos cerrados, siguen cerrados (no se «arrepiente»).
    //  · Guiño: si un ojo está cerrado y el otro abierto, se respeta, con carita (mejilla arriba, sonrisa de lado).
    //  · Si pasan unos segundos sin pestañear, pestañea solo (los ojos fijos dan miedo).
    public class ExpressiveFace {
        public bool enabled=true;
        struct Raw{public float blinkL,blinkR,squintL,squintR,cheekL,cheekR,browUpL,browUpR,smileL,smileR,jaw,wide;}
        enum Phase{Idle,Closing,Hold,Opening}
        Phase phase=Phase.Idle;float phaseTime,closeTime=.07f,holdTime=.03f,openTime=.13f,peak=1;bool slowBlink;
        float nextAuto=2.2f,doubleAt=-1,winkSince=-1,lastBlink;int lastSequence=-1,overCount;
        Raw raw;float smile,smirk,lidL,lidR,partialL,partialR;bool winking;
        public float pupil=1;             // 1 = normal; hasta ~1,12 con ternura
        float Ease(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
        float Rand(float a,float b)=>Random.Range(a,b);
        void StartBlink(float t){
            slowBlink=smile>.3f?Random.value<.55f:Random.value<.12f;
            if(slowBlink){closeTime=Rand(.11f,.15f);holdTime=Rand(.09f,.16f);openTime=Rand(.2f,.28f);}
            else{closeTime=Rand(.06f,.085f);holdTime=Rand(.02f,.045f);openTime=Rand(.11f,.16f);}
            peak=1;phase=Phase.Closing;phaseTime=0;lastBlink=t;
            // Un pestañeo doble de cuando en cuando (nunca tras uno lento).
            doubleAt=!slowBlink&&Random.value<.16f?t+Rand(.17f,.26f):-1;
            nextAuto=t+Rand(2.6f,6.2f);
        }
        float Curve(){
            switch(phase){
                case Phase.Closing:return Ease(phaseTime/closeTime)*peak;
                case Phase.Hold:return peak;
                case Phase.Opening:return (1-Ease(phaseTime/openTime))*peak;
            }
            return 0;
        }
        // Se llama cada fotograma de Unity con la cara más reciente de la cámara; escribe el resultado en la misma cara.
        public void Process(FaceFrame f,float t,float dt){
            if(!enabled||f==null)return;
            // Solo se guardan las medidas de la cámara cuando llega una imagen nueva; así no se procesa dos veces la misma.
            if(f.sequence!=lastSequence){
                lastSequence=f.sequence;
                // Confirmación: un pestañeo real se ve cerrado en dos imágenes seguidas; un tic de la cámara dura una sola.
                overCount=Mathf.Max(f.eyeBlinkLeft,f.eyeBlinkRight)>.5f?overCount+1:0;
                raw=new Raw{blinkL=f.eyeBlinkLeft,blinkR=f.eyeBlinkRight,squintL=f.eyeSquintLeft,squintR=f.eyeSquintRight,cheekL=f.cheekSquintLeft,cheekR=f.cheekSquintRight,
                    browUpL=f.browOuterUpLeft,browUpR=f.browOuterUpRight,smileL=f.mouthSmileLeft,smileR=f.mouthSmileRight,jaw=f.jawOpen,wide=(f.eyeWideLeft+f.eyeWideRight)*.5f};
            }
            smile+=((raw.smileL+raw.smileR)*.5f-smile)*(1-Mathf.Exp(-dt/.25f));
            smirk+=((raw.smileL-raw.smileR)-smirk)*(1-Mathf.Exp(-dt/.18f));
            float m=Mathf.Max(raw.blinkL,raw.blinkR),asymmetry=Mathf.Abs(raw.blinkL-raw.blinkR);

            // Guiño: un ojo claramente cerrado y el otro abierto durante un momento.
            if(asymmetry>.5f&&Mathf.Min(raw.blinkL,raw.blinkR)<.3f){if(winkSince<0)winkSince=t;}else winkSince=-1;
            winking=winkSince>=0&&t-winkSince>.2f;

            if(!winking){
                // Disparo: cuando la cámara ve que los ojos empiezan a cerrarse, se lanza el pestañeo completo.
                if(phase==Phase.Idle&&(overCount>=2||m>.9f)&&t-lastBlink>.12f)StartBlink(t);
                else if(phase==Phase.Idle&&doubleAt>0&&t>=doubleAt){StartBlink(t);doubleAt=-1;}
                else if(phase==Phase.Idle&&t>=nextAuto)StartBlink(t);
            }else if(phase!=Phase.Idle)phase=Phase.Idle;

            phaseTime+=dt;
            if(phase==Phase.Closing&&phaseTime>=closeTime){phase=Phase.Hold;phaseTime=0;}
            if(phase==Phase.Hold){
                // Ojos cerrados a propósito: siguen cerrados mientras la cámara los vea cerrados.
                if(phaseTime>=holdTime&&m<=.55f){phase=Phase.Opening;phaseTime=0;}
            }
            if(phase==Phase.Opening&&phaseTime>=openTime){phase=Phase.Idle;phaseTime=0;}
            float animation=Curve();

            // Entrecerrar a medias (cansancio, sonrisa grande): se sigue con suavidad, ignorando el temblor de la cámara.
            float halfL=Mathf.Clamp01((raw.blinkL-.3f)/.5f)*.85f,halfR=Mathf.Clamp01((raw.blinkR-.3f)/.5f)*.85f;
            partialL+=(halfL-partialL)*(1-Mathf.Exp(-dt/.07f));partialR+=(halfR-partialR)*(1-Mathf.Exp(-dt/.07f));
            if(winking){
                // Guiño: cada ojo con su medida, pero con curva suave y rápida.
                lidL+=(raw.blinkL-lidL)*(1-Mathf.Exp(-dt/(raw.blinkL>lidL?.035f:.07f)));
                lidR+=(raw.blinkR-lidR)*(1-Mathf.Exp(-dt/(raw.blinkR>lidR?.035f:.07f)));
            }else{
                // Los dos párpados siguen la misma curva; solo el entrecerrado puede diferir un poco entre ojos.
                lidL=Mathf.Max(animation,phase==Phase.Idle?partialL:0);lidR=Mathf.Max(animation,phase==Phase.Idle?partialR:0);
            }
            f.eyeBlinkLeft=Mathf.Clamp01(lidL);f.eyeBlinkRight=Mathf.Clamp01(lidR);

            // Ojos felices: con una sonrisa grande los ojos se curvan y las mejillas suben (como un « ^ ^ » suave).
            float happy=Mathf.Clamp01((smile-.3f)/.5f);
            float slowBoost=phase!=Phase.Idle&&slowBlink?Mathf.Clamp01(animation)*.35f:0;
            float winkL=winking&&raw.blinkL>.5f?.8f:0,winkR=winking&&raw.blinkR>.5f?.8f:0;
            f.eyeSquintLeft=Mathf.Clamp01(Mathf.Max(raw.squintL,happy*.65f+slowBoost));f.eyeSquintRight=Mathf.Clamp01(Mathf.Max(raw.squintR,happy*.65f+slowBoost));
            f.cheekSquintLeft=Mathf.Clamp01(Mathf.Max(raw.cheekL,Mathf.Max(happy*.55f,winkL)));f.cheekSquintRight=Mathf.Clamp01(Mathf.Max(raw.cheekR,Mathf.Max(happy*.55f,winkR)));
            f.mouthSmileLeft=raw.smileL;f.mouthSmileRight=raw.smileR;f.browOuterUpLeft=raw.browUpL;f.browOuterUpRight=raw.browUpR;
            if(winking){
                // Guiño con carita: la sonrisa se tuerce hacia el lado del guiño y la ceja del otro ojo sube.
                f.mouthSmileLeft=Mathf.Max(raw.smileL,winkL);f.mouthSmileRight=Mathf.Max(raw.smileR,winkR);
                f.browOuterUpLeft=Mathf.Max(raw.browUpL,winkR>0?.7f:0);f.browOuterUpRight=Mathf.Max(raw.browUpR,winkL>0?.7f:0);
            }else{
                // Descaro: una sonrisa de lado levanta la ceja de ese lado y entrecierra un poco ese ojo.
                float cheeky=Mathf.Clamp01((Mathf.Abs(smirk)-.2f)/.35f)*(raw.jaw<.35f?1:0);
                if(smirk>0){f.browOuterUpLeft=Mathf.Max(raw.browUpL,cheeky*.75f);f.eyeSquintLeft=Mathf.Max(f.eyeSquintLeft,cheeky*.4f);}
                else{f.browOuterUpRight=Mathf.Max(raw.browUpR,cheeky*.75f);f.eyeSquintRight=Mathf.Max(f.eyeSquintRight,cheeky*.4f);}
            }
            // Ternura: las pupilas se agrandan con la sonrisa y los ojos muy abiertos (se suaviza para no «latir»).
            pupil+=(1+.12f*Mathf.Clamp01(smile*1.3f+raw.wide*.6f)-pupil)*(1-Mathf.Exp(-dt/.35f));
        }
    }
}
