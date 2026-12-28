using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Traigger.Editor {
    // Escena del repositorio público: solo el arranque y las manos de Vision Pro. El personaje se monta al pulsar Play.
    public static class PublicScene {
        [MenuItem("Traigger/Crear escena sin personaje")]
        public static void Create(){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var studio=new GameObject("Traigger Studio");studio.AddComponent<StudioBootstrap>();
            new GameObject("TraiggerVisionInput").AddComponent<VisionMotionInput>();
            EditorSceneManager.SaveScene(scene,IOSBuild.PublicScene);
            Debug.Log("PUBLIC_SCENE_READY");
        }
    }
}
