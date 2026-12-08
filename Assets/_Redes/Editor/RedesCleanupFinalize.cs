using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>Removes scene leftovers of deleted features, including inactive objects that GameObject.Find cannot see.</summary>
    public static class RedesCleanupFinalize
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t != null && t.name == "DeathScreenPanel") Object.DestroyImmediate(t.gameObject);
            }

            int removed = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            Debug.Log($"[REDES][TEST] cleanup: removed {removed} missing-script components");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
