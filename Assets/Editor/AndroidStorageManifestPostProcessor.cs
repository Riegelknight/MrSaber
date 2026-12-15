using System.IO;
using UnityEditor.Android;

namespace BeatSaber.EditorTools
{
    /// <summary>
    /// PICO 4 (Android 10) manifest additions for the song folders outside the app sandbox
    /// (the official Beat Saber's SongCore folder, MrSaber's own folder, Download):
    /// read/write storage permission with legacy storage, plus the folder chooser activity of
    /// QuestSaber's SafHelper (Plugins/Android/SafPickActivity.java, synced from QuestSaber).
    /// </summary>
    public sealed class AndroidStorageManifestPostProcessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest))
            {
                manifest = Path.Combine(path, "unityLibrary", "src", "main", "AndroidManifest.xml");
                if (!File.Exists(manifest)) return;
            }

            string xml = File.ReadAllText(manifest);
            foreach (var perm in new[] { "android.permission.READ_EXTERNAL_STORAGE", "android.permission.WRITE_EXTERNAL_STORAGE" })
                if (!xml.Contains("\"" + perm + "\""))
                    xml = xml.Replace("<application", "<uses-permission android:name=\"" + perm + "\" />\n    <application");
            if (!xml.Contains("requestLegacyExternalStorage"))
                xml = xml.Replace("<application", "<application android:requestLegacyExternalStorage=\"true\"");
            if (!xml.Contains("com.questsaber.SafPickActivity") && xml.Contains("</application>"))
                xml = xml.Replace("</application>",
                    "  <activity android:name=\"com.questsaber.SafPickActivity\" android:exported=\"false\" " +
                    "android:theme=\"@android:style/Theme.Translucent.NoTitleBar\" />\n  </application>");
            File.WriteAllText(manifest, xml);
        }
    }
}
