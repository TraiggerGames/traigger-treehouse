using UnityEngine;
namespace Traigger.Rooms {
    // Representación provisional de un participante: cabeza, ojos que parpadean y boca que se abre según su FaceFrame.
    // Se construye con mallas primitivas sin colisionador (el proyecto no incluye física).
    public class RoomPeerView : MonoBehaviour {
        Transform head,eyeL,eyeR,mouth;Renderer[] parts;
        public static RoomPeerView Create(Transform parent,uint id){
            var go=new GameObject("Participante "+id.ToString("X8"));go.transform.SetParent(parent,false);
            var v=go.AddComponent<RoomPeerView>();
            var color=Color.HSVToRGB((id%360)/360f,.45f,.95f);
            v.head=Part(PrimitiveType.Sphere,go.transform,Vector3.zero,new Vector3(.45f,.5f,.45f),color);
            v.eyeL=Part(PrimitiveType.Sphere,v.head,new Vector3(-.2f,.12f,.45f),new Vector3(.14f,.16f,.08f),Color.black);
            v.eyeR=Part(PrimitiveType.Sphere,v.head,new Vector3(.2f,.12f,.45f),new Vector3(.14f,.16f,.08f),Color.black);
            v.mouth=Part(PrimitiveType.Cube,v.head,new Vector3(0,-.22f,.46f),new Vector3(.26f,.04f,.04f),new Color(.35f,.05f,.1f));
            v.parts=go.GetComponentsInChildren<Renderer>();
            return v;
        }
        static Transform Part(PrimitiveType type,Transform parent,Vector3 pos,Vector3 scale,Color c){
            var mesh=Resources.GetBuiltinResource<Mesh>(type==PrimitiveType.Sphere?"Sphere.fbx":"Cube.fbx");
            var go=new GameObject(type.ToString());go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")??Shader.Find("Unlit/Color");
            r.material=new Material(shader){color=c};return go.transform;
        }
        // visible=false mientras el propio dispositivo está grabando o duplicando la pantalla.
        public void Show(FaceFrame f,bool visible){
            foreach(var r in parts)if(r)r.enabled=visible;
            if(f==null)return;
            head.localRotation=Quaternion.Slerp(head.localRotation,Quaternion.Euler(-f.headPitch,-f.headYaw,f.headRoll),.5f);
            eyeL.localScale=new Vector3(.14f,.16f*Mathf.Clamp01(1-f.eyeBlinkLeft)+.01f,.08f);
            eyeR.localScale=new Vector3(.14f,.16f*Mathf.Clamp01(1-f.eyeBlinkRight)+.01f,.08f);
            mouth.localScale=new Vector3(.26f+.08f*(f.mouthSmileLeft+f.mouthSmileRight)*.5f,.04f+.18f*Mathf.Clamp01(f.jawOpen),.04f);
        }
    }
}
