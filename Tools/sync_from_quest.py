#!/usr/bin/env python3
"""
MrSaber <- QuestSaber: copies the game (code, stages, shaders, demo song) from the Quest project
(read-only there) into this project and adapts it for Unity 2022.3 + PICO 4.
QuestSaber itself is never changed. PICO-only code lives in Assets/PicoPort and Assets/Scripts/PICO
(not touched here), the URP settings, the main scene and Bloomfog (URP 14 render path) stay MrSaber's own.

  python3 Tools/sync_from_quest.py [path to QuestSaber]

- Left out: QuestSaber's Meta platform layer (MetaSeeThrough / MetaHaptics / MetaPerformance / MetaExtras:
  PicoPort has PICO classes with the same names), the Quest editor tools, the Android manifest.
- Unity 6 -> 2022 API names (linearVelocity -> velocity ...).
- PICO values: saber mount of the PICO 4 controller pose, song folders of the official Beat Saber on the PICO,
  storage permission for Android 10.
Every patch must apply exactly once, otherwise the script stops BEFORE writing anything and names it.
Only files whose bytes change are written; line endings and BOMs are kept.
"""
import os, re, shutil, sys

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
QUEST = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(HERE), "QuestSaber")
SRC = os.path.join(QUEST, "Assets")
DST = os.path.join(HERE, "Assets")

# whole folders that mirror QuestSaber (files missing in QuestSaber are removed here)
SYNC_DIRS = ["Scripts/BeatSaber", "ArcViewerEnvironment", "ArcViewerEnvironmentScenes", "BeatSaberAssets",
             "Resources/QuestSaber", "Resources/QuestSaberDemo", "Plugins/EzySlice", "Branding"]
# single files
SYNC_FILES = ["Plugins/Android/SafHelper.java", "Plugins/Android/SafPickActivity.java",
              "Editor/ArcViewerAssetPostprocessor.cs"]
EXCLUDE = ["Scripts/BeatSaber/Platform/MetaExtras.cs", "Scripts/BeatSaber/Platform/MetaHaptics.cs",
           "Scripts/BeatSaber/Platform/MetaPerformance.cs", "Scripts/BeatSaber/Platform/MetaSeeThrough.cs"]
# MrSaber's old copies of what now comes from QuestSaber under a new name
OBSOLETE_DIRS = ["Resources/BeatSaber", "Resources/BeatSaberDemo"]

RENAMES = [
    (r"\.linearVelocity\b", ".velocity"),
    (r"\.linearDamping\b", ".drag"),
    (r"\.angularDamping\b", ".angularDrag"),
    (r"\bPhysicsMaterialCombine\b", "PhysicMaterialCombine"),
    (r"\bPhysicsMaterial\b", "PhysicMaterial"),
    # Unity 2022 has no FindObjectsByType(FindObjectsInactive) overload without the sort mode
    (r"FindObjectsByType<([^>]+)>\(FindObjectsInactive\.(\w+)\)", r"FindObjectsByType<\1>(FindObjectsInactive.\2, FindObjectsSortMode.None)"),
]

