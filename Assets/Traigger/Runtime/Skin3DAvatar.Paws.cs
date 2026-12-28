using System.Collections.Generic;
using UnityEngine;
namespace Traigger {
    public partial class Skin3DAvatar {
        // En edición no hay un siguiente fotograma que libere las copias temporales.
        static void ReleaseTemporary(Object item){
            if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);
        }
        readonly Transform[] toes=new Transform[8];
        readonly Quaternion[] toeRest=new Quaternion[8];
        readonly SkinnedMeshRenderer[] soles=new SkinnedMeshRenderer[2];
        Renderer shoes,shirtRenderer,shortRenderer;
        Material dressedBody;
        Vector4 previousCoverage=new Vector4(-1,-1,-1,0);
        // Actualizar la máscara solo al cambiar de ropa. El pie vuelve a estar entero al descalzarse.
        void UpdateCoverage(){
            if(!dressedBody)return;
            var coverage=new Vector4(shirtRenderer&&shirtRenderer.enabled?1:0,
                shortRenderer&&shortRenderer.enabled?1:0,shoes&&shoes.enabled?1:0,0);
            if(coverage==previousCoverage)return;
            dressedBody.SetVector("_Covered",coverage);
            previousCoverage=coverage;
        }
        Material pawMaterial;
        // La planta original es lisa. Cada dedo mueve su propio volumen y su almohadilla
        // en una única malla por pie. No se toca el archivo de intercambio.
        void MakePaws(){
            foreach(var r in model.GetComponentsInChildren<Renderer>())if(r.name.EndsWith("Shoes"))shoes=r;
            pawMaterial=new Material(material){name="Skin 3D · Patitas"};
            pawMaterial.SetFloat("_Shoes",1);pawMaterial.SetFloat("_Roughness",.68f);
            for(int side=0;side<2;side++){
                var foot=Bone(side==0?"Foot.R":"Foot.L");
                if(!foot)continue;
                var go=new GameObject("Planta "+side){layer=model.gameObject.layer};
                go.transform.SetParent(foot,false);
                var bones=new Transform[5];bones[0]=foot;
                var points=new List<Vector3>();var normals=new List<Vector3>();var colors=new List<Color>();
                var triangles=new List<int>();var weights=new List<BoneWeight>();
                float unit=Vector3.Distance(foot.position,Bone(side==0?"Lower Leg.R":"Lower Leg.L").position)/.251f;
                Vector3 World(Vector3 v)=>foot.position+unit*v;
                // Elipsoides de bajo coste, con las normales compensadas por el radio.
                void Pad(Vector3 center,Vector3 radii,Color color,int bone){
                    const int rings=10,slices=16;
                    int first=points.Count;
                    for(int i=0;i<=rings;i++)for(int j=0;j<slices;j++){
                        float a=i*Mathf.PI/rings,b=j*2*Mathf.PI/slices;
                        var n=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                        points.Add(foot.InverseTransformPoint(World(center+Vector3.Scale(n,radii))));
                        normals.Add(foot.InverseTransformDirection(new Vector3(n.x/radii.x,n.y/radii.y,n.z/radii.z).normalized));
                        colors.Add(color);weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
                        if(i==rings)continue;
                        int k=first+i*slices+j,l=first+i*slices+(j+1)%slices;
                        if(i>0)triangles.AddRange(new[]{k,l,k+slices});
                        if(i<rings-1)triangles.AddRange(new[]{l,l+slices,k+slices});
                    }
                }
                var vanilla=new Color(1,.87f,.62f);var pink=new Color(1,.39f,.53f);
                Pad(new Vector3(0,-.018f,-.044f),new Vector3(.046f,.030f,.080f),vanilla,0);
                Pad(new Vector3(0,-.044f,-.051f),new Vector3(.030f,.012f,.026f),pink,0);
                Pad(new Vector3(-.013f,-.043f,-.063f),new Vector3(.017f,.010f,.019f),pink,0);
                Pad(new Vector3(.013f,-.043f,-.063f),new Vector3(.017f,.010f,.019f),pink,0);
                for(int d=0;d<4;d++){
                    float x=(d-1.5f)*.026f,z=Mathf.Abs(x)>.02f?-.110f:-.123f;
                    var pivot=new GameObject("Dedo "+(d+1)).transform;
                    pivot.SetParent(foot,false);pivot.position=World(new Vector3(x*.75f,-.02f,-.084f));
                    pivot.rotation=Quaternion.identity;bones[d+1]=pivot;
                    toes[side*4+d]=pivot;toeRest[side*4+d]=pivot.localRotation;
                    Pad(new Vector3(x,-.018f,z),new Vector3(.016f,.025f,.032f),vanilla,d+1);
                    Pad(new Vector3(x,-.041f,z-.006f),new Vector3(.011f,.006f,.015f),pink,d+1);
                }
                var mesh=new Mesh{name="Almohadillas articuladas"};
                mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
                mesh.boneWeights=weights.ToArray();
                mesh.bindposes=System.Array.ConvertAll(bones,t=>t.worldToLocalMatrix*foot.localToWorldMatrix);
                extraMeshes.Add(mesh);
                var r=soles[side]=go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh=mesh;r.bones=bones;r.rootBone=foot;r.sharedMaterial=pawMaterial;r.updateWhenOffscreen=true;
            }
        }
        void BareFeet(bool show,float t,float amount){
            if(shoes)shoes.enabled=!show;
            UpdateCoverage();
            foreach(var sole in soles)if(sole)sole.enabled=show;
            for(int i=0;i<8;i++)if(toes[i]){
                float phase=2*Mathf.PI*t*1.2f-i*.93f;
                toes[i].localRotation=toeRest[i]*Quaternion.Euler(26*amount*Mathf.Sin(phase),amount*(i%4-1.5f)*5,0);
            }
        }
        // El eje de la palma se deduce de los nudillos, también en la mano reflejada.
        static readonly string[] fingerParts={" Proximal"," Intermediate"};
        void Palm(string suffix,float side,float angle,float t,float amount){
            var hand=Bone("Hand"+suffix);var mid=Bone("Middle Proximal"+suffix);
            var index=Bone("Index Proximal"+suffix);var little=Bone("Little Proximal"+suffix);
            if(!hand||!mid||!index||!little)return;
            var axis=(mid.position-hand.position).normalized;
            var normal=Vector3.Cross(axis,index.position-little.position)*-side;
            var wanted=Quaternion.AngleAxis(angle,Vector3.forward)*Vector3.up;
            var change=Quaternion.LookRotation(Vector3.back,wanted)*Quaternion.Inverse(Quaternion.LookRotation(normal,axis));
            hand.rotation=Quaternion.Slerp(Quaternion.identity,change,amount)*hand.rotation;
            for(int d=0;d<4;d++){
                float curl=(.5f+.5f*Mathf.Sin(t*2*Mathf.PI*1.2f-d*1.12f+side)) *amount;
                foreach(string part in fingerParts){
                    var joint=Bone(digits[d]+part+suffix);if(!joint)continue;
                    var hinge=Vector3.Cross(joint.up,Vector3.back).normalized;
                    joint.rotation=Quaternion.AngleAxis((d==0?25:47)*curl,hinge)*joint.rotation;
                }
            }
        }
        // Saludo en directo: solo el brazo, la mano y los dedos de un lado, mezclados sobre lo que marque el seguimiento.
        readonly System.Collections.Generic.List<(Transform bone,Quaternion rest)> waveBones=new System.Collections.Generic.List<(Transform,Quaternion)>();
        Quaternion[] waveTracked;
        void WaveArm(float t,float amount){
            const string suffix=".R";const float side=-1;
            var arm=Bone("Upper Arm"+suffix);var elbow=Bone("Lower Arm"+suffix);var hand=Bone("Hand"+suffix);
            if(!arm||!elbow||!hand)return;
            if(waveBones.Count==0||!waveBones[0].bone||waveBones[0].bone!=arm){
                waveBones.Clear();
                void Add(Transform b){if(b)foreach(var r in rest)if(r.bone==b){waveBones.Add((b,r.rotation));break;}}
                Add(arm);Add(elbow);Add(hand);
                for(int d=0;d<4;d++)foreach(string part in fingerParts)Add(Bone(digits[d]+part+suffix));
                waveTracked=new Quaternion[waveBones.Count];
            }
            for(int i=0;i<waveBones.Count;i++){waveTracked[i]=waveBones[i].bone.localRotation;waveBones[i].bone.localRotation=waveBones[i].rest;}
            float swing=Mathf.Sin((t-.8f)*2*Mathf.PI*1.1f);
            Aim(arm,elbow,new Vector3(side*.98f,.54f,-.38f));
            Aim(elbow,hand,new Vector3(side*(.85f+.36f*swing),.88f,-.55f));
            Palm(suffix,side,-side*(13+27*swing),t,1);
            for(int i=0;i<waveBones.Count;i++)waveBones[i].bone.localRotation=Quaternion.Slerp(waveTracked[i],waveBones[i].bone.localRotation,amount);
        }
        public void PreviewPaws(float t,bool wave,bool sample=false,bool testShoes=false){
            // Igualar el inicio y final del gesto con la postura relajada.
            float ease=sample?1:Mathf.SmoothStep(0,1,Mathf.Min(t,5-t)/.8f);
            // Al levantar la mano, el torso y las orejas siguen respirando en directo.
            if(!studio)foreach(var r in rest){r.bone.localPosition=r.position;r.bone.localRotation=r.rotation;}
            float amount=wave?Mathf.SmoothStep(0,1,Mathf.Min(t,5-t)/.8f):ease;
            float swing=Mathf.Sin((t-.8f)*2*Mathf.PI*1.1f);
            BareFeet(studio ? (!wave||studio.barePaws) : (!wave&&!testShoes),t,wave?0:amount);
            for(int s=0;s<2;s++){
                string suffix=s==0?".R":".L";float side=s==0?-1:1;
                float lift=wave&&s==1?0:amount;
                var arm=Bone("Upper Arm"+suffix);var elbow=Bone("Lower Arm"+suffix);var hand=Bone("Hand"+suffix);
                Aim(arm,elbow,Vector3.Lerp(new Vector3(side*.32f,-1,-.1f),new Vector3(side*.98f,.54f,-.38f),lift));
                Aim(elbow,hand,Vector3.Slerp(new Vector3(side*.22f,-1,-.25f),new Vector3(side*(wave?.85f+.36f*swing:.64f),.88f,-.55f),lift));
                Palm(suffix,side,-side*(wave?13+27*swing:10),t,lift);
                if(!wave){
                    Turn(Bone("Upper Leg"+suffix),side*5*ease,64*ease,side*3*ease);
                    Turn(Bone("Lower Leg"+suffix),0,-22*ease,0);
                    Turn(Bone("Foot"+suffix),-side*5*ease,(48+4*Mathf.Sin(2*Mathf.PI*t+side))*ease,0);
                }
            }
            if(!studio)MoveFabric(1f/24f);
            Turn(Bone("Head"),0,0,amount*(wave?5:3)*Mathf.Sin(t*2*Mathf.PI*.4f));
            void Shape(string key,float value){if(gestures.TryGetValue(key,out var id))shapeFace.SetBlendShapeWeight(id,100*value);}
            float blink=Mathf.SmoothStep(1,0,Mathf.Abs(t-2.25f)/.14f);
            Shape("HappyEye_L",.17f*amount*(1-blink));Shape("HappyEye_R",.17f*amount*(1-blink));
            Shape("HappyMouth",.65f*amount);Shape("Blink_L",blink);Shape("Blink_R",blink);
            Shape("vrc.v_aa",amount*(.10f+.10f*Mathf.Sin(t*2*Mathf.PI*.8f)));
        }
    }
}
