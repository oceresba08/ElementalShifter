using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Read-only: never deletes, moves, or modifies Unity assets.
public static class ModularArenaAudit
{
    private const string Root = "Assets/LoafbrrAssets/ModularArena";
    private static bool InPack(string path) => path.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase);
    private static long Bytes(string path) => File.Exists(path) ? new FileInfo(path).Length : 0L;
    private static string Size(long bytes) => (bytes / 1048576d).ToString("0.00") + " MiB";
    private static bool IsRuntimeOrDoc(string path)
    {
        string name = Path.GetFileName(path);
        string[] parts = path.Split('/');
        return parts.Any(p => p.Equals("Resources", StringComparison.OrdinalIgnoreCase) ||
                              p.Equals("StreamingAssets", StringComparison.OrdinalIgnoreCase)) ||
            name.StartsWith("README", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("COPYING", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("CHANGELOG", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("ATTRIBUTION", StringComparison.OrdinalIgnoreCase) ||
            new[] { ".cs", ".dll", ".asmdef", ".asmref", ".js", ".so", ".dylib" }.Contains(Path.GetExtension(path).ToLowerInvariant());
    }

    [MenuItem("Tools/Elemental Shifter/Audit Modular Arena (Read Only)")]
    public static void Audit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Exit Play Mode before auditing."); return; }
        if (!AssetDatabase.IsValidFolder(Root))
        { Debug.LogError("Folder not found: " + Root + ". Edit Root in ModularArenaAudit.cs if your package is elsewhere."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isDirty || string.IsNullOrEmpty(scene.path))
            { Debug.LogWarning("Save all open scenes before auditing so their references are included."); return; }
        }
        GameObject selected = Selection.activeObject as GameObject;
        string selectedPath = selected == null ? "" : AssetDatabase.GetAssetPath(selected);
        if (selected != null && string.IsNullOrEmpty(selectedPath))
            selectedPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(selected);
        if (string.IsNullOrEmpty(selectedPath))
        { Debug.LogWarning("Select BuildTest_E in the Hierarchy (or its prefab in Project), then run the audit again."); return; }
        // Scan references from ALL project assets outside the imported pack, not just enabled build scenes.
        // Demo scenes inside the pack are intentionally not roots.
        try
        {
            EditorUtility.DisplayProgressBar("Arena dependency audit", "Collecting project references", .2f);
            string[] assets = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && !AssetDatabase.IsValidFolder(p)).ToArray();
            string[] pack = assets.Where(InPack).ToArray();
            var roots = new HashSet<string>(assets.Where(p => !InPack(p)), StringComparer.OrdinalIgnoreCase);
            roots.Add(selectedPath);
            // Preserve explicitly configured build scenes, even if they are inside the pack.
            foreach (var scene in EditorBuildSettings.scenes)
                if (!string.IsNullOrEmpty(scene.path)) roots.Add(scene.path);
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (!string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                    roots.Add(SceneManager.GetSceneAt(i).path);
            foreach (var p in pack.Where(IsRuntimeOrDoc)) roots.Add(p);
            EditorUtility.DisplayProgressBar("Arena dependency audit", "Finding recursive dependencies", .5f);
            var referenced = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true), StringComparer.OrdinalIgnoreCase);
            referenced.UnionWith(roots);
            var keep = pack.Where(referenced.Contains).OrderBy(p => p).ToArray();
            var candidates = pack.Where(p => !referenced.Contains(p)).OrderByDescending(Bytes).ThenBy(p => p).ToArray();
            var report = new StringBuilder();
            report.AppendLine("MODULAR ARENA - READ-ONLY DEPENDENCY AUDIT");
            report.AppendLine("Selected prefab/model: " + selectedPath);
            report.AppendLine("Scope: " + Root);
            report.AppendLine("Imported files: " + pack.Length + " | " + Size(pack.Sum(Bytes)));
            report.AppendLine("KEEP: " + keep.Length + " | " + Size(keep.Sum(Bytes)));
            report.AppendLine("REVIEW FOR REMOVAL: " + candidates.Length + " | " + Size(candidates.Sum(Bytes)));
            report.AppendLine("No assets were changed. Sizes are source asset sizes, not Git or build sizes. Meta files are not included.");
            report.AppendLine("Candidates have no detected serialized dependency from external project assets or selected prefab. Manually check string-based loading, Addressables, custom tools, and future use. Back up before deleting via Unity Project window.");
            report.AppendLine("\n=== REVIEW FOR REMOVAL (largest first) ===");
            foreach (var p in candidates) report.AppendLine(Size(Bytes(p)).PadLeft(15) + "  " + p);
            report.AppendLine("\n=== KEEP ===");
            foreach (var p in keep) report.AppendLine(Size(Bytes(p)).PadLeft(15) + "  " + p);
            string output = Path.Combine(Path.GetTempPath(), "ElementalShifter_ModularArena_Audit.txt");
            File.WriteAllText(output, report.ToString());
            Debug.Log("[ARENA AUDIT] Keep " + keep.Length + " files (" + Size(keep.Sum(Bytes)) + "). Review " + candidates.Length + " files (" + Size(candidates.Sum(Bytes)) + "). Report: " + output);
            EditorUtility.RevealInFinder(output);
        }
        catch (Exception e) { Debug.LogError("Arena audit failed: " + e); }
        finally { EditorUtility.ClearProgressBar(); }
    }
}
