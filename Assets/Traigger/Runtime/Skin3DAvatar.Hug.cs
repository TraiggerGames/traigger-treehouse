using System.Collections.Generic;
using UnityEngine;
namespace Traigger {
    // Abrazo en 3D (StudioController.Hug.cs): brazos abiertos hacia la cámara que se cierran delante del pecho, uno
    // por encima del otro. Vale para cualquier esqueleto con brazo, antebrazo y mano.
    public partial class Skin3DAvatar {
        readonly List<(Transform bone,Quaternion rest)> hugBones=new List<(Transform,Quaternion)>();
        Quaternion[] hugTracked;
        // Brazos cerrados: dirección del brazo y del antebrazo, derecho (fuera) e izquierdo (dentro). x positiva = hacia su
        // lado. Salen de SearchHug, que busca la postura sin que se atraviesen los brazos ni la ropa.
        static Vector3[] hugPose={new Vector3(.140f,.286f,-.948f),new Vector3(-.692f,-.337f,-.638f),new Vector3(.520f,-.387f,-.762f),new Vector3(-.897f,-.234f,-.375f)};
        static Transform Either(Transform a,Transform b)=>a?a:b;
        Transform ArmBone(string part,int s)=>Either(Bone(part+(s==0?".R":".L")),Bone((s==0?"Right":"Left")+(part=="Upper Arm"?"UpperArm":part=="Lower Arm"?"LowerArm":"Hand")));
        void HugArms(float time,float amount,float close){
            if(hugBones.Count==0||!hugBones[0].bone){
                hugBones.Clear();
                void Add(Transform b){if(b)foreach(var r in rest)if(r.bone==b){hugBones.Add((b,r.rotation));break;}}
                for(int s=0;s<2;s++){
                    Add(ArmBone("Upper Arm",s));Add(ArmBone("Lower Arm",s));Add(ArmBone("Hand",s));
                    foreach(var d in digits)foreach(var part in fingerParts)Add(Bone(d+part+(s==0?".R":".L")));
                }
                hugTracked=new Quaternion[hugBones.Count];
            }
            if(hugBones.Count==0)return;
            for(int i=0;i<hugBones.Count;i++){hugTracked[i]=hugBones[i].bone.localRotation;hugBones[i].bone.localRotation=hugBones[i].rest;}
            float squeeze=StudioController.HugSqueeze(time)*close;
            for(int s=0;s<2;s++){
                float side=s==0?-1:1;var arm=ArmBone("Upper Arm",s);var elbow=ArmBone("Lower Arm",s);var hand=ArmBone("Hand",s);
                if(!arm||!elbow||!hand)continue;
                // El izquierdo cierra primero, pegado al cuerpo; el derecho va después, por fuera.
                float shut=Mathf.SmoothStep(0,1,s==0?close*1.6f-.6f:close*1.6f);
                Vector3 up=hugPose[s*2],fore=hugPose[s*2+1];fore.z+=.02f*squeeze;up.x*=side;fore.x*=side;
                Aim(arm,elbow,Vector3.Slerp(new Vector3(side*.95f,.10f,-.42f),up,shut));
                Aim(elbow,hand,Vector3.Slerp(new Vector3(side*.62f,.34f,-.70f),fore,shut));
                // Palmas hacia quien recibe el abrazo, con los dedos algo recogidos al apretar.
                string suffix=s==0?".R":".L";
                var mid=Bone("Middle Proximal"+suffix);var index=Bone("Index Proximal"+suffix);var little=Bone("Little Proximal"+suffix);
                if(!mid||!index||!little)continue;
                var axis=(mid.position-hand.position).normalized;var palm=Vector3.Cross(axis,index.position-little.position)*-side;
                var wanted=Vector3.ProjectOnPlane(Vector3.Lerp(new Vector3(-side*.6f,0,-.8f),Vector3.forward,shut),axis);
                if(palm.sqrMagnitude>1e-8f&&wanted.sqrMagnitude>1e-4f)
                    hand.rotation=Quaternion.AngleAxis(.7f*Vector3.SignedAngle(Vector3.ProjectOnPlane(palm,axis),wanted,axis),axis)*hand.rotation;
            }
            for(int i=0;i<hugBones.Count;i++)hugBones[i].bone.localRotation=Quaternion.Slerp(hugTracked[i],hugBones[i].bone.localRotation,amount);
        }
#if UNITY_EDITOR
        public void TestHug(float time){
            foreach(var r in rest){r.bone.localPosition=r.position;r.bone.localRotation=r.rotation;}
            HugArms(time,1,StudioController.HugClosing(time));
        }
        // Medidas del solape, en metros: hueco entre los dos brazos y entre los brazos y el tronco (negativo = se atraviesan).
        // El grosor de cada tramo sale de la malla real (piel y mangas) en reposo.
        List<(Transform bone,Vector3 local)> hugTorso;float[] hugRadius;
        Transform HugTip(int s)=>Bone("Middle Intermediate"+(s==0?".R":".L"));
        Transform[] HugChain(int s)=>new[]{ArmBone("Upper Arm",s),ArmBone("Lower Arm",s),ArmBone("Hand",s),HugTip(s)};
        void MeasureHug(){
            foreach(var r in rest){r.bone.localPosition=r.position;r.bone.localRotation=r.rotation;}
            hugTorso=new List<(Transform,Vector3)>();var spread=new[]{new List<float>(),new List<float>(),new List<float>()};var chain=HugChain(0);
            foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>()){
                if(!r.enabled||!r.sharedMesh)continue;
                var mesh=new Mesh();r.BakeMesh(mesh,true);var v=mesh.vertices;var w=r.sharedMesh.boneWeights;
                for(int i=0;i<v.Length&&i<w.Length;i++){
                    var bone=r.bones[w[i].boneIndex0];var p=r.transform.TransformPoint(v[i]);if(!bone)continue;
                    for(int k=0;k<3;k++)if(bone==chain[k])spread[k].Add(SegmentGap(p,p,chain[k].position,chain[k+1].position));
                    if((bone.name=="Chest"||bone.name=="Spine")&&w[i].weight0>.7f)hugTorso.Add((bone,bone.InverseTransformPoint(p)));
                }
                Object.DestroyImmediate(mesh);
            }
            hugRadius=System.Array.ConvertAll(spread,l=>{l.Sort();return l.Count==0?.02f:l[(int)(l.Count*.8f)];});
        }
        static float SegmentGap(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
            float best=float.MaxValue;
            for(int i=0;i<=12;i++){var p=Vector3.Lerp(a,b,i/12f);var u=d-c;float t=u.sqrMagnitude<1e-12f?0:Mathf.Clamp01(Vector3.Dot(p-c,u)/u.sqrMagnitude);best=Mathf.Min(best,Vector3.Distance(p,c+u*t));}
            return best;
        }
        public (float arms,float torso) HugGap(){
            if(hugTorso==null)throw new System.InvalidOperationException("MeasureHug");
            var R=HugChain(0);var L=HugChain(1);float arms=1,torso=1;
            for(int i=0;i<3;i++)for(int j=0;j<3;j++)if(i+j>0)arms=Mathf.Min(arms,SegmentGap(R[i].position,R[i+1].position,L[j].position,L[j+1].position)-hugRadius[i]-hugRadius[j]);
            foreach(var t in hugTorso){var p=t.bone.TransformPoint(t.local);foreach(var c in new[]{R,L})for(int k=1;k<3;k++)torso=Mathf.Min(torso,SegmentGap(p,p,c[k].position,c[k+1].position)-hugRadius[k]);}
            return (arms,torso);
        }
        float HugScore(){
            float bad=0;
            foreach(float c in new[]{1f,1.01f,.9f,.8f,.7f,.6f,.5f,.4f,.3f}){
                foreach(var b in rest)if(!hugMoves.Contains(b.bone))continue;else{b.bone.localPosition=b.position;b.bone.localRotation=b.rotation;}
                HugArms(c>1?1.8f:1.8f+1/1.3f,1,Mathf.Min(c,1));var g=HugGap();
                bad+=300*Mathf.Max(0,.004f-g.arms)+300*Mathf.Max(0,.002f-g.torso);
                if(c!=1)continue;
                // Que parezca un abrazo: manos cruzando al otro lado, a la altura del pecho, cerca del cuerpo y codos bajos.
                for(int s=0;s<2;s++){
                    var h=HugChain(s);float side=s==0?-1:1;var shoulder=h[0].position;
                    bad+=30*Mathf.Max(0,.07f+h[3].position.x*side)+12*Mathf.Abs(h[3].position.y-(shoulder.y-.055f))+12*Mathf.Abs(h[2].position.y-(shoulder.y-.075f));
                    bad+=5*Mathf.Max(0,shoulder.z-.17f-h[3].position.z)+8*Mathf.Max(0,h[1].position.y-shoulder.y+.04f);
                }
            }
            return bad;
        }
        HashSet<Transform> hugMoves;
        public string SearchHug(){
            MeasureHug();TestHug(1);hugMoves=new HashSet<Transform>();foreach(var b in hugBones)hugMoves.Add(b.bone);
            var all=hugTorso;hugTorso=new List<(Transform,Vector3)>();for(int i=0;i<all.Count;i+=9)hugTorso.Add(all[i]);
            var random=new System.Random(4);float N()=>(float)(random.NextDouble()*2-1);
            var start=(Vector3[])hugPose.Clone();var best=start;float bestScore=float.MaxValue;var clock=System.Diagnostics.Stopwatch.StartNew();
            for(int run=0;run<6;run++){
                var now=(Vector3[])start.Clone();if(run>0)for(int k=0;k<4;k++)now[k]=(now[k]+.5f*new Vector3(N(),N(),N())).normalized;
                hugPose=now;float score=HugScore();
                for(int i=0;i<900&&clock.Elapsed.TotalSeconds<(run+1)*12;i++){
                    float step=.35f*Mathf.Pow(.02f,i/900f);var next=(Vector3[])now.Clone();int k=random.Next(4);next[k]=(next[k]+step*new Vector3(N(),N(),N())).normalized;
                    hugPose=next;float value=HugScore();if(value<score){score=value;now=next;}
                }
                if(score<bestScore){bestScore=score;best=now;}
            }
            hugPose=best;hugTorso=all;return "puntos "+bestScore.ToString("F2")+" "+string.Join(" ",System.Array.ConvertAll(best,v=>v.ToString("F3")));
        }
        public string HugReport(){
            MeasureHug();var text=new System.Text.StringBuilder("radios "+string.Join(" ",System.Array.ConvertAll(hugRadius,x=>x.ToString("F3")))+" tronco "+hugTorso.Count);
            foreach(var t in HugChain(0))text.Append(" "+t.name+" "+t.position.ToString("F3"));
            float a=1,b=1,ta=0,tb=0;
            for(float t=.2f;t<5;t+=.05f){TestHug(t);var g=HugGap();if(g.arms<a){a=g.arms;ta=t;}if(g.torso<b){b=g.torso;tb=t;}}
            text.Append($" · hueco brazos {a:F3} (t {ta:F2}) · tronco {b:F3} (t {tb:F2})");return text.ToString();
        }
#endif
    }
}
