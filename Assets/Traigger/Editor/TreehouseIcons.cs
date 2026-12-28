using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using System.Linq;

namespace Traigger.Editor {
    public static class TreehouseIcons {
        // Guardamos los iconos en ProjectSettings para que también se usen al compilar desde Build Profiles.
        [MenuItem("Traigger/Aplicar iconos de Treehouse")]
        public static void Apply(){
            Texture2D Load(string name){
                string path="Assets/Traigger/Editor/Icons/"+name+".png";
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                if(importer.mipmapEnabled||importer.textureCompression!=TextureImporterCompression.Uncompressed){
                    importer.mipmapEnabled=false;
                    importer.textureCompression=TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var mobile=Load("AppIcon");
            var desktop=Load("Desktop");
            var round=Load("Round");
            var sky=Load("Background");
            var adaptive=Load("AdaptiveFront");
            var bannerBack=Load("BannerBack");
            var bannerFront=Load("BannerFront");
            var vision=Load("VisionFront");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{desktop},IconKind.Application);
            var pc=NamedBuildTarget.Standalone;
            var sizes=PlayerSettings.GetIconSizes(pc,IconKind.Application);
            if(sizes.Length>0)PlayerSettings.SetIcons(pc,sizes.Select(_=>desktop).ToArray(),IconKind.Application);
            foreach(var target in new[]{NamedBuildTarget.iOS,NamedBuildTarget.Android,NamedBuildTarget.VisionOS}){
                foreach(var kind in PlayerSettings.GetSupportedIconKinds(target)){
                    var slots=PlayerSettings.GetPlatformIcons(target,kind);
                    if(slots.Length==0)continue;
                    Debug.Log($"TREEHOUSE_ICON {target.TargetName} {kind} {slots.Length} x {slots[0].width} capas {slots[0].maxLayerCount}");
                    foreach(var slot in slots){
                        // visionOS empieza por el frente. Android enumera primero el fondo.
                        if(target==NamedBuildTarget.VisionOS)slot.SetTextures(new Texture2D[]{vision,null,sky});
                        else if(target==NamedBuildTarget.Android&&slot.maxLayerCount>1)slot.SetTextures(slot.width==slot.height?new[]{sky,adaptive}:new[]{bannerBack,bannerFront});
                        else if(target==NamedBuildTarget.Android&&kind.ToString().ToLowerInvariant().Contains("round"))slot.SetTexture(round);
                        else slot.SetTexture(mobile);
                    }
                    PlayerSettings.SetPlatformIcons(target,kind,slots);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("TREEHOUSE_ICONS_READY");
        }
    }
}
