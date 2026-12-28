using System.IO;
using UnityEngine;
using UnityEditor;
namespace Traigger.Editor {
    public static class PawPreview {
        [MenuItem("Traigger/Pruebas/Ver patitas")]
        public static void Inspect()=>Render(false);
        [MenuItem("Traigger/Pruebas/Grabar patitas")]
        public static void Film()=>Render(true);
        [MenuItem("Traigger/Pruebas/Comprobar cara 3D")]
        public static void CheckFace()=>Render(false,true);
        [MenuItem("Traigger/Pruebas/Comprobar Kou 3D")]
        public static void CheckKou()=>Render(false,true,"Perridan");
        // Don Cartón 3D: cara, boca, lengua, abrazo y balanceo, como los demás.
        public static void CheckDonCarton(){Render(false,true,Skin3DAvatar.GenericId);hugOnly=true;try{Render(false,true,Skin3DAvatar.GenericId);}finally{hugOnly=false;}}
        static bool hugOnly;
        // Solo el abrazo, en los dos personajes: imágenes de cerca y huecos entre brazos y ropa.
        public static void CheckHug(){hugOnly=true;try{Render(false,true,"Perridan");Render(false,true);}finally{hugOnly=false;}}
        static void Render(bool film,bool checkFace=false,string id="PerridanCustom"){
            string dir=id==Skin3DAvatar.GenericId?"Validation/DonCarton3D/":id=="Perridan"?"Validation/Kou3D/":checkFace?"Validation/Face3D/":"Validation/Paws/";
            Directory.CreateDirectory(dir);
            var obj=new GameObject("Previsualización"){hideFlags=HideFlags.HideAndDontSave,layer=29};
            var rig=obj.AddComponent<AvatarRig>();
            var cam=new GameObject("Cámara de prueba"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Camera>();
            var old=RenderTexture.active;
            var rt=new RenderTexture(768,768,24){antiAliasing=4};
            var tex=new Texture2D(768,768,TextureFormat.RGB24,false);
            Skin3DAvatar skin=null;
            try{
                skin=Skin3DAvatar.Create(id,null,rig);
                cam.orthographic=true;cam.cullingMask=1<<29;cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.13f,.19f,.28f);cam.targetTexture=rt;
                cam.nearClipPlane=.01f;cam.farClipPlane=50;
                // Forzar el cálculo de la malla en cada toma. En edición la GPU conserva la pose anterior.
                var copies=new System.Collections.Generic.List<(SkinnedMeshRenderer source,Mesh mesh,MeshRenderer target)>();
                foreach(var r in obj.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    var temp=new GameObject("Fotograma"){layer=29};temp.transform.SetParent(r.transform,false);
                    var mesh=new Mesh();temp.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var target=temp.AddComponent<MeshRenderer>();target.sharedMaterials=r.sharedMaterials;
                    copies.Add((r,mesh,target));
                }
                void Shot(string file,Vector3 target,float size,float tilt=0,float yaw=0){
                    cam.orthographicSize=size;cam.transform.rotation=Quaternion.Euler(tilt,yaw,0);
                    cam.transform.position=target-cam.transform.forward*6;
                    foreach(var c in copies){
                        c.target.enabled=c.source.enabled;
                        if(c.source.enabled)c.source.BakeMesh(c.mesh);
                        c.source.forceRenderingOff=true;
                    }
                    cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,768,768),0,0);tex.Apply();
                    File.WriteAllBytes(dir+file+".png",tex.EncodeToPNG());
                }
                void HugShots(){
                    int h=0;foreach(float t in new[]{.7f,1.3f,1.5f,1.65f,2.6f,3.3f}){
                        skin.TestHug(t);Shot("hug"+h+"a",new Vector3(0,.88f,0),.34f);Shot("hug"+h+"b",new Vector3(0,.88f,0),.34f,35,40);h++;
                    }
                    Debug.Log("HUG_3D "+id+" "+skin.HugReport());
                }
                if(hugOnly){try{cam.Render();if(id=="Perridan"&&System.Environment.GetEnvironmentVariable("HUG_SEARCH")!=null)Debug.Log("HUG_SEARCH "+skin.SearchHug());skin.TestHug(1);Shot("hug0a",Vector3.up,.3f);HugShots();}finally{foreach(var c in copies)Object.DestroyImmediate(c.mesh);}return;}
                if(checkFace){
                    try{
                        // Comprobar la captura y la retransmisión sin necesitar la cámara.
                        var source=obj.AddComponent<ARKitFaceSource>();
                        var raw=new float[59];
                        raw[4]=.85f;raw[9]=.6f;raw[10]=.2f;
                        raw[40]=.22f;raw[44]=.65f;raw[54]=.72f;raw[58]=.91f;
                        var packet=JsonUtility.FromJson<FaceFrame>(JsonUtility.ToJson(source.Convert(raw)));
                        if(!FaceReceiver.Finite(packet)||packet.eyeBlinkLeft!=.85f||packet.eyeBlinkRight!=0||
                           packet.eyeLookLeftX<=packet.eyeLookRightX||packet.mouthClose!=.22f||
                           packet.jawLeft!=.65f||packet.jawRight!=0||packet.mouthLowerDownRight!=.72f||
                           packet.mouthStretchRight!=.91f||packet.mouthStretchLeft!=0)
                            throw new System.Exception("Se han mezclado los canales de la cara");
                        if(source.Convert(new float[40]).jawLeft!=0||source.Convert(new float[44]).mouthStretchRight!=0)
                            throw new System.Exception("Un paquete antiguo conserva una expresión anterior");
                        packet.mouthStretchRight=float.NaN;
                        if(FaceReceiver.Finite(packet))throw new System.Exception("El receptor admite datos no válidos");
                        // Calentar el render antes de capturar el primer fotograma.
                        cam.Render();
                        foreach(int i in new[]{0,1,2,3,4,5,6,7,8,10,9}){
                            skin.CheckDetails(i);
                            Shot("face"+i,new Vector3(0,1.085f,0),.275f);
                            if(i==0)Shot("face0",new Vector3(0,1.085f,0),.275f);
                        }
                        if(id==Skin3DAvatar.GenericId){   // de cuerpo entero y girando
                            foreach(int yaw in new[]{0,35,90,180}){skin.PreviewPaws(0,true);Shot("full"+yaw,new Vector3(0,.66f,0),.74f,yaw==0?0:14,yaw);}
                            skin.PreviewPaws(1.9f,true);Shot("saludo",new Vector3(0,.75f,0),.74f,10,-28);skin.PreviewPaws(0,true);
                        }
                        Debug.Log("RIG_3D "+id+": "+skin.RigReport());
                        skin.TestTongue(1);Shot("tongue",new Vector3(0,1.085f,0),.275f);skin.TestTongue(0);
                        for(int i=0;i<Skin3DAvatar.MouthPoses.Length;i++){
                            skin.PoseMouth(i);Shot("mouth"+i.ToString("D2"),new Vector3(0,.995f,0),.115f);
                        }
                        skin.PoseMouth(0);
                        float most=0;
                        for(int i=0;i<=150;i++){
                            most=Mathf.Max(most,skin.TestSway(i/60f,1/60f));
                            if(i>0&&i%25==0)Shot("sway"+i.ToString("D3"),new Vector3(0,.95f,0),.62f,0,i%50==0?0:35);
                        }
                        Debug.Log("HUG_3D "+id+" "+skin.HugReport());
                        Debug.Log("SWAY_3D "+id+" máximo "+most.ToString("0.0")+"°");
                        Debug.Log("FACE_3D_PASS · red, compatibilidad y reposo");
                    }finally{foreach(var c in copies)Object.DestroyImmediate(c.mesh);}
                    return;
                }
                // Revisar las costuras sin depender de una cámara ni de un dispositivo de captura.
                if(!film){
                    var body=System.Array.Find(obj.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("Body"));
                    foreach(int angle in new[]{0,90,180,270}){
                        var centre=new Vector3(0,.51f,-.29f);
                        skin.PreviewPaws(1.9f,true);
                        // Fallar si el material no recibe las tres prendas en el modelo real.
                        if(!System.Array.Exists(body.sharedMaterials,m=>m && m.HasProperty("_Covered") &&
                            m.GetVector("_Covered")==new Vector4(1,1,1,0)))
                            throw new System.Exception("Falta la máscara de vestuario");
                        Shot("shirt"+angle,centre,.55f,0,angle);
                        skin.PreviewPaws(1.9f,false,true,true);
                        Shot("short"+angle,centre,.55f,0,angle);
                    }
                }
                skin.PreviewPaws(0,true);
                Shot("front",new Vector3(0,.8f,0),1.2f);
                Shot("under",new Vector3(0,0,0),.5f,-90);
                for(int i=0;i<(film?120:1);i++){
                    skin.PreviewPaws(film?i/24f:1.9f,false,true);
                    Shot("paws"+i.ToString("D3"),new Vector3(0,.268f,-.65f),.205f);
                    skin.PreviewPaws(film?i/24f:1.9f,true);
                    Shot("wave"+i.ToString("D3"),new Vector3(-.095f,1.10f,0),.47f);
                    if(i>=24&&i<96)Shot("hand"+(i-24).ToString("D3"),new Vector3(-.30f,1.13f,-.3f),.237f);
                }
                if(!film&&skin.Clothing!=null&&skin.Clothing.HasImage){
                    // Comparar el contorno del PNG sobre dos telas y con dos escalas.
                    var chest=new Vector3(0,.76f,0);
                    skin.Clothing.PreviewPrint(1,0x4A80AD,0,0);
                    Shot("decal",chest,.18f);
                    skin.Clothing.PreviewPrint(1.65f,0x883864,.23f,-.12f);
                    Shot("decalLarge",chest,.18f);
                    // La textura se superpone al color de la prenda sin sustituir el decal.
                    var test=KouClothing.Decals;
                    if(test.Length>0){
                        var probe=new GameObject("Prueba de galería"){hideFlags=HideFlags.HideAndDontSave};
                        probe.SetActive(false);
                        try{probe.AddComponent<StudioController>().TestFabricStorage(test[0]);}
                        finally{Object.DestroyImmediate(probe);}
                        var texture=KouClothing.Decode(test[0],null,true);
                        try{
                            skin.Clothing.Fabric(false,texture,new Vector4(.37f,.37f,.48f,0),0x6C398B);
                            Shot("fabric",new Vector3(0,.61f,0),.40f);
                        }finally{Object.DestroyImmediate(texture);}
                    }
                }
                foreach(var c in copies)Object.DestroyImmediate(c.mesh);
                Debug.Log("PAWS_RENDER_PASS");
            }finally{
                RenderTexture.active=old;cam.targetTexture=null;
                if(skin)Object.DestroyImmediate(skin);
                Object.DestroyImmediate(obj);Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);
            }
        }
    }
}