B = "Scripts/BeatSaber/"
PATCHES = [
    # MrSaber's older MR template has no SpawnedObjectsManager (nothing to switch off there)
    (B + "Core/GameManager.Rig.cs",
     "                foreach (var som in FindObjectsByType<UnityEngine.XR.Templates.MR.SpawnedObjectsManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))\n"
     "                    som.enabled = false;\n",
     ""),
    (B + "Core/GameConfig.cs",
     "public const OVRManager.FoveatedRenderingLevel FoveationLevel = OVRManager.FoveatedRenderingLevel.Off;",
     "public const int FoveationLevel = 0;   // PICO port: no OVRManager, PicoSeeThrough sets the foveation"),
    # PICO 4: the controller pose differs from the Quest Touch Plus aim pose. Start values = MrSaber's mount
    # (blade 25 deg above the controller's forward axis, root 3 cm back); fine tuning: saber calibration page.
    (B + "Core/GameConfig.cs", "public static float SaberMountPitchUpDeg = 47.7f;",
     "public static float SaberMountPitchUpDeg = 25f;   // PICO port: PICO 4 controller pose"),
    (B + "Core/GameConfig.cs", "public static float SaberMountRollDeg = 1f;",
     "public static float SaberMountRollDeg = 0f;   // PICO port"),
    (B + "Core/GameConfig.cs", "public static Vector3 SaberMountLocalOffset = new Vector3(-0.0071f, -0.0311f, -0.0397f);",
     "public static Vector3 SaberMountLocalOffset = new Vector3(0f, 0f, -0.03f);   // PICO port"),
    (B + "Core/GameConfig.cs", "public static Vector3 SaberAlignOffset = new Vector3(0f, -0.0037f, -0.0034f);",
     "public static Vector3 SaberAlignOffset = Vector3.zero;   // PICO port"),
    # songs of the official Beat Saber (SongCore) and MrSaber's own folder on the PICO - as in MrSaber v1.1
    (B + "Core/GameConfig.cs",
     "                roots.Add(SongsRootPath);\n                roots.Add(ImportedSongsPath);\n",
     "                // PICO port: the official Beat Saber's custom songs and MrSaber's own folder (MrSaber v1.1)\n"
     "                roots.Add(\"/storage/emulated/0/ModData/com.beatgames.beatsaber/Mods/SongCore/CustomLevels\");\n"
     "                roots.Add(\"/storage/emulated/0/ModData/MrSaber/CustomLevels\");\n"
     "                roots.Add(SongsRootPath);\n                roots.Add(ImportedSongsPath);\n"),
    (B + "Platform/SafSongFolder.cs", "public const string VisibleFolderName = \"QuestSaberSongs\";",
     "public const string VisibleFolderName = \"MrSaberSongs\";   // PICO port"),
    # the Java side creates the visible song folder: same name as the C# side above
    ("Plugins/Android/SafHelper.java", "public static final String VISIBLE_FOLDER = \"QuestSaberSongs\";",
     "public static final String VISIBLE_FOLDER = \"MrSaberSongs\";   // PICO port"),
    (B + "Core/ProjectInfo.cs", "public const string DeviceName = \"Meta Quest 3\";",
     "public const string DeviceName = \"PICO 4\";"),
    (B + "Core/ProjectInfo.cs", "public static string BuildStamp => \"QuestSaber \" + Application.version",
     "public static string BuildStamp => \"MrSaber \" + Application.version"),
    # PICO: the floor origin needs the PXR call in addition to the OpenXR one (MrSaber v1.1)
    (B + "Core/GameManager.Room.cs", "                // --- Set mode (OpenXR) ---\n",
     "                // --- Set mode (OpenXR) ---\n"
     "                PicoPlatform.SetFloorOrigin(mustSucceed);   // PICO port: PXR floor origin\n"),
    # Android 10 (PICO 4) has no "All files access": the classic storage permission decides there
    ("Plugins/Android/SafHelper.java",
     "            return android.os.Environment.isExternalStorageManager();\n",
     "            if (android.os.Build.VERSION.SDK_INT < 30) {   // PICO port: Android 10\n"
     "                Activity a = com.unity3d.player.UnityPlayer.currentActivity;\n"
     "                return a != null && a.checkSelfPermission(android.Manifest.permission.READ_EXTERNAL_STORAGE)\n"
     "                        == android.content.pm.PackageManager.PERMISSION_GRANTED;\n"
     "            }\n"
     "            return android.os.Environment.isExternalStorageManager();\n"),
    ("Plugins/Android/SafHelper.java",
     "        if (hasAllFilesAccess()) {\n            return \"\";\n        }\n",
     "        if (hasAllFilesAccess()) {\n            return \"\";\n        }\n"
     "        if (android.os.Build.VERSION.SDK_INT < 30) {   // PICO port: Android 10 asks with the normal dialog\n"
     "            act.requestPermissions(new String[] { android.Manifest.permission.READ_EXTERNAL_STORAGE,\n"
     "                    android.Manifest.permission.WRITE_EXTERNAL_STORAGE }, 4711);\n"
     "            return \"\";\n"
     "        }\n"),
]

