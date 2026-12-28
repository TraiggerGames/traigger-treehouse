using UnityEngine;

namespace Traigger {
    public partial class Skin3DAvatar {
        // Formas creadas una vez sobre la copia del personaje. El FBX y sus pesos no se tocan.
        static readonly string[] details={
            "SmileL","SmileR","FrownL","FrownR","BrowL","BrowR","BrowInner","Puff",
            "NoseL","NoseR","JawSide","JawForward","LipSide","LipUpper","LipLower",
            "CornerL","CornerR","PressL","PressR","UpperL","UpperR","LowerL","LowerR",
            "RollUpper","RollLower","Purse","BrowTiltL","BrowTiltR","CheekLiftL","CheekLiftR"
        };
        static readonly string[] speechShapes={"aa","oh","ou","e","ih","ff","ss","ch","th","dd","kk","nn","rr","pp","sil"};
        readonly float[] speechMix=new float[speechShapes.Length];
        readonly int[] speechIds=new int[speechShapes.Length];
        readonly int[] faceIds=new int[details.Length];
        bool detailedFace;
        // Solo se activa cuando el modelo ha preparado las expresiones nuevas.
        public bool DetailedFaceActive => detailedFace;
        float leftAxis=1;
        Vector2 eyeDifference;

        void PrepareDetails(){
            if(!shapeFace||openShape<0||happyShape<0||blinkLShape<0)return;
            var mesh=shapeFace.sharedMesh;
            if(ownFace){
                int sadShape=mesh.GetBlendShapeIndex("SadMouth");
                for(int n=0;n<details.Length;n++){faceIds[n]=mesh.GetBlendShapeIndex("Traigger_"+details[n]);if(faceIds[n]<0)sadShape=-1;}
                if(sadShape<0||!mesh.isReadable){Debug.LogWarning("Traigger: al modelo 3D le faltan formas de la cara");return;}
                for(int i=0;i<speechIds.Length;i++)speechIds[i]=mesh.GetBlendShapeIndex("vrc.v_"+speechShapes[i]);
                leftAxis=-1;   // aquí «TongueLeft» es la izquierda del personaje
                detailedFace=true;return;
            }
            if(!mesh.isReadable||!extraMeshes.Contains(mesh))return;
            int sad=mesh.GetBlendShapeIndex("SadMouth");
            if(sad<0)return;
            var points=mesh.vertices;
            var weights=mesh.boneWeights;
            var joints=shapeFace.bones;
            Vector3[] Read(int id){
                var offsets=new Vector3[points.Length];
                mesh.GetBlendShapeFrameVertices(id,0,offsets,null,null);
                return offsets;
            }
            var smile=Read(happyShape);var frown=Read(sad);var jaw=Read(openShape);var blink=Read(blinkLShape);
            var uv=mesh.uv;bool mapped=uv.Length==points.Length;
            // El importador puede invertir X. El parpadeo izquierdo identifica el lado anatómico.
            float side=0;
            for(int i=0;i<points.Length;i++)side+=points[i].x*blink[i].sqrMagnitude;
            if(Mathf.Abs(side)<1e-7f)return;
            leftAxis=Mathf.Sign(side);
            var delta=new Vector3[details.Length][];
            for(int n=0;n<details.Length;n++)delta[n]=new Vector3[points.Length];
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                float x=p.x*leftAxis,a=Mathf.Abs(x),y=p.y,z=p.z;
                // La base del carrillo acompaña al moflete. Las puntas suben más.
                // Excluir los mechones con huesos propios, los ojos y las orejas.
                if(i<weights.Length && a>.082f && y>.94f && y<1.084f && z>-.06f){
                    int bone=weights[i].boneIndex0;
                    if(bone<joints.Length && joints[bone] && joints[bone].name=="Head"){
                        float tip=Step01(.082f,.213f,a);
                        float mask=Step01(.94f,.99f,y)*(1-Step01(1.043f,1.084f,y))*Step01(-.06f,.01f,z);
                        delta[x>=0?28:29][i]=new Vector3(Mathf.Sign(p.x)*.009f,.019f,.004f)*tip*mask;
                    }
                }
                if(z<.05f||a>.19f||y<.92f||y>1.21f)continue;
                // La zona central comparte los dos lados para evitar una costura en el hocico.
                float l=Step01(-.023f,.023f,x),r=1-l;
                delta[0][i]=smile[i]*l;delta[1][i]=smile[i]*r;
                delta[2][i]=frown[i]*l;delta[3][i]=frown[i]*r;
                int sideIndex=x>=0?0:1;
                // Las cejas son dos islas separadas por encima de los párpados.
                if(y>1.174f&&y<1.197f&&a>.026f&&a<.074f&&z>.139f&&z<.170f){
                    float outer=Step01(.027f,.073f,a);
                    delta[4+sideIndex][i].y=.012f;
                    delta[6][i].y=.010f*(1-outer);
                    delta[26+sideIndex][i].y=.008f*(outer-.5f);
                }
                // Inflar por debajo de los ojos, sin desplazar pupilas ni dientes.
                float cheek=Step01(.044f,.09f,a)*(1-Step01(.135f,.182f,a))*
                    Step01(.946f,.994f,y)*(1-Step01(1.015f,1.035f,y))*Step01(.055f,.116f,z);
                delta[7][i]=new Vector3(Mathf.Sign(p.x)*.024f,.004f,.016f)*cheek;
                float nose=(1-Step01(.018f,.055f,a))*Step01(1.004f,1.024f,y)*
                    (1-Step01(1.036f,1.071f,y))*Step01(.154f,.185f,z);
                var wrinkle=new Vector3(0,.006f,-.002f)*nose;
                delta[8][i]=wrinkle*l;delta[9][i]=wrinkle*r;
                // La forma de la A ya contiene el mentón, la lengua y la dentadura inferior.
                float chin=Mathf.Clamp01(-jaw[i].y/.024f);
                delta[10][i].x=leftAxis*.008f*chin;
                delta[11][i].z=.006f*chin;
                // Dientes, encías y lengua tienen sus propias zonas del atlas: los labios se mueven sin arrastrarlos.
                bool inner=mapped&&(uv[i].x>.575f&&uv[i].x<.735f&&uv[i].y>.48f&&uv[i].y<.61f||
                    uv[i].x>.271f&&uv[i].x<.365f&&uv[i].y>.497f&&uv[i].y<.589f);
                // Hacia los lados se mueve todo junto (piel, interior, dientes y lengua) con un campo suave: si cada capa
                // fuera por su cuenta, el interior de la boca atravesaría el hocico.
                float zone=Step01(.075f,.105f,z)*(1-Step01(.046f,.095f,a))*Step01(.935f,.965f,y)*(1-Step01(1.000f,1.022f,y));
                delta[10][i].x=leftAxis*.011f*zone;
                delta[12][i].x=leftAxis*.017f*zone;
                delta[25][i].x=-p.x*.45f*zone;
                if(inner)continue;
                // «A» del modelo dice qué es labio inferior. El superior es el borde que queda quieto, siguiendo la curva del hocico.
                float low=Mathf.Clamp01(-jaw[i].y/.020f);
                float surface=.187f-15*a*a;
                float skin=Step01(surface-.024f,surface-.009f,z);
                float across=1-Step01(.040f,.064f,a);
                float top=skin*across*(1-low)*Step01(.978f,.985f,y)*(1-Step01(.993f,1.013f,y));
                float bottom=skin*low*Step01(.955f,.972f,y);
                float rim=Mathf.Max(top,bottom);
                float corner=Step01(.012f,.040f,a)*(1-Step01(.050f,.090f,a))*
                    Step01(.960f,.982f,y)*(1-Step01(1.000f,1.026f,y))*Step01(surface-.045f,surface-.012f,z);
                float outward=Mathf.Sign(p.x);
                delta[11][i].z+=.007f*low;
                // Encoger el labio superior; el inferior sube y hace puchero.
                delta[13][i]=new Vector3(0,.006f,.003f)*top;
                delta[14][i]=new Vector3(0,.007f,.009f)*bottom+new Vector3(0,.004f,.001f)*top;
                delta[15+sideIndex][i]=new Vector3(.013f*outward,.001f,-.005f)*corner;
                // Labios apretados: comisuras hundidas y la línea recta.
                var press=new Vector3(.003f*outward,-.006f,-.005f)*corner+new Vector3(0,.002f,-.003f)*rim;
                delta[17][i]=press*l;delta[18][i]=press*r;
                var bare=new Vector3(0,.0080f,-.001f)*top;
                delta[19][i]=bare*l;delta[20][i]=bare*r;
                var drop=jaw[i]*(.36f*across*bottom);
                delta[21][i]=drop*l;delta[22][i]=drop*r;
                // Morderse un labio: se mete hacia dentro y deja ver el borde de los dientes.
                delta[23][i]=new Vector3(0,-.006f,-.007f)*top;
                delta[24][i]=new Vector3(0,.004f,-.010f)*bottom+new Vector3(0,.0045f,0)*top;
                delta[25][i].z=.009f*rim;   // beso: labios hacia fuera
                delta[7][i].x-=.006f*outward*corner;
            }
            for(int n=0;n<details.Length;n++){
                string name="Traigger_"+details[n];
                mesh.AddBlendShapeFrame(name,100,delta[n],null,null);
                faceIds[n]=mesh.GetBlendShapeIndex(name);
            }
            for(int i=0;i<speechIds.Length;i++)speechIds[i]=mesh.GetBlendShapeIndex("vrc.v_"+speechShapes[i]);
            detailedFace=true;
        }

