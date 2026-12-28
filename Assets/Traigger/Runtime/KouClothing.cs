using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Traigger {
    // Solo se crea para la copia editable de Kou. Las imágenes se guardan fuera del proyecto.
    public sealed class KouClothing {
        const string Key="traigger.kou.shirt.";
        // Estampado antiguo (uno solo) y biblioteca de decals guardados.
        static string Legacy=>Path.Combine(Application.persistentDataPath,"KouShirt.png");
        static string Library=>Path.Combine(Application.persistentDataPath,"KouDecals");
        Material shirt, trousers;
        // Cada zona conserva un poco de inercia al frenar el hueso que la mueve.
        struct Fold {
            Quaternion last;
            float offset, speed;
            bool ready;
            public float Follow(Transform bone,float dt){
                if(!bone)return 0;
                var rotation=bone.rotation;
                float drive=ready?Mathf.Clamp01(Quaternion.Angle(last,rotation)/(dt*200)):0;
                last=rotation;ready=true;
                speed+=(drive-offset)*180*dt;
                speed*=Mathf.Exp(-11*dt);
                offset+=speed*dt;
                return Mathf.Clamp01(offset);
            }
        }
        Fold hem,left,right,legL,legR;
        public void Animate(float dt,Transform chest,Transform armL,Transform armR,Transform thighL,Transform thighR){
            if(dt<=0)return;
            dt=Mathf.Min(dt,.04f);
            if(shirt)shirt.SetVector("_Drape",new Vector4(hem.Follow(chest,dt),left.Follow(armL,dt),right.Follow(armR,dt),0));
            if(trousers)trousers.SetVector("_Drape",new Vector4(0,legL.Follow(thighL,dt),legR.Follow(thighR,dt),0));
        }
        Texture2D print;
        public string Design {get;private set;}="plain";
        public string Error {get;private set;}="";
        public float Size {get;private set;}=Mathf.Clamp(PlayerPrefs.GetFloat(Key+"size",1),.5f,2f);
        public float Height {get;private set;}=Mathf.Clamp(PlayerPrefs.GetFloat(Key+"height",0),-1,1);
        public float Horizontal {get;private set;}=Mathf.Clamp(PlayerPrefs.GetFloat(Key+"horizontal",0),-1,1);
        public int Tint {get;private set;}=PlayerPrefs.GetInt(Key+"color",0x4A80AD)&0xffffff;
        public void SetTint(int rgb){
            Tint=rgb&0xffffff;
            PlayerPrefs.SetInt(Key+"color",Tint);
            Refresh();
        }
        public bool HasImage=>print!=null;

        public void Setup(SkinnedMeshRenderer r,List<Mesh> meshes){
            if(!r.sharedMesh || !(r.name.Contains("Shirt")||r.name.Contains("Short")||r.name.Contains("Shoes")))return;
            // Algunos FBX contienen también ranuras vacías del pelo o la cara.
            var cloth=Array.Find(r.sharedMaterials,m=>m && m.name.EndsWith(" · Clothes"));
            if(!cloth)return;
            if(r.name.Contains("Shoes")){
                var shoes=KouSneakers.Build(r);
                if(!shoes)return;
                meshes.Add(shoes);
                r.sharedMesh=shoes;
                r.localBounds=shoes.bounds;
                var shoeMaterial=new Material(cloth){name="Skin 3D · Kou · Zapatillas"};
                shoeMaterial.SetFloat("_Shoes",1);
                r.sharedMaterials=new[]{shoeMaterial};
                return;
            }

            // El ribete y el dibujo se fijan a la tela antes de que la animación la deforme.
            bool shorts=r.name.Contains("Short");
            var mesh=UnityEngine.Object.Instantiate(r.sharedMesh);
            meshes.Add(mesh);
            mesh.SetUVs(1,mesh.vertices);
            r.sharedMesh=mesh;
            var garment=new Material(cloth){name=shorts?"Skin 3D · Kou · Pantalón":"Skin 3D · Kou · Camiseta"};
            garment.SetFloat("_KouPart",shorts?5:4);
            var slots=r.sharedMaterials;
            for(int i=0;i<slots.Length;i++)if(slots[i]==cloth)slots[i]=garment;
            r.sharedMaterials=slots;
            garment.SetFloat("_Roughness",shorts?.68f:.61f);
            if(shorts){trousers=garment;return;}
            shirt=garment;
            MigrateLegacy();
            string current=PlayerPrefs.GetString(Key+"decal","");
            if(current.Length==0||!File.Exists(Path.Combine(Library,current))){var all=Decals;current=all.Length>0?Path.GetFileName(all[0]):"";}
            if(current.Length>0&&LoadImage(Path.Combine(Library,current),null))Current=current;
            string design=PlayerPrefs.GetString(Key+"design","plain");
            Select(design=="custom"&&!print?"plain":design);
        }

        // Decal en uso (nombre del archivo dentro de la biblioteca) y todos los guardados, el más reciente primero.
        public string Current {get;private set;}="";
        public static string[] Decals{get{
            if(!Directory.Exists(Library))return new string[0];
            var files=new List<string>(Directory.GetFiles(Library,"*.png"));
            files.Sort((a,b)=>File.GetCreationTimeUtc(b).CompareTo(File.GetCreationTimeUtc(a)));
            return files.ToArray();
        }}
        static void MigrateLegacy(){
            try{
                if(!File.Exists(Legacy))return;
                Directory.CreateDirectory(Library);
                string target=Path.Combine(Library,"decal-original.png");
                if(!File.Exists(target)){File.Move(Legacy,target);PlayerPrefs.SetString(Key+"decal","decal-original.png");}
                else File.Delete(Legacy);
            }catch(Exception e){Debug.LogWarning("Traigger: no se pudo mover el estampado antiguo. "+e.Message);}
        }
        // Una importación fallida deja el diseño anterior disponible. La imagen nueva se guarda en la biblioteca.
        public void Import(string path){
            if(!shirt)return;
            Directory.CreateDirectory(Library);
            string name="decal-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".png";
            if(LoadImage(path,Path.Combine(Library,name))){Current=name;PlayerPrefs.SetString(Key+"decal",name);Select("custom");}
        }
        // Ponerse un decal guardado.
        public void UseDecal(string name){
            name=Path.GetFileName(name??"");
            string path=Path.Combine(Library,name);
            if(!shirt||name.Length==0||!File.Exists(path))return;
            if(LoadImage(path,null)){Current=name;PlayerPrefs.SetString(Key+"decal",name);Select("custom");}
        }
        // Borrar un decal guardado. Si era el que se lleva puesto, la camiseta vuelve a ser lisa.
        public void DeleteDecal(string name){
            name=Path.GetFileName(name??"");
            string path=Path.Combine(Library,name);
            if(name.Length==0||!File.Exists(path))return;
            try{File.Delete(path);}catch(Exception e){Error="No se pudo borrar el decal. "+e.Message;return;}
            if(name!=Current)return;
            Current="";PlayerPrefs.DeleteKey(Key+"decal");
            if(print){Release(print);print=null;}
            if(Design=="custom"){Design="plain";PlayerPrefs.SetString(Key+"design",Design);Refresh();}
        }
        // La prueba de render también carga el PNG cuando el juego está detenido.
        internal static void Release(Texture2D texture){
            if(Application.isPlaying)UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }
#if UNITY_EDITOR
        // Probar el mismo material sin guardar cambios en el armario del usuario.
        public void PreviewPrint(float size,int tint,float x,float y){
            Size=size;Tint=tint;Horizontal=x;Height=y;Design="custom";
            Refresh();
        }
#endif
        bool LoadImage(string path,string saveTo){
            try{
                var next=Decode(path,saveTo,false);
                if(print)Release(print);
                print=next;
                Error="";
                return true;
            }catch(Exception e){
                Error="No se pudo cargar el estampado. "+e.Message;
                return false;
            }
        }
        public static Texture2D Decode(string path,string saveTo,bool fabric){
   Texture2D next=null;
            try{
                var file=new FileInfo(path);
                if(file.Length>12*1024*1024)throw new IOException("La imagen supera los 12 MB.");
                var bytes=File.ReadAllBytes(path);
                next=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                if(!next.LoadImage(bytes,false)||next.width>4096||next.height>4096)
                    throw new IOException("Usa una imagen PNG o JPG de hasta 4096 píxeles por lado.");
                // Reservar un margen transparente y premultiplicar el color antes de generar los niveles de detalle.
                // Así un píxel invisible nunca aporta negro al contorno cuando se reduce el dibujo.
                int w=next.width,h=next.height;
                var source=next.GetPixels32();
                bool linearSpace=QualitySettings.activeColorSpace==ColorSpace.Linear;
                // En una tela repetida los extremos se tocan, sin margen entre copias.
                int pad=fabric?0:2;
                int width=w+2*pad,height=h+2*pad;
                var padded=new Color32[width*height];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    Color32 c=source[y*w+x];
                    if(c.a==0)continue;
                    if(c.a<255){
                        Color rgb=c;
                        if(linearSpace)rgb=rgb.linear;
                        rgb*=rgb.a;
                        if(linearSpace)rgb=rgb.gamma;
                        rgb.a=c.a/255f;c=rgb;
                    }
                    padded[(y+pad)*width+x+pad]=c;
                }
                Release(next);
                next=new Texture2D(width,height,TextureFormat.RGBA32,true){wrapMode=fabric?TextureWrapMode.Repeat:TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                next.SetPixels32(padded);next.Apply(true,true);
                if(saveTo!=null)File.WriteAllBytes(saveTo,bytes);
                         return next;
            }catch{
                if(next)Release(next);
                throw;
            }
        }
        // Solo tocamos los dos materiales de ropa. La piel y las zapatillas comparten el shader.
        public void Fabric(bool top,Texture2D image,Vector4 fit,int color){
            var mat=top?shirt:trousers;
            if(!mat)return;
            mat.SetTexture("_FabricTex",image);
            mat.SetVector("_FabricFit",fit);
            if(!top)mat.SetVector("_ShortsRGB",new Vector4((color>>16&255)/255f,(color>>8&255)/255f,(color&255)/255f,color<0?0:1));
        }
        public void Select(string design){
            if(!shirt || !(design=="plain"||design=="paw"||(design=="custom"&&print)))return;
            Design=design;
            PlayerPrefs.SetString(Key+"design",Design);
            Refresh();
        }
        public void Fit(float size,float height,float horizontal){
            Horizontal=Mathf.Clamp(horizontal,-1,1);
            PlayerPrefs.SetFloat(Key+"horizontal",Horizontal);
            Size=Mathf.Clamp(size,.5f,2f);
            Height=Mathf.Clamp(height,-1,1);
            PlayerPrefs.SetFloat(Key+"size",Size);
            PlayerPrefs.SetFloat(Key+"height",Height);
            Refresh();
        }
        void Refresh(){
            if(!shirt)return;
            // Conservar la proporción del dibujo, incluso si es muy panorámico.
            float ratio=Design=="custom"?(float)print.width/print.height:1;
            float width=.124f*Size*Mathf.Min(1,ratio);
            float height=.124f*Size*Mathf.Min(1,1/ratio);
            shirt.SetVector("_PrintFit",new Vector4(1/width,1/height,.075f*Height,.065f*Horizontal));
            shirt.SetVector("_ShirtRGB",new Vector4((Tint>>16)/255f,((Tint>>8)&255)/255f,(Tint&255)/255f,1));
            shirt.SetTexture("_PrintTex",print);
            shirt.SetFloat("_PrintMode",Design=="paw"?1:Design=="custom"?2:0);
        }
        public void Dispose(){if(print)Release(print);}
    }
}
