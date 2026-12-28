using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LanParty.EditorTools
{
    /// <summary>
    /// Menü „LAN PARTY" und Batch-Einstieg für den Windows- und den Browser-Build.
    /// Kommandozeile: Unity.exe -batchmode -quit -projectPath . -executeMethod LanParty.EditorTools.BuildTool.BuildWindows
    /// Für den Browser genauso mit BuildWeb und -buildTarget WebGL; dafür muss das WebGL-Modul im Unity Hub installiert sein.
    /// </summary>
    public static class BuildTool
    {
        private const string Scene = "Assets/LanParty/Boot.unity";
        private const string Exe = "Build/LanParty/LanParty.exe";
        private const string Web = "Build/Web";
        private const string Notices = "THIRD-PARTY-NOTICES.txt";

        [MenuItem("LAN PARTY/Windows-Build erstellen", priority = 1)]
        public static void BuildFromMenu()
        {
            if (Build(false)) EditorUtility.RevealInFinder(Exe);
        }

        [MenuItem("LAN PARTY/Browser-Build erstellen", priority = 2)]
        public static void BuildWebFromMenu()
        {
            if (Build(true)) EditorUtility.RevealInFinder(Web + "/index.html");
        }

        [MenuItem("LAN PARTY/Startszene öffnen", priority = 20)]
        public static void OpenScene()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scene);
        }

        /// <summary>Für -executeMethod: beendet Unity mit Code 1, wenn der Build scheitert.</summary>
        public static void BuildWindows() => Batch(false);

        /// <summary>Wie <see cref="BuildWindows"/>, nur für den Browser.</summary>
        public static void BuildWeb() => Batch(true);

        private static void Batch(bool web)
        {
            bool ok = Build(web);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build(bool web)
        {
            if (web && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                Debug.LogError("[LAN PARTY] Das WebGL-Modul fehlt: Unity Hub → Installs → Add modules → Web Build Support");
                return false;
            }
            Prepare();
            string version = Argument("-buildVersion");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
            string target = web ? Web : Exe;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = target,
                target = web ? BuildTarget.WebGL : BuildTarget.StandaloneWindows64,
                targetGroup = web ? BuildTargetGroup.WebGL : BuildTargetGroup.Standalone,
                options = web ? BuildOptions.None : BuildOptions.CompressWithLz4HC
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[LAN PARTY] Build fehlgeschlagen: {sum.totalErrors} Fehler");
                return false;
            }
            if (!web) AddExtras(Path.GetDirectoryName(Exe));
            else if (File.Exists(Notices)) File.Copy(Notices, Path.Combine(Web, Notices), true);
            Debug.Log($"[LAN PARTY] Build fertig: {Path.GetFullPath(target)} ({sum.totalSize / 1048576} MB, {sum.totalTime.TotalSeconds:0} s)");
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
            // Gepackt mit Entpacker im Lader: läuft auf jedem Webserver, auch ohne passende Kopfzeilen
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:LanParty";
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;    // im LAN läuft die Seite ohne HTTPS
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
