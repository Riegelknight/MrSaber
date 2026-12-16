using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace QuestSaber.PicoTools
{
    /// <summary>
    /// MrSaber APK build (Unity 2022.3, PICO 4). The game comes from QuestSaber through
    /// Tools/sync_from_quest.py; the XR side (PICO loader, URP asset, main scene) is MrSaber's own. Batch mode:
    ///   Unity.exe -batchmode -quit -buildTarget Android -projectPath . -executeMethod QuestSaber.PicoTools.MrSaberBuild.BuildFromCommandLine
    /// Output: Builds/MrSaber-&lt;QuestSaber version&gt;.apk (only the newest APK stays in Builds/).
    /// </summary>
    public static class MrSaberBuild
    {
        const string BuildsDir = "Builds";
        const string MainScene = "Assets/Scenes/SampleScene.unity";
        const string StageScenes = "Assets/ArcViewerEnvironmentScenes";
        static string ApkPath => BuildsDir + "/MrSaber-" + PlayerSettings.bundleVersion + ".apk";

        [MenuItem("MrSaber/APK bauen")]
        public static void BuildFromMenu() { Build(); }

        public static void BuildFromCommandLine()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (Exception e) { Debug.LogError("[MrSaber] " + e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            ApplyAppIcon();

            // Main scene + every stage (EnvironmentDirector loads the stages by name: they must be in the build).
            var scenes = new[] { MainScene }
                .Concat(Directory.GetFiles(StageScenes, "*.unity").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
                .ToArray();
            EditorBuildSettings.scenes = scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();

            // Named after the QuestSaber state the code was synced from (Tools/quest_version.txt, written by the
            // sync): apk8 on both headsets. Another PICO build of the same state: apk8.1, .2, ...
            // versionCode = quest code * 100 + n, so every build installs over the previous one.
            string questVer = "apk0"; int questCode = 0;
            try
            {
                var parts = File.ReadAllText("Tools/quest_version.txt").Trim().Split(' ');
                questVer = parts[0]; questCode = int.Parse(parts[1]);
            }
            catch (Exception e) { Debug.LogWarning("[MrSaber] Tools/quest_version.txt fehlt (erst syncen): " + e.Message); }
            int prev = PlayerSettings.Android.bundleVersionCode;
            int n = prev / 100 == questCode ? prev % 100 + 1 : 0;
            int code = questCode * 100 + n;
            if (code <= prev) code = prev + 1;
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.bundleVersion = n == 0 ? questVer : questVer + "." + n;
            AssetDatabase.SaveAssets();

            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory(BuildsDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = ApkPath,
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
            });
            bool ok = report.summary.result == BuildResult.Succeeded && File.Exists(ApkPath);
            if (!ok) { Debug.LogError("[MrSaber] Build fehlgeschlagen: " + report.summary.result + " (" + report.summary.totalErrors + " Fehler)"); return false; }
            Debug.Log("[MrSaber] APK gebaut: " + Path.GetFullPath(ApkPath) + " (" + new FileInfo(ApkPath).Length / (1024 * 1024) + " MB, versionCode " + code + ")");
            foreach (var f in Directory.GetFiles(BuildsDir, "*.apk"))
                if (Path.GetFullPath(f) != Path.GetFullPath(ApkPath)) File.Delete(f);
            if (System.Environment.GetEnvironmentVariable("MRSABER_NO_PUSH") != "1") Push(Path.GetFullPath(ApkPath));
            return true;
        }

        /// <summary>The shared app icon (Assets/Branding/AppIcon.png, same for QuestSaber and MrSaber) in every
        /// Android icon slot: Android ignores the default icon once its own slots exist, which kept Unity's icon.</summary>
        private static void ApplyAppIcon()
        {
            const string path = "Assets/Branding/AppIcon.png";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[MrSaber] App-Icon fehlt: " + path); return; }
            if (imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed)
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/AppIconForeground.png");
            if (icon == null) return;
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var ic in icons)
                    if (ic.maxLayerCount > 1) ic.SetTextures(icon, fg != null ? fg : icon);   // adaptive: background + empty foreground
                    else ic.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
        }

        /// <summary>Copies the APK into the Download folder of a USB-connected PICO (MTP, no ADB). None connected is fine.</summary>
        static void Push(string apk)
        {
            string script = Path.GetFullPath("Tools/PushApkToPico.ps1");
            if (Application.platform != RuntimePlatform.WindowsEditor || !File.Exists(script)) return;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -ApkPath \"" + apk + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (var p = new System.Diagnostics.Process { StartInfo = psi })
                {
                    // read asynchronously so the timeout really works (a hung MTP copy cannot block the build)
                    var sb = new System.Text.StringBuilder();
                    p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit(15 * 60 * 1000))
                    {
                        try { p.Kill(); } catch { }
                        Debug.LogWarning("[MrSaber] APK auf PICO kopieren: Zeitlimit (15 min) überschritten.");
                        return;
                    }
                    p.WaitForExit();
                    Debug.Log("[MrSaber] APK auf PICO kopieren (exit " + p.ExitCode + "):\n" + sb);
                }
            }
            catch (Exception e) { Debug.LogWarning("[MrSaber] Push auf PICO übersprungen: " + e.Message); }
        }
    }
}
