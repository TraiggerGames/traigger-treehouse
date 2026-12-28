using System.Collections.Generic;
using UnityEngine;
namespace Traigger {
    // Skins 3D experimentales: un modelo humanoide (p. ej. exportado de Meshy) que sustituye al dibujo 2D. El
    // estudio sigue calculando la pose como siempre (StudioController) y aquí se pasa a los huesos del modelo:
    // cabeza y cuello (girar, asentir, inclinar), torso, brazos y el balanceo. No hay animaciones ni Animator: los
    // huesos se colocan a mano cada fotograma partiendo de la pose de reposo del propio modelo (su «bind pose»), así
    // da igual en qué postura venga el archivo. Sin rig facial: la boca y los ojos no se mueven.
    public partial class Skin3DAvatar : MonoBehaviour {
        public const string Prefix="3d:";
        // Si falta un recurso en la copia editable, se busca en la carpeta del modelo original.
        public static readonly (string id,string name,string model)[] Available={("SkyPaw","Traigger 3D (experimental)",""),("Perridan","Perridan (Kou) 3D (experimental)",""),("PerridanCustom","Traigger 3D","Perridan"),(GenericId,"Don Cartón 3D","")};
        public const string GenericId="DonCarton3D";   // libre (CC0), hecho con Tools/don_carton_3d.py
        // Los modelos 3D de Traigger y Kou no van en el repositorio público. Su carpeta lleva «instalado.txt» para saber si está
        // sin cargar el modelo entero (la lista de personajes se consulta a menudo).
        public static bool Installed(string id)=>Resources.Load<TextAsset>("Skins3D/"+id+"/instalado");
        static string ModelOf(string id){foreach(var s in Available)if(s.id==id&&!string.IsNullOrEmpty(s.model))return s.model;return id;}
        // Textura del skin; si falta (p. ej. normales), la del modelo base.
        // Texturas de un material: primero las exportadas de Substance («<id>_M_<Material>_BaseMap / _Normal»), si no «<id>_<Material>_color / _normal».
        static Texture2D ColorOf(string id,string key)=>Resources.Load<Texture2D>("Skins3D/"+id+"/"+id+"_M_"+key+"_BaseMap")??Tex(id,"_"+key+"_color");
        static Texture2D NormalOf(string id,string key)=>Resources.Load<Texture2D>("Skins3D/"+id+"/"+id+"_M_"+key+"_Normal")??Tex(id,"_"+key+"_normal");
        static Texture2D Tex(string id,string name){
            var t=Resources.Load<Texture2D>("Skins3D/"+id+"/"+id+name);
            return t?t:Resources.Load<Texture2D>("Skins3D/"+ModelOf(id)+"/"+ModelOf(id)+name);
        }
        public StudioController studio;
        Transform model;
        Vector3 walkOrigin,walkScale;
        float walkHeight;
        readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
        readonly List<(Transform bone,Vector3 position,Quaternion rotation)> rest=new List<(Transform,Vector3,Quaternion)>();
        readonly List<Renderer> hidden=new List<Renderer>();Transform rigRoot;
        float hideCheck,diagAt,mouthBlend;bool logged,mouthOpen;float armL,armR;
        Material material;SkinnedMeshRenderer face;SkinnedMeshRenderer shapeFace;int blinkRShape=-1,blinkLShape=-1,openShape=-1,roundShape=-1,happyShape=-1;int mouthClosedShape=-1,smileShape=-1,narrowShape=-1,fillShape=-1;
        // Muelles de la cola y las orejas (ángulo y velocidad), y lo que hicieron la cabeza y el cuerpo el fotograma anterior.
        float tailPhase,tailAngle,tailSpeed,tailLift,tailLiftSpeed,earL,earLSpeed,earR,earRSpeed,lastYaw,lastRoll,lastChest,twitchAt,twitchStart=-10,twitchSide;

        public static Skin3DAvatar Create(string id,StudioController studio,AvatarRig rig){
            var prefab=Resources.Load<GameObject>("Skins3D/"+id+"/"+id);if(!prefab)prefab=Resources.Load<GameObject>("Skins3D/"+ModelOf(id)+"/"+ModelOf(id));   // el propio FBX del skin, o el del modelo base
            if(!prefab)throw new System.Exception("No se encuentra el skin 3D «"+id+"»");
            var skin=rig.gameObject.AddComponent<Skin3DAvatar>();skin.studio=studio;skin.Build(prefab,id,rig);
            return skin;
        }

        public KouClothing Clothing {get;private set;}

