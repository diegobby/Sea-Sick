#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Turns the files in Assets/_Project/Audio into named sounds automatically.
//
//   Audio/SFX/Fishing/fish_caught.wav          -> "fish_caught"
//   Audio/SFX/Player/footstep_grass_01.wav     -> "footstep_grass" (variation 1)
//   Audio/SFX/Player/footstep_grass_02.wav     -> "footstep_grass" (variation 2)
//   Audio/Music/music_home.ogg                 -> "music_home"  (Music category, loops)
//
// The first folder under Audio decides the category: SFX, Music, Ambience, UI, Voice.
// Runs by itself whenever audio is added/removed/renamed in that folder,
// and from the menu: Sea Sick > Audio > Rebuild Sound Library.
// Also writes SoundIds.cs so code can use SoundIds.FishCaught (no typos).
public static class SoundLibraryBuilder
{
    public const string AudioRoot = "Assets/_Project/Audio";
    const string LibraryFolder = AudioRoot + "/Resources";
    const string LibraryPath = LibraryFolder + "/SoundLibrary.asset";
    const string IdsPath = "Assets/_Project/Scripts/Audio/SoundIds.cs";

    static readonly string[] AudioExtensions = { ".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac" };
    static readonly Regex VariantSuffix = new Regex(@"[_\- ]?\d+$");

    public static bool IsAudioInRoot(string path) =>
        path.Replace('\\', '/').StartsWith(AudioRoot + "/") &&
        AudioExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static SoundCategory CategoryFor(string assetPath)
    {
        string rel = assetPath.Replace('\\', '/').Substring(AudioRoot.Length).TrimStart('/');
        string top = rel.Contains("/") ? rel.Substring(0, rel.IndexOf('/')) : "";
        switch (top.ToLowerInvariant())
        {
            case "music": return SoundCategory.Music;
            case "ambience": case "ambient": return SoundCategory.Ambience;
            case "ui": return SoundCategory.UI;
            case "voice": case "voices": return SoundCategory.Voice;
            default: return SoundCategory.SFX;
        }
    }

    public static string IdFor(string assetPath)
    {
        string name = Path.GetFileNameWithoutExtension(assetPath).Trim().ToLowerInvariant();
        name = Regex.Replace(name, @"\s+", "_");
        string stripped = VariantSuffix.Replace(name, "");
        return string.IsNullOrEmpty(stripped) ? name : stripped;
    }

    [MenuItem("Sea Sick/Audio/Rebuild Sound Library")]
    public static void RebuildFromMenu()
    {
        CreateFolders();
        int n = Rebuild(logChanges: true);
        EditorUtility.DisplayDialog("Sound Library", $"Sound library has {n} sounds.\n\n{LibraryPath}", "OK");
    }

    [MenuItem("Sea Sick/Audio/Create Audio Folders")]
    public static void CreateFolders()
    {
        Ensure("Assets/_Project");
        Ensure(AudioRoot);
        foreach (var f in new[] { "SFX", "Music", "Ambience", "UI", "Voice", "Resources" })
            Ensure(AudioRoot + "/" + f);
        foreach (var f in new[] { "Player", "Fishing", "Combat", "Enemies", "World" })
            Ensure(AudioRoot + "/SFX/" + f);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Sea Sick/Audio/Select Sound Library")]
    static void SelectLibrary()
    {
        var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (lib == null) { Rebuild(true); lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath); }
        Selection.activeObject = lib;
        EditorGUIUtility.PingObject(lib);
    }

    static void Ensure(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Ensure(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static int Rebuild(bool logChanges = false)
    {
        if (!AssetDatabase.IsValidFolder(AudioRoot)) return 0;
        Ensure(LibraryFolder);

        var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }

        // gather clips grouped by id
        var groups = new Dictionary<string, List<(string path, AudioClip clip)>>();
        var categories = new Dictionary<string, SoundCategory>();
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsAudioInRoot(path)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;
            string id = IdFor(path);
            var cat = CategoryFor(path);
            if (categories.TryGetValue(id, out var existingCat) && existingCat != cat)
                Debug.LogWarning($"[Sound] '{id}' exists in two categories ({existingCat} and {cat}). Rename one of the files.");
            categories[id] = cat;
            if (!groups.TryGetValue(id, out var list)) groups[id] = list = new List<(string, AudioClip)>();
            list.Add((path, clip));
        }

        var byId = lib.sounds.Where(s => s != null && !string.IsNullOrEmpty(s.id))
                             .GroupBy(s => s.id.ToLowerInvariant())
                             .ToDictionary(g => g.Key, g => g.First());
        var added = new List<string>();
        var result = new List<SoundEntry>();

        foreach (var kv in groups.OrderBy(k => k.Key))
        {
            var clips = kv.Value.OrderBy(c => c.path).Select(c => c.clip).ToArray();
            if (byId.TryGetValue(kv.Key, out var entry))
            {
                entry.clips = clips;           // keep the tuning, refresh the clips
                entry.category = categories[kv.Key];
                byId.Remove(kv.Key);
            }
            else
            {
                entry = new SoundEntry { id = kv.Key, category = categories[kv.Key], clips = clips, autoGenerated = true };
                entry.ApplyCategoryDefaults();
                added.Add(kv.Key);
            }
            result.Add(entry);
        }

        // keep hand-made entries; drop auto entries whose files are gone
        var removed = new List<string>();
        foreach (var leftover in byId.Values)
        {
            if (leftover.autoGenerated) removed.Add(leftover.id);
            else result.Add(leftover);
        }

        lib.sounds = result;
        lib.BuildLookup();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();

        WriteIds(result);

        if (logChanges || added.Count > 0 || removed.Count > 0)
        {
            var sb = new StringBuilder($"[Sound] Library: {result.Count} sounds.");
            if (added.Count > 0) sb.Append(" New: " + string.Join(", ", added) + ".");
            if (removed.Count > 0) sb.Append(" Removed: " + string.Join(", ", removed) + ".");
            Debug.Log(sb.ToString());
        }
        return result.Count;
    }

    static void WriteIds(List<SoundEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// AUTO-GENERATED by Sea Sick > Audio > Rebuild Sound Library. Don't edit by hand.");
        sb.AppendLine("// Use like: Sound.Play(SoundIds.FishCaught);");
        sb.AppendLine("public static class SoundIds");
        sb.AppendLine("{");
        var used = new HashSet<string>();
        foreach (var e in entries.OrderBy(e => e.id))
        {
            string name = ToIdentifier(e.id);
            if (!used.Add(name)) continue;
            sb.AppendLine($"    public const string {name} = \"{e.id}\";");
        }
        sb.AppendLine("}");
        string text = sb.ToString();

        string full = Path.GetFullPath(IdsPath);
        if (File.Exists(full) && File.ReadAllText(full) == text) return; // unchanged: avoid a recompile
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text);
        AssetDatabase.ImportAsset(IdsPath);
    }

    static string ToIdentifier(string id)
    {
        var parts = Regex.Split(id, @"[^a-zA-Z0-9]+").Where(p => p.Length > 0);
        string name = string.Concat(parts.Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        if (name.Length == 0) name = "Sound";
        if (char.IsDigit(name[0])) name = "_" + name;
        return name;
    }
}

// Rebuild automatically when audio in the folder changes.
class SoundLibraryAutoRebuild : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool touched = imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(SoundLibraryBuilder.IsAudioInRoot);
        if (!touched) return;
        EditorApplication.delayCall -= RebuildLater;
        EditorApplication.delayCall += RebuildLater;
    }

    static void RebuildLater() => SoundLibraryBuilder.Rebuild();
}
#endif
