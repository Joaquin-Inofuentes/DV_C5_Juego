using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Redes.Combat;
using Redes.Controllers;
using Redes.Views;

namespace Redes.EditorTools
{
    /// <summary>One-shot, idempotent scene setup: match timer donut, damage flash, particle material and destructible props.</summary>
    public static class RedesMatchSetup
    {
        private const string ScenePath = "Assets/_Redes/Scenes/Game.unity";
        private const string RingPath = "Assets/_Redes/Art/UI/UI_Ring.png";
        private const string PanelPath = "Assets/_Redes/Art/UI/UI_Panel.png";
        private const string ParticleMaterialPath = "Assets/_Redes/Art/Materials/M_Particle.mat";
        private const string CratePrefabPath = "Assets/_Redes/Prefabs/Environment/Obstacle_Crate.prefab";
        private const string BreakSoundPath = "Assets/_Redes/Art/Audio/Sfx/Bomb.mp3";
        private const int CrateCount = 6;

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Material particle = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
            AudioClip breakSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BreakSoundPath);

            AssignParticleMaterial(particle);
            PrepareCratePrefab(breakSound);
            BuildTimer();
            BuildDamageFlash();
            MakeBuildingsDestructible(breakSound);
            PlaceCrates();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[REDES][TEST] Match setup applied: timer, damage flash, particle material, destructible props");
        }

        private static void AssignParticleMaterial(Material particle)
        {
            var vfx = Object.FindFirstObjectByType<VFXManager>();
            var so = new SerializedObject(vfx);
            so.FindProperty("_particleMaterial").objectReferenceValue = particle;
            so.ApplyModifiedProperties();
        }

        private static void PrepareCratePrefab(AudioClip breakSound)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(CratePrefabPath);
            if (root.GetComponent<DestructibleProp>() == null) root.AddComponent<DestructibleProp>();
            if (root.GetComponent<ObstacleHitFeedback>() == null) root.AddComponent<ObstacleHitFeedback>();

            var so = new SerializedObject(root.GetComponent<DestructibleProp>());
            so.FindProperty("_breakSound").objectReferenceValue = breakSound;
            so.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(root, CratePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void BuildTimer()
        {
            var canvas = GameObject.Find("Canvas_Main");
            Transform existing = canvas.transform.Find("MatchTimer");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            Sprite ring = AssetDatabase.LoadAssetAtPath<Sprite>(RingPath);
            Font font = Object.FindFirstObjectByType<ResultView>().GetComponentInChildren<Text>(true).font;

            var root = NewUi("MatchTimer", canvas.transform);
            Anchor(root, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(170f, 170f));

            var track = NewUi("Track", root.transform).AddComponent<Image>();
            Stretch(track.rectTransform);
            track.sprite = ring;
            track.color = new Color(1f, 1f, 1f, 0.18f);
            track.raycastTarget = false;

            var fill = NewUi("Fill", root.transform).AddComponent<Image>();
            Stretch(fill.rectTransform);
            fill.sprite = ring;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;

            Text seconds = NewText("Seconds", root.transform, font, 54, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(seconds.rectTransform);

            Text caption = NewText("Caption", root.transform, font, 20, FontStyle.Bold, TextAnchor.UpperCenter);
            Anchor(caption.gameObject, new Vector2(0.5f, 0f), new Vector2(0f, -8f), new Vector2(360f, 30f), new Vector2(0.5f, 1f));

            var view = root.AddComponent<MatchTimerView>();
            var so = new SerializedObject(view);
            so.FindProperty("_ring").objectReferenceValue = fill;
            so.FindProperty("_secondsText").objectReferenceValue = seconds;
            so.FindProperty("_captionText").objectReferenceValue = caption;
            so.ApplyModifiedProperties();

            var match = Object.FindFirstObjectByType<MatchController>();
            var matchSo = new SerializedObject(match);
            matchSo.FindProperty("_timerView").objectReferenceValue = view;
            matchSo.ApplyModifiedProperties();
        }

        private static void BuildDamageFlash()
        {
            var canvas = GameObject.Find("Canvas_Main");
            Transform existing = canvas.transform.Find("DamageFlash");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var flash = NewUi("DamageFlash", canvas.transform);
            var image = flash.AddComponent<Image>();
            Stretch(image.rectTransform);
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath);
            image.color = new Color(0.85f, 0f, 0f, 0f);
            image.raycastTarget = false;
            flash.AddComponent<DamageFlashView>();
            flash.transform.SetSiblingIndex(0);
        }

        private static void MakeBuildingsDestructible(AudioClip breakSound)
        {
            foreach (var feedback in Object.FindObjectsByType<ObstacleHitFeedback>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform building = feedback.transform.parent;
                if (building == null || !building.name.StartsWith("Building_")) continue;

                var prop = feedback.GetComponent<DestructibleProp>() ?? feedback.gameObject.AddComponent<DestructibleProp>();
                var so = new SerializedObject(prop);
                so.FindProperty("_target").objectReferenceValue = building.gameObject;
                so.FindProperty("_breakSound").objectReferenceValue = breakSound;
                so.ApplyModifiedProperties();
            }
        }

        private static void PlaceCrates()
        {
            var environment = GameObject.Find("_Environment");
            Transform old = environment.transform.Find("_Crates");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var parent = new GameObject("_Crates").transform;
            parent.SetParent(environment.transform, false);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CratePrefabPath);
            var ground = GameObject.Find("Ground");
            Bounds bounds = ground.GetComponentInChildren<Renderer>().bounds;

            var spawns = new List<Vector3>();
            foreach (var spawn in GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (spawn.name.StartsWith("SpawnPoint_")) spawns.Add(spawn.position);

            Physics.SyncTransforms();
            var random = new System.Random(20260607);
            int placed = 0;
            for (int attempt = 0; attempt < 3000 && placed < CrateCount; attempt++)
            {
                float x = Mathf.Lerp(bounds.min.x, bounds.max.x, (float)random.NextDouble() * 0.84f + 0.08f);
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, (float)random.NextDouble() * 0.84f + 0.08f);
                var position = new Vector3(x, bounds.max.y + 0.75f, z);

                if (spawns.Exists(s => Vector3.Distance(new Vector3(s.x, 0, s.z), new Vector3(x, 0, z)) < 4f)) continue;
                if (Physics.CheckBox(position + Vector3.up, new Vector3(1.4f, 0.8f, 1.4f))) continue;

                var crate = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                crate.name = $"Crate_{placed + 1:00}";
                crate.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, random.Next(0, 90), 0f));
                crate.transform.localScale = Vector3.one * 1.5f;
                Physics.SyncTransforms();
                placed++;
            }
            Debug.Log($"[REDES][TEST] Placed {placed} destructible crates");
        }

        private static GameObject NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Text NewText(string name, Transform parent, Font font, int size, FontStyle style, TextAnchor anchor)
        {
            var text = NewUi(name, parent).AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Anchor(GameObject go, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
