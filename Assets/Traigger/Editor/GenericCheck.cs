using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Traigger.Editor {
    // Monta el personaje genérico desde la copia incluida en la app y guarda dos poses en Validation/DonCarton.
    public static class GenericCheck {
        [MenuItem("Traigger/Pruebas/Comprobar Don Cartón")]
        public static void Render(){
            const string dir="Validation/DonCarton/";Directory.CreateDirectory(dir);
            var listed=CharacterPack.List().FirstOrDefault(c=>c.path==CharacterPack.Generic);
            if(listed==null||!File.Exists(listed.preview))throw new System.Exception("Don Cartón no sale en la lista");
            var definition=CharacterPack.Load(CharacterPack.Generic,out var info);
            var root=new GameObject("Previsualización"){hideFlags=HideFlags.HideAndDontSave};
            var cam=new GameObject("Cámara"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Camera>();
            var rt=new RenderTexture(900,900,24){antiAliasing=4};var old=RenderTexture.active;
            try{
                var rig=AutoRig.Build(definition,root.transform);
                foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                cam.orthographic=true;cam.orthographicSize=info.cameraSize;cam.transform.position=new Vector3(info.cameraX,info.cameraHeight,-10);
                cam.cullingMask=1<<31;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.13f,.19f,.28f);cam.targetTexture=rt;
                Shot(root,cam,rt,dir+"reposo.png");
                rig.Rotate("LeftUpperArm",105);rig.Rotate("LeftLowerArm",25);rig.Rotate("Head",7);rig.Rotate("Tail1",12);rig.Rotate("RightEar",-14);
                Shot(root,cam,rt,dir+"saludo.png");
                Hug(rig,.7f);Shot(root,cam,rt,dir+"abrazo0.png");
                StudioController.RaiseArms(rig);Hug(rig,2.6f);Shot(root,cam,rt,dir+"abrazo1.png");
                Debug.Log("GENERIC_PASS "+definition.layers.Length+" piezas, "+definition.bones.Length+" huesos");
            }finally{
                RenderTexture.active=old;cam.targetTexture=null;
                Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(root);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(definition);
            }
        }
        static void Hug(AvatarRig rig,float t){
            var a=StudioController.HugArm2D(t,StudioController.HugClosing(t));rig.ResetPose();
            rig.Rotate("RightUpperArm",a.x);rig.Rotate("RightLowerArm",a.y);rig.Rotate("RightHand",a.z);
            rig.Rotate("LeftUpperArm",-a.x);rig.Rotate("LeftLowerArm",-a.y);rig.Rotate("LeftHand",-a.z);
        }
        // El abrazo en el Traigger 2D de la escena. No guarda nada.
        public static void RenderHug(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(IOSBuild.Scene);
            var body=Object.FindAnyObjectByType<KemonoBodyRig>();var seams=body.GetComponent<SleeveSeams>();
            body.rig.CaptureRest();if(seams)seams.PrepareShoulders();
            for(int i=0;i<2;i++){
                Hug(body.rig,i==0?.7f:2.6f);
                body.ApplyShoulderFollow();body.ApplyConstraints();body.SyncHelpers();body.UpdateLayering();if(seams)seams.Sync();
                StudioSetup.Render("Validation/DonCarton/traigger"+i+".png");
            }
            Render();Debug.Log("HUG_2D_PASS");
        }
        // En edición la GPU conserva la pose anterior: se dibuja una copia fija de cada malla.
        static void Shot(GameObject root,Camera cam,RenderTexture rt,string file){
            var copies=new System.Collections.Generic.List<GameObject>();var sources=root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled).ToArray();
            foreach(var s in sources){
                var mesh=new Mesh();s.BakeMesh(mesh,true);
                var go=new GameObject("Copia"){layer=31,hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(s.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();
                r.sharedMaterial=s.sharedMaterial;r.sortingLayerID=s.sortingLayerID;r.sortingOrder=s.sortingOrder;s.enabled=false;copies.Add(go);
            }
            cam.Render();RenderTexture.active=rt;
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            File.WriteAllBytes(file,image.EncodeToPNG());Object.DestroyImmediate(image);
            foreach(var go in copies){Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);Object.DestroyImmediate(go);}
            foreach(var s in sources)s.enabled=true;
        }
    }
}
