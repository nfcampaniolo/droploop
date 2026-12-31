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
            // lo stesso registrato in Firebase: dopo la pubblicazione non si cambia
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.ggg.droploop");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.ggg.droploop");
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

#if CATENA_FIREBASE
        /// <summary>Scarica le librerie Android di Firebase con l'External Dependency Manager (caricato a parte dall'SDK: si chiama per nome).</summary>
        static void ResolveFirebase()
        {
            System.Type t = null;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) t = t ?? a.GetType("GooglePlayServices.PlayServicesResolver");
            var m = t == null ? null : t.GetMethod("ResolveSync", new[] { typeof(bool) });
            if (m == null) throw new BuildFailedException("External Dependency Manager non trovato: reimporta l'SDK Firebase");
            if (!(bool)m.Invoke(null, new object[] { false })) throw new BuildFailedException("Librerie Android di Firebase non scaricate");
            AssetDatabase.Refresh();
        }
#endif

        [MenuItem("DropLooP/Build Android (APK di prova)")]
        public static void BuildAndroid()
        {
            Prepare();
#if CATENA_FIREBASE
            ResolveFirebase();
#endif
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/droploop.apk", BuildTarget.Android, BuildOptions.Development);
            Debug.Log("Build Android: " + report.summary.result);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
