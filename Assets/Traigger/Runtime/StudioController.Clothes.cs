using UnityEngine;
using System.IO;
namespace Traigger {
    // Color de la ropa: camiseta y pantalón. -1 = color original. En Traigger 2D tiñe las capas «Shirt*» y «Short*»
    // (UnlitAlpha · _Recolor) conservando sus sombras pintadas; en Kou 3D la camiseta usa su tinte de siempre y el
    // pantalón _ShortsRGB. Se recuerda entre sesiones (e iCloud, con el resto de PlayerPrefs).
    public partial class StudioController {
        public static readonly string[] ClothesParts={"shirt","shorts"};
        static int ClothesColor(string part)=>PlayerPrefs.GetInt("traigger.clothes."+part,-1);
        // Cada personaje conserva su selección y su ajuste. Las imágenes se pueden reutilizar.
        static string FabricFolder=>Path.Combine(Application.persistentDataPath,"Fabrics");
        [System.Serializable] public class FabricChoice {
            public string name="";
            public float size=1,x,y;
            public bool repeat;
            [System.NonSerialized] public Texture2D image;
            public Vector4 Fit {
                get{
                    if(!image)return Vector4.zero;
                    float ratio=(float)image.width/image.height;
                    return new Vector4(size*Mathf.Min(1,ratio),size*Mathf.Min(1,1/ratio),x,y);
                }
            }
        }
        FabricChoice[] fabrics=new FabricChoice[2];
        string fabricKey,fabricError="";
        string[] fabricFiles;
        void ReleaseFabrics(){
            foreach(var f in fabrics)if(f!=null&&f.image)KouClothing.Release(f.image);
        }
        void ReadFabrics(){
            string key="traigger.fabric."+Hash128.Compute(PlayerPrefs.GetString("traigger.character","default"))+".";
#if UNITY_EDITOR
            if(testKey!=null)key=testKey;
#endif
            if(key==fabricKey)return;
            ReleaseFabrics();fabricKey=key;fabricError="";
            for(int i=0;i<2;i++){
                var f=fabrics[i]=new FabricChoice();
                try{
                    string json=PlayerPrefs.GetString(key+i,"");
                    if(json!="")JsonUtility.FromJsonOverwrite(json,f);
                    if(!string.IsNullOrEmpty(f.name)){
                        if(File.Exists(FabricPath(f.name)))f.image=KouClothing.Decode(FabricPath(f.name),null,true);
                        else f.name="";
                    }
                }catch(System.Exception e){f.name="";fabricError=e.Message;}
            }
            RefreshFiles();
        }
        static string FabricPath(string name){
            if(string.IsNullOrEmpty(name)||Path.GetFileName(name)!=name||!name.EndsWith(".png"))throw new IOException("Textura no válida.");
            return Path.Combine(FabricFolder,name);
        }
#if UNITY_EDITOR
        string testKey;
        // Usar preferencias de prueba para no tocar las prendas que lleva el usuario.
        public void TestFabricStorage(string source){
            testKey="test.fabric."+System.Guid.NewGuid()+".";
            string copy=null;
            try{
                FabricCommand(new BridgeCommand{cmd="fabric.import",i=1,s=source});
                if(!fabrics[1].image)throw new IOException(fabricError);
                copy=FabricPath(fabrics[1].name);
                FabricCommand(new BridgeCommand{cmd="fabric.x",i=1,f=.31f});
                FabricCommand(new BridgeCommand{cmd="fabric.repeat",i=1,b=true});
                fabricKey=null;ReadFabrics();
                var f=fabrics[1];
                if(!f.image||!f.repeat||f.x!=.31f||FabricPath(f.name)!=copy||fabrics[0].image)
                    throw new IOException("No se restauró la textura del pantalón.");
                FabricCommand(new BridgeCommand{cmd="fabric.clear",i=1});
                if(fabrics[1].image||!File.Exists(copy))throw new IOException("No se conservó la copia.");
                Debug.Log("FABRIC_STORAGE_PASS");
            }finally{
                ReleaseFabrics();
                if(copy!=null)File.Delete(copy);
                PlayerPrefs.DeleteKey(testKey+1);PlayerPrefs.Save();
                testKey=null;fabricKey=null;
            }
        }
#endif
        void RefreshFiles(){
            fabricFiles=Directory.Exists(FabricFolder)?Directory.GetFiles(FabricFolder,"*.png"):new string[0];
            System.Array.Sort(fabricFiles);System.Array.Reverse(fabricFiles);
        }
        void FabricCommand(BridgeCommand c){
            if(c.i<0||c.i>1)return;
            ReadFabrics();
            var f=fabrics[c.i];fabricError="";
            try{
                switch(c.cmd){
                case "fabric.import":case "fabric.use":
                    bool add=c.cmd=="fabric.import";
                    Directory.CreateDirectory(FabricFolder);
                    string name=add?System.DateTime.UtcNow.Ticks+".png":c.s;
                    string path=FabricPath(name);
                    // Sustituir solo después de comprobar y guardar la imagen nueva.
                    var next=KouClothing.Decode(add?c.s:path,add?path:null,true);
                    if(f.image)KouClothing.Release(f.image);
                    f.image=next;f.name=name;
                    if(add)RefreshFiles();
                    break;
                case "fabric.delete":
                    File.Delete(FabricPath(c.s));
                    for(int i=0;i<2;i++)if(fabrics[i].name==c.s){
                        if(fabrics[i].image)KouClothing.Release(fabrics[i].image);
                        fabrics[i]=new FabricChoice();
                        PlayerPrefs.DeleteKey(fabricKey+i);
                    }
                    f=fabrics[c.i];RefreshFiles();break;
                case "fabric.clear":
                    if(f.image)KouClothing.Release(f.image);
                    f=fabrics[c.i]=new FabricChoice();break;
                case "fabric.repeat":f.repeat=c.b;break;
                case "fabric.size":f.size=Mathf.Clamp(c.f,.2f,4);break;
                case "fabric.x":f.x=Mathf.Clamp(c.f,-1,1);break;
                case "fabric.y":f.y=Mathf.Clamp(c.f,-1,1);break;
                case "fabric.center":f.x=f.y=0;f.size=1;break;
                default:return;
                }
                PlayerPrefs.SetString(fabricKey+c.i,JsonUtility.ToJson(f));
                if(c.cmd=="fabric.import"||c.cmd=="fabric.clear"||c.cmd=="fabric.use"||c.cmd=="fabric.delete")PlayerPrefs.Save();
                clothesAt=0;ApplyClothesColors();
            }catch(System.Exception e){fabricError="No se pudo aplicar la textura. "+e.Message;}
            finally{
                // Sólo limpiar copias creadas por el selector, nunca el archivo elegido por el usuario.
                if(c.cmd=="fabric.import"&&c.s!=null&&Path.GetDirectoryName(c.s)==Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)
                   &&Path.GetFileName(c.s).StartsWith("TraiggerFabric-")&&System.Guid.TryParse(Path.GetFileNameWithoutExtension(c.s).Substring(15),out _)){
                    try{File.Delete(c.s);}catch(IOException){}
                }
            }
        }
        // Menú de Unity para el editor y los equipos sin panel SwiftUI.
        int fabricPart;
        bool fabricOpen;
#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_STANDALONE_WIN
        string fabricPath="";
#endif
        void DrawFabrics(){
            fabricOpen=GUILayout.Toggle(fabricOpen,"Ropa y texturas");
            if(!fabricOpen)return;
            ReadFabrics();
            fabricPart=GUILayout.SelectionGrid(fabricPart,new[]{"Camiseta","Pantalón"},2);
            int i=fabricPart;
            var f=fabrics[i];
            void Send(string cmd,string path="",float value=0,bool flag=false){
                FabricCommand(new BridgeCommand{cmd="fabric."+cmd,i=i,s=path,f=value,b=flag});
            }
            if(i==1||KouShirt==null){
                int old=ClothesColor(ClothesParts[i]),rgb=old<0?0xB3E7E6:old;
                int next=0;
                foreach(int shift in new[]{16,8,0}){
                    GUILayout.Label(shift==16?"Rojo":shift==8?"Verde":"Azul");
                    next|=Mathf.RoundToInt(GUILayout.HorizontalSlider(rgb>>shift&255,0,255))<<shift;
                }
                if(next!=rgb)SetClothesColor(ClothesParts[i],next);
                if(GUILayout.Button("Color original"))SetClothesColor(ClothesParts[i],-1);
            }
#if UNITY_EDITOR
            if(GUILayout.Button("Archivos…")){
                string path=UnityEditor.EditorUtility.OpenFilePanel("Textura PNG o JPG","","png,jpg,jpeg");
                if(path.Length>0)Send("import",path);
            }
#elif UNITY_ANDROID
            if(GUILayout.Button("Archivos o fotos…")){
                using(var picker=new AndroidJavaClass("com.traigger.FabricPicker"))
                    picker.CallStatic("open",gameObject.name,i);
            }
#elif UNITY_STANDALONE_WIN
            if(GUILayout.Button("Archivos o imágenes…")){
                var dialog=new FileDialog();
                dialog.file=System.Runtime.InteropServices.Marshal.AllocHGlobal(8192);
                try{
                    System.Runtime.InteropServices.Marshal.WriteInt16(dialog.file,0);
                    if(GetOpenFileNameW(dialog))Send("import",System.Runtime.InteropServices.Marshal.PtrToStringUni(dialog.file));
                }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(dialog.file);}
            }
#else
            fabricPath=GUILayout.TextField(fabricPath);
            if(GUILayout.Button("Importar PNG o JPG"))Send("import",fabricPath);
#endif
            if(fabricFiles.Length>0)GUILayout.Label("Mis texturas");
            for(int j=0;j<fabricFiles.Length;j++)
                if(GUILayout.Button((Path.GetFileName(fabricFiles[j])==f.name?"✓ ":"")+"Textura "+(j+1)))Send("use",Path.GetFileName(fabricFiles[j]));
            if(f.image){
                bool repeat=GUILayout.Toggle(f.repeat,"Repetir por toda la prenda");
                if(repeat!=f.repeat)Send("repeat",flag:repeat);
                void Slider(string title,string cmd,float v,float lo,float hi){
                    GUILayout.Label(title);float value=GUILayout.HorizontalSlider(v,lo,hi);
                    if(value!=v)Send(cmd,value:value);
                }
                Slider("Tamaño","size",f.size,.2f,4);Slider("Horizontal","x",f.x,-1,1);Slider("Vertical","y",f.y,-1,1);
                if(GUILayout.Button("Restablecer ajuste"))Send("center");
                if(GUILayout.Button("Quitar textura"))Send("clear");
            }
            if(fabricError.Length>0)GUILayout.Label(fabricError);
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        [UnityEngine.Scripting.Preserve]
        public void FabricPicked(string result){
            if(result.Length<2){fabricError="No se pudo leer la imagen.";return;}
            FabricCommand(new BridgeCommand{cmd="fabric.import",i=result[0]-'0',s=result.Substring(1)});
        }
#endif
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Cuadro de selección de Windows. El panel Imágenes incluye fotos locales.
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        class FileDialog {
            public int size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(FileDialog));
            public System.IntPtr owner,instance;
            public string filter="Imágenes\0*.jpg;*.jpeg;*.png\0\0";
            public System.IntPtr custom;
            public int maxCustom,index=1;
            public System.IntPtr file;
            public int maxFile=4096;
            public System.IntPtr title;
            public int maxTitle;
            public System.IntPtr folder,caption;
            public int flags=0x80000|0x1000|8;
            public short offset,extension;
            public System.IntPtr suffix,data,hook,template,reserved;
            public int reserved2,extra;
        }
        [System.Runtime.InteropServices.DllImport("comdlg32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
        static extern bool GetOpenFileNameW([System.Runtime.InteropServices.In,System.Runtime.InteropServices.Out] FileDialog dialog);
#endif
        float clothesAt;
        MaterialPropertyBlock clothesBlock;

        void SetClothesColor(string part,int rgb){
            if(System.Array.IndexOf(ClothesParts,part)<0)return;
            PlayerPrefs.SetInt("traigger.clothes."+part,rgb<0?-1:rgb&0xffffff);PlayerPrefs.Save();
            if(part=="shirt"&&rgb>=0)KouShirt?.SetTint(rgb);
            clothesAt=0;ApplyClothesColors();
        }
        // El signo del ancho permite distinguir una sola imagen de un patrón repetido.
        public static Vector4 FabricFit(FabricChoice f){
            var fit=f.Fit;if(f.repeat)fit.x=-fit.x;return fit;
        }
        static Color Rgb(int rgb)=>new Color((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f,1);

        // Las capas pueden rehacerse (outfits, cambio de personaje): se vuelve a aplicar cada poco.
        void ApplyClothesColors(){
            if(!rig||Time.unscaledTime<clothesAt)return;clothesAt=Time.unscaledTime+1.5f;
            ReadFabrics();
            int shirt=ClothesColor("shirt"),shorts=ClothesColor("shorts");
            for(int i=0;i<2;i++){
                var f=fabrics[i];
                if(f.image)f.image.wrapMode=f.repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
                KouShirt?.Fabric(i==0,f.image,FabricFit(f),shorts);
            }
            foreach(var r in rig.GetComponentsInChildren<Renderer>(true)){
                string n=r.name;
                bool isShirt=n.Contains("Shirt")||n.Contains("Sleeve"),isShorts=n.Contains("Short")||n.Contains("Pant")||n.Contains("Trouser");
                if(!isShirt&&!isShorts)continue;
                var m=r.sharedMaterial;if(!m)continue;
                if(!m.HasProperty("_Recolor"))continue;
                int rgb=isShirt?shirt:shorts;
                // Unity permite crear el bloque cuando la escena ya está cargada.
                clothesBlock??=new MaterialPropertyBlock();
                r.GetPropertyBlock(clothesBlock);
                var tint=Rgb(Mathf.Max(0,rgb));tint.a=rgb<0?0:1;
                var fabric=fabrics[isShirt?0:1];
                clothesBlock.SetTexture("_FabricTex",fabric.image?fabric.image:Texture2D.whiteTexture);
                clothesBlock.SetVector("_FabricFit",FabricFit(fabric));
                clothesBlock.SetColor("_Recolor",tint);
                r.SetPropertyBlock(clothesBlock);
            }
        }
    }
}
