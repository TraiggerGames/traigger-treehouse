using UnityEngine;
using System.Runtime.InteropServices;
namespace Traigger {
    // Mac: ventana 100 % transparente encima del escritorio (TraiggerMacWindow.swift), como la de Vision Pro.
    // Solo se ve a Traigger; los clics fuera de él pasan a las apps de detrás. ⌥ mantenida: arrastrar la ventana. Tecla O.
    public partial class StudioController {
        public bool desktopWindow;
        bool desktopApplied;Color backgroundBeforeDesktop;CameraClearFlags clearBeforeDesktop;
        public static bool DesktopWindowSupported=>Application.platform==RuntimePlatform.OSXPlayer;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [DllImport("TraiggerMoviePlayer")] static extern void TraiggerMacWindowTransparent(int on);
        [DllImport("TraiggerMoviePlayer")] static extern void TraiggerMacWindowArea(float x,float y,float w,float h);
#else
        static void TraiggerMacWindowTransparent(int on){}
        static void TraiggerMacWindowArea(float x,float y,float w,float h){}
#endif
        void UpdateDesktopWindow(){
            if(!DesktopWindowSupported||!avatarCamera)return;
            if(desktopWindow!=desktopApplied){
                desktopApplied=desktopWindow;
                if(desktopWindow){
                    backgroundBeforeDesktop=avatarCamera.backgroundColor;clearBeforeDesktop=avatarCamera.clearFlags;
                    var c=avatarCamera.backgroundColor;c.a=0;avatarCamera.backgroundColor=c;avatarCamera.clearFlags=CameraClearFlags.SolidColor;
                } else {avatarCamera.backgroundColor=backgroundBeforeDesktop;avatarCamera.clearFlags=clearBeforeDesktop;}
                try{TraiggerMacWindowTransparent(desktopWindow?1:0);}catch(System.Exception e){Debug.LogWarning("Traigger: ventana transparente no disponible · "+e.Message);desktopWindow=desktopApplied=false;}
            }
            if(desktopWindow&&manipulator){
                var r=manipulator.ViewportRect();
                if(r.width>.01f&&r.height>.01f)try{TraiggerMacWindowArea(r.x,r.y,r.width,r.height);}catch(System.Exception){}
            }
        }
    }
}
