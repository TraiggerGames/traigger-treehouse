using UnityEngine;
namespace Traigger {
    // Control con teclado y ratón. Los atajos se suman al seguimiento (no lo apagan): las flechas y el ratón
    // añaden giro sobre la cabeza que llegue de la cámara, y las expresiones usan los presets de cara.
    // Unity lee el teclado cuando su vista tiene el foco (Mac, iPad con teclado). Donde no lo recibe
    // (Traigger Control, Vision Pro, panel SwiftUI con foco) la interfaz nativa reenvía la tecla con «key»
    // y el puntero con «pointer», y se usa la misma tabla.
    public partial class StudioController {
        public bool keyboardControl=true;
        public bool mouseLook;
        float pointerX,pointerY,pointerAt=-10,lookYaw,lookPitch;
        bool armUpLeft,armUpRight;
        public const string KeyboardHelp=
            "1–8 · expresiones (neutral, sorpresa, enfado, pícaro, carrillos, tristeza, alegría, lengua)\n"+
            "0 · volver a seguir mi cara\nEspacio · abrir / cerrar la boca\nB · cerrar / abrir los ojos\n"+
            "Flechas · girar y asentir la cabeza   Z / C · inclinarla\n"+
            "Q / E · subir / bajar brazo izquierdo / derecho   W · saludar   A · abrazo\n"+
            "M · mirar con el ratón (cabeza y ojos siguen al puntero; botón derecho mantenido también)\n"+
            "F · encuadre cara / cuerpo   T · seguimiento sí / no   R · pose neutra y recentrar\nO · ventana transparente sobre el escritorio (Mac; ⌥ para arrastrarla)\nK · calibrar la posición de la cara (mira a la pantalla dos segundos)";

        void HandleKeyboard(){
            if(Application.isEditor&&Input.GetKeyDown(KeyCode.Tab))showPanel=!showPanel;
            if(!keyboardControl||GUIUtility.keyboardControl!=0)return; // no robar teclas a un campo de texto de OnGUI
            for(int i=0;i<=8;i++)if(Input.GetKeyDown(KeyCode.Alpha0+i)||Input.GetKeyDown(KeyCode.Keypad0+i))KeyAction(i.ToString());
            if(Input.GetKeyDown(KeyCode.Space))KeyAction("space");
            foreach(var k in "bqewmftrzcoka")if(Input.GetKeyDown((KeyCode)k))KeyAction(k.ToString());
            if(Input.GetKeyDown(KeyCode.LeftArrow))KeyAction("left");if(Input.GetKeyDown(KeyCode.RightArrow))KeyAction("right");
            if(Input.GetKeyDown(KeyCode.UpArrow))KeyAction("up");if(Input.GetKeyDown(KeyCode.DownArrow))KeyAction("down");
            if(Input.mousePresent&&(mouseLook||Input.GetMouseButton(1))&&Screen.width>0&&Screen.height>0){
                var p=Input.mousePosition;
                Pointer(p.x/Screen.width*2-1,p.y/Screen.height*2-1);
            }
        }
        // Coordenadas del puntero de -1 a 1 (y hacia arriba), desde Unity o reenviadas por SwiftUI.
        void Pointer(float x,float y){pointerX=Mathf.Clamp(x,-1,1);pointerY=Mathf.Clamp(y,-1,1);pointerAt=Time.unscaledTime;}

        public void KeyAction(string key){
            if(!keyboardControl||string.IsNullOrEmpty(key))return;
            key=key.ToLowerInvariant();
            if(key.Length==1&&key[0]>='1'&&key[0]<='8'){ApplyControl("do:face.preset."+(key[0]-'1'),1);return;}
            switch(key){
            case "0":ApplyControl("do:face.follow",1);break;
            case "space":case " ":mouth=mouth>.5f?0:1;break;
            case "b":blinkLeft=blinkRight=blinkLeft>.5f?0:1;break;
            case "left":turn=Mathf.Clamp(turn-6,-18,18);break;
            case "right":turn=Mathf.Clamp(turn+6,-18,18);break;
            case "up":nod=Mathf.Clamp(nod+4,-12,12);break;
            case "down":nod=Mathf.Clamp(nod-4,-12,12);break;
            case "z":head=Mathf.Clamp(head+6,-20,20);break;
            case "c":head=Mathf.Clamp(head-6,-20,20);break;
            case "q":armUpLeft=!armUpLeft;previewActive=false;upperArmLeft=armUpLeft?-76:0;armLeft=armUpLeft?-40:0;break;
            case "e":armUpRight=!armUpRight;previewActive=false;upperArmRight=armUpRight?76:0;armRight=armUpRight?40:0;break;
            case "w":ApplyControl("do:pose.wave",1);break;
            case "a":ApplyControl("do:pose.hug",1);break;
            case "m":mouseLook=!mouseLook;break;
            case "o":if(DesktopWindowSupported)desktopWindow=!desktopWindow;break;
            case "f":if(framing){faceFramed=!faceFramed;framing.Center(faceFramed);}break;
            case "k":CalibrateFacePosition();if(vision)vision.RecenterHead();break;
            case "t":tracking=!tracking;break;
            case "r":
                head=turn=nod=lateral=mouth=smile=blinkLeft=blinkRight=armLeft=armRight=legLeft=legRight=torso=hips=neck=tail=earLeft=earRight=earMood=0;
                ResetBodyPose();demo=false;armUpLeft=armUpRight=false;lookYaw=lookPitch=0;
                if(vision)vision.Recenter();
                break;
            }
        }
        bool faceFramed;

        // Se suma a la cabeza (de cualquier fuente) y sustituye a la mirada mientras se usa el ratón.
        void ApplyPointerLook(ref float targetYaw,ref float targetPitch,ref float gazeX,ref float gazeY,float dt){
            bool active=keyboardControl&&Time.unscaledTime-pointerAt<.4f;
            float k=1-Mathf.Exp(-dt*10);
            lookYaw=Mathf.Lerp(lookYaw,active?pointerX*14:0,k);
            lookPitch=Mathf.Lerp(lookPitch,active?pointerY*9:0,k);
            targetYaw+=lookYaw;targetPitch+=lookPitch;
            if(active){gazeX=pointerX;gazeY=pointerY;}
        }
    }
}
