using UnityEngine;
namespace Traigger {
    // Mide la fluidez real: cada 5 s escribe en el registro los fotogramas por segundo, el peor fotograma, los tirones
    // (más de 25 ms), lo que tardan el código y la gráfica, y cómo llegó la cara por la red.
    [DefaultExecutionOrder(-1000)] public class FramePacing : MonoBehaviour {
        public static float stateMs;   // lo que más ha tardado en prepararse el estado para la interfaz
        int frames,hitches,gpuFrames,mode=-1;float worst,since,scripts,scriptsWorst;double gpu,gpuWorst,spread;bool test;
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();readonly FrameTiming[] timing=new FrameTiming[1];
        // Medido el 28-12-2026 en el Mac: con vSync se perdían 5–9 refrescos cada 5 s; con temporizador a 60, 0–1.
        // Prueba de ritmos: defaults write com.Traigger.Traigger-VTuber-Studio traigger.pacingTest -int 1
        static readonly (int sync,int fps,int queue)[] Modes={(1,60,2),(1,-1,2),(1,-1,3),(1,-1,1),(0,60,2),(0,120,2)};
        void Start(){since=Time.realtimeSinceStartup;test=PlayerPrefs.GetInt("traigger.pacingTest",0)==1;}
        void Update(){
            float ms=Time.unscaledDeltaTime*1000;frames++;clock.Restart();if(ms>25)hitches++;worst=Mathf.Max(worst,ms);spread+=(ms-16.667f)*(ms-16.667f);
            FrameTimingManager.CaptureFrameTimings();
            if(FrameTimingManager.GetLatestTimings(1,timing)>0){gpu+=timing[0].gpuFrameTime;gpuWorst=System.Math.Max(gpuWorst,timing[0].gpuFrameTime);gpuFrames++;}
            float now=Time.realtimeSinceStartup;if(now-since<5)return;
            Debug.Log($"Traigger: fluidez {frames/(now-since):F1} fps, peor {worst:F0} ms, tirones {hitches}, irregularidad {System.Math.Sqrt(spread/frames):F1} ms, código {scripts/Mathf.Max(1,frames):F1}/{scriptsWorst:F0} ms, gráfica {gpu/System.Math.Max(1,gpuFrames):F1}/{gpuWorst:F0} ms, menú {stateMs:F1} ms, cara: {FaceReceiver.TakePacing()}, {Screen.width}x{Screen.height} a {Screen.currentResolution.refreshRateRatio.value:F2} Hz, vSync {QualitySettings.vSyncCount}, tope {Application.targetFrameRate}, cola {QualitySettings.maxQueuedFrames}, delante {Application.isFocused}");
            if(test){mode=(mode+1)%Modes.Length;QualitySettings.vSyncCount=Modes[mode].sync;Application.targetFrameRate=Modes[mode].fps;QualitySettings.maxQueuedFrames=Modes[mode].queue;}
            frames=hitches=gpuFrames=0;worst=stateMs=scripts=scriptsWorst=0;gpu=gpuWorst=spread=0;since=now;
        }
        // Desde el primer Update hasta el dibujo: lo que tarda todo el código del fotograma.
        void OnEnable(){Application.onBeforeRender+=Measure;}
        void OnDisable(){Application.onBeforeRender-=Measure;}
        void Measure(){if(!clock.IsRunning)return;float ms=(float)clock.Elapsed.TotalMilliseconds;clock.Reset();scripts+=ms;scriptsWorst=Mathf.Max(scriptsWorst,ms);}
    }
}
