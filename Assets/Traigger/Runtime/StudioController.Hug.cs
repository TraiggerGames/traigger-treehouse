using UnityEngine;
namespace Traigger {
    // Abrazo: abre los brazos hacia ti, los cierra, aprieta meciéndose y suelta. Como el saludo, es una capa sobre
    // el seguimiento: la cara, la voz y las piernas siguen contigo y los brazos vuelven a donde los tengas. Tecla A.
    public partial class StudioController {
        const float HugLength=6.5f,HugEase=.7f;
        float hugUntil=-1,hugEase;int[] hugOrders;
        public float HugAmount{get;private set;}   // cuánto manda el abrazo sobre el seguimiento
        public float HugClose{get;private set;}    // 0 brazos abiertos · 1 brazos cerrados
        public float HugTime{get;private set;}
        void StartHug(){
            if(previewActive)ResetBodyPose();
            waveUntil=-1;
            if(HugAmount<=0)HugTime=0;
            hugUntil=Time.time+HugLength;   // repetirlo alarga el achuchón sin saltos
        }
        void UpdateHug(float dt){
            float left=hugUntil-Time.time;
            hugEase=Mathf.MoveTowards(hugEase,left>HugEase?1:0,dt/HugEase);
            HugAmount=Mathf.SmoothStep(0,1,hugEase);
            if(HugAmount>0)HugTime+=dt;
            HugClose=HugClosing(HugTime)*Mathf.SmoothStep(0,1,(left-HugEase*.6f)/.7f);
            LayerHug();
        }
        public static float HugClosing(float time)=>Mathf.SmoothStep(0,1,(time-1.1f)/.7f);
        // Dos apretones suaves cada vez que se mece.
        public static float HugSqueeze(float time)=>.5f-.5f*Mathf.Cos((time-1.8f)*Mathf.PI*1.3f);
        public static float HugRock(float time)=>Mathf.Sin((time-1.8f)*Mathf.PI*.65f);
        // Ángulos del dibujo 2D para el lado izquierdo de la pantalla (el otro es su reflejo).
        public static Vector3 HugArm2D(float time,float close){
            float squeeze=HugSqueeze(time)*close;
            return new Vector3(Mathf.Lerp(-62,-16,close)+5*squeeze,Mathf.Lerp(-22,118,close)+7*squeeze,Mathf.Lerp(-10,12,close));
        }
        // En los personajes de paquete los brazos van detrás de la ropa: al cerrarlos pasan por delante del cuerpo.
        void LayerHug(){
            if(!rig||rig.layers==null)return;
            bool front=HugAmount*HugClose>.25f;
            if(front==(hugOrders!=null))return;
            if(!front){for(int i=0;i<hugOrders.Length;i++)if(rig.layers[i])rig.layers[i].sortingOrder=hugOrders[i];hugOrders=null;return;}
            hugOrders=System.Array.ConvertAll(rig.layers,r=>r?r.sortingOrder:0);RaiseArms(rig);
        }
        public static void RaiseArms(AvatarRig rig){
            var shirt=System.Array.Find(rig.layers,r=>r&&r.name=="Shirt");if(!shirt)return;
            foreach(var r in rig.layers)if(r&&r.name.StartsWith("Arm")&&r.sortingOrder<=shirt.sortingOrder)r.sortingOrder=shirt.sortingOrder+1;
        }
    }
}
