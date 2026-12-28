using System;

namespace Traigger {
    // Recibe una muestra nueva de ARKit por llamada. El volumen nunca decide cuánto abrir.
    // 0 natural, 1 exige voz, 2 sólo cámara. La lengua tiene su propio umbral.
    public sealed class MouthGate {
        public const int Direct=3;
        // Se exige tono de voz además de volumen. Un soplido sin tono no confirma el habla.
        public static bool HasVoice(float level,float rms,float pitch,float crossings){
            return level>.065f&&rms>.003f&&pitch>=65&&pitch<=520&&crossings>=0&&crossings<.32f;
        }
        // El audio con demasiado ruido agudo o muy débil no refuerza el gesto.
        public static float LaughEnergy(float level,float rms,float crossings){
            return rms>.004f && crossings>.004f && crossings<.28f ? Unit((level-.09f)*1.6f) : 0;
        }
        float previousEnergy, pulseAt=-10, pulseLevel;
        string reason="Esperando cara",notice="";
        float noticeUntil=-1;
        public string Reason=>last<noticeUntil?notice:reason;
        float last=-10, voiceAt=-10, jawSince=-1, tongueSince=-1;
        float rest=.025f, sum, calibrateAt=-1, quietSince=-1;
        int samples;
        // La calibración de cara respeta la mirada, la pose, la lengua y el filtro de mandíbula.
        readonly float[] neutral=new float[59],accumulated=new float[59];
        bool fullFace,hasNeutral;
        static bool Adjustable(int i)=>i>=4&&i<=7||i>=17&&i<=38||i>=44&&i<59;
        public void ClearNeutral(){
            Reset();rest=.025f;hasNeutral=false;fullFace=false;
            notice="Calibración restablecida";noticeUntil=0;
        }
        public void ApplyNeutral(float[] v){
            if(!hasNeutral)return;
            for(int i=4;i<Math.Min(v.Length,neutral.Length);i++){
                if(!Adjustable(i))continue;
                v[i]=Unit((v[i]-neutral[i])/(1-neutral[i]));
            }
        }
        bool open, tongue;
        // Seguimos la subida desde el reposo para distinguirla de un valor fijo erróneo.
        float riseStart=-1, riseBase, previousGap;
        bool rising;
        float restSeen=-10, lastStrong=-10;
        public float Tongue { get; private set; }

        public void Reset(){
            displayed=pending=0;pendingAt=-10;
            last=voiceAt=-10;
            jawSince=tongueSince=quietSince=calibrateAt=-1;
            open=tongue=rising=false;riseStart=-1;restSeen=lastStrong=pulseAt=-10;previousEnergy=pulseLevel=0;
            Tongue=0;
            noticeUntil=-1;reason="Esperando cara";
        }
        public void Calibrate(float now,bool face=false){
            Reset();
            fullFace=face;calibrateAt=now+.8f;
        }
        static float Unit(float x)=>float.IsNaN(x)?0:Math.Min(1,Math.Max(0,x));

        // Solo guardamos una reapertura, durante un máximo de 40 ms.
        // Así un cierre entre vocales puede verse sin acumular retraso al hablar.
        float displayed,pending,pendingAt=-10;
        public bool TakeReopening(float now,out float value){
            value=pending;
            pending=0;
            if(value<=0 || now<pendingAt || now-pendingAt>.040f)return false;
            displayed=value;
            return true;
        }

        public float StepBatch(float[] batch,double[] times,int count,double origin,float[] values,
            bool speaking,int mode,float energy,ref int recovered,ref int skipped){
            if(count<=0)return 0;
            // Directo usa la misma muestra que ojos y cabeza. Nunca reproduce
            // una apertura anterior, aunque Unity reciba varias juntas.
            if(mode==Direct){
                pending=displayed=0;
                skipped+=count-1;
                Array.Copy(batch,(count-1)*values.Length,values,0,values.Length);
                return Step(values,(float)(times[count-1]-origin),false,Direct);
            }
            float newest=(float)(times[count-1]-origin);
            if(newest-last>.10f || newest<last)displayed=0;
            bool wasOpen=displayed>.045f;
            bool showPending=TakeReopening(newest,out float prior);
            float peak=showPending?prior:0;
            bool closed=false;
            for(int i=0;i<count;i++){
                if(times[count-1]-times[i]>.065){skipped++;continue;}
                if(i<count-1)recovered++;
                Array.Copy(batch,i*values.Length,values,0,values.Length);
                float sample=Step(values,(float)(times[i]-origin),speaking,mode,energy);
                // Un fallo de voz no implica cierre. Exigir labios juntos en cámara.
                if(wasOpen && !closed && sample==0 && Unit(values[3])-Unit(values[40])<=rest+.014f){
                    closed=true;
                    peak=0;
                }
                peak=Math.Max(peak,sample);
            }
            if(closed && peak>0){
                pending=peak;pendingAt=newest;
                peak=0;
            }
            displayed=peak;
            return peak;
        }

