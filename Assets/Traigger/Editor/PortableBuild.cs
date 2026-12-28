using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Traigger.Editor {
    public static class PortableBuild {
        [MenuItem("Traigger/Compilar Windows x64")]
        public static void Windows()=>Build(BuildTarget.StandaloneWindows64,"Builds/Windows/TraiggerTreehouse.exe");
        [MenuItem("Traigger/Compilar Android ARM64")]
        public static void Android()=>Build(BuildTarget.Android,"Builds/Android/TraiggerTreehouse.apk");

        // El APK es una aplicación de panel. No declarar un visor inmersivo sin proveedor XR.
        static void Build(BuildTarget target,string path){
            if(EditorApplication.isPlaying)throw new Exception("Sal de Play antes de compilar");
            var group=BuildPipeline.GetBuildTargetGroup(target);
            if(!BuildPipeline.IsBuildTargetSupported(group,target))throw new Exception("Falta el módulo "+target);
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool android=target==BuildTarget.Android;
            var platform=android?NamedBuildTarget.Android:NamedBuildTarget.Standalone;
            var previous=PlayerSettings.GetScriptingBackend(platform);
            var appBundle=EditorUserBuildSettings.buildAppBundle;
            var arch=PlayerSettings.Android.targetArchitectures;
            var internet=PlayerSettings.Android.forceInternetPermission;
            var oldId=PlayerSettings.GetApplicationIdentifier(platform);
            try{
                PlayerSettings.SetScriptingBackend(platform,android?ScriptingImplementation.IL2CPP:ScriptingImplementation.Mono2x);
                if(android){
                    EditorUserBuildSettings.buildAppBundle=false;
                    PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                    PlayerSettings.Android.forceInternetPermission=true;
                    PlayerSettings.SetApplicationIdentifier(platform,"com.traigger.treehouse");
                }
                var report=BuildPipeline.BuildPlayer(new[]{IOSBuild.Scene},path,target,BuildOptions.None);
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Error al compilar "+target);
                Debug.Log("TRAIGGER_PORTABLE_PASS "+target+" "+report.summary.totalSize);
            }finally{
                if(android){
                    EditorUserBuildSettings.buildAppBundle=appBundle;
                    PlayerSettings.Android.targetArchitectures=arch;
                    PlayerSettings.Android.forceInternetPermission=internet;
                    if(!string.IsNullOrEmpty(oldId))PlayerSettings.SetApplicationIdentifier(platform,oldId);
                }
                PlayerSettings.SetScriptingBackend(platform,previous);
            }
        }
    }
}