        void Build(GameObject prefab,string id,AvatarRig rig){
            // Tamaño y sitio del dibujo 2D, para que el 3D ocupe lo mismo en el encuadre.
            var bounds=new Bounds(rig.transform.position,Vector3.zero);bool any=false;
            foreach(var r in rig.GetComponentsInChildren<Renderer>()){if(!r.enabled)continue;if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}
            rigRoot=rig.transform;HideDrawing();

            model=Instantiate(prefab,rig.transform,false).transform;model.name="Skin 3D · "+id;
            ApplyEdits(model,id,extraMeshes);
            if(id=="PerridanCustom")Clothing=new KouClothing();
            var material=new Material(Shader.Find("Traigger/Skin3D")){name="Skin 3D · "+id};
            material.mainTexture=Tex(id,"_color");
            if(id==GenericId){material.SetFloat("_Real",1);var surface=Tex(id,"_mask");if(surface)material.SetTexture("_MaskMap",surface);}
            var normal=Tex(id,"_normal");if(normal)material.SetTexture("_BumpMap",normal);
            // Parpadeo por textura (Tools/Skins3D/closed.py): ojos cerrados pintados y la máscara de cada ojo.
            var closedEyes=Tex(id,"_closed");var blinkMask=Tex(id,"_blinkmask");
            if(closedEyes&&blinkMask){material.SetTexture("_ClosedTex",closedEyes);material.SetTexture("_BlinkMask",blinkMask);}
            this.material=material;
            // Modelos con varios materiales (cuerpo, ropa, pelo…): sin «<id>_color», cada material usa «<id>_<nombre>_color» (M_Body → Body).
            bool multi=!material.mainTexture;var perMaterial=new Dictionary<string,Material>();
            SkinnedMeshRenderer skinned=null;
            foreach(var r in model.GetComponentsInChildren<Renderer>()){
                if(multi){
                    var slots=r.sharedMaterials;var made=new Material[slots.Length];
                    for(int i=0;i<slots.Length;i++){
                        string slotKey=MaterialKey(slots[i]?slots[i].name:""),key=slotKey;
                        if(!perMaterial.TryGetValue(slotKey,out var m)){
                            m=new Material(material){name="Skin 3D · "+id+" · "+key};
                            m.mainTexture=ColorOf(id,key);
                            if(!m.mainTexture){key="Body";m.mainTexture=ColorOf(id,"Body");}   // sin textura propia (ojos): usa la del cuerpo
                            var n=NormalOf(id,key);if(n)m.SetTexture("_BumpMap",n);
                            // PBR de Substance: máscara (metal, oclusión, suavidad) y emisión del mismo material.
                            var mask=Resources.Load<Texture2D>("Skins3D/"+id+"/"+id+"_M_"+slotKey+"_MaskMap");
                            if(mask){m.SetTexture("_MaskMap",mask);m.SetFloat("_UsePBR",1);var glow=Resources.Load<Texture2D>("Skins3D/"+id+"/"+id+"_M_"+slotKey+"_Emissive");if(glow)m.SetTexture("_EmissiveTex",glow);}
                            // Los ojos reflejan la luz con más nitidez que el pelo, el pelaje o la tela.
                            if(Clothing!=null){
                                m.SetFloat("_KouPart",key=="Hair" ? 1 : key=="Eyes" ? 2 : key=="Body" ? 3 : 0);
                                m.SetFloat("_Roughness",key=="Eyes" ? .29f : key=="Hair" ? .44f : key=="Body" ? .65f : .88f);
                                m.SetFloat("_Rim",key=="Hair" ? .19f : .11f);
                            }
                            // Las texturas de color de estos modelos ya llevan luces pintadas; los ojos conservan más brillo.
                            else m.SetFloat("_Calm",slotKey=="Eyes" ? .5f : 1);
                            perMaterial[slotKey]=m;
                        }
                        made[i]=m;
                    }
                    r.sharedMaterials=made;
                    if(Clothing!=null && r is SkinnedMeshRenderer garment){
                        // La silueta y los colores viajan juntos durante el parpadeo y los giros.
                        if(garment.sharedMesh && r.name.Contains("Body")){
                            var copy=Instantiate(garment.sharedMesh);
                            // La raíz de la cola se solapa con la cintura. Distinguirla por los huesos
                            // evita recortar su silueta cuando el pantalón tapa las caderas.
                            var vertices=copy.vertices;
                            var weights=copy.boneWeights;
                            var tailBones=System.Array.ConvertAll(garment.bones,b=>b&&b.name.StartsWith("Tail"));
                            var bodyUV=new Vector4[vertices.Length];
                            for(int j=0;j<vertices.Length;j++){
                                bodyUV[j]=vertices[j];
                                if(j<weights.Length && tailBones[weights[j].boneIndex0])bodyUV[j].w=1;
                            }
                            copy.SetUVs(1,bodyUV);
                            extraMeshes.Add(copy);
                            garment.sharedMesh=copy;
                        }
                        Clothing.Setup(garment,extraMeshes);
                    }
                }else r.sharedMaterial=material;
                r.gameObject.layer=rig.gameObject.layer;
                if(r is SkinnedMeshRenderer s){s.updateWhenOffscreen=true;skinned??=s;}
                if(r is SkinnedMeshRenderer blend&&blend.sharedMesh&&blend.sharedMesh.GetBlendShapeIndex("Blink_L")>=0){
                    // Formas de parpadeo y boca propias del modelo (Perridan): sustituyen a la textura de ojos cerrados.
                    var mesh=blend.sharedMesh;shapeFace=blend;blinkRShape=mesh.GetBlendShapeIndex("Blink_R");blinkLShape=mesh.GetBlendShapeIndex("Blink_L");
                    openShape=mesh.GetBlendShapeIndex("vrc.v_aa");roundShape=mesh.GetBlendShapeIndex("vrc.v_ou");happyShape=mesh.GetBlendShapeIndex("HappyMouth");
                }
                if(r is SkinnedMeshRenderer withShapes&&withShapes.sharedMesh&&withShapes.sharedMesh.GetBlendShapeIndex("MouthClosed")>=0){
                    face=withShapes;mouthClosedShape=withShapes.sharedMesh.GetBlendShapeIndex("MouthClosed");smileShape=withShapes.sharedMesh.GetBlendShapeIndex("Smile");narrowShape=withShapes.sharedMesh.GetBlendShapeIndex("MouthNarrow");fillShape=withShapes.sharedMesh.GetBlendShapeIndex("MouthFill");}
            }
            foreach(var t in model.GetComponentsInChildren<Transform>()){t.gameObject.layer=rig.gameObject.layer;bones[t.name]=t;}
            // Los huesos que de verdad deforman la malla mandan sobre otros nodos con el mismo nombre.
            if(skinned)foreach(var b in skinned.bones)if(b)bones[b.name]=b;
            Debug.Log("Traigger: skin 3D «"+id+"» con "+(skinned?skinned.bones.Length:0)+" huesos: "+(skinned?string.Join(", ",System.Array.ConvertAll(skinned.bones,b=>b?b.name:"-")):"sin malla con huesos"));
            // Pose de reposo: la del enlace de la malla con sus huesos (T o A), no el primer fotograma de la animación.
            if(skinned&&skinned.bones.Length==skinned.sharedMesh.bindposes.Length){
                var root=skinned.transform.localToWorldMatrix;var poses=skinned.sharedMesh.bindposes;
                var order=new List<int>();for(int i=0;i<skinned.bones.Length;i++)order.Add(i);
                order.Sort((a,b)=>Depth(skinned.bones[a]).CompareTo(Depth(skinned.bones[b])));   // padres antes que hijos
                foreach(int i in order){var bone=skinned.bones[i];if(!bone)continue;var world=root*poses[i].inverse;bone.SetPositionAndRotation(world.GetColumn(3),world.rotation);}
            }
            if(skinned)FixCollar(skinned);
            // Mirando a la cámara: el hueso «headfront» (delante de la cara) dice hacia dónde mira el modelo.
            if(bones.TryGetValue("headfront",out var front)&&bones.TryGetValue("Head",out var head)){
                var facing=front.position-head.position;facing.y=0;
                if(facing.sqrMagnitude>1e-8f)model.rotation=Quaternion.FromToRotation(facing.normalized,Vector3.back)*model.rotation;
            }else model.rotation=Quaternion.Euler(0,180,0)*model.rotation;
            // Escala y posición: misma altura que el dibujo, pies abajo del todo, centrado.
            var size=ModelBounds();
            float scale=any&&size.size.y>1e-4f?bounds.size.y/size.size.y:1;
            model.localScale*=scale;size=ModelBounds();
            model.position+=new Vector3(bounds.center.x-size.center.x,bounds.min.y-size.min.y,rig.transform.position.z-size.center.z);
            walkOrigin=model.localPosition;walkScale=model.localScale;walkHeight=size.size.y;
            foreach(var t in model.GetComponentsInChildren<Transform>())if(t!=model)rest.Add((t,t.localPosition,t.localRotation));
            // Un modelo que ya trae todas las formas de la cara en su archivo las usa tal cual (Don Cartón 3D).
            ownFace=shapeFace&&shapeFace.sharedMesh.GetBlendShapeIndex("Traigger_"+details[0])>=0;
            // Kou y Traigger 3D comparten esqueleto, formas de la cara y UV: los dos usan el movimiento completo.
            if(Bone("Head")&&Bone("HairBase021.L")&&Bone("Index Proximal.R")&&blinkLShape>=0){
                PrepareJacket();
                PrepareHair();
                PrepareFangs();
                PrepareTongue();
                PrepareDetails();
                PrepareGestures();
                if(!ownFace)MakePaws();   // las patitas descalzas son de Kou y Traigger
                // Cada copia del avatar tiene sus propios materiales y su propio vestuario.
                if(Clothing!=null)perMaterial.TryGetValue("Body",out dressedBody);   // la máscara de ropa depende de su vestuario
                foreach(var part in model.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(part.name.EndsWith("Shirt"))shirtRenderer=part;
                    if(part.name.EndsWith("Short"))shortRenderer=part;
                }
                BareFeet(false,0,0);
                eyeBones[0]=Bone("Eye.L");eyeBones[1]=Bone("Eye.R");
            }
        }
        // Meshy pesa el cuello de la camiseta al hueso Neck y se pega al cuello al girar la cabeza. Se pasa ese peso al
        // pecho en la base del cuello, con transición suave hacia arriba (la piel del cuello sigue al cuello).
        void FixCollar(SkinnedMeshRenderer skinned){
            var mesh=skinned.sharedMesh;if(!mesh.isReadable){Debug.LogWarning("Traigger: el skin 3D no es legible; no se corrige el cuello");return;}
            int neck=System.Array.FindIndex(skinned.bones,b=>b&&b.name=="Neck");
            int chest=System.Array.FindIndex(skinned.bones,b=>b&&b.name=="UpperChest");if(chest<0)chest=System.Array.FindIndex(skinned.bones,b=>b&&b.name=="Chest");
            int head=System.Array.FindIndex(skinned.bones,b=>b&&b.name=="Head");
            if(neck<0||chest<0||head<0)return;
            var poses=mesh.bindposes;
            Vector3 neckAt=poses[neck].inverse.GetColumn(3),headAt=poses[head].inverse.GetColumn(3); // en el espacio de la malla
            var axis=headAt-neckAt;float length=axis.magnitude;if(length<1e-5f)return;axis/=length;
            // Hacia dónde mira la cara, en el espacio de la malla (hueso «headfront», delante de la cabeza).
            int frontBone=System.Array.FindIndex(skinned.bones,b=>b&&b.name=="headfront");
            Vector3 forward=frontBone>=0?(Vector3)poses[frontBone].inverse.GetColumn(3)-headAt:Vector3.zero;
            // Si «headfront» no deforma la malla no está en la lista de la piel: se toma del nodo (ya en la pose de reposo).
            if(frontBone<0&&bones.TryGetValue("headfront",out var frontNode))forward=skinned.transform.InverseTransformPoint(frontNode.position)-headAt;
            forward-=axis*Vector3.Dot(forward,axis);forward=forward.sqrMagnitude>1e-10f?forward.normalized:Vector3.zero;
            var vertices=mesh.vertices;var weights=mesh.boneWeights;int changed=0,chinCount=0,withHead=0;
            for(int i=0;i<weights.Length;i++){
                float t=Vector3.Dot(vertices[i]-neckAt,axis)/length;   // 0 = base del cuello, 1 = cabeza
                Vector3 radial=vertices[i]-neckAt-axis*Vector3.Dot(vertices[i]-neckAt,axis);
                // Barbilla (delante y por encima de la base del cuello): todo su peso de cuello pasa a la cabeza, para que se
                // mueva solo con ella. Cuello de la camiseta (abajo, alrededor): el peso de cuello pasa al pecho.
                // Debajo de la barbilla Meshy puso casi el 60 % del peso en los hombros: al mover la cabeza esa piel se
                // quedaba atrás. Toda la piel de la barbilla (la que ya tiene algo de peso de cabeza; la camiseta no tiene) pasa
                // entera a la cabeza.
                float headShare=WeightOf(weights[i],head);
                float chinAmount=headShare>0.05f&&t>-.20f?Step01(.02f,.05f,Vector3.Dot(radial,forward)):0;
                float collarAmount=(1-Step01(-.05f,.45f,t))*(1-chinAmount);
                bool touched=false;
                if(headShare>0.05f)withHead++;
                if(chinAmount>0){chinCount++;touched|=AllTo(ref weights[i],head,chinAmount);}
                touched|=Transfer(ref weights[i],neck,chest,collarAmount);
                if(touched)changed++;
            }
            Debug.Log($"Traigger: skin 3D cuello: delante={forward:F2} eje={axis:F2} hueso frontal={(frontBone>=0)} vértices con cabeza={withHead} barbilla={chinCount}");
            if(changed==0)return;
            var copy=Instantiate(mesh);copy.name=mesh.name+" · cuello corregido";copy.boneWeights=weights;skinned.sharedMesh=copy;
            Debug.Log("Traigger: skin 3D, pesos del cuello corregidos en "+changed+" vértices (camiseta al pecho; barbilla y bajo la barbilla, a la cabeza)");
        }
        // Transición suave de 0 a 1 entre e0 y e1 (Mathf.SmoothStep NO es esto: interpola entre sus dos primeros números).
        static float Step01(float e0,float e1,float x){float t=Mathf.Clamp01((x-e0)/(e1-e0));return t*t*(3-2*t);}
        static float WeightOf(BoneWeight w,int bone)=>(w.boneIndex0==bone?w.weight0:0)+(w.boneIndex1==bone?w.weight1:0)+(w.boneIndex2==bone?w.weight2:0)+(w.boneIndex3==bone?w.weight3:0);
        // Lleva una fracción del peso de todos los demás huesos al hueso «to».
        static bool AllTo(ref BoneWeight w,int to,float amount){
            int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] ws={w.weight0,w.weight1,w.weight2,w.weight3};
            int c=System.Array.IndexOf(ids,to);if(c<0)return false;
            float moved=0;for(int k=0;k<4;k++)if(k!=c){float give=ws[k]*amount;ws[k]-=give;moved+=give;}
            if(moved<=1e-5f)return false;ws[c]+=moved;
            w=new BoneWeight{boneIndex0=ids[0],boneIndex1=ids[1],boneIndex2=ids[2],boneIndex3=ids[3],weight0=ws[0],weight1=ws[1],weight2=ws[2],weight3=ws[3]};
            return true;
        }
        // Pasa una fracción del peso del hueso «from» al hueso «to» en un vértice (máximo 4 huesos, se conserva el total).
        static bool Transfer(ref BoneWeight w,int from,int to,float amount){
            if(amount<=0)return false;
            int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] ws={w.weight0,w.weight1,w.weight2,w.weight3};
            int n=System.Array.IndexOf(ids,from);if(n<0||ws[n]<=0)return false;
            float give=ws[n]*amount;ws[n]-=give;
            int c=-1;for(int k=0;k<4;k++)if(ids[k]==to&&ws[k]>0)c=k;
            if(c<0){for(int k=0;k<4;k++)if(k!=n&&(c<0||ws[k]<ws[c]))c=k;give+=ws[c];ids[c]=to;ws[c]=0;}   // sin hueco: sustituye al de menos peso
            ws[c]+=give;
            w=new BoneWeight{boneIndex0=ids[0],boneIndex1=ids[1],boneIndex2=ids[2],boneIndex3=ids[3],weight0=ws[0],weight1=ws[1],weight2=ws[2],weight3=ws[3]};
            return true;
        }
        static int Depth(Transform t){int d=0;while(t.parent){d++;t=t.parent;}return d;}
        Bounds ModelBounds(){
            var renderers=model.GetComponentsInChildren<Renderer>();var b=renderers.Length>0?renderers[0].bounds:new Bounds(model.position,Vector3.one);
            foreach(var r in renderers)b.Encapsulate(r.bounds);return b;
        }
        // Oculta todo lo 2D del rig, también lo que se crea después (pelo con mechas, costuras…), que no existía al cargar el skin.
        void HideDrawing(){
            if(!rigRoot)return;
            foreach(var r in rigRoot.GetComponentsInChildren<Renderer>(true)){
                if(!r||(model&&r.transform.IsChildOf(model))||r.forceRenderingOff)continue;
                r.forceRenderingOff=true;hidden.Add(r);
            }
        }

        // Prendas o mallas que se quitan y holgura de la ropa de un skin («<id>_hide.txt», «<id>_loose.txt»).
        public static void ApplyEdits(Transform model,string id,List<Mesh> created){
            // Prendas o mallas que se quitan: «<id>_hide.txt», un nombre (o parte del nombre) de malla por línea; # = comentario.
            var hide=Resources.Load<TextAsset>("Skins3D/"+id+"/"+id+"_hide");
            if(hide)foreach(var raw in hide.text.Split('\n')){
                string part=raw.Trim();if(part.Length==0||part[0]=='#')continue;
                int colon=part.IndexOf(':');
                if(colon>0){HideSubMesh(model,part.Substring(0,colon).Trim(),part.Substring(colon+1).Trim(),created);continue;}   // «Malla:Material»: solo ese trozo de la malla
                foreach(var r in model.GetComponentsInChildren<Renderer>(true))if(r.name.Contains(part))r.gameObject.SetActive(false);
            }
            // Holgura de la ropa: «<id>_loose.txt». Solo mueve los vértices en reposo; pesos y huesos no se tocan, así que el skinning sigue igual.
            var loose=Resources.Load<TextAsset>("Skins3D/"+id+"/"+id+"_loose");
            if(loose)foreach(var raw in loose.text.Split('\n')){
                var f=raw.Trim().Split(new[]{' ','\t'},System.StringSplitOptions.RemoveEmptyEntries);
                if(f.Length<5||f[0][0]=='#')continue;
                float extend=f.Length>5?float.Parse(f[5],System.Globalization.CultureInfo.InvariantCulture):0;
                var ci=System.Globalization.CultureInfo.InvariantCulture;
                foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())if(r.name.Contains(f[1]))
                    Loosen(r,created,id=="PerridanCustom" && f[0]=="legs"?"kouLegs":f[0],float.Parse(f[2],ci),float.Parse(f[3],ci),float.Parse(f[4],ci),extend);
            }
        }
        // Oculta de una malla solo los triángulos que usan un material (p. ej. «Body:M_Clothes» = la tirita de la cara).
        static void HideSubMesh(Transform model,string meshName,string materialName,List<Mesh> created){
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!r.name.Contains(meshName)||!r.sharedMesh)continue;
                var mats=r.sharedMaterials;var copy=Instantiate(r.sharedMesh);bool changed=false;
                for(int i=0;i<mats.Length&&i<copy.subMeshCount;i++)if(mats[i]&&mats[i].name==materialName){copy.SetIndices(new int[0],MeshTopology.Triangles,i);changed=true;}
                if(changed){copy.RecalculateBounds();r.sharedMesh=copy;created.Add(copy);}else ReleaseTemporary(copy);
            }
        }
        // radial: empuja hacia fuera (con forma de la malla) entre yTop (nada) y yFull (todo); legs: ensancha cada pernera (escala) alrededor de su eje.
        // Los vértices pesados a brazos/manos no se mueven. Medidas en metros, en el espacio de la malla.
        static void Loosen(SkinnedMeshRenderer r,List<Mesh> created,string mode,float yTop,float yFull,float amount,float extend=0){
            if(!r.sharedMesh)return;
            var mesh=Instantiate(r.sharedMesh);var v=mesh.vertices;var bw=mesh.boneWeights;var bones=r.bones;
            var arm=new bool[bones.Length];
            for(int i=0;i<bones.Length;i++){string n=bones[i]?bones[i].name:"";arm[i]=n.Contains("Arm")||n.Contains("Hand")||n.Contains("Shoulder")||n.Contains("Index")||n.Contains("Middle")||n.Contains("Ring")||n.Contains("Little")||n.Contains("Thumb");}
            var c=mesh.bounds.center;var e=mesh.bounds.extents;
            // La costura central contiene puntos que cruzan el eje X. Identificamos cada
            // pernera por su hueso dominante, incluso si Unity ha reflejado el modelo.
            var legCenters=new float[bones.Length];
            if(mode=="kouLegs" && bw.Length==v.Length){
                for(int i=0;i<v.Length;i++)legCenters[bw[i].boneIndex0]+=v[i].x-c.x;
            }
            // sleeves: eje de cada manga = centro (y,z) de su anillo exterior
            Vector2 axisL=Vector2.zero,axisR=Vector2.zero;
            if(mode=="sleeves"){
                int nl=0,nr=0;float edge=e.x*0.88f;
                for(int i=0;i<v.Length;i++){
                    if(v[i].x-c.x>edge){axisL+=new Vector2(v[i].y,v[i].z);nl++;}
                    else if(c.x-v[i].x>edge){axisR+=new Vector2(v[i].y,v[i].z);nr++;}
                }
                if(nl>0)axisL/=nl;if(nr>0)axisR/=nr;
            }
            for(int i=0;i<v.Length;i++){
                float t=Mathf.InverseLerp(yTop,yFull,v[i].y);t=t*t*(3-2*t);
                if(mode=="sleeves"){   // yTop/yFull = distancia al centro en x (m): 0 en yTop, todo en yFull
                    float ax=Mathf.Abs(v[i].x-c.x),side=v[i].x>=c.x?1:-1;
                    float ts=Mathf.InverseLerp(yTop,yFull,ax);ts=ts*ts*(3-2*ts);if(ts<=0)continue;
                    var axis=side>0?axisL:axisR;float sc=Mathf.Lerp(1,amount,ts);
                    v[i].y=axis.x+(v[i].y-axis.x)*sc;v[i].z=axis.y+(v[i].z-axis.y)*sc;v[i].x+=side*extend*ts;
                    continue;
                }
                if(bw.Length==v.Length){
                    float armWeight=0;var w=bw[i];
                    if(w.boneIndex0<arm.Length&&arm[w.boneIndex0])armWeight+=w.weight0;if(w.boneIndex1<arm.Length&&arm[w.boneIndex1])armWeight+=w.weight1;
                    if(w.boneIndex2<arm.Length&&arm[w.boneIndex2])armWeight+=w.weight2;if(w.boneIndex3<arm.Length&&arm[w.boneIndex3])armWeight+=w.weight3;
                    t*=1-Mathf.Clamp01(armWeight);
                }
                if(t<=0)continue;
                if(mode=="radial"){
                    var d=new Vector2((v[i].x-c.x)/(e.x*e.x),(v[i].z-c.z)/(e.z*e.z));
                    if(d.sqrMagnitude>1e-12){d.Normalize();v[i].x+=d.x*amount*t;v[i].z+=d.y*amount*t;}
                    v[i].y-=extend*t;
                }else if(mode=="kouLegs" && bw.Length==v.Length){
                    float offset=v[i].x-c.x;
                    float side=Mathf.Sign(legCenters[bw[i].boneIndex0]);
                    float hem=Mathf.InverseLerp(.465f,.38f,v[i].y);
                    float seam=1-Mathf.Clamp01(Mathf.Abs(offset)/.095f);
                    v[i].x+=offset*t*(amount-1)*.4f+side*.019f*hem*hem*seam;
                    v[i].z=c.z+(v[i].z-c.z)*Mathf.Lerp(1,amount,t);
                    v[i].y-=extend*t;
                }else if(mode=="legs"){
                    float side=v[i].x>=c.x?1:-1,inner=side*(v[i].x-c.x);if(inner<0.004f)continue;   // la entrepierna no se mueve
                    float axis=c.x+side*e.x*0.5f,scale=Mathf.Lerp(1,amount,t);
                    float nx=axis+(v[i].x-axis)*scale;if(side*(nx-c.x)<0.004f)nx=c.x+side*0.004f;   // no cruza la línea central
                    v[i].x=nx;v[i].z=c.z+(v[i].z-c.z)*scale;v[i].y-=extend*t;
                }
            }
            mesh.vertices=v;mesh.RecalculateBounds();r.sharedMesh=mesh;created.Add(mesh);
        }
        readonly List<Mesh> extraMeshes=new List<Mesh>();
        // «M_Body» → «Body» (nombre del material del modelo sin prefijo ni sufijo de instancia).
        static string MaterialKey(string name){name=name.Replace(" (Instance)","");return name.StartsWith("M_")?name.Substring(2):name;}
        // Otros nombres de huesos (modelos hechos en Blender): «LeftUpperArm» → «Upper Arm.L», «LeftEar» → «Ear1.L».
        static string Alias(string name){
            bool left=name.StartsWith("Left"),right=name.StartsWith("Right");if(!left&&!right)return null;
            string side=left?".L":".R",part=name.Substring(left?4:5);
            switch(part){case "UpperArm":return "Upper Arm"+side;case "LowerArm":return "Lower Arm"+side;case "Hand":return "Hand"+side;case "Ear":return "Ear1"+side;default:return null;}
        }
        Transform Bone(string name){
            if(bones.TryGetValue(name,out var t))return t;
            var alias=Alias(name);return alias!=null&&bones.TryGetValue(alias,out t)?t:null;
        }
        static void Turn(Transform bone,float yaw,float pitch,float roll){
            if(!bone)return;
            // En ejes del mundo (la cámara mira a +Z): no depende de cómo vengan orientados los huesos en el archivo.
            bone.rotation=Quaternion.AngleAxis(roll,Vector3.forward)*Quaternion.AngleAxis(pitch,Vector3.right)*Quaternion.AngleAxis(-yaw,Vector3.up)*bone.rotation;
        }
        // Apunta un hueso (de él a su hijo) hacia una dirección del mundo.
        static void Aim(Transform bone,Transform child,Vector3 direction){
            if(!bone||!child)return;var current=child.position-bone.position;if(current.sqrMagnitude<1e-10f)return;
            bone.rotation=Quaternion.FromToRotation(current,direction)*bone.rotation;
        }
        // Como Aim, pero el giro pasa siempre por «brazo en cruz» hacia su lado. Con el giro mínimo directo, al subir el
        // brazo por encima de la cabeza (casi opuesto al reposo) el eje de giro salta y el brazo y la mano se daban la
        // vuelta hacia atrás. Pasando por el lateral el giro es siempre el mismo camino y sólo falla si la mano apunta
        // justo al lado contrario, que el límite de cruce evita.
        static void AimSide(Transform bone,Transform child,Vector3 direction,float side){
            if(!bone||!child)return;var current=child.position-bone.position;if(current.sqrMagnitude<1e-10f||direction.sqrMagnitude<1e-10f)return;
            var lateral=new Vector3(side,0,0);
            if(Vector3.Dot(direction.normalized,-lateral)>.95f||Vector3.Dot(current.normalized,-lateral)>.95f){Aim(bone,child,direction);return;}
            bone.rotation=Quaternion.FromToRotation(lateral,direction)*Quaternion.FromToRotation(current,lateral)*bone.rotation;
        }
        static Vector3 ArmDirection(float side,float raise,float forward){
            float e=(18+Mathf.Clamp(raise,-10,150))*Mathf.Deg2Rad;   // 0° = brazo colgando
            return new Vector3(side*Mathf.Sin(e),-Mathf.Cos(e),-forward).normalized;
        }

        // Los nombres se resuelven una vez. El resto de avatares mantiene su controlador.
        readonly Dictionary<string,int> gestures=new();
        readonly HairSpring earTips=new HairSpring(14f,12f);
        float mood;
        int fangShape=-1,lowerTeeth=-1;
        bool ownFace;
        void PrepareFangs(){
            if(!shapeFace||ownFace)return;
            var mesh=shapeFace.sharedMesh;
            if(!mesh.isReadable)return;
            // Solo trabajamos en una copia. Las encías, la lengua y la fila inferior
            // tienen otras islas UV y deben seguir sus animaciones originales.
            if(!extraMeshes.Contains(mesh)){
                mesh=Instantiate(mesh);
                extraMeshes.Add(mesh);
                shapeFace.sharedMesh=mesh;
            }
            var vertices=mesh.vertices;
            var uv=mesh.uv;
            if(uv.Length!=vertices.Length)return;
            var delta=new Vector3[vertices.Length];
            var lower=new Vector3[vertices.Length];
            int affected=0;
            for(int i=0;i<vertices.Length;i++){
                float row=1-uv[i].y;
                // Retraer un poco los incisivos inferiores al abrir para que no atraviesen el labio.
                if(row>=.398f && row<.4533f && uv[i].x>=.575f && uv[i].x<.726f &&
                   vertices[i].y>.96f && vertices[i].y<1.02f && vertices[i].z>.10f)
                    lower[i].z=-.009f;
                if(row<.4533f || row>.509f || uv[i].x<.575f || uv[i].x>.726f)continue;
                var point=vertices[i];
                float distance=Mathf.Abs(Mathf.Abs(point.x)-.0153f);
                // Dos cúspides simétricas, con el extremo ligeramente redondeado.
                float tip=Mathf.SmoothStep(0,1,1-distance/.0067f);
                float edge=Mathf.SmoothStep(0,1,(.998f-point.y)/.012f);
                float front=Mathf.SmoothStep(0,1,(point.z-.150f)/.013f);
                delta[i].y=-.0105f*tip*edge*front;
                if(delta[i].y<0)affected++;
            }
            if(affected==0){Debug.LogWarning("Traigger 3D VR: no se encontró el esmalte superior");return;}
            mesh.AddBlendShapeFrame("TraiggerFangs",100,delta,null,null);
            mesh.AddBlendShapeFrame("TraiggerLowerTeeth",100,lower,null,null);
            lowerTeeth=mesh.GetBlendShapeIndex("TraiggerLowerTeeth");
            fangShape=mesh.GetBlendShapeIndex("TraiggerFangs");
        }

        // La lengua ya forma parte del cuerpo de Traigger. La separamos por su zona del
        // atlas y sus límites en reposo, sin modificar el FBX ni tocar los pesos del rig.
        int tongueReach=-1,tongueDrop=-1,tongueLeft=-1,tongueRight=-1;
        float tongue, tongueSpeed, tongueLean, leanSpeed, tongueHold;
        void PrepareTongue(){
            if(!shapeFace||openShape<0)return;
            var mesh=shapeFace.sharedMesh;
            if(ownFace){
                tongueReach=mesh.GetBlendShapeIndex("TraiggerTongueOut");tongueDrop=mesh.GetBlendShapeIndex("TraiggerTongueTip");
                tongueLeft=mesh.GetBlendShapeIndex("TraiggerTongueLeft");tongueRight=mesh.GetBlendShapeIndex("TraiggerTongueRight");
                if(tongueDrop<0||tongueLeft<0||tongueRight<0)tongueReach=-1;
                return;
            }
            if(!mesh.isReadable||!extraMeshes.Contains(mesh))return;
            var points=mesh.vertices;
            var uv=mesh.uv;
            if(uv.Length!=points.Length)return;
            var jaw=new Vector3[points.Length];
            mesh.GetBlendShapeFrameVertices(openShape,0,jaw,null,null);
            var reach=new Vector3[points.Length];
            var drop=new Vector3[points.Length];
            var left=new Vector3[points.Length];
            var right=new Vector3[points.Length];
            int count=0;
            for(int i=0;i<points.Length;i++){
                var p=points[i];var map=uv[i];
                if(map.x<.271f||map.x>.365f||map.y<.497f||map.y>.589f||
                   Mathf.Abs(p.x)>.030f||p.y<.984f||p.y>1.032f||p.z<.093f||p.z>.157f)continue;
                count++;
                // La raíz queda anclada. La punta avanza entre los dientes antes de caer.
                float t=Mathf.InverseLerp(.109f,.156f,p.z);
                var opened=p+jaw[i]*.85f;
                float middle=.989f+(.156f-p.z)*.53f;
                float level=.972f+(p.y-middle)*.60f;
                // Redondear el extremo: ensancharlo y reducir el estiramiento en la punta.
                float round=Step01(.54f,.96f,t);
                float forward=.074f*t*(1+.58f*t*(1-t));
                reach[i]=new Vector3(p.x*.12f*round,(level-opened.y)*Step01(.05f,.57f,t),forward);
                float tip=Step01(.65f,1,t);
                float edge=Mathf.Clamp01(Mathf.Abs(p.x)/.020f);
                drop[i].y=tip*(-.024f+.003f*edge*edge);
                right[i].x=.011f*t*t;
                left[i]=-right[i];
            }
            if(count<150||count>500){Debug.LogWarning("Traigger: no se reconoce la malla de la lengua.");return;}
            int Add(string name,Vector3[] delta){
                mesh.AddBlendShapeFrame(name,100,delta,null,null);
                return mesh.GetBlendShapeIndex(name);
            }
            tongueReach=Add("TraiggerTongueOut",reach);
            tongueDrop=Add("TraiggerTongueTip",drop);
            tongueLeft=Add("TraiggerTongueLeft",left);
            tongueRight=Add("TraiggerTongueRight",right);
        }

        void AnimateTongue(ref StudioController.PoseState p,float dt){
            if(tongueReach<0||!shapeFace)return;
            var f=p.expression;
            float input=Mathf.Clamp01(f?.tongueOut??0);
            float target=Mathf.InverseLerp(.055f,.93f,input);
            if(studio.tongueOverride>0)target=studio.tongueOverride;
            // Un instante de margen evita que la lengua salte al perder un fotograma.
            if(target>.08f)tongueHold=.055f;
            else if(tongueHold>0){tongueHold-=dt;target=tongue;}
            tongue=Mathf.SmoothDamp(tongue,target,ref tongueSpeed,target>tongue?.090f:.115f,8,dt);
            float side=f==null?0:leftAxis*Mathf.Clamp(f.mouthLeft-f.mouthRight,-1,1);
            tongueLean=Mathf.SmoothDamp(tongueLean,side,ref leanSpeed,.12f,5,dt);
            float size=studio.facialExpressions?studio.facialExpressions.tongueSize:1.4f;
            float length=Mathf.Clamp(1+(size-1.4f)*.24f,.84f,1.14f);
            float advance=tongue*length;
            float bend=Step01(.43f,1,tongue)*length;
            shapeFace.SetBlendShapeWeight(tongueReach,advance*100);
            shapeFace.SetBlendShapeWeight(tongueDrop,bend*100);
            shapeFace.SetBlendShapeWeight(tongueLeft,Mathf.Max(0,-tongueLean)*bend*100);
            shapeFace.SetBlendShapeWeight(tongueRight,Mathf.Max(0,tongueLean)*bend*100);
            // Abrir antes de que asome y dejar que vuelva a entrar antes de cerrar.
            float space=Step01(.01f,.36f,tongue);
            p.mouth=Mathf.Lerp(p.mouth,.73f,space);
            p.mouthShape*=1-space;
            p.smile*=1-.8f*space;
        }

        void PrepareGestures(){
            if(!shapeFace)return;
            var mesh=shapeFace.sharedMesh;
            for(int i=0;i<mesh.blendShapeCount;i++)gestures[mesh.GetBlendShapeName(i)]=i;
        }
        // Cada ojo guarda su propio cierre para conservar los guiños.
        sealed class Lid {
            float closure,hold;
            public float grin;
            public Vector4 emotion;

            public float Step(float signal,float dt){
                // La cámara suele registrar picos breves por debajo del 100 %.
                float target=Step01(.12f,.65f,signal);
                if(signal>=.65f)hold=.042f;
                else hold=Mathf.Max(0,hold-dt);
                if(hold>0)target=1;
                // El párpado baja más deprisa de lo que vuelve a subir.
                closure=Mathf.MoveTowards(closure,target,dt/(target>closure?.043f:.105f));
                return closure;
            }
        }
        readonly Lid leftLid=new Lid(),rightLid=new Lid();

        void Express(StudioController.PoseState p,float dt){
            if(!shapeFace)return;
            var f=p.expression;
            // Los gestos capturados en directo no se suavizan; solo los generados (IA, voz, poses).
            float k=f!=null&&f.directFace?1f:1-Mathf.Exp(-18*dt);
            void Blend(string name,float value){
                if(!gestures.TryGetValue(name,out int index))return;
                float old=shapeFace.GetBlendShapeWeight(index);
                shapeFace.SetBlendShapeWeight(index,Mathf.Lerp(old,100*Mathf.Clamp01(value),k));
            }
            float sad=Mathf.Clamp01(((f?.mouthFrownLeft??0)+(f?.mouthFrownRight??0))*.8f);
            float concern=f?.browInnerUp??0;
            float joy=p.smile*(1-sad);
            mood=Mathf.Lerp(mood,joy*.5f-sad+concern*.25f,k);
            if(detailedFace&&f!=null){
                // Las comisuras independientes sustituyen las dos formas simétricas.
                shapeFace.SetBlendShapeWeight(happyShape,0);
                shapeFace.SetBlendShapeWeight(gestures["SadMouth"],0);
                // En directo las comisuras siguen la misma imagen que la mandíbula.
                DriveDetails(f,f.directFace?1f:k,p.mouth);
            }else Blend("SadMouth",sad*(1-p.mouth*.65f));
            // No sumar dos parpadeos completos. Los párpados mandan sobre la expresión.
            void Eye(bool left,float blink,float wide,float squint,float down,float up,float cheek){
                var lid=left?leftLid:rightLid;
                // Leer el pico original evita perderlo en el filtro general de la pose.
                float close=lid.Step(p.liveEyes?(left?f.eyeBlinkLeft:f.eyeBlinkRight):blink,dt);
                float sideSmile=f==null?joy:Mathf.Clamp01(left?f.mouthSmileLeft:f.mouthSmileRight)*(1-sad);
                float delight=Mathf.Clamp01(.45f*joy+.35f*sideSmile+.55f*cheek);
                float happy=Mathf.Clamp01(delight+.22f*squint);
                float angry=Step01(.08f,.85f,down);
                float fear=Mathf.Clamp01(wide+up*.35f+concern*.25f)*(1-angry);
                float sorrow=Mathf.Clamp01(sad+concern*.5f)*(1-fear);
                // Suavizar primero la emoción. Al cerrar, retirar su peso inmediatamente.
                lid.emotion=Vector4.Lerp(lid.emotion,new Vector4(happy,angry,fear,sorrow),k);
                var e=lid.emotion;
                float weight=(1-close)*.84f/Mathf.Max(1,e.x+e.y+e.z+e.w);
                void ApplyEye(string name,float amount){
                    if(gestures.TryGetValue(name,out int id))shapeFace.SetBlendShapeWeight(id,100*amount*weight);
                }
                ApplyEye(left?"HappyEye_L":"HappyEye_R",e.x);
                ApplyEye(left?"AngryEye_L":"AngryEye_R",e.y);
                ApplyEye(left?"FearEye_L":"FearEye_R",e.z);
                ApplyEye(left?"SadEye_L":"SadEye_R",e.w);
                // Un guiño por sí solo no implica una sonrisa.
                lid.grin=Mathf.Lerp(lid.grin,Step01(.18f,.95f,delight),k);
                bool hasSmile=gestures.TryGetValue(left?"HappyBlink_L":"HappyBlink_R",out int smileBlink);
                float grin=hasSmile?lid.grin:0;
                int index=left?blinkLShape:blinkRShape;
                if(index>=0)shapeFace.SetBlendShapeWeight(index,100*close*(1-grin));
                if(hasSmile)
                    shapeFace.SetBlendShapeWeight(smileBlink,100*close*grin);
            }
            Eye(true,p.blinkLeft,f?.eyeWideLeft??0,f?.eyeSquintLeft??0,f?.browDownLeft??0,f?.browOuterUpLeft??0,f?.cheekSquintLeft??0);
            Eye(false,p.blinkRight,f?.eyeWideRight??0,f?.eyeSquintRight??0,f?.browDownRight??0,f?.browOuterUpRight??0,f?.cheekSquintRight??0);
            // La mirada se expresa en los ejes de la cabeza incluso durante un giro.
            // Conservar la mirada común y añadir sólo una diferencia pequeña entre pupilas.
            Vector2 difference=Vector2.zero;
            if(p.separateEyes&&f!=null&&f.independentEyes){
                difference=f.EyeSplit();
                difference.x=Mathf.Clamp(difference.x,-.24f,.24f);
            }
            eyeDifference=Vector2.Lerp(eyeDifference,difference,k);
            for(int i=0;i<eyeBones.Length;i++){
                var eye=eyeBones[i];
                var gaze=p.look+(i==0?1:-1)*eyeDifference;
                if(eye)eye.rotation=hairHead.rotation*Quaternion.Euler(-Mathf.Clamp(gaze.y,-1,1)*8,-Mathf.Clamp(gaze.x,-1,1)*11,0)*Quaternion.Inverse(hairHead.rotation)*eye.rotation;
            }
        }
        readonly Transform[] eyeBones=new Transform[2];

        // Solo el controlador lee la cámara. Los dos avatares usan la misma muestra.
        float[] body=>studio.motion;
        float lean;
        readonly Vector3[] legAngles=new Vector3[2];
        readonly float[] fingerCurl=new float[8];
        static readonly string[] digits={"Thumb","Index","Middle","Little"};
        readonly Transform[,] fingers=new Transform[8,2];
        bool fingersReady;
        bool TestingLegs=>Time.unscaledTime<studio.legTestEnd;
        void MoveLimbs(bool tracked,float response){
            var v=studio.vision;
            if(!fingersReady){
                for(int n=0;n<8;n++){
                    string suffix=n<4?".R":".L";
                    fingers[n,0]=Bone(digits[n%4]+" Proximal"+suffix);
                    fingers[n,1]=Bone(digits[n%4]+" Intermediate"+suffix);
                }
                fingersReady=true;
            }
            for(int side=0;side<2;side++){
                bool left=side==0;
                string suffix=left?".R":".L";
                float sign=left?-1:1;
                int j=16+4*side;
                // X abre la cadera, Y lleva el muslo al frente, Z flexiona la rodilla.
                Vector3 goal=new Vector3(sign*(left?studio.thighLeft:studio.thighRight),0,-sign*(left?studio.legLeft:studio.legRight));
                if(TestingLegs){
                    // Dos flexiones lentas. Los muslos avanzan la mitad del ángulo de rodilla.
                    float wave=Mathf.Sin((studio.legTestEnd-Time.unscaledTime)*Mathf.PI/3);
                    goal=new Vector3(0,36*wave*wave,72*wave*wave);
                }else if(studio.Previewing){
                    float lift=Mathf.Abs(left?studio.legLeft:studio.legRight);
                    goal=new Vector3(3+lift*.12f,lift*1.1f,lift*1.55f);
                }else if(tracked&&body[j+3]>0)goal=new Vector3(body[j+2],body[j],body[j]-body[j+1]);
                else if(!studio.Previewing&&studio.tracking&&v&&v.legsLive)
                    goal=new Vector3(left?v.bodyLegSpreadLeft:v.bodyLegSpreadRight,0,left?v.bodyKneeLeft:v.bodyKneeRight);
                else if(!studio.Previewing&&studio.walkVelocity.sqrMagnitude>.001f){
                    float phase=studio.walkPhase+(left?0:Mathf.PI);
                    float lift=Mathf.Max(0,Mathf.Sin(phase))*studio.walkVelocity.magnitude;
                    float stride=Mathf.Cos(phase);
                    goal=new Vector3(sign*stride*studio.walkVelocity.x*12,18*lift+stride*studio.walkVelocity.y*16,36*lift);
                }
                else if(!studio.Previewing&&studio.tracking&&v&&v.LegEstimateActive){
                    // Flexión simétrica calculada por el descenso del visor.
                    goal=new Vector3(0,v.KneeEstimate*.5f,v.KneeEstimate);
                }
                goal.x=Mathf.Clamp(goal.x,-25,60);goal.y=Mathf.Clamp(goal.y,-40,95);goal.z=Mathf.Clamp(goal.z,0,120);
                var a=legAngles[side]=Vector3.Lerp(legAngles[side],goal,response);
                var thigh=Bone("Upper Leg"+suffix);var shin=Bone("Lower Leg"+suffix);var foot=Bone("Foot"+suffix);
                if(a.sqrMagnitude>.01f){
                    Turn(thigh,0,a.y,sign*a.x);Turn(shin,0,-a.z,0);
                    Turn(foot,0,a.z-a.y,-sign*a.x);
                }
                // Calcular la cara interior desde los nudillos reales, también en la mano reflejada.
                var hand=Bone("Hand"+suffix);
                var index=fingers[side*4+1,0];var middle=fingers[side*4+2,0];var little=fingers[side*4+3,0];
                var inside=hand&&index&&middle&&little?
                    -sign*Vector3.Cross(middle.position-hand.position,index.position-little.position).normalized:Vector3.zero;
                for(int d=0;d<4;d++){
                    int n=side*4+d;
                    float curl=tracked&&body[32+side]>0?body[24+n]:0;
                    if(!studio.Previewing&&studio.tracking&&studio.armInput<=1&&v&&Time.unscaledTime-(left?v.lastLeftHand:v.lastRightHand)<.3f)
                        curl=v.Finger(left,d);
                    // Una prueba independiente permite comprobar el rig sin datos de cámara.
                    if(v&&v.testingDigits)curl=v.TestCurl(d);
                    fingerCurl[n]=Mathf.Lerp(fingerCurl[n],Mathf.Clamp01(curl),response);
                    if(!fingers[n,0]||!fingers[n,1])continue;
                    var aim=d==0&&middle?(middle.position-fingers[n,0].position).normalized+inside*.5f:inside;
                    var hinge=Vector3.Cross(fingers[n,1].position-fingers[n,0].position,aim).normalized;
                    if(hinge.sqrMagnitude<.5f)continue;
                    for(int k=0;k<2;k++){
                        var joint=fingers[n,k];
                        float degrees=d==0?(k==0?34:27):(k==0?52:63);
                        joint.rotation=Quaternion.AngleAxis(degrees*fingerCurl[n],hinge)*joint.rotation;
                    }
                }
            }
        }
        // Cada articulación conserva un instante su última lectura válida. Así una
        // oclusión breve no hace que toda la extremidad vuelva de golpe al reposo.
        sealed class ArmMotion {
            float upperZ,lowerZ;
            Vector3 filteredTarget,goalSpeed,handFwd,handAcross;bool wasSpatial;
            Vector3 elbowPole;
            float palmRoll;
            float shoulder=18,elbow,wrist,shoulderAt=-10,elbowAt=-10,wristAt=-10;
            float upper=18,bend,palm,upperSpeed,bendSpeed,palmSpeed;
            public void Step(Skin3DAvatar avatar,bool left,bool live,float manual){
                var data=avatar.body;
                int i=left?1:4,h=left?7:9;
                float side=left?-1:1,now=Time.unscaledTime;
                if(live && data[i+2]>=1){
                    shoulder=Mathf.Clamp(data[i],-30,170);
                    shoulderAt=now;
                    if(data[i+2]>=2){
                        // La flexión es relativa al brazo. Limitarla evita que el codo se doble sobre sí mismo.
                        float angle=Mathf.DeltaAngle(shoulder,data[i+1]);
                        if(Mathf.Abs(angle)>160)angle=Mathf.Sign(elbow==0?1:elbow)*160;
                        elbow=Mathf.Clamp(angle,-125,138);
                        elbowAt=now;
                        if(data[h+1]>0){
                            float tilt=Mathf.DeltaAngle(data[i+1],data[h]);
                            if(Mathf.Abs(tilt)<95){
                                wrist=Mathf.Clamp(tilt*.72f,-38,38);
                                wristAt=now;
                            }
                        }
                    }
                }
                float rest=18+Mathf.Clamp(manual,-10,150);
                bool active=live;
                bool armVisible=active && now-shoulderAt<.17f;
                bool forearmVisible=armVisible && now-elbowAt<.14f;
                float target=armVisible?shoulder:rest;
                float flex=forearmVisible?elbow:-.2f*(target-18);
                float hand=forearmVisible && now-wristAt<.12f?wrist:0;
                var studio=avatar.studio;
                var sensor=studio.vision;
                float z1=-.12f,z2=-.35f;
                if(live&&data[15]>0&&forearmVisible){
                    int z=left?11:13;
                    z1=-data[z];z2=-data[z+1];
                }else if(studio.Previewing){
                    target=18+side*(left?studio.upperArmLeft:studio.upperArmRight);
                    flex=side*(left?studio.armLeft:studio.armRight);
                    hand=side*(left?studio.wristLeft:studio.wristRight);
                }else if(!live&&studio.tracking&&studio.armInput<=1&&sensor&&sensor.bodyLive&&(left?sensor.bodyLeftTracked:sensor.bodyRightTracked)){
                    flex=left?sensor.elbowBend.x:sensor.elbowBend.y;
                    target=Mathf.Clamp((left?sensor.bodyArmLeft:sensor.bodyArmRight)-flex*.5f,5,160);
                    if(sensor.body3D)z1=z2=-(left?sensor.armForward.x:sensor.armForward.y)/.65f;
                }
                // Amortiguar el ruido de Vision y hacer más lenta la pérdida de seguimiento.
                float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
                upper=Mathf.SmoothDamp(upper,target,ref upperSpeed,armVisible?.105f:.26f,390,dt);
                bend=Mathf.SmoothDamp(bend,flex,ref bendSpeed,forearmVisible?.11f:.23f,460,dt);
                palm=Mathf.SmoothDamp(palm,hand,ref palmSpeed,.115f,280,dt);
                var b=avatar.Bone(left?"RightUpperArm":"LeftUpperArm");
                var e=avatar.Bone(left?"RightLowerArm":"LeftLowerArm");
                var w=avatar.Bone(left?"RightHand":"LeftHand");
                var finger=avatar.Bone(left?"Middle Proximal.R":"Middle Proximal.L");
                bool spatial=!studio.Previewing&&!live&&studio.tracking&&studio.armInput<=1&&sensor&&sensor.hasHead
                    &&now-sensor.lastArrival<.35f&&(left?sensor.leftTracked:sensor.rightTracked);
                if(spatial){
                    // Aproximamos el hombro bajo el visor. El personaje mira hacia -Z.
                    var shoulderPos=new Vector3(side*sensor.Shoulder(left),-.18f,0);
                    var reach=left?sensor.leftWrist:sensor.rightWrist;reach.z=-reach.z;   // delante del personaje = -Z
                    reach.x=side*Mathf.Max(-.08f,side*reach.x);
                    var goal=reach-shoulderPos;
                    // Filtro «One Euro»: quieto apenas tiembla y en movimientos rápidos casi no se retrasa.
                    if(!wasSpatial){filteredTarget=goal;goalSpeed=Vector3.zero;}
                    var rawSpeed=(goal-filteredTarget)/Mathf.Max(dt,.001f);
                    goalSpeed=Vector3.Lerp(goalSpeed,rawSpeed,1-Mathf.Exp(-dt*2*Mathf.PI));
                    float cutoff=1.2f+4f*goalSpeed.magnitude;
                    filteredTarget=Vector3.Lerp(filteredTarget,goal,1-Mathf.Exp(-dt*2*Mathf.PI*cutoff));
                    var fwd=left?sensor.leftFwd:sensor.rightFwd;fwd.z=-fwd.z;
                    var acr=left?sensor.leftAcross:sensor.rightAcross;acr.z=-acr.z;
                    bool oriented=fwd.sqrMagnitude>.5f;
                    if(oriented){if(!wasSpatial||handFwd.sqrMagnitude<.5f){handFwd=fwd;handAcross=acr;}
                        float k=1-Mathf.Exp(-dt*14);handFwd=Vector3.Slerp(handFwd,fwd,k);handAcross=Vector3.Slerp(handAcross,acr,k);}
                    bool first=!wasSpatial;wasSpatial=true;
                    // Triángulo hombro-codo-muñeca en metros. Sólo rotamos los huesos.
                    // Limitar después del filtro. Las patas de Traigger son anchas y sus brazos cortos.
                    // Cuanto más se acerca la muñeca al centro, más debe adelantarse.
                    var safe=filteredTarget;
                    float outside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.23f,safe.x*side));
                    safe.z=Mathf.Min(safe.z,Mathf.Lerp(-.37f,-.05f,outside));
                    var dir=safe.normalized;
                    float distance=Mathf.Clamp(safe.magnitude,.31f,.555f);
                    var pole=Vector3.ProjectOnPlane(new Vector3(side*.65f,-1,.3f),dir);
                    // Codo: donde está tu antebrazo (manos) o detrás de la mano según apunta (mandos).
                    Vector3 fore=Vector3.zero;
                    if(left?sensor.leftHasElbow:sensor.rightHasElbow){var el=(left?sensor.leftElbow:sensor.rightElbow)-(left?sensor.leftWrist:sensor.rightWrist);el.z=-el.z;fore=el.normalized;}
                    else if(oriented)fore=(-handFwd*.7f+Vector3.down*.3f).normalized;
                    // Evitar que el codo cambie de lado cuando se estira el brazo.
                    if(pole.sqrMagnitude<.001f)pole=Vector3.ProjectOnPlane(Vector3.back,dir);
                    pole.Normalize();
                    var hint=Vector3.ProjectOnPlane(fore,dir);
                    if(hint.sqrMagnitude>.005f){
                        float confidence=Mathf.InverseLerp(.08f,.42f,hint.magnitude);
                        pole=Vector3.RotateTowards(pole,hint.normalized,confidence*1.35f,0);
                    }
                    var previous=Vector3.ProjectOnPlane(elbowPole,dir);
                    if(!first&&previous.sqrMagnitude>.01f)
                        pole=Vector3.RotateTowards(previous.normalized,pole,dt*7,0);
                    elbowPole=pole;
                    float along=(.30f*.30f-.26f*.26f+distance*distance)/(2*distance);
                    var mid=along*dir+pole.normalized*Mathf.Sqrt(Mathf.Max(0,.09f-along*along));
                    // Apuntar desde la articulación anterior conserva el giro de la cadena.
                    // El codo sale por el lateral del pecho. Corregir ambas direcciones
                    // conserva la longitud de los huesos incluso al tocarse el hombro.
                    mid.x=side*Mathf.Max(.12f,mid.x*side);
                    mid.z=Mathf.Min(.04f,mid.z);
                    mid=mid.normalized*.30f;
                    var lower=dir*distance-mid;
                    lower.z=Mathf.Min(lower.z,-.06f);
                    if(mid.z>-.13f)lower.x=side*Mathf.Max(-.34f*Mathf.Abs(lower.z),side*lower.x);
                    var protectedWrist=mid+lower.normalized*.26f;
                    AimSide(b,e,mid,side);
                    Aim(e,w,lower);
                    var forearm=lower.normalized;
                    var direction=oriented?Vector3.RotateTowards(forearm,handFwd,55*Mathf.Deg2Rad,0):forearm;
                    // Evitar que la punta de los dedos vuelva hacia el pecho.
                    if(protectedWrist.x*side<.22f){
                        direction.z=Mathf.Min(direction.z,-.12f);
                        if(protectedWrist.z>-.26f)direction.x=side*Mathf.Max(0,direction.x*side);
                    }
                    Aim(w,finger,direction);
                    var ix=avatar.Bone(left?"Index Proximal.R":"Index Proximal.L");
                    var lt=avatar.Bone(left?"Little Proximal.R":"Little Proximal.L");
                    if(w&&finger&&ix&&lt&&e){
                        var axis=(finger.position-w.position).normalized;
                        var have=Vector3.ProjectOnPlane(ix.position-lt.position,axis);
                        var want=Vector3.ProjectOnPlane(handAcross,axis);
                        if(first)palmRoll=0;
                        if(oriented&&have.sqrMagnitude>1e-8f&&want.sqrMagnitude>.06f){
                            float angle=Vector3.SignedAngle(have,want,axis);
                            // No saltar de +180 a -180 cuando pasa la palma por detrás.
                            float continuous=palmRoll+Mathf.DeltaAngle(palmRoll,angle);
                            palmRoll=Mathf.MoveTowards(palmRoll,Mathf.Clamp(continuous,-112,112),330*dt);
                        }else palmRoll=Mathf.MoveTowards(palmRoll,0,120*dt);
                        // Guardar el objetivo mundial ANTES de girar el padre evita sumar el giro dos veces.
                        var targetRotation=Quaternion.AngleAxis(palmRoll,axis)*w.rotation;
                        e.rotation=Quaternion.AngleAxis(palmRoll*.55f,forearm)*e.rotation;
                        w.rotation=targetRotation;
                    }
                    return;
                }
                wasSpatial=false;
                upperZ=Mathf.Lerp(upperZ,z1,dt*10);lowerZ=Mathf.Lerp(lowerZ,z2,dt*10);
                AimSide(b,e,TrackedDirection(side,upper,upperZ),side);
                AimSide(e,w,TrackedDirection(side,upper+bend,lowerZ),side);
                // El eje de la palma se mide hasta el nudillo. Los dedos conservan su pose.
                AimSide(w,finger,TrackedDirection(side,upper+bend+palm,lowerZ),side);
            }
        }
        readonly ArmMotion leftMotion=new ArmMotion(),rightMotion=new ArmMotion();
        static Vector3 TrackedDirection(float side,float degrees,float depth){
            float angle=degrees*Mathf.Deg2Rad;
            float z=Mathf.Clamp(depth,-.98f,.98f),plane=Mathf.Sqrt(1-z*z);
            return new Vector3(side*Mathf.Sin(angle)*plane,-Mathf.Cos(angle)*plane,z);
        }

        void MoveFabric(float dt){
            Clothing?.Animate(dt,Bone("Chest"),Bone("Upper Arm.L"),Bone("Upper Arm.R"),Bone("Upper Leg.L"),Bone("Upper Leg.R"));
        }
        void LateUpdate(){
            if(!model||!studio)return;
            // La cámara es ortográfica. Simular acercamiento manteniendo los pies en el suelo.
            var travel=studio.walkPosition;
            model.localPosition=walkOrigin;
            model.localScale=walkScale*(1+travel.y*.14f);
            model.position+=Vector3.right*(travel.x*walkHeight*.21f);
            if(Time.unscaledTime>hideCheck){hideCheck=Time.unscaledTime+0.2f;HideDrawing();}   // otros sistemas pueden volver a mostrar capas
            foreach(var r in rest){r.bone.localPosition=r.position;r.bone.localRotation=r.rotation;}
            var p=studio.Pose;
            if(detailedFace&&(studio.Previewing||p.expression==null))ClearDetails();
            if(hairHead&&studio.Previewing&&studio.ShowingPaws){
                // Los gestos de prueba usan su propia boca, casi cerrada.
                if(tongueReach>=0&&tongue>0){
                    tongue=tongueSpeed=tongueHold=0;
                    shapeFace.SetBlendShapeWeight(tongueReach,0);
                    shapeFace.SetBlendShapeWeight(tongueDrop,0);
                    shapeFace.SetBlendShapeWeight(tongueLeft,0);
                    shapeFace.SetBlendShapeWeight(tongueRight,0);
                }
                PreviewPaws(studio.GestureTime,false);
                Physics(p);MoveFabric(Time.deltaTime);MoveJacket(Time.deltaTime);MoveHair(Time.deltaTime);return;
            }
            if(hairHead)BareFeet(studio.barePaws,Time.time,studio.toeMotion);
            bool tracked=studio.motionLive&&!studio.Previewing;
            float response=1-Mathf.Exp(-Time.deltaTime*12);
            lean=Mathf.Lerp(lean,tracked?Mathf.Clamp(body[0],-22,22):0,response);
            p.chest+=lean*.75f;
            // Torso y cadera: la inclinación del cuerpo y el balanceo lateral.
            // Vision Pro: el cuerpo sigue despacio a la cabeza solo cuando miras mucho rato a un lado (VisionMotionInput.torsoYaw);
            // la cabeza gira por su cuenta sobre ese cuerpo. Así mirar a un lado no arrastra el torso.
            var vision=studio.vision;
            float torso=tracked&&vision&&vision.hasHead&&Time.unscaledTime-vision.lastArrival<.5f?vision.torsoYaw:0;
            Turn(Bone("Hips"),torso*.25f,0,p.hips*.6f);
            Turn(Bone("Spine"),p.yaw*.10f+torso*.35f,0,p.chest*.35f);
            Turn(Bone("Chest"),p.yaw*.10f+torso*.25f,0,p.chest*.35f);
            Turn(Bone("UpperChest"),p.yaw*.05f+torso*.15f,p.breathe*.6f,p.chest*.2f);
            // Inclinarte o echarte hacia delante/atrás/al lado mueve el torso (medido en ejes de tu postura de calibración).
            if(torso!=0||tracked&&vision&&vision.hasHead&&Time.unscaledTime-vision.lastArrival<.5f){
                var o=vision.headOffset*vision.torsoLean;float fl=Mathf.Clamp(-o.z*80,-15,15),sl=Mathf.Clamp(-o.x*80,-15,15);
                Turn(Bone("Spine"),0,fl*.4f,sl*.4f);Turn(Bone("Chest"),0,fl*.35f,sl*.35f);Turn(Bone("UpperChest"),0,fl*.25f,sl*.25f);}
            // Cuello y cabeza se reparten el gesto (el 3D aguanta más recorrido arriba/abajo que el dibujo). Se quita lo
            // que ya giró el cuerpo para que la cara siga mirando a donde miras tú.
            float yaw=p.yaw*1.6f-torso*1.25f,pitch=p.pitch*1.8f,roll=p.roll;
            Turn(Bone("Neck"),yaw*.25f,pitch*.25f,roll*.25f);
            Turn(Bone("Head"),yaw*.55f,pitch*.75f,roll*.75f);
            // Brazos: colgando y un poco separados; el seguimiento los levanta. El de la izquierda de la pantalla son los
            // huesos «Right» del personaje (mira a la cámara).
            // Suavizado propio (los brazos 3D delatan cualquier temblor) con zona muerta para el ruido del seguimiento.
            if(hairHead){
                leftMotion.Step(this,true,tracked,p.armLeft);
                rightMotion.Step(this,false,tracked,p.armRight);
            }else{
                float k=1-Mathf.Exp(-Time.deltaTime*6f);
                armL=Mathf.Lerp(armL,Mathf.Abs(p.armLeft)<4?0:p.armLeft,k);armR=Mathf.Lerp(armR,Mathf.Abs(p.armRight)<4?0:p.armRight,k);
                Aim(Bone("RightUpperArm"),Bone("RightLowerArm"),ArmDirection(-1,armL,.12f));
                Aim(Bone("RightLowerArm"),Bone("RightHand"),ArmDirection(-1,armL*.8f,.35f));
                Aim(Bone("LeftUpperArm"),Bone("LeftLowerArm"),ArmDirection(1,armR,.12f));
                Aim(Bone("LeftLowerArm"),Bone("LeftHand"),ArmDirection(1,armR*.8f,.35f));
            }
            if(hairHead){
                var hips=Bone("Hips");
                var ankle=Bone("Foot.R");
                float before=ankle?ankle.position.y:0;
                MoveLimbs(tracked,response);
                if(hips&&ankle&&(TestingLegs||(!tracked&&studio.walkVelocity.sqrMagnitude<=.001f&&!studio.Previewing&&studio.tracking&&vision&&vision.LegEstimateActive&&!vision.legsLive)))
                    hips.position+=Vector3.down*Mathf.Max(0,ankle.position.y-before);
            }
            // Para cualquier skin con este esqueleto (Traigger 3D y Kou); los demás levantan el brazo con p.armLeft.
            if(studio.WaveAmount>0&&!studio.Previewing)WaveArm(studio.WaveTime,studio.WaveAmount);
            if(studio.HugAmount>0&&!studio.Previewing)HugArms(studio.HugTime,studio.HugAmount,studio.HugClose);
            if(!logged){logged=true;var arm=Bone("RightUpperArm");var low=Bone("RightLowerArm");Debug.Log("Traigger: skin 3D brazo "+(arm&&low?(low.position-arm.position).normalized.ToString("F2"):"no encontrado"));}
            // Cara. La boca pintada está abierta: cerrada del todo va por textura (boca de gato «ω», Tools/Skins3D/closed.py)
            // y entre medias los labios se juntan con la forma «MouthClosed» (como mucho al 60 %, sin tocar la barbilla).
            // Ojos: parpadeo por textura, nítido (sin quedarse a medias, que se veía translúcido).
            // Umbral con histéresis: el seguimiento lee la mandíbula algo abierta en reposo (0,2–0,35); la boca se abre
            // de verdad pasado 0,4 y no vuelve a cerrarse hasta bajar de 0,25.
            AnimateTongue(ref p,Mathf.Min(.05f,Time.unscaledDeltaTime));
            // Captura directa (Face ID): la mandíbula ya llega limpia. Sin histéresis ni fundido, cada
            // fotograma de captura se ve tal cual; el filtro solo queda para voz y estimaciones.
            bool capturedMouth=p.expression!=null&&p.expression.mouthVerified&&p.expression.directFace;
            if(capturedMouth)mouthOpen=p.mouth>0.04f;
            else mouthOpen=mouthOpen?p.mouth>0.25f:p.mouth>0.40f;
            float m=mouthOpen?Mathf.Clamp01((p.mouth-0.25f)/0.6f):0;
            mouthBlend=capturedMouth?(mouthOpen?1:0):Mathf.MoveTowards(mouthBlend,mouthOpen?1:0,Time.deltaTime*14f);   // cambio rápido pero sin parpadeos
            float textureClosed=1-mouthBlend;
            float squeeze=0.6f*(1-Step01(0f,0.8f,m))*mouthBlend;
            // TrueDepth ya ha descartado los falsos positivos. Una segunda zona
            // muerta aquí ocultaba el inicio de la sonrisa y la apertura lenta.
            if(capturedMouth || detailedFace && p.expression!=null && p.expression.mouthVerified)
                m=Mathf.Clamp01(p.mouth);
            else if(hairHead)m=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.94f,p.mouth));
            if(face){
                if(mouthClosedShape>=0)face.SetBlendShapeWeight(mouthClosedShape,squeeze*100);
                if(smileShape>=0)face.SetBlendShapeWeight(smileShape,Mathf.Clamp01(p.smile)*100);
                // La boca es un hueco con la lengua al fondo: cerrada, se rellena hasta el morro (si no, de lado se ve el hueco).
                if(fillShape>=0)face.SetBlendShapeWeight(fillShape,textureClosed*100);
                if(narrowShape>=0)face.SetBlendShapeWeight(narrowShape,Mathf.Clamp01(-p.mouthShape)*m*100);   // «o/u» al hablar
            }else if(!shapeFace)Turn(Bone("Head"),0,-p.mouth*3f,0);   // sin formas: un pequeño cabeceo al hablar
            if(shapeFace){
                if(!hairHead&&blinkRShape>=0)shapeFace.SetBlendShapeWeight(blinkRShape,Step01(0.35f,0.7f,p.blinkRight)*100);
                if(!hairHead&&blinkLShape>=0)shapeFace.SetBlendShapeWeight(blinkLShape,Step01(0.35f,0.7f,p.blinkLeft)*100);
                if(detailedFace&&p.expression!=null)Articulate(p.expression,m,Mathf.Clamp01(-p.mouthShape));
                else if(detailedFace)SpeakByVoice(m,p.mouthShape);
                else if(openShape>=0)shapeFace.SetBlendShapeWeight(openShape,m*100*Mathf.Clamp01(1+Mathf.Min(0,p.mouthShape)*(hairHead?1f:.5f)));
                if(roundShape>=0&&!detailedFace)shapeFace.SetBlendShapeWeight(roundShape,Mathf.Clamp01(-p.mouthShape)*m*100);
                if(happyShape>=0)shapeFace.SetBlendShapeWeight(happyShape,Mathf.Clamp01(p.smile)*100);
            }
            if(Time.unscaledTime>diagAt){diagAt=Time.unscaledTime+3;Debug.Log($"Traigger: skin 3D cara: formas {(face?"sí":"no")} (cerrada {mouthClosedShape}, sonrisa {smileShape}, «o» {narrowShape}), boca {p.mouth:0.00} → textura cerrada {textureClosed:0.00}, labios {squeeze:0.00}, parpadeo {p.blinkLeft:0.00}/{p.blinkRight:0.00}");}
            if(material){
                material.SetFloat("_MouthClosed",face?textureClosed:0);
                material.SetFloat("_BlinkR",Step01(0.35f,0.7f,p.blinkRight));material.SetFloat("_BlinkL",Step01(0.35f,0.7f,p.blinkLeft));
            }
            if(hairHead){
                Express(p,Time.deltaTime);
                // El labio tapa los colmillos en reposo. Al sonreír asoman un poco antes.
                if(fangShape>=0){
                    float visible=Mathf.InverseLerp(.30f,1f-.03f*p.smile,m);
                    if(lowerTeeth>=0)shapeFace.SetBlendShapeWeight(lowerTeeth,100*m);
                    shapeFace.SetBlendShapeWeight(fangShape,Mathf.SmoothStep(0,100,visible));
                }
            }
            Physics(p);
            MoveFabric(Time.deltaTime);
            if(hairHead){MoveJacket(Time.deltaTime);MoveHair(Time.deltaTime);}
        }

        // El pelo parte de la pose original en cada fotograma. Solo guardamos el
        // balanceo pendiente, para que los giros nunca se acumulen en el esqueleto.
        Transform hairHead;
        Quaternion lastHeadRotation=Quaternion.identity;
        Vector3 lastHeadPosition;
        float lastHairScale;
        bool hairReady;
        sealed class HairSpring {
            public Vector3 angle, speed;
            readonly float frequency, limit;
            public HairSpring(float frequency,float limit){
                this.frequency=frequency;
                this.limit=limit;
            }
            public void Advance(Vector3 rotationStep,float dt){
                // La cabeza gira primero. Las puntas se retrasan y vuelven con un pequeño rebote.
                // Pasos cortos para mantener la estabilidad aunque baje la tasa de fotogramas.
                int steps=Mathf.CeilToInt(dt*120f);
                float h=dt/steps;
                for(int i=0;i<steps;i++){
                    angle-=rotationStep*(1.05f/steps);
                    speed-=(angle*frequency+speed*1.12f)*(frequency*h);
                    angle=Vector3.ClampMagnitude(angle+speed*h,limit);
                }
            }
        }
        HairSpring fringe, sides, nape;
        readonly List<(Transform bone,HairSpring spring,float amount)> hairLocks=new();

        void PrepareHair(){
            hairHead=Bone("Head");
            fringe=new HairSpring(18f,5f);
            sides=new HairSpring(12f,11f);
            nape=new HairSpring(10f,9f);
            // Usamos los huesos que realmente tienen pesos en la malla de pelo.
            // Un nodo auxiliar con el mismo nombre no debe quedarse con el movimiento.
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>()){
                if(!renderer.name.Contains("Hair"))continue;
                foreach(var bone in renderer.bones){
                    if(bone && bone.name.StartsWith("Hair"))bones[bone.name]=bone;
                }
            }
            // Cada hijo hereda la rotación de su padre. Repartimos el giro entre los dos.
            void Add(string name,HairSpring spring,float amount){
                var bone=Bone(name);
                if(bone) hairLocks.Add((bone,spring,amount));
            }
            foreach(string side in new[]{".L",".R"}){
                Add("HairBase011"+side,fringe,.25f);
                Add("HairBase012"+side,fringe,.5f);
                if(side==".R") Add("HairBase013.R",fringe,.25f);  // Solo este lado tiene tercer hueso.
                Add("HairBase021"+side,fringe,.35f);
                Add("HairBase022"+side,fringe,.55f);
                Add("HairBase031"+side,sides,.35f);
                Add("HairBase032"+side,sides,.55f);
                Add("HairBase4"+side,sides,1f);
                Add("HairBack1"+side,nape,.65f);
                Add("HairBack2"+side,nape,.9f);
            }
            Add("HairBase1",sides,.35f);
            Add("HairBase2",sides,.65f);
            // «Neak» es el nombre que usa el FBX para la nuca.
            Add("HairNeak1",nape,.25f);
            Add("HairNeak2",nape,.4f);
            Add("HairNeak3",nape,.8f);
            Add("HairNeak4",nape,1f);
        }

        void OnDisable(){hairReady=false;foreach(var d in dangles)d.ready=false;}

        static void DriveHair(HairSpring fringe,HairSpring sides,HairSpring nape,
                              Vector3 turn,Vector3 travel,float dt){
            // Distancia del pivote a las puntas, en metros del modelo.
            Vector3 drag=new Vector3(-travel.z,0,travel.x)*(Mathf.Rad2Deg/.23f);
            Vector3 swing=turn+drag;
            float bounce=travel.y*100f;
            fringe.Advance(new Vector3(.55f*swing.x-bounce,.85f*turn.y,.65f*swing.z-.45f*turn.y),dt);
            sides.Advance(new Vector3(.8f*swing.x-bounce,turn.y,swing.z-.65f*turn.y),dt);
            nape.Advance(new Vector3(.48f*swing.x+bounce,turn.y,.9f*swing.z+.55f*turn.y),dt);
            // Limita el avance de las puntas traseras hacia el cuello al asentir.
            nape.angle.x=Mathf.Clamp(nape.angle.x,-4f,4f);
        }

        void MoveHair(float dt){
            // El giro real incluye cuello, torso y cabeza, también al mirar hacia atrás.
            Quaternion current=hairHead.rotation;
            Quaternion delta=current*Quaternion.Inverse(lastHeadRotation);
            lastHeadRotation=current;
            // Descontamos el zoom. Así el balanceo del cuerpo también arrastra las puntas
            // aunque la persona mire al frente sin girar la cabeza.
            float scale=Mathf.Max(.0001f,Mathf.Abs(model.lossyScale.y));
            Vector3 position=hairHead.position;
            Vector3 offset=(position-rigRoot.position)/scale;
            Vector3 travel=(position-lastHeadPosition-offset*(scale-lastHairScale))/scale;
            lastHeadPosition=position;
            lastHairScale=scale;
            if(delta.w<0) delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);
            // Ignora saltos de seguimiento, pausas y el primer fotograma.
            if(!hairReady || dt<=0 || dt>.12f || delta.w<.94f || travel.sqrMagnitude>.0225f){
                fringe.angle=fringe.speed=sides.angle=sides.speed=nape.angle=nape.speed=Vector3.zero;
                earTips.angle=earTips.speed=Vector3.zero;
                hairReady=true;
                return;
            }
            // En giros pequeños, el vector del cuaternión representa la mitad del ángulo.
            Vector3 step=new Vector3(delta.x,delta.y,delta.z)*(2f*Mathf.Rad2Deg);
            // Un desplazamiento lateral tira del pelo en sentido contrario. Al girar,
            // el flequillo y la nuca están a lados opuestos del eje de la cabeza.
            DriveHair(fringe,sides,nape,step,travel,dt);
            // Segundo tramo flexible. La base conserva el gesto y el pequeño tic original.
            earTips.Advance(.52f*step+new Vector3(travel.y*60,0,-travel.x*75),dt);
            var tilt=earTips.angle;
            Turn(Bone("Ear2.L"),-tilt.y,tilt.x,tilt.z-earL*.32f+5*mood);
            Turn(Bone("Ear2.R"),-tilt.y,tilt.x,tilt.z+earR*.32f-5*mood);
            foreach(var strand in hairLocks){
                Vector3 turn=strand.spring.angle*strand.amount;
                strand.bone.rotation=Quaternion.Euler(turn)*strand.bone.rotation;
            }
        }

        // Cola y orejas con muelles amortiguados: reaccionan a los giros de la cabeza y del cuerpo y, en reposo, la cola
        // se mece despacio y de vez en cuando una oreja se sacude. Giros en ejes del mundo, repartidos por la cadena.
        void Physics(StudioController.PoseState p){
            float dt=Mathf.Clamp(Time.deltaTime,0.001f,0.05f),t=Time.time;
            float yawSpeed=(p.yaw-lastYaw)/dt,rollSpeed=(p.roll-lastRoll)/dt,chestSpeed=(p.chest-lastChest)/dt;lastYaw=p.yaw;lastRoll=p.roll;lastChest=p.chest;
            void Spring(ref float x,ref float v,float target,float stiffness,float damping){v+=(stiffness*(target-x)-damping*v)*dt;x+=v*dt;}
            // Una curva lateral permite ver la cola de frente. La punta sigue a la base con retraso.
            float remaining=studio.tailTestEnd-Time.unscaledTime;
            float test=remaining>0?Mathf.Clamp01(Mathf.Min(remaining,6-remaining)*3):0;
            tailPhase=Mathf.Repeat(tailPhase+dt*studio.tailSpeed*2.7f,Mathf.PI*2);
            float amplitude=Mathf.Clamp(studio.tailWag,0,1.5f);
            float sway=23+studio.tail+amplitude*(19*Mathf.Sin(tailPhase)+4*Mathf.Sin(2*tailPhase));
            float target=Mathf.Lerp(sway,58*Mathf.Sin(remaining*Mathf.PI),test);
            Spring(ref tailAngle,ref tailSpeed,Mathf.Clamp(target-yawSpeed*.055f-chestSpeed*.12f,-64,64),68,13);
            // En este modelo la cola apunta hacia +Z. Un giro X negativo la eleva.
            Spring(ref tailLift,ref tailLiftSpeed,12+p.smile*9+p.mouth*4+test*12,42,10);
            for(int k=1;k<=6;k++){
                var bone=Bone("Tail"+k);if(!bone)break;
                float share=(7-k)/21f;
                float ripple=amplitude*2.2f*Mathf.Sin(tailPhase-.52f*k)*(1-test);
                Turn(bone,tailAngle*share+ripple,-tailLift*share,0);
            }
            // Orejas: inercia de la cabeza y un tic ocasional.
            // Tic: cada 3–9 s una oreja da un golpe rápido (el muelle hace el resto).
            if(t>twitchAt){twitchStart=t;twitchAt=t+Random.Range(3f,9f);twitchSide=Random.value<.5f?-1:1;}
            float pulse=t-twitchStart<0.12f?14f:0;
            Spring(ref earL,ref earLSpeed,Mathf.Clamp(-rollSpeed*.05f-yawSpeed*.03f,-18,18)+(twitchSide>0?pulse:0),70,9);
            Spring(ref earR,ref earRSpeed,Mathf.Clamp(-rollSpeed*.05f+yawSpeed*.03f,-18,18)+(twitchSide<0?pulse:0),70,9);
            Turn(Bone("LeftEar"),0,0,-earL);Turn(Bone("RightEar"),0,0,earR);
        }

        void OnDestroy(){
            Clothing?.Dispose();
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            foreach(var mesh in extraMeshes)if(mesh)ReleaseTemporary(mesh);
            if(model){
                var materials=new HashSet<Material>();
                foreach(var r in model.GetComponentsInChildren<Renderer>())
                    foreach(var m in r.sharedMaterials)if(m && m.name.StartsWith("Skin 3D · "))materials.Add(m);
                if(material)materials.Add(material);
                foreach(var m in materials)ReleaseTemporary(m);
                ReleaseTemporary(model.gameObject);
            }
        }
    }
}
