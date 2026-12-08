using UnityEditor;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>After removing legacy content: keep only the shipped scenes in Build Settings and refresh Fusion's prefab table.</summary>
    public static class RedesCleanupFinalize
    {
        public static void Run()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
            var deathPanel = GameObject.Find("DeathScreenPanel");
            if (deathPanel != null) Object.DestroyImmediate(deathPanel);
            int removed = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            Debug.Log($"[REDES][TEST] removed {removed} missing-script components");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/_Redes/Scenes/Game.unity", true)
            };
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssets();
            Debug.Log("[REDES][TEST] Cleanup finalized: build settings and Fusion prefab table updated");
        }
    }
}