        // Repartir una sola apertura entre formas compatibles. Es una aproximación visual,
        // sin transcribir el audio ni intentar adivinar qué palabra dice el usuario.
        void Articulate(FaceFrame f,float m,float round){
            // El hocico tapa el primer tramo de apertura. Compensarlo con una
            // curva continua que conserva tanto el cierre como la apertura máxima.
            float smallOpening=1-m;
            m+=1.85f*m*smallOpening*smallOpening*smallOpening;
            // Unos labios claramente en «o» separan un poco la boca aunque la mandíbula apenas baje.
            m=Mathf.Max(m,.30f*Step01(.40f,1,f.mouthFunnel));
            float spread=Mathf.Clamp01((f.mouthStretchLeft+f.mouthStretchRight)*.5f);
            float lower=(f.mouthLowerDownLeft+f.mouthLowerDownRight)*.5f;
            float upper=(f.mouthUpperUpLeft+f.mouthUpperUpRight)*.5f;
            float press=(f.mouthPressLeft+f.mouthPressRight)*.5f;
            float small=1-m;
            float o=Mathf.Clamp01(Mathf.Max(round,f.mouthFunnel));
            float u=Mathf.Clamp01(f.mouthPucker);
            float wide=Mathf.Clamp01(spread+.35f*(f.mouthSmileLeft+f.mouthSmileRight));
            speechMix[0]=.12f+m*(1-o)*(1-u);
            speechMix[1]=o*(1-u)*m;
            speechMix[2]=u+o*small;
            speechMix[3]=wide*m;
            // Una sonrisa abierta conserva la vocal abierta al levantar las comisuras.
            speechMix[4]=spread*small;
            speechMix[5]=f.mouthRollLower*small;
            speechMix[6]=spread*small*small;
            speechMix[7]=o*small*upper;
            speechMix[8]=Mathf.Min(.25f,f.tongueOut)*small;
            speechMix[9]=upper*small;
            speechMix[10]=lower*m*(1-o);
            speechMix[11]=f.mouthShrugUpper*small;
            speechMix[12]=f.jawForward*o;
            // Silencio y labios juntos son casi neutros en este FBX. Usar también la presión real.
            speechMix[13]=Mathf.Clamp01(press+f.mouthClose)*small;
            speechMix[14]=1-m;
            float total=0;
            for(int i=0;i<13;i++)if(speechIds[i]>=0)total+=Mathf.Clamp01(speechMix[i]);
            for(int i=0;i<speechIds.Length;i++){
                if(speechIds[i]<0)continue;
                float weight=i<13?m*Mathf.Clamp01(speechMix[i])/Mathf.Max(.001f,total):
                    i==13?speechMix[13]*(1-m):speechMix[14]*(1-speechMix[13]);
                shapeFace.SetBlendShapeWeight(speechIds[i],100*weight);
            }
        }
        // Solo voz (sin cámara de cara): «a», «e», «i», «o» y «u» según el timbre y lo abierta que esté la boca.
        void SpeakByVoice(float m,float shape){
            if(!detailedFace)return;
            float round=Mathf.Clamp01(-shape),wide=Mathf.Clamp01(shape),open=Step01(.35f,.85f,m);
            void Say(int n,float share){if(speechIds[n]>=0)shapeFace.SetBlendShapeWeight(speechIds[n],100*m*share);}
            float plain=1-Mathf.Max(round,wide);
            Say(0,plain+wide*open*.45f);
            Say(1,round*open);Say(2,round*(1-open));
            Say(3,wide*(.55f*open+.45f*(1-open)));Say(4,wide*(1-open)*.55f);
        }
        void DriveDetails(FaceFrame f,float k,float m){
            void Set(int n,float value,bool signed=false){
                int id=faceIds[n];
                float target=100*Mathf.Clamp(value,signed?-1:0,1);
                shapeFace.SetBlendShapeWeight(id,Mathf.Lerp(shapeFace.GetBlendShapeWeight(id),target,k));
            }
            float strength=1-.65f*m;
            // Realzar el principio de cada sonrisa sin sobrepasar el máximo del modelo.
            float Smile(float value){
                float t=Mathf.InverseLerp(.018f,1,value);
                return t*(2-t);
            }
            float left=Smile(f.mouthSmileLeft)*(1-f.mouthFrownLeft);
            float right=Smile(f.mouthSmileRight)*(1-f.mouthFrownRight);
            Set(0,left);Set(1,right);
            // Los carrillos también se mueven al inflarlos con la boca cerrada.
            Set(28,.74f*left+.52f*f.cheekSquintLeft+.88f*f.cheekPuff);
            Set(29,.74f*right+.52f*f.cheekSquintRight+.88f*f.cheekPuff);
            // Estirar la boca («iii», susto) también baja un poco las comisuras.
            Set(2,f.mouthFrownLeft*strength+.18f*f.mouthStretchLeft);Set(3,f.mouthFrownRight*strength+.18f*f.mouthStretchRight);
            Set(4,.7f*f.browOuterUpLeft-.35f*f.browDownLeft,true);
            Set(5,.7f*f.browOuterUpRight-.35f*f.browDownRight,true);
            Set(6,f.browInnerUp);Set(7,f.cheekPuff*(1-m));
            Set(8,f.noseSneerLeft);Set(9,f.noseSneerRight);
            Set(10,f.jawLeft-f.jawRight,true);Set(11,f.jawForward);
            Set(12,f.mouthLeft-f.mouthRight,true);
            Set(13,f.mouthShrugUpper);Set(14,f.mouthShrugLower);
            Set(15,f.mouthDimpleLeft+.6f*f.mouthStretchLeft);
            Set(16,f.mouthDimpleRight+.6f*f.mouthStretchRight);
            Set(17,f.mouthPressLeft);Set(18,f.mouthPressRight);
            // Enseñar los dientes sin abrir la mandíbula. El umbral evita que el ruido en reposo separe los labios.
            float Bare(float value)=>Step01(.12f,.85f,value);
            Set(19,Bare(f.mouthUpperUpLeft));Set(20,Bare(f.mouthUpperUpRight));
            Set(21,Bare(f.mouthLowerDownLeft)*(1-.6f*m));Set(22,Bare(f.mouthLowerDownRight)*(1-.6f*m));
            Set(23,f.mouthRollUpper);Set(24,f.mouthRollLower);
            // Con la boca abierta, la «o» y la «u» ya estrechan las comisuras: no sumarlo dos veces.
            Set(25,(f.mouthPucker+.6f*f.mouthFunnel)*(1-Mathf.Clamp01(1.6f*m)));
            Set(26,f.browOuterUpLeft+f.browDownLeft);Set(27,f.browOuterUpRight+f.browDownRight);
        }
        // La prueba usa los mismos canales del seguimiento y deja de intervenir al terminar.
        public static FaceFrame FaceSample(int n,float amount){
            var f=new FaceFrame();
            switch(n){
                case 1:f.eyeBlinkLeft=amount;f.mouthSmileLeft=amount;break;
                case 2:f.eyeBlinkRight=amount;f.mouthSmileRight=amount;break;
                case 3:f.cheekPuff=amount;f.mouthPressLeft=f.mouthPressRight=amount;break;
                case 4:f.noseSneerLeft=amount;f.browOuterUpRight=amount;break;
                case 5:f.jawLeft=amount;f.mouthLeft=amount;f.mouthDimpleLeft=amount;break;
                case 6:f.jawOpen=.68f*amount;f.mouthFunnel=amount;break;
                case 7:f.jawOpen=.4f*amount;f.mouthStretchLeft=f.mouthStretchRight=amount;break;
                case 10:f.mouthSmileLeft=f.mouthSmileRight=.22f*amount;f.jawOpen=.16f*amount;break;
                case 8:f.jawOpen=.7f*amount;f.browInnerUp=amount;f.eyeWideLeft=f.eyeWideRight=amount;break;
            }
            return f;
        }
#if UNITY_EDITOR
        float[] neutralWeights;
        public void CheckDetails(int sample){
            if(!detailedFace)throw new System.Exception("No se pudo preparar la cara");
            var f=FaceSample(sample,1);
            ClearDetails();
            var pose=new StudioController.PoseState{expression=f,liveEyes=true,mouth=f.jawOpen,
                smile=(f.mouthSmileLeft+f.mouthSmileRight)*.9f};
            // Simular un segundo completo para que los párpados y las emociones se estabilicen.
            for(int step=0;step<60;step++)Express(pose,1f/60);
            Articulate(f,f.jawOpen,f.mouthFunnel);
            // El FBX trae correcciones permanentes, como Offset. Comparar con el reposo real.
            if(sample==0)neutralWeights=new float[shapeFace.sharedMesh.blendShapeCount];
            if(sample==0||sample==9){
                for(int i=0;i<neutralWeights.Length;i++){
                    float weight=shapeFace.GetBlendShapeWeight(i);
                    if(sample==0)neutralWeights[i]=weight;
                    else if(Mathf.Abs(weight-neutralWeights[i])>.01f)
                        throw new System.Exception("Peso residual al volver a reposo: "+shapeFace.sharedMesh.GetBlendShapeName(i));
                }
            }
            var mesh=shapeFace.sharedMesh;
            var d=new Vector3[mesh.vertexCount];
            if(sample==0){
                foreach(int id in speechIds)if(id<0)throw new System.Exception("Falta un visema");
                foreach(int id in faceIds){
                    mesh.GetBlendShapeFrameVertices(id,0,d,null,null);
                    float max=0;
                    foreach(var offset in d)max=Mathf.Max(max,offset.magnitude);
                    if(!(max>.0001f&&max<.04f))throw new System.Exception(mesh.GetBlendShapeName(id)+" fuera de rango");
                }
            }
        }
        // Una pose por canal de la boca, con el mismo camino que la captura en directo.
        public static readonly string[] MouthPoses={
            "neutral","jawOpen","jawOpen=.5","jawOpen=.25","jawLeft","jawRight","jawForward","mouthClose","mouthFunnel","mouthPucker",
            "mouthLeft","mouthRight","mouthSmileLeft","mouthSmileRight","mouthSmileLeft+mouthSmileRight","mouthSmileLeft+mouthSmileRight+jawOpen=.6",
            "mouthFrownLeft","mouthFrownRight","mouthFrownLeft+mouthFrownRight","mouthFrownLeft+mouthFrownRight+jawOpen=.6",
            "mouthDimpleLeft+mouthDimpleRight","mouthStretchLeft+mouthStretchRight","mouthRollLower","mouthRollUpper","mouthShrugLower","mouthShrugUpper",
            "mouthPressLeft+mouthPressRight","mouthLowerDownLeft+mouthLowerDownRight","mouthUpperUpLeft+mouthUpperUpRight","cheekPuff",
            "mouthFunnel+jawOpen=.5","mouthPucker+jawOpen=.25","mouthStretchLeft+mouthStretchRight+jawOpen=.4","mouthUpperUpLeft+mouthUpperUpRight+mouthLowerDownLeft+mouthLowerDownRight+jawOpen=.3","tongueOut","tongueOut+mouthSmileLeft+mouthSmileRight"};
        public string PoseMouth(int n){
            var f=new FaceFrame();
            if(n>0)foreach(string part in MouthPoses[n].Split('+')){
                var pair=part.Split('=');
                typeof(FaceFrame).GetField(pair[0]).SetValue(f,pair.Length>1?float.Parse(pair[1],System.Globalization.CultureInfo.InvariantCulture):1f);
            }
            ClearDetails();
            for(int i=0;i<shapeFace.sharedMesh.blendShapeCount;i++)if(posedMouth!=null)shapeFace.SetBlendShapeWeight(i,posedMouth[i]);
            if(posedMouth==null){posedMouth=new float[shapeFace.sharedMesh.blendShapeCount];for(int i=0;i<posedMouth.Length;i++)posedMouth[i]=shapeFace.GetBlendShapeWeight(i);}
            f.directFace=true;
            var pose=new StudioController.PoseState{expression=f,liveEyes=true,mouth=f.jawOpen,smile=(f.mouthSmileLeft+f.mouthSmileRight)*.5f};
            Articulate(f,pose.mouth,Mathf.Clamp01(f.mouthFunnel));
            for(int i=0;i<30;i++)Express(pose,1f/60);
            if(f.tongueOut>0)TestTongue(f.tongueOut);
            return MouthPoses[n];
        }
        float[] posedMouth;
#endif
        void ClearDetails(){
            if(!detailedFace)return;
            foreach(int id in faceIds)shapeFace.SetBlendShapeWeight(id,0);
            foreach(int id in speechIds)if(id>=0)shapeFace.SetBlendShapeWeight(id,0);
        }
    }
}