def is_excluded(rel):
    r = rel.replace(os.sep, "/")
    return any(r == e or r == e + ".meta" for e in EXCLUDE)

PATCHED = {p for p, _, _ in PATCHES}

def build(rel, plan):
    """Final bytes of one file: QuestSaber's bytes, for code with renames and patches applied.
    Line endings and a BOM of the source are kept, so an unchanged file stays byte-identical."""
    key = rel.replace(os.sep, "/")
    raw = open(os.path.join(SRC, rel), "rb").read()
    if key.endswith(".cs") or key in PATCHED:
        bom = raw.startswith(b"\xef\xbb\xbf")
        text = raw.decode("utf-8-sig")
        crlf = "\r\n" in text
        text = text.replace("\r\n", "\n")
        if key.endswith(".cs"):
            for a, b in RENAMES: text = re.sub(a, b, text)
        plan[key] = [text, crlf, bom]
    else:
        plan[key] = raw

def main():
    if not os.path.isdir(SRC): sys.exit("QuestSaber nicht gefunden: " + SRC)
    # 1) everything is built in memory first ...
    plan = {}
    for d in SYNC_DIRS:
        base = os.path.join(SRC, d)
        if not os.path.isdir(base): continue
        if os.path.exists(base + ".meta"): build(d + ".meta", plan)
        for root, dirs, files in os.walk(base):
            for name in files:
                rel = os.path.relpath(os.path.join(root, name), SRC)
                if not is_excluded(rel): build(rel, plan)
    for f in SYNC_FILES:
        for rel in (f, f + ".meta"):
            if os.path.exists(os.path.join(SRC, rel)): build(rel, plan)
    # 2) ... every patch must fit exactly once - otherwise NOTHING is written (no half-synced state)
    for path, a, b in PATCHES:
        entry = plan.get(path)
        n = entry[0].count(a) if entry else 0
        if n != 1: sys.exit("PATCH passt nicht (%dx), nichts geschrieben: %s :: %s" % (n, path, a.strip()[:70]))
        entry[0] = entry[0].replace(a, b)
    # 3) write only files whose bytes really change (no churn)
    written = 0
    for key, v in plan.items():
        if isinstance(v, list):
            text, crlf, bom = v
            if crlf: text = text.replace("\n", "\r\n")
            v = (b"\xef\xbb\xbf" if bom else b"") + text.encode("utf-8")
        dst = os.path.join(DST, key)
        if os.path.exists(dst) and open(dst, "rb").read() == v: continue
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        open(dst, "wb").write(v); written += 1
    # files that are gone in QuestSaber go away here too (only inside the mirrored folders)
    removed = 0
    for d in SYNC_DIRS:
        base = os.path.join(DST, d)
        if not os.path.isdir(base): continue
        for root, dirs, files in os.walk(base, topdown=False):
            for name in files:
                rel = os.path.relpath(os.path.join(root, name), DST).replace(os.sep, "/")
                if rel in plan or is_excluded(rel): continue
                os.remove(os.path.join(root, name)); removed += 1
            if root != base and not os.listdir(root):
                os.rmdir(root)
                if os.path.exists(root + ".meta"): os.remove(root + ".meta")
    for d in OBSOLETE_DIRS:
        p = os.path.join(DST, d)
        if os.path.isdir(p): shutil.rmtree(p); removed += 1
        if os.path.exists(p + ".meta"): os.remove(p + ".meta")
    # MrSaber is named after the QuestSaber state it was synced from
    ps = open(os.path.join(QUEST, "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8").read()
    ver = re.search(r"^\s*bundleVersion: (\S+)", ps, re.M).group(1)
    code = re.search(r"^\s*AndroidBundleVersionCode: (\d+)", ps, re.M).group(1)
    open(os.path.join(HERE, "Tools", "quest_version.txt"), "w").write(ver + " " + code + "\n")
    print("ok: %d Dateien, %d geschrieben, %d alte entfernt, Stand %s" % (len(plan), written, removed, ver))

main()
