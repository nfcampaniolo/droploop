using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using Catena4.Game;

namespace Catena4.EditorTools
{
    /// <summary>Menu DropLooP: prepara la scena e le impostazioni, costruisce l'APK di prova.</summary>
    public static class Catena4Setup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("DropLooP/Prepara il progetto")]
        public static void Prepare()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Catena4", typeof(Catena4Bootstrap));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else EditorSceneManager.OpenScene(ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "DropLooP";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            // identificativo provvisorio: va scelto quello definitivo prima di pubblicare
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.nfcampaniolo.droploop");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.nfcampaniolo.droploop");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            Icons();
            // avvio: niente logo, solo il fondo carta
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = UiKit.Bg;
        }

        /// <summary>Icona da Assets/Art: intera per tutti, a due strati (fondo e disegno) dove il telefono la ritaglia.</summary>
        static void Icons()
        {
            Texture2D full = Art("icon"), front = Art("icon_front"), back = Art("icon_back");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var i in icons) if (i.minLayerCount >= 2) i.SetTextures(back, front); else i.SetTextures(full);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static Texture2D Art(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/" + name + ".png");
        }

        [MenuItem("DropLooP/Build Android (APK di prova)")]
        public static void BuildAndroid()
        {
            Prepare();
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/droploop.apk", BuildTarget.Android, BuildOptions.Development);
            Debug.Log("Build Android: " + report.summary.result);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
