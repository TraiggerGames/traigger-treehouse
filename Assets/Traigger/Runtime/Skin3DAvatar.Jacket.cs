using System.Collections.Generic;
using UnityEngine;
namespace Traigger {
    // Sudadera abierta (Kou): los cordones y los faldones tienen huesos propios. Cuelgan por su peso cuando el torso se
    // inclina, se retrasan con los movimientos y el muslo empuja el faldón al levantar la pierna.
    public partial class Skin3DAvatar {
        sealed class Dangle {
            public Transform root,thigh,knee;
            public readonly List<(Transform bone,float share)> chain=new List<(Transform,float)>();
            public float frequency,gravity,inertia,back,front,side;
            public Vector2 angle,speed;   // x: hacia delante (+) o hacia el cuerpo (-); y: hacia los lados
            public Vector3 last;public Quaternion lastTurn;public bool ready;
        }
        readonly List<Dangle> dangles=new List<Dangle>();
        Transform jacketBody;Quaternion jacketRest;
        float jacketScale;

        public bool HasFullRig=>hairHead;

        void PrepareJacket(){
            jacketBody=Bone("Chest");
            Renderer jacket=null;
            // La sudadera puede estar quitada («_hide.txt»): entonces no hay nada que mover.
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())if(r.name.Contains("Jacket"))jacket=r;
            if(!jacketBody||!jacket)return;
            jacketRest=Quaternion.Inverse(model.rotation)*jacketBody.rotation;
            foreach(string suffix in new[]{".L",".R"}){
                var rope=new Dangle{frequency=9.5f,gravity=.85f,inertia=1,back=-3,front=26,side=24};
                for(int i=1;i<=3;i++){var b=Bone("Rope"+i+suffix);if(b)rope.chain.Add((b,i==1?.4f:.3f));}
                if(rope.chain.Count>0){rope.root=rope.chain[0].bone;dangles.Add(rope);}
                var hem=Bone("Corner"+suffix);
                if(hem){
                    var flap=new Dangle{frequency=12,gravity=.45f,inertia=.55f,back=-2,front=30,side=9,root=hem,
                        thigh=Bone("Upper Leg"+suffix),knee=Bone("Lower Leg"+suffix)};
                    flap.chain.Add((hem,1));dangles.Add(flap);
                }
            }
        }

        void MoveJacket(float dt){
            if(dangles.Count==0)return;
            float scale=Mathf.Max(.0001f,Mathf.Abs(model.lossyScale.y));
            var turn=jacketBody.rotation*Quaternion.Inverse(model.rotation*jacketRest);
            var up=turn*Vector3.up;
            // Inclinación del torso respecto a su reposo, en los mismos ejes que usa el resto del esqueleto.
            var tilt=new Vector2(Mathf.Atan2(up.z,up.y),Mathf.Atan2(-up.x,up.y))*Mathf.Rad2Deg;
            foreach(var d in dangles){
                // Descontar el zoom para que acercarse a la cámara no parezca un tirón.
                var at=(d.root.position-rigRoot.position)/scale;
                var travel=at-d.last;
                var step=turn*Quaternion.Inverse(d.lastTurn);
                if(step.w<0)step=new Quaternion(-step.x,-step.y,-step.z,-step.w);
                var target=-d.gravity*tilt;
                if(d.thigh&&d.knee){
                    var leg=d.knee.position-d.thigh.position;
                    target.x+=.4f*Mathf.Max(0,Mathf.Atan2(-leg.z,Mathf.Max(.01f,-leg.y))*Mathf.Rad2Deg-8);
                }
                target.x=Mathf.Clamp(target.x,d.back,d.front);target.y=Mathf.Clamp(target.y,-d.side,d.side);
                d.last=at;d.lastTurn=turn;
                if(!d.ready||dt<=0||dt>.12f||step.w<.94f||travel.sqrMagnitude>.0225f||Mathf.Abs(scale-jacketScale)>.2f*scale){
                    d.angle=target;d.speed=Vector2.zero;d.ready=true;
                }else{
                    var kick=new Vector2(travel.z-.5f*Mathf.Abs(travel.y),-travel.x)*(Mathf.Rad2Deg/.20f*d.inertia);
                    kick-=new Vector2(step.x,step.z)*(2*Mathf.Rad2Deg*d.gravity);
                    int steps=Mathf.CeilToInt(dt*120f);float h=dt/steps;
                    for(int i=0;i<steps;i++){
                        d.angle+=kick/steps;
                        d.speed-=((d.angle-target)*d.frequency+d.speed*.75f)*(d.frequency*h);
                        d.angle+=d.speed*h;
                        // El pecho frena la tela: ni atraviesa el cuerpo ni sigue empujando contra el tope.
                        var free=d.angle;
                        d.angle=new Vector2(Mathf.Clamp(free.x,d.back,d.front),Mathf.Clamp(free.y,-d.side,d.side));
                        if(free.x!=d.angle.x)d.speed.x=0;
                        if(free.y!=d.angle.y)d.speed.y=0;
                    }
                }
                foreach(var link in d.chain)Turn(link.bone,0,d.angle.x*link.share,d.angle.y*link.share);
            }
            jacketScale=scale;
        }
#if UNITY_EDITOR
        // Prueba sin cámara: qué partes se han preparado y cómo responden a un balanceo del torso y la cabeza.
        public string RigReport(){
            int f=0;foreach(var d in digits)foreach(var s in new[]{".L",".R"})foreach(var part in fingerParts)if(Bone(d+part+s))f++;
            return $"cara {detailedFace}, lengua {tongueReach>=0}, colmillos {fangShape>=0}, pelo {hairLocks.Count}, dedos {f}, ojos {(eyeBones[0]?1:0)+(eyeBones[1]?1:0)}, sudadera {dangles.Count}, patas {(toes[0]?1:0)+(toes[4]?1:0)}";
        }
        public float TestSway(float time,float dt){
            foreach(var r in rest){r.bone.localPosition=r.position;r.bone.localRotation=r.rotation;}
            float s=Mathf.Sin(time*2*Mathf.PI*.6f);
            Turn(Bone("Spine"),0,6*s,8*s);Turn(Bone("Chest"),12*s,6*s,8*s);Turn(Bone("Head"),26*s,8*s,10*s);
            MoveJacket(dt);MoveHair(dt);
            float max=0;foreach(var d in dangles){if(!float.IsFinite(d.angle.sqrMagnitude))throw new System.Exception("Muelle inestable");max=Mathf.Max(max,d.angle.magnitude);}
            return max;
        }
        public void TestTongue(float amount){
            if(tongueReach<0)return;
            shapeFace.SetBlendShapeWeight(openShape,73*amount);shapeFace.SetBlendShapeWeight(tongueReach,100*amount);shapeFace.SetBlendShapeWeight(tongueDrop,100*amount);
        }
#endif
    }
}
