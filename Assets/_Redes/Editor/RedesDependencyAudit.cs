using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>Lists the assets the shipped scene really depends on, grouped by top-level Assets folder, to find unused legacy content.</summary>
    public static class RedesDependencyAudit
    {
        public static void Run()
        {
            var roots = new List<string> { "Assets/_Redes/Scenes/Game.unity" };
            roots.AddRange(Directory.GetFiles("Assets/Resources", "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace(Path.DirectorySeparatorChar, (char)47)));
            roots.AddRange(AssetDatabase.FindAssets("t:NetworkProjectConfigAsset").Select(AssetDatabase.GUIDToAssetPath));
            roots.AddRange(AssetDatabase.FindAssets("t:PhotonAppSettings").Select(AssetDatabase.GUIDToAssetPath));

            var used = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));
            var sb = new StringBuilder("[REDES][TEST] DEPAUDIT\n");
            foreach (string path in used.Where(p => p.StartsWith("Assets/")).OrderBy(p => p))
                sb.AppendLine("USED " + path);
            Debug.Log(sb.ToString());
        }
    }
}
