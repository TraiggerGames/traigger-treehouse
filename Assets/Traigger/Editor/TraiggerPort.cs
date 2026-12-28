using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Este archivo también se copia en el proyecto VRChat. No requiere el SDK para auditar el modelo.
public static class TraiggerPort {
    const string root="Assets/TraiggerVR";
    const string model=root+"/PerridanCustom.fbx";
    static readonly string[] vowels="sil pp ff th dd kk ch ss nn rr aa e ih oh ou".Split(' ');
    [MenuItem("Traigger/Exportar/Preparar y verificar Humanoid")]
    public static void Build(){
        if(EditorApplication.isPlaying)throw new Exception("Sal de Play antes de importar el modelo");
        bool studio=Directory.Exists("Assets/Traigger/Resources/Skins3D/PerridanCustom");
        string source=(studio?"":"../")+"Assets/Traigger/Resources/Skins3D/PerridanCustom";
        Directory.CreateDirectory(root);
        // Copiar solo recursos del personaje. El FBX original sigue usando Generic.
        if(Directory.Exists(source)){
            foreach(var file in Directory.GetFiles(source).Where(x=>x.EndsWith("_BaseMap.png")||x.EndsWith("PerridanCustom.fbx")))
                File.Copy(file,root+"/"+Path.GetFileName(file),true);
        }
        AssetDatabase.Refresh();
        var importer=(ModelImporter)AssetImporter.GetAtPath(model);
        importer.animationType=ModelImporterAnimationType.Human;
        importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importBlendShapes=true;importer.optimizeGameObjects=false;importer.importAnimation=true;
        importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();
        // El importador automático confunde pelo y mandíbula y asigna cinco dedos.
        // Fijamos el nombre anatómico del FBX y dejamos el anular sin asignar.
        var description=importer.humanDescription;
        var mapping=description.human.Where(h=>h.humanName!="Jaw"&&!h.humanName.Contains(" ")).ToList();
        var names=AssetDatabase.LoadAssetAtPath<GameObject>(model).GetComponentsInChildren<Transform>(true).Select(t=>t.name).ToArray();
        void Map(string human,string bone){
            if(names.Contains(bone)&&!mapping.Any(h=>h.humanName==human))
                mapping.Add(new HumanBone{humanName=human,boneName=bone,limit=new HumanLimit{useDefaultValues=true}});
        }
        Map("Chest","Chest");
        foreach(string side in new[]{"Left","Right"})
            foreach(string finger in new[]{"Thumb","Index","Middle","Little"})
                foreach(string joint in new[]{"Proximal","Intermediate","Distal"})
                    Map(side+" "+finger+" "+joint,finger+" "+joint+(side=="Left"?".L":".R"));
        description.human=mapping.ToArray();importer.humanDescription=description;
        importer.SaveAndReimport();
        var fbx=AssetDatabase.LoadAssetAtPath<GameObject>(model);
        var animator=fbx.GetComponent<Animator>();
        var report=new System.Text.StringBuilder();
        var renderers=fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach(var r in renderers){
            var m=r.sharedMesh;
            report.AppendLine($"{r.name} · {m.triangles.Length/3} triángulos · {m.blendShapeCount} formas · "+string.Join(",",r.sharedMaterials.Select(x=>x?x.name:"-")));
            if(m.blendShapeCount>0)report.AppendLine(string.Join(", ",Enumerable.Range(0,m.blendShapeCount).Select(m.GetBlendShapeName)));
        }
        var avatar=animator?animator.avatar:null;
        bool valid=avatar&&avatar.isValid&&avatar.isHuman;
        report.AppendLine("Humanoid válido = "+valid);
        if(valid)foreach(var h in avatar.humanDescription.human)report.AppendLine(h.humanName+" → "+h.boneName);
        var face=renderers.FirstOrDefault(r=>vowels.All(v=>r.sharedMesh.GetBlendShapeIndex("vrc.v_"+v)>=0));
        report.AppendLine("15 visemas = "+(face?face.name:"faltan"));
        File.WriteAllText("Traigger-auditoria.txt",report.ToString());
        if(!valid||!face)throw new Exception("Revisa Traigger-auditoria.txt");
        foreach(bool mobile in new[]{false,true})MakeVariant(fbx,mobile);
        AssetDatabase.SaveAssets();
        if(studio){
            // El proyecto secundario recibirá los archivos fuente, nunca los .meta de Unity 6.
            Directory.CreateDirectory("VRChat/Assets/Editor");
            // El generador del avatar es independiente y tiene su propio importador.
            Directory.CreateDirectory("VRChat/Assets/TraiggerVR");
            foreach(string file in Directory.GetFiles(root).Where(x=>x.EndsWith(".fbx")||x.EndsWith(".png")))
                File.Copy(file,"VRChat/"+file,true);
        }
        Debug.Log("TRAIGGER_PORT_PASS");
    }
    static void MakeVariant(GameObject fbx,bool mobile){
        string id=mobile?"Quest":"PC";
        var go=UnityEngine.Object.Instantiate(fbx);
        go.name="Traigger-"+id;
        try{
            var renderers=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach(var r in renderers){
                // Conservar la ropa opcional en PC. La variante móvil omite las prendas ocultas.
                if(r.name.EndsWith("Jacket")||r.name.EndsWith("Bandana")){
                    if(mobile)UnityEngine.Object.DestroyImmediate(r);
                    else r.gameObject.SetActive(false);
                    continue;
                }
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    if(!mats[i])continue;
                    string key=mats[i].name;
                    var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"/PerridanCustom_"+key+"_BaseMap.png");
                    if(!tex)continue;
                    string path=root+"/"+id+"-"+key+".mat";
                    var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                    Shader shader=mobile?Shader.Find("VRChat/Mobile/Toon Lit"):Shader.Find("Standard");
                    if(!shader)shader=Shader.Find("Standard"); // Solo previsualización si falta el SDK.
                    if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}
                    mat.shader=shader;mat.mainTexture=tex;EditorUtility.SetDirty(mat);
                    mats[i]=mat;
                    var ti=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex));
                    var android=ti.GetPlatformTextureSettings("Android");
                    if(!android.overridden||android.maxTextureSize!=1024){
                        android.overridden=true;android.maxTextureSize=1024;android.format=TextureImporterFormat.ASTC_6x6;
                        ti.SetPlatformTextureSettings(android);ti.SaveAndReimport();
                    }
                }
                r.sharedMaterials=mats;
            }
            PrefabUtility.SaveAsPrefabAsset(go,root+"/"+go.name+".prefab");
        }finally{UnityEngine.Object.DestroyImmediate(go);}
    }
}
