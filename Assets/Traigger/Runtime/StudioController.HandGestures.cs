using UnityEngine;
using System.Runtime.InteropServices;
namespace Traigger {
    // Gestos de mano como las reacciones de FaceTime: cada gesto lanza el mismo atajo que su tecla (KeyAction),
    // así sirven para lo que la captura de la cara no logra. La detección es de Vision de Apple (TraiggerHands.swift)
    // sobre la imagen de la cámara de la cara: Face ID en iPhone/iPad y la cámara del Mac.
    // Las expresiones duran mientras mantienes el gesto (y un momento después); luego vuelve a seguir tu cara.
    public partial class StudioController {
        public bool handGestures=true;
        public float gestureHold=.5f,gestureLinger=1.5f;
        public static readonly string[] GestureNames={"","corazón","pulgar arriba","pulgar abajo","paz","las dos palmas","puño","cuernos","palma abierta"};
        // Tecla que lanza cada gesto (mismo índice que GestureNames).
        public static readonly string[] GestureKeys={"","5","7","6","4","2","3","8","w"};
        public const string GestureHelp=
            "❤️ corazón con las dos manos → carrillos (5)\n👍 pulgar arriba → alegría (7)   👎 pulgar abajo → tristeza (6)\n"+
            "✌️ paz → pícaro (4)   🙌 las dos palmas → sorpresa (2)\n✊ puño → enfado (3)   🤘 cuernos → lengua (8)\n✋ palma abierta → saludar (W)";
        int gestureSeen,gestureActive;float gestureSince,gestureLast;
        public string CurrentGesture=>gestureActive>0?GestureNames[gestureActive]:"";

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int TraiggerHandsRead();
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        [DllImport("TraiggerMoviePlayer")] static extern int TraiggerHandsRead();
#else
        static int TraiggerHandsRead()=>0;
#endif
        bool handsMissing;
        int ReadHandGesture(){
            if(vision){int vg=VisionGesture();if(vg>0)return vg;}
            if(handsMissing)return 0;
            try{return TraiggerHandsRead();}catch(System.Exception){handsMissing=true;return 0;}
        }

        // Vision Pro: mismos gestos con el seguimiento de manos del casco (curvatura de cada dedo, 0 estirado · 1 cerrado).
        int VisionGesture(){
            var a=vision.leftGesture;var b=vision.rightGesture;float now=Time.unscaledTime;
            bool la=a.ok&&now-a.at<.3f,lb=b.ok&&now-b.at<.3f;
            if(la&&lb){
                if(Vector3.Distance(a.thumbTip,b.thumbTip)<.05f&&Vector3.Distance(a.indexTip,b.indexTip)<.05f&&a.indexTip.y>a.thumbTip.y)return 1;
                if(Open(a.curls)&&Open(b.curls))return 5;
            }
            if(la){int g=OneHand(a);if(g>0)return g;}
            if(lb){int g=OneHand(b);if(g>0)return g;}
            return 0;
        }
        static bool Ext(float c)=>c>=0&&c<.35f;
        static bool Bent(float c)=>c>.55f;
        static bool Open(float[] c)=>Ext(c[1])&&Ext(c[2])&&Ext(c[3])&&Ext(c[4]);
        static int OneHand(VisionMotionInput.GestureHand h){
            var c=h.curls;
            if(Bent(c[1])&&Bent(c[2])&&Bent(c[3])&&Bent(c[4])){
                if(Ext(c[0])){float dy=h.thumbTip.y-h.wrist.y;if(dy>.05f)return 2;if(dy<-.05f)return 3;}
                return Bent(c[0])?6:0;
            }
            if(Ext(c[1])&&Ext(c[2])&&Bent(c[3])&&Bent(c[4]))return 4;
            if(Ext(c[1])&&Bent(c[2])&&Bent(c[3])&&Ext(c[4]))return 7;
            if(Open(c))return 8;
            return 0;
        }
        void HandleHandGestures(){
            if(!handGestures||!keyboardControl){EndGesture();return;}
            int g=ReadHandGesture();
            float now=Time.unscaledTime;
            if(g!=gestureSeen){gestureSeen=g;gestureSince=now;}
            if(g>0&&g<GestureKeys.Length&&now-gestureSince>=gestureHold){
                gestureLast=now;
                if(g!=gestureActive){EndGesture();gestureActive=g;KeyAction(GestureKeys[g]);}
            } else if(gestureActive>0&&now-gestureLast>gestureLinger)EndGesture();
        }
        void EndGesture(){
            if(gestureActive==0)return;
            var k=GestureKeys[gestureActive];gestureActive=0;
            if(k.Length==1&&k[0]>='1'&&k[0]<='8')KeyAction("0");   // las expresiones vuelven a seguir tu cara
        }
    }
}
