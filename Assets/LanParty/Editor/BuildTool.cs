using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LanParty.EditorTools
{
    /// <summary>
    /// Menü „LAN PARTY" und Batch-Einstieg für den Windows-Build.
    /// Kommandozeile: Unity.exe -batchmode -quit -projectPath . -executeMethod LanParty.EditorTools.BuildTool.BuildWindows
    /// </summary>
    public static class BuildTool
    {
        private const string Scene = "Assets/LanParty/Boot.unity";
        private const string Exe = "Build/LanParty/LanParty.exe";
        private const string Notices = "THIRD-PARTY-NOTICES.txt";

        [MenuItem("LAN PARTY/Windows-Build erstellen", priority = 1)]
        public static void BuildFromMenu()
        {
            if (Build()) EditorUtility.RevealInFinder(Exe);
        }

        [MenuItem("LAN PARTY/Startszene öffnen", priority = 20)]
        public static void OpenScene()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scene);
        }

        /// <summary>Für -executeMethod: beendet Unity mit Code 1, wenn der Build scheitert.</summary>
        public static void BuildWindows()
        {
            bool ok = Build();
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build()
        {
            Prepare();
            string version = Argument("-buildVersion");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
            Directory.CreateDirectory(Path.GetDirectoryName(Exe));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Exe,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.CompressWithLz4HC
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[LAN PARTY] Build fehlgeschlagen: {sum.totalErrors} Fehler");
                return false;
            }
            AddExtras(Path.GetDirectoryName(Exe));
            Debug.Log($"[LAN PARTY] Build fertig: {Path.GetFullPath(Exe)} ({sum.totalSize / 1048576} MB, {sum.totalTime.TotalSeconds:0} s)");
            return true;
        }

        private static string Argument(string name)
        {
            string[] all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        /// <summary>Startdatei für den Dedicated Server und die Lizenztexte neben die EXE legen.</summary>
        private static void AddExtras(string folder)
        {
            string[] start =
            {
                "@echo off",
                "rem Port, Anzahl der Raeume (1-8) und Name lassen sich hier anpassen.",
                "rem Beenden mit Strg+C oder durch Schliessen dieses Fensters. Das Protokoll steht auch in Server.log.",
                "set PORT=27750",
                "set ROOMS=4",
                "set NAME=%COMPUTERNAME%",
                "title LAN PARTY Server",
                "\"%~dp0LanParty.exe\" -batchmode -nographics -dedicated -port %PORT% -rooms %ROOMS% -servername \"%NAME%\" -logFile \"%~dp0Server.log\"",
                "pause",
                ""
            };
            File.WriteAllText(Path.Combine(folder, "Dedicated Server starten.bat"), string.Join("\r\n", start));
            if (File.Exists(Notices)) File.Copy(Notices, Path.Combine(folder, Notices), true);
        }

        /// <summary>Einstellungen, ohne die das Spiel falsch aussieht oder im Hintergrund einschläft.</summary>
        private static void Prepare()
        {
            PlayerSettings.companyName = "LAN PARTY";
            PlayerSettings.productName = "LAN PARTY";
            PlayerSettings.colorSpace = ColorSpace.Gamma;    // die Shader rechnen selbst linear und wandeln am Ende um
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LanParty/Icon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>Importeinstellungen für die erzeugten Klänge: Musik bleibt komprimiert im Speicher, Effekte liegen entpackt bereit.</summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/LanParty/Resources/", StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            bool music = assetPath.Contains("/Music/");
            s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = 0.7f;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = false;
        }

        private void OnPreprocessTexture()
        {
            if (assetPath != "Assets/LanParty/Icon.png") return;
            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
