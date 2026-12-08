using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Redes.Combat;
using Redes.Core;
using Redes.Player;
using Redes.Views;

namespace Redes.EditorTools
{
    /// <summary>One-shot setup: team visuals on the player prefab, fast bullets, readable meshes for fracturing.</summary>
    public static class RedesGameplaySetup
    {
        private const string PlayerPrefabPath = "Assets/_Redes/Prefabs/Player/Player.prefab";
        private const string BulletPrefabPath = "Assets/_Redes/Prefabs/Player/Bullet.prefab";
        private const string CratePrefabPath = "Assets/_Redes/Prefabs/Environment/Obstacle_Crate.prefab";
        private const string RingPath = "Assets/_Redes/Art/UI/UI_Ring.png";

        public static void Apply()
        {
            SetupPlayerPrefab();
            SetupBulletPrefab();
            MakeMeshesReadable();
            Debug.Log("[REDES][TEST] Gameplay setup applied");
        }

        private static void SetupPlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            var visual = root.GetComponent<TeamVisual>() ?? root.AddComponent<TeamVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("_ringSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(RingPath);
            so.ApplyModifiedProperties();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void SetupBulletPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BulletPrefabPath);
            var projectile = root.GetComponent<Projectile>();
            var so = new SerializedObject(projectile);
            so.FindProperty("_speed").floatValue = GameConstants.BULLET_SPEED;
            so.ApplyModifiedProperties();
            PrefabUtility.SaveAsPrefabAsset(root, BulletPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void MakeMeshesReadable()
        {
            var paths = new HashSet<string>();
            GameObject crate = PrefabUtility.LoadPrefabContents(CratePrefabPath);
            Collect(crate, paths);
            PrefabUtility.UnloadPrefabContents(crate);

            EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity", OpenSceneMode.Single);
            foreach (var prop in Object.FindObjectsByType<DestructibleProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(prop);
                var target = so.FindProperty("_target").objectReferenceValue as GameObject;
                Collect(target != null ? target : prop.gameObject, paths);
            }

            foreach (string path in paths)
            {
                if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    Debug.Log($"[REDES][TEST] mesh made readable: {path}");
                }
            }
        }

        private static void Collect(GameObject root, HashSet<string> paths)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
                if (!string.IsNullOrEmpty(path)) paths.Add(path);
            }
        }
    }
}