        // Si se pierde la cara a mitad de una frase, acompañar solo esa frase
        // durante una pausa corta. El sonido solo nunca inicia el movimiento.
        public static float BridgeSpeech(float age,float lastJaw,bool voice,float level,int mode){
            if(mode!=0 || !voice || age<0 || age>=.32f || lastJaw<.05f)return 0;
            return Math.Min(.32f,Math.Min(lastJaw,Unit(level)*.5f))*Unit((.32f-age)/.12f);
        }

        public float Step(float[] v,float now,bool speaking,int mode,float energy=0){
            // No sumar tiempo de una cara perdida ni mantener una sílaba antigua.
            if(now-last>.16f||now<last){
                open=tongue=rising=false;riseStart=-1;restSeen=lastStrong=pulseAt=-10;previousEnergy=pulseLevel=0;
                jawSince=tongueSince=quietSince=voiceAt=-1;
            }
            last=now;
            float jaw=Unit(v[3]), close=Unit(v[40]), lower=Unit(v[41]);
            float pressure=Math.Max(Unit(v[35]),Unit(v[36]));
            float nose=Math.Max(Unit(v[37]),Unit(v[38]));
            float cheek=Math.Max(Unit(v[28]),Math.Max(Unit(v[29]),Unit(v[30])));
            float sideways=Math.Max(Unit(v[43]),Math.Max(Unit(v[33]),Unit(v[34])));
            float gap=Math.Max(0,jaw-close);
            float outValue=Unit(v[39]);
            if(calibrateAt>=0){
                bool quiet=!speaking&&gap<.16f&&outValue<.12f&&Math.Max(nose,Math.Max(cheek,sideways))<.32f;
                if(fullFace){
                    for(int i=4;i<Math.Min(v.Length,neutral.Length);i++)
                        if(Adjustable(i)&&v[i]>.35f)quiet=false;
                }
                if(now>calibrateAt+5){
                    calibrateAt=-1;
                    noticeUntil=now+2;notice="Repite la calibración en reposo";
                    return 0;
                }
                if(now<calibrateAt||!quiet){quietSince=-1;samples=0;sum=0;}
                else{
                    if(quietSince<0){quietSince=now;samples=0;sum=0;}
                    if(fullFace){
                        if(samples==0)Array.Clear(accumulated,0,accumulated.Length);
                        for(int i=4;i<Math.Min(v.Length,neutral.Length);i++)
                            if(Adjustable(i))accumulated[i]+=Unit(v[i]);
                    }
                    sum+=mode==Direct?Math.Max(0,jaw-.5f*close)+.6f*(Unit(v[41])+Unit(v[42]))*.5f+.45f*Unit(v[17])+.2f*Unit(v[18]):gap;samples++;
                    if(now-quietSince>=.55f&&samples>=6){
                        if(fullFace){
                            for(int i=0;i<neutral.Length;i++)neutral[i]=Math.Min(.18f,accumulated[i]/samples);
                            hasNeutral=true;
                        }
                        rest=Math.Min(.12f,sum/samples);
                        calibrateAt=-1;
                    }
                }
                reason="Relaja la cara y cierra los labios";
                if(calibrateAt<0){noticeUntil=now+1.5f;notice=fullFace?"Cara calibrada":"Reposo calibrado";}
                return 0;
            }
            if(mode==Direct){
                // Solo quitar el reposo y el cierre medidos. Sin esperas, voz ni predicción.
                Tongue=outValue;
                // Al hablar se separan sobre todo los labios (labio inferior abajo, superior arriba)
                // y poco la mandíbula: contarlos también, o muchas sílabas quedan por debajo del reposo.
                // Face ID sube «labios juntos» casi a la par que la mandíbula al hablar («ta»: 0,21 y 0,20):
                // restarlo entero anulaba la apertura. Solo se descuenta la mitad.
                // En «o» y «u» casi no se abre la mandíbula: los labios se redondean (embudo) o se fruncen.
                // También cuentan, para que «po», «mo», «pu», «mu» se vean tras el cierre.
                float lips=Math.Max(0,jaw-.5f*close)+.6f*(Unit(v[41])+Unit(v[42]))*.5f+.45f*Unit(v[17])+.2f*Unit(v[18]);
                // Pequeña zona muerta: el reposo sin calibrar no mide los labios.
                float separation=Unit((lips-rest-.02f)/(1-rest));
                reason=separation>0?"TrueDepth directo · apertura":"TrueDepth directo · reposo";
                return separation;
            }
            if(speaking)voiceAt=now;
            bool voice=mode!=2&&now-voiceAt<=.095f;
            // Una sola lectura de lengua espuria también abría la boca desde el rig.
            if(outValue<(tongue?.10f:.20f)){tongue=false;tongueSince=-1;}
            else{
                if(tongueSince<0)tongueSince=now;
                if(now-tongueSince>=.032f)tongue=true;
            }
            Tongue=tongue?outValue:0;

            float movement=Math.Max(0,gap-rest);
            // Al reír suben las dos comisuras y las mejillas. Inflar los mofletes
            // o arrugar la nariz sigue contando como interferencia.
            float smile=Math.Min(Unit(v[6]),Unit(v[7]));
            // Un pulso solo cuenta cuando coinciden comisuras, mejillas y labios.
            // Se usa el nivel sin suavizar para seguir el ritmo de cada «ja».
            energy=mode==0?Unit(energy):0;
            bool grin=smile>.10f && Math.Max(Unit(v[29]),Unit(v[30]))>.10f &&
                nose<.30f && pressure<.22f && sideways<.28f && Unit(v[28])<.28f &&
                close<.06f && movement>.014f;
            if(grin && energy>.12f && (energy-previousEnergy>.055f || speaking)){
                pulseAt=now;pulseLevel=energy;
            }
            previousEnergy=energy;
            if(!grin || mode!=0)pulseAt=-10;
            float assist=grin?pulseLevel*Unit(1-(now-pulseAt)/.14f):0;
            bool assisted=assist>.025f;
            bool laugh=assisted || smile>.13f && close<.08f && movement>.024f;
            float interference=Math.Max(nose,Math.Max(laugh?Unit(v[28]):cheek,sideways));
            float penalty=pressure*.10f+interference*.085f;
            float evidence=movement+Math.Min(movement*.45f,lower*.18f);

            // Una apertura gradual debe empezar cerca del reposo y crecer sin saltos.
            if(movement<.009f || movement-previousGap>.05f || movement<previousGap-.025f
                || interference>.32f || pressure>.25f || close>.12f){
                rising=false;riseStart=-1;
            }else if(riseStart<0 && movement<.045f){
                riseStart=now;riseBase=movement;
            }else if(riseStart>=0 && now-riseStart>=.06f && movement-riseBase>.018f){
                rising=true;
            }
            previousGap=movement;
            bool clearLips=lower>.095f && close<.08f;
            float visual=mode==2?.077f:.155f;
            // Detectar también un salto desde el reposo. Una lectura alta y fija
            // al conectar la cámara no basta para confirmar este gesto.
            bool clean=interference<.25f && pressure<.18f && close<.08f;
            if(clean && movement<.014f)restSeen=now;
            bool fromRest=clean && (now-restSeen<.32f || open);
            if(fromRest)visual=.055f;
            if(laugh || rising || clearLips)visual=.032f;
            float threshold=(voice?Math.Min(.043f,visual):visual)+penalty;
            // La cámara fija el límite del refuerzo. Una risa no puede forzar
            // una apertura grande con los labios apenas separados.
            if(assisted){
                evidence+=Math.Min(.105f,movement*1.35f)*assist;
                threshold=.014f;
            }
            // Natural sigue la separación visible sin esperar al micro.
            // La presión, el olfateo y las muecas mantienen el filtro anterior.
            bool direct=mode==0 && pressure<.24f && nose<.30f && Unit(v[28])<.24f &&
                sideways<.32f && (cheek<.35f || laugh) && close<.12f && movement>.025f &&
                (voice || lower>.045f || movement>.11f || (fromRest && movement>.045f));
            if(direct)threshold=.025f;
            if(open)threshold*=.65f;
            bool eligible=(mode!=1||voice)&&evidence>=threshold&&movement>(assisted?.014f:.022f);
            // Tolerar una caída breve del detector sin mantener la boca abierta
            // al cerrar los labios, perder la voz en estricto o hacer una mueca.
            if(eligible)lastStrong=now;
            if(!eligible && open && clean && movement>.022f && now-lastStrong<.038f
                && (mode!=1||voice))eligible=true;
            if(!eligible){open=false;jawSince=-1;}
            else{
                if(jawSince<0)jawSince=now;
                // Dos muestras distintas para gestos claros. Mantener más cautela
                // si la señal es ambigua o hay otras muecas.
                bool clear=clean && (fromRest || laugh || rising || clearLips || movement>.18f);
                float delay=voice || clear || assisted ? .008f : mode==2 ? .028f : .045f;
                // Una vocal puede durar una sola muestra. Aceptarla si coinciden
                // voz, mandíbula y labio inferior. En Natural se admite un pequeño
                // desfase entre el micro y la cámara durante el habla rápida.
                bool voiced=speaking || (mode==0 && now-voiceAt<=.055f);
                bool vowel=voiced && mode!=2 && clean && lower>.075f && movement>.035f;
                if(vowel || (direct && voice && (lower>.045f || now-restSeen<.32f)) ||
                    now-jawSince>=(direct?.008f:delay))open=true;
            }
            reason=tongue?"Lengua":open?(assisted?"Risa · cara y audio":voice?"Cara y voz":"Apertura visual"):voice?"Voz sin apertura":"Labios cerrados";
            // La señal ya está verificada. Dar más recorrido al inicio, sin
            // amplificar los ruidos que no pasaron el filtro ni saturar antes.
            float opening=Unit(evidence*1.35f);
            return open?opening+.52f*opening*(1-opening):0;
        }
    }
}
