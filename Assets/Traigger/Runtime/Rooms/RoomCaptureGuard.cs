using System;
using System.Runtime.InteropServices;
using UnityEngine;
namespace Traigger.Rooms {
    // Protección contra capturas mientras se está en una sala. Lo que da cada sistema, sin prometer más:
    // · macOS: NSWindow.sharingType = .none: las demás apps capturan la ventana en negro (TraiggerRoomGuard.swift).
    // · Windows: SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE).
    // · Android: FLAG_SECURE (bloquea capturas y grabación).
    // · iPhone, iPad y Vision Pro: no se puede bloquear. Se detecta la grabación o el duplicado (Hidden=true: hay que
    //   ocultar a los demás) y las capturas (se avisa a la sala).
    // Nada impide filmar la pantalla con otro dispositivo.
    public class RoomCaptureGuard : MonoBehaviour {
        public RoomSession session;
        public bool Blocks{get;private set;}        // el sistema impide de verdad la captura
        public bool Hidden{get;private set;}        // se está grabando o duplicando: ocultar a los demás
        bool armed; int lastShots;

#if (UNITY_IOS || UNITY_VISIONOS) && !UNITY_EDITOR
        const string Lib="__Internal";
#else
        const string Lib="TraiggerMoviePlayer";
#endif
#if UNITY_IOS || UNITY_VISIONOS || UNITY_STANDALONE_OSX
        [DllImport(Lib)]static extern int TraiggerRoomGuardSet(int on);       // 1 si el sistema bloquea la captura
        [DllImport(Lib)]static extern int TraiggerRoomGuardCaptured();        // 1 mientras se graba o duplica
        [DllImport(Lib)]static extern int TraiggerRoomGuardScreenshots();     // capturas hechas desde que se activó
#endif
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll")]static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
        [DllImport("user32.dll")]static extern IntPtr GetActiveWindow();
        IntPtr window;
#endif
        public void Arm(bool on){
            if(armed==on)return;armed=on;lastShots=0;Blocks=false;
            try{
#if UNITY_EDITOR
                // En el editor no hay protección: avisar en vez de fingirla.
#elif UNITY_IOS || UNITY_VISIONOS || UNITY_STANDALONE_OSX
                Blocks=TraiggerRoomGuardSet(on?1:0)==1&&on;
#elif UNITY_STANDALONE_WIN
                if(on)window=GetActiveWindow();
                Blocks=window!=IntPtr.Zero&&SetWindowDisplayAffinity(window,on?0x11u:0u)&&on;
#elif UNITY_ANDROID
                SetSecureAndroid(on);Blocks=on;
#endif
            }catch(Exception e){Debug.LogWarning("Traigger: protección de sala no disponible: "+e.Message);Blocks=false;}
            if(session)session.LocalGuarded=Blocks;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        static void SetSecureAndroid(bool on){
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer")){
                var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread",new AndroidJavaRunnable(()=>{
                    using(var w=activity.Call<AndroidJavaObject>("getWindow")){const int FLAG_SECURE=0x2000;if(on)w.Call("addFlags",FLAG_SECURE);else w.Call("clearFlags",FLAG_SECURE);}
                }));
            }
        }
#else
        static void SetSecureAndroid(bool on){}
#endif
        void Update(){
            if(!armed)return;
#if (UNITY_IOS || UNITY_VISIONOS) && !UNITY_EDITOR
            bool captured=TraiggerRoomGuardCaptured()==1;
            if(captured&&!Hidden&&session)session.ReportCapture("grabación o duplicado de pantalla");
            Hidden=captured;
            int shots=TraiggerRoomGuardScreenshots();
            if(shots>lastShots){lastShots=shots;if(session)session.ReportCapture("captura de pantalla");}
#endif
        }
        void OnDisable()=>Arm(false);
    }
}
