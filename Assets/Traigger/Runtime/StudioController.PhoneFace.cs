using UnityEngine;
namespace Traigger {
    // Mac: usar solo el Face ID del iPhone/iPad (llega por Wi-Fi) y apagar la cámara del Mac, para que no gaste
    // analizando una capturadora o una cámara trasera de Continuidad. Se recuerda entre sesiones.
    public partial class StudioController {
        public const int PhoneFaceCamera=1000;
        bool phoneFaceOnly;bool phoneFaceLoaded;
        void SetPhoneFaceOnly(bool on){
            phoneFaceOnly=on;PlayerPrefs.SetInt("traigger.mac.phoneFace",on?1:0);
            if(deviceFace&&Application.platform==RuntimePlatform.OSXPlayer)deviceFace.enabled=!on;
        }
        void LoadPhoneFace(){
            if(phoneFaceLoaded||Application.platform!=RuntimePlatform.OSXPlayer)return;
            phoneFaceLoaded=true;
            if(PlayerPrefs.GetInt("traigger.mac.phoneFace",0)==1)SetPhoneFaceOnly(true);
        }
        // Se calibra la cara que se está usando, en cualquier plataforma: la que llega de otro aparato (o es la elegida)
        // o la de la cámara propia. El Face ID propio manda, igual que al elegir la cara en Update.
        bool UsesPhoneFace=>receiver&&!(faceInput!=2&&deviceFace&&deviceFace.TrueDepthLive)&&(phoneFaceOnly||faceInput==2||faceInput==0&&receiver.Live&&receiver.latest.mouthVerified);
        void CalibrateFacePosition(){
            if(UsesPhoneFace)receiver.CalibrateCenter();
            else if(deviceFace)deviceFace.CalibrateFace();
            else if(receiver&&receiver.Live)receiver.CalibrateCenter();
        }
        string PhoneFaceStatus(){
            bool live=receiver&&receiver.latest!=null&&Time.unscaledTime-receiver.lastArrival<.5f;
            if(live)return receiver.latest.mouthVerified?"Face ID del iPhone · recibiendo (TrueDepth)":"Cara de otro aparato · recibiendo";
            return "Esperando al iPhone: en Traigger del iPhone, Ajustes → Cara desde otro aparato → Enviar mi cara y elige este Mac";
        }
    }
}
