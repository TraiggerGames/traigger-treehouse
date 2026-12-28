using UnityEngine;
namespace Traigger {
    // La escena entregada referencia una receta y crea el rig real al pulsar Play.
    public class StudioBootstrap : MonoBehaviour {
        public RigDefinition definition;
        public AvatarRig preparedRig;
        public Camera preparedCamera, preparedControlCamera;
        [Tooltip("Activa para recibir el iPhone en una red local de confianza.")] public bool listenOnLAN;
        public int udpPort=49983;
        public static string CharacterStatus="";
        // El arte de Traigger no va en el repositorio público: sin él, el estudio arranca con el personaje genérico.
        public static bool HasTraigger{get;private set;}
        public static bool TraiggerHair{get;private set;}
        void Awake() {
            HasTraigger=TraiggerHair=definition;
            if(!definition&&PlayerPrefs.GetString("traigger.character","").Length==0)PlayerPrefs.SetString("traigger.character",CharacterPack.Generic);
            // Personaje elegido por el usuario (paquete de personaje, CharacterPack.cs); si falla, vuelve a Traigger.
            AvatarRig rig=null;float cameraSize=2.8f,cameraHeight=2.45f,cameraX=0;
            // En equipos nuevos sin panel de Apple, arrancar con la demostración 3D.
            if((Application.platform==RuntimePlatform.WindowsPlayer||Application.platform==RuntimePlatform.Android)&&!PlayerPrefs.HasKey("traigger.character"))
                PlayerPrefs.SetString("traigger.character",Skin3DAvatar.Installed("PerridanCustom")?Skin3DAvatar.Prefix+"PerridanCustom":CharacterPack.Generic);
            string pack=PlayerPrefs.GetString("traigger.character","");
            bool skin3D=pack.StartsWith(Skin3DAvatar.Prefix);
            if(pack.Length>0&&!skin3D){
                try{
                    var custom=CharacterPack.Load(pack,out var info);
                    if(preparedRig)preparedRig.gameObject.SetActive(false);
                    rig=AutoRig.Build(custom);definition=custom;cameraSize=info.cameraSize;cameraHeight=info.cameraHeight;cameraX=info.cameraX;
                    CharacterStatus="«"+custom.name+"» cargado";TraiggerHair=custom.name.StartsWith("Traigger");
                }catch(System.Exception e){
                    CharacterStatus="No se pudo cargar el personaje: "+e.Message;Debug.LogError("Traigger: "+CharacterStatus);
                    PlayerPrefs.DeleteKey("traigger.character");
                }
            }
            if(!rig&&!definition){
                try{definition=CharacterPack.Load(CharacterPack.Generic,out var info);cameraSize=info.cameraSize;cameraHeight=info.cameraHeight;cameraX=info.cameraX;}
                catch(System.Exception e){Debug.LogError("Traigger: falta el personaje genérico: "+e.Message);enabled=false;return;}
            }
            if(!rig)rig=preparedRig ? preparedRig : AutoRig.Build(definition);
            // Outfit de Traigger (ropa encima del rig montado, StreamingAssets/Outfits/Traigger).
            if(pack.Length==0&&HasTraigger){try{if(Outfits.Apply(rig,"Traigger"))CharacterStatus=Outfits.Status;}catch(System.Exception e){Debug.LogError("Traigger: outfit: "+e);}}
            var camera=preparedCamera ? preparedCamera : new GameObject("Avatar Camera").AddComponent<Camera>();
            camera.transform.position=new Vector3(cameraX,cameraHeight,-10);camera.orthographic=true;camera.orthographicSize=cameraSize;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.08f,.12f,0);
            var controlCamera=preparedControlCamera ? preparedControlCamera : new GameObject("Control Camera").AddComponent<Camera>();
            controlCamera.cullingMask=0;controlCamera.depth=-1;controlCamera.backgroundColor=new Color(.07f,.08f,.12f);
            var controller=gameObject.AddComponent<StudioController>();controller.rig=rig;controller.avatarCamera=camera;
            // Skin 3D: el rig 2D sigue calculando la pose (oculto) y el modelo 3D la copia.
            if(skin3D){
                try{Skin3DAvatar.Create(pack.Substring(Skin3DAvatar.Prefix.Length),controller,rig);CharacterStatus="Skin 3D cargado (experimental)";}
                catch(System.Exception e){CharacterStatus="No se pudo cargar el skin 3D: "+e.Message;Debug.LogError("Traigger: "+CharacterStatus);PlayerPrefs.DeleteKey("traigger.character");}
            }
            var network=new GameObject("Face Network");network.SetActive(false);
            var receiver=network.AddComponent<FaceReceiver>();receiver.listenOnLAN=listenOnLAN;receiver.port=udpPort;
            controller.receiver=receiver;network.SetActive(true);Application.runInBackground=true;
            controller.mic=gameObject.AddComponent<MicMouth>();
            controller.vision=Object.FindAnyObjectByType<VisionMotionInput>();
            // Vision Pro: el host nativo envía la cabeza y las manos a este objeto (TraiggerVisionInput.OnNative).
            if(Application.platform==RuntimePlatform.VisionOS){
                if(!controller.vision){var input=new GameObject("TraiggerVisionInput");controller.vision=input.AddComponent<VisionMotionInput>();}
                Application.targetFrameRate=90;
            }
            // En el Mac, la cámara que elijas mueve al personaje (cara y cuerpo con Vision, sin necesitar TrueDepth).
            if(Application.platform==RuntimePlatform.OSXPlayer){
                controller.deviceFace=gameObject.AddComponent<ARKitFaceSource>();gameObject.AddComponent<FramePacing>();
                // Sin tope, con vSync Traigger dibuja una imagen por refresco: en un monitor de 240 Hz saturaba la GPU
                // y bloqueaba el Mac (WindowServer esperando a la gráfica). 60 basta para la cámara virtual y la emisión.
                // Un vSync cada N refrescos también se probó: pierde más imágenes que el temporizador (ver FramePacing).
                QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            }
            // En iPhone/iPad, la cámara frontal (ARKit) mueve al personaje sin otro dispositivo.
            if(Application.platform==RuntimePlatform.IPhonePlayer){
                controller.deviceFace=gameObject.AddComponent<ARKitFaceSource>();
                Application.targetFrameRate=60;Screen.sleepTimeout=SleepTimeout.NeverSleep;
            }
        }
    }
}
