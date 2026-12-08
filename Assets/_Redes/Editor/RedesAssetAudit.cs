using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>Audit tool: lists renderers whose material shader is missing or unsupported (they render magenta). Run with -executeMethod Redes.EditorTools.RedesAssetAudit.ListBrokenMaterials</summary>
    public static class RedesAssetAudit
    {
        public static void ListBrokenMaterials()
        {
            EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
            var seen = new HashSet<string>();
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Inspect(renderer, seen);

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Redes", "Assets/Prefabs" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    Inspect(renderer, seen);
            }
        }

        private static void Inspect(Renderer renderer, HashSet<string> seen)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null)
                {
                    Log(seen, $"NULL material on {PathOf(renderer.transform)} ({renderer.GetType().Name}) enabled={renderer.enabled} scene={renderer.gameObject.scene.name}");
                    continue;
                }

                bool broken = material.shader == null || !material.shader.isSupported || material.shader.name.Contains("InternalErrorShader");
                if (broken) Log(seen, $"BROKEN {AssetDatabase.GetAssetPath(material)} shader={material.shader?.name} on {renderer.name}");
            }
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }

        private static void Log(HashSet<string> seen, string message)
        {
            if (seen.Add(message)) Debug.Log("[REDES][DIAG] " + message);
        }
    }
}
