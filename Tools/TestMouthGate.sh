#!/bin/sh
# Ejecutar desde la raíz con Mono. Los canales coinciden con TraiggerFaceTracking.mm.
set -eu
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cat > "$work/Test.cs" <<'CS'
using System;
using Traigger;
class Test {
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        checks++;
    }
    static void Main(){
        Check(MouthGate.HasVoice(.3f,.04f,140,.06f),"voz con tono");
        Check(!MouthGate.HasVoice(.3f,.04f,0,.06f),"soplido");
        Check(!MouthGate.HasVoice(.3f,.04f,160,.5f),"ruido agudo");
        Check(!MouthGate.HasVoice(.01f,.04f,160,.1f),"ruido de fondo");
        Check(MouthGate.BridgeSpeech(.18f,.3f,true,.6f,0)>0,"continuar frase durante pérdida breve");
        Check(MouthGate.BridgeSpeech(.18f,0,true,.6f,0)==0,"audio sin gesto anterior");
        Check(MouthGate.BridgeSpeech(.33f,.3f,true,.6f,0)==0,"no sostener cara perdida");
        Check(MouthGate.BridgeSpeech(.18f,.3f,true,.6f,1)==0 && MouthGate.BridgeSpeech(.18f,.3f,true,.6f,2)==0,"respetar modos");
        foreach(int fps in new[]{24,30,60,90}){
            float dt=1f/fps;
            var gate=new MouthGate();
            var v=new float[59];
            float now=0;
            // Probar el mismo gesto con y sin voz y con distintas tasas de captura.
            Func<int,bool,float> run=(mode,voice)=>{
                gate.Reset();
                float peak=0;
                for(int i=0;i<fps;i++)peak=Math.Max(peak,gate.Step(v,now+=dt,voice,mode));
                return peak;
            };
            Check(run(0,true)==0,"ruido solo");
            v[3]=.25f;v[40]=.24f;v[41]=.5f;v[42]=.6f;v[43]=.8f;
            Check(run(0,true)==0,"labios juntos con voz");
            foreach(int c in new[]{28,29,30,33,34,35,36,37,38,43}){
                Array.Clear(v,0,v.Length);v[3]=.11f;v[c]=.9f;
                Check(run(0,false)==0&&run(0,true)==0,"mueca "+c);
            }
            Array.Clear(v,0,v.Length);
            // Una apertura corta desde reposo debe llegar en la segunda muestra.
            foreach(int mode in new[]{0,1,2}){
                gate.Reset();
                v[3]=.025f;
                gate.Step(v,now+=dt,false,mode);
                v[3]=.10f;
                Check(gate.Step(v,now+=dt,false,mode)==0,"descartar pico aislado");
                float second=gate.Step(v,now+=dt,false,mode);
                Check(mode==1?second==0:second>.1f,"apertura breve sin voz");
                if(mode==1)Check(gate.Step(v,now+=dt,true,mode)==0 && gate.Step(v,now+=dt,true,mode)>0,"confirmación con voz");
                if(fps>=30){
                    v[3]=.051f;
                    Check(gate.Step(v,now+=dt,mode==1,mode)>0,"caída breve");
                }
                v[40]=v[3];
                Check(gate.Step(v,now+=dt,true,mode)==0,"cierre sin espera");
                Array.Clear(v,0,v.Length);
            }
            gate.Reset();
            gate.Step(v,now+=dt,false,0);
            v[3]=.10f;
            Check(gate.Step(v,now+=.5f,false,0)==0 && gate.Step(v,now+=dt,false,0)==0,"descartar reposo anterior tras perder seguimiento");
            // Risa entrecortada sin tono estable. Solo Natural acepta el refuerzo.
            float pulse=MouthGate.LaughEnergy(.8f,.035f,.09f);
            Check(pulse>.9f && MouthGate.LaughEnergy(.8f,.035f,.5f)==0,"descartar ruido agudo");
            foreach(int mode in new[]{0,1,2}){
                gate.Reset();
                Array.Clear(v,0,v.Length);
                v[3]=.046f;v[6]=v[7]=.19f;v[29]=v[30]=.3f;
                Check(gate.Step(v,now+=dt,false,mode,pulse)==0,"sin pico de risa");
                float laugh=gate.Step(v,now+=dt,false,mode,pulse);
                Check(mode==0?laugh>.05f:laugh==0,"risa sin tono según modo");
                if(mode==0)Check(gate.Reason=="Risa · cara y audio","diagnóstico de risa");
                for(int i=0;i<fps;i++)laugh=gate.Step(v,now+=dt,false,mode,pulse);
                Check(laugh==0,"ruido constante sin pulsos");
                v[40]=.046f;
                gate.Step(v,now+=dt,false,mode,0);
                gate.Step(v,now+=dt,false,mode,pulse);
                Check(gate.Step(v,now+=dt,false,mode,pulse)==0,"sonido y sonrisa cerrada");
            }
            Array.Clear(v,0,v.Length);
            // La vocal ocurre entre dos dibujos de Unity. El último dato es un cierre.
            var batch=new float[59*4];
            var times=new double[]{20,20.016,20.032,20.048};
            int recovered=0,skipped=0;
            batch[59+3]=.14f;batch[59+41]=.22f;
            batch[3*59+6]=.55f;
            gate.Reset();
            Check(gate.StepBatch(batch,times,4,19,v,true,0,0,ref recovered,ref skipped)>.1f,"vocal de una muestra");
            Check(recovered==3 && skipped==0 && v[3]==0 && v[6]==.55f,"se conserva la última pose");
            Check(gate.Step(v,1.065f,true,0)==0,"no repetir vocal");
            gate.Reset();
            Check(gate.StepBatch(batch,times,4,19,v,false,0,0,ref recovered,ref skipped)==0,"pico sin voz");
            gate.Reset();
            Check(gate.StepBatch(batch,times,4,19,v,true,2,0,ref recovered,ref skipped)==0,"solo cámara ignora voz");
            gate.Reset();times[3]=20.20;
            Check(gate.StepBatch(batch,times,4,19,v,true,0,0,ref recovered,ref skipped)==0 && skipped==3,"no reproducir sílabas antiguas");
            Array.Clear(v,0,v.Length);
            // Habla rápida con dos capturas por imagen. La primera abre,
            // las siguientes contienen un cierre y la vocal que viene detrás.
            gate.Reset();
            Array.Clear(batch,0,batch.Length);
            batch[59+3]=.13f;batch[59+41]=.09f;
            times[0]=30;times[1]=30.016;
            Check(gate.StepBatch(batch,times,2,29,v,true,0,0,ref recovered,ref skipped)>.1f,"primera vocal corta");
            for(int syllable=0;syllable<6;syllable++){
                times[0]+=.032;times[1]+=.032;
                Check(gate.StepBatch(batch,times,2,29,v,true,0,0,ref recovered,ref skipped)==0,"cierre entre vocales");
                times[0]+=.032;times[1]+=.032;
                Check(gate.StepBatch(batch,times,2,29,v,true,0,0,ref recovered,ref skipped)>.1f,"reapertura en el dibujo siguiente");
            }
            times[0]+=.032;times[1]+=.032;
            gate.StepBatch(batch,times,2,29,v,true,0,0,ref recovered,ref skipped);
            float next;
            Check(gate.TakeReopening((float)(times[1]-29+.016),out next) && next>.1f,"reapertura sin captura nueva");
            Check(!gate.TakeReopening((float)(times[1]-29+.022),out next),"no repetir reapertura");
            times[0]+=.032;times[1]+=.032;
            gate.StepBatch(batch,times,2,29,v,true,0,0,ref recovered,ref skipped);
            Check(!gate.TakeReopening((float)(times[1]-29+.055),out next),"caducar reapertura");
            gate.Reset();
            Array.Clear(v,0,v.Length);
            gate.Step(v,1,true,0);
            v[3]=.11f;v[41]=.09f;
            Check(gate.Step(v,1.033f,false,0)>0,"micro anterior a vocal breve");
            Array.Clear(v,0,v.Length);
            // Directo nunca espera una segunda muestra ni conserva el máximo anterior.
            gate.Reset();
            Array.Clear(batch,0,batch.Length);
            batch[3]=.55f;batch[59+3]=.062f;
            times[0]=50;times[1]=50+dt;
            float direct=gate.StepBatch(batch,times,2,49,v,false,MouthGate.Direct,0,ref recovered,ref skipped);
            Check(direct>.03f && direct<.05f,"apertura sutil inmediata");
            Check(gate.Step(v,1+2*dt,true,MouthGate.Direct,1)==direct,"voz no modifica la apertura");
            batch[59+40]=.062f;
            Check(gate.StepBatch(batch,times,2,49,v,true,MouthGate.Direct,1,ref recovered,ref skipped)==0,"cierre actual prevalece sobre pico y voz");
            Check(!gate.TakeReopening(1+dt,out next),"sin reapertura artificial");
            v[40]=0;v[3]=.3f;
            Check(gate.Step(v,1+3*dt,false,MouthGate.Direct)>direct,"sin latencia al volver a abrir");
            Array.Clear(v,0,v.Length);
            // Una risa puede no tener tono de voz, pero necesita separación real.
            v[6]=v[7]=.18f;v[3]=.062f;
            Check(run(0,false)>.065f && run(1,false)==0,"risa sutil sin voz");
            v[40]=.058f;
            Check(run(0,true)==0,"risa sutil con labios cerrados");
            v[40]=0;
            v[6]=v[7]=.65f;v[29]=v[30]=.8f;v[3]=.11f;
            Check(run(0,false)>.1f && run(1,false)==0,"risa y modo estricto");
            v[40]=.11f;
            Check(run(0,true)==0,"sonrisa con labios juntos");
            Array.Clear(v,0,v.Length);
            gate.Reset();
            float previous=0;
            for(int i=0;i<=fps;i++){
                v[3]=.025f+.10f*i/fps;
                float current=gate.Step(v,now+=dt,false,0);
                Check(current>=previous,"apertura progresiva sin retrocesos");
                previous=current;
            }
            Check(previous>.12f,"apertura lenta antes del umbral antiguo");
            v[3]=.025f;
            Check(gate.Step(v,now+=dt,false,0)==0,"cierre tras apertura lenta");
            v[3]=.13f;
            Check(run(0,false)==0&&run(0,true)>.08f,"habla pequeña");
            Check(run(1,true)>0,"habla estricta");
            for(int i=0;i<fps;i++)gate.Step(v,now+=dt,false,1);
            Check(gate.Step(v,now+=dt,false,1)==0,"caducidad de voz");
            v[3]=.42f;
            Check(run(0,false)>.4f&&run(1,false)==0&&run(2,false)>.4f,"apertura silenciosa");
            gate.Reset();
            Check(gate.Step(v,now+=dt,true,0)==0,"pico de mandíbula");
            v[3]=0;v[39]=.72f;
            gate.Step(v,now+=dt,false,1);
            Check(gate.Tongue==0,"pico de lengua");
            run(1,false);
            Check(gate.Tongue>.7f,"lengua sin voz");
            gate.Step(v,now+=.5f,false,1);
            Check(gate.Tongue==0,"pérdida de seguimiento");
            v[3]=.12f;v[39]=0;
            gate.Calibrate(now);
            for(int i=0;i<fps*2;i++)gate.Step(v,now+=dt,false,0);
            Check(gate.Reason=="Reposo calibrado","confirmación de reposo");
            Check(run(0,true)==0,"reposo personalizado");
            v[3]=.4f;
            Check(run(0,false)>.25f,"apertura después de calibrar");
            Array.Clear(v,0,v.Length);
            v[6]=.13f;v[29]=.1f;v[57]=.14f;v[9]=.4f;
            gate.Calibrate(now,true);
            for(int i=0;i<fps*2;i++)gate.Step(v,now+=dt,false,0);
            gate.ApplyNeutral(v);
            Check(v[6]<.001f&&v[29]<.001f&&v[57]<.001f,"cara en reposo");
            Check(v[9]==.4f,"mirada conservada");
            v[6]=1;v[7]=.5f;gate.ApplyNeutral(v);
            Check(v[6]==1&&v[7]==.5f,"lados independientes");
            gate.ClearNeutral();v[6]=.13f;gate.ApplyNeutral(v);
            Check(v[6]==.13f,"restablecer reposo");
        }
        Console.WriteLine(checks+" comprobaciones correctas");
    }
}
CS
mcs -out:"$work/Test.exe" Assets/Traigger/Runtime/MouthGate.cs "$work/Test.cs"
mono "$work/Test.exe"
