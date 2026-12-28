using System.Collections.Generic;
using UnityEngine;

namespace Traigger {
    // Zapatillas de Kou. Las medidas están en milímetros para facilitar el ajuste.
    static class KouSneakers {
        const int Count=40;
        static readonly Color32 Ink=new(22,42,69,255), Blue=new(40,84,135,255),
            Aqua=new(52,199,217,255), White=new(249,249,242,255), Rubber=new(207,227,234,255);
        public static Mesh Build(SkinnedMeshRenderer renderer){
            var original=renderer.sharedMesh;
            var bones=renderer.bones;
            var vertices=new List<Vector3>();
            var weights=new List<BoneWeight>();
            var colors=new List<Color32>();
            var indices=new List<int>();
            var source=original.vertices;
            var skin=original.boneWeights;
            if(source.Length!=skin.Length)return null;
            foreach(int side in new[]{-1,1}){
                // Localizamos cada pie por sus pesos, sin suponer cómo Unity refleja el eje X.
                int foot=-1,leg=-1;
                for(int i=0;i<source.Length;i++){
                    if(source[i].x*side<=0)continue;
                    int bone=skin[i].boneIndex0;
                    if(!bones[bone])continue;
                    if(bones[bone].name.StartsWith("Foot"))foot=bone;
                    if(bones[bone].name.StartsWith("Lower Leg"))leg=bone;
                }
                if(foot<0||leg<0)return null;
                void Point(float x,float y,float z,Color32 color){
                    vertices.Add(new Vector3(side*69+x,y,z)*.001f);
                    colors.Add(color);
                    float ankle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(42,86,y));
                    weights.Add(new BoneWeight{boneIndex0=foot,boneIndex1=leg,weight0=1-ankle,weight1=ankle});
                }
                // Une dos secciones consecutivas sin dejar una costura en el talón.
                void Join(int start,int count){
                    for(int i=0;i<count;i++){
                        int a=start+i,b=start+(i+1)%count;
                        indices.Add(a);indices.Add(a+count);indices.Add(b);
                        indices.Add(b);indices.Add(a+count);indices.Add(b+count);
                    }
                }
                int previous=-1;
                void Ring(float y,float rx,float back,float toe,Color32 color,float rise=0,float exponent=.78f){
                    int first=vertices.Count;
                    for(int i=0;i<Count;i++){
                        float angle=i*2*Mathf.PI/Count;
                        float Round(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),exponent);
                        float t=Round(Mathf.Sin(angle));
                        Point(rx*Round(Mathf.Cos(angle)),y+rise*t,(toe+back+(toe-back)*t)*.5f,color);
                    }
                    if(previous>=0)Join(previous,Count);
                    previous=first;
                }
                // Suela redondeada, banda de goma, puntera y empeine.
                Ring(-5,0,9,9,Ink);
                Ring(-5,41,-78,100,Ink);
                Ring(-2,46,-82,105,Ink);
                Ring(3,47,-83,106,Ink);
                Ring(4,47,-83,106,White);
                Ring(15,47,-83,106,White);
                Ring(18,46,-82,105,Rubber);
                Ring(19,45,-81,104,Ink);
                Ring(22,45,-81,103,Ink);
                Ring(23,45,-81,103,Blue);
                Ring(39,44,-81,99,Blue,-6);
                Ring(42,44,-81,97,Aqua,-6);
                Ring(46,44,-81,95,Aqua,-7);
                Ring(47,44,-81,94,Blue,-7);
                Ring(56,43,-81,80,Blue,-10);
                Ring(65,42,-80,47,Blue,-9);
                Ring(76,40,-80,18,Ink,-7);
                Ring(82,39,-79,6,Ink,-4);
                Ring(84,36,-76,1,Aqua,-3);
                Ring(80,34,-74,-2,Ink,-2);
                // Calcetín tobillero con un ribete turquesa estrecho.
                Ring(80,34,-74,-2,White,-2,1);
                Ring(98,33,-75,-5,White,0,1);
                Ring(99,34,-76,-4,Aqua,0,1);
                Ring(102,34,-76,-4,Aqua,0,1);
                Ring(103,34,-76,-4,White,0,1);
                Ring(109,34,-76,-4,White,0,1);
                Ring(110,32,-74,-6,White,0,1);
                Ring(107,25,-67,-13,White,0,1);

                // Cordones curvos en relieve. Cada extremo entra en el empeine.
                for(int row=0;row<4;row++){
                    const int steps=12;
                    float z=64-row*15;
                    float y=new float[]{54,59,65,72}[row];
                    for(int j=0;j<=steps;j++){
                        float t=2f*j/steps-1;
                        int start=vertices.Count;
                        for(int k=0;k<8;k++){
                            float a=k*Mathf.PI/4;
                            Point(32*t,y-11*t*t+2.6f*Mathf.Cos(a),z-3.4f*Mathf.Sin(a),White);
                        }
                        if(j>0)Join(start-8,8);
                    }
                }
            }
            var mesh=new Mesh{name="Kou · Zapatillas y tobilleros"};
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.bindposes=original.bindposes;
            mesh.boneWeights=weights.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
