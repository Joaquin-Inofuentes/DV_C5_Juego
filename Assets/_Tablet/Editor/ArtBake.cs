using System.IO;
using System.Reflection;
using Redes.Core;
using Redes.Maps;
using Redes.Views;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Dibuja con el propio juego las miniaturas del selector de nivel y el fondo del menu.
/// Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod ArtBake.Bake   (sin -nographics)
/// </summary>
public static class ArtBake
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static void Bake()
    {
        EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
        Directory.CreateDirectory("Assets/_Tablet/Resources/Thumbs");
        var camera = new GameObject("Bake").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.farClipPlane = 200f;

        for (int i = 0; i < MapDefs.Count; i++)
        {
            MapDirector map = Build((MapId)i);
            Vector3 center = MapDefs.Center((MapId)i);
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            camera.fieldOfView = i == 0 ? 36f : 40f;
            camera.transform.position = center + new Vector3(0f, i == 0 ? 34f : 38f, i == 0 ? -20f : -23f);
            camera.transform.LookAt(center + new Vector3(0f, 0f, -1f));
            string path = $"Assets/_Tablet/Resources/Thumbs/map{i}.jpg";
            File.WriteAllBytes(path, Render(camera, 384, 216).EncodeToJPG(88));
            Object.DestroyImmediate(map.gameObject);
        }

        Menu(camera);
        AssetDatabase.Refresh();
        for (int i = 0; i < MapDefs.Count; i++)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath($"Assets/_Tablet/Resources/Thumbs/map{i}.jpg");
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            var web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 512;
            web.format = TextureImporterFormat.RGB16;
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
        }
        Debug.Log("[ART] listo");
    }

    private static MapDirector Build(MapId id)
    {
        var map = new GameObject("BakeMap").AddComponent<MapDirector>();
        typeof(MapDirector).GetProperty("Id").SetValue(map, id);
        typeof(MapDirector).GetField("_center", Any).SetValue(map, MapDefs.Center(id));
        typeof(MapDirector).GetMethod("Build", Any).Invoke(map, null);
        var train = (Transform)typeof(MapDirector).GetField("_train", Any).GetValue(map);
        if (train != null)
        {
            train.gameObject.SetActive(true);
            train.position = MapDefs.Center(id) + new Vector3(4f, 0f, 0f);
        }
        return map;
    }

    // Los dos soldados del juego enfrentados sobre la fragua, con los bordes libres para el titulo y los botones.
    private static void Menu(Camera camera)
    {
        MapDirector map = Build(MapId.LavaForge);
        Vector3 center = MapDefs.Center(MapId.LavaForge);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Redes/Prefabs/Player/Player.prefab");
        var clip = System.Array.Find(AssetDatabase.LoadAllAssetsAtPath("Assets/_Redes/Art/Models/ToonSoldier/animation/assault_combat_shoot.FBX"),
            o => o is AnimationClip && !o.name.StartsWith("__preview")) as AnimationClip;

        for (int side = -1; side <= 1; side += 2)
        {
            var soldier = Object.Instantiate(prefab, center + new Vector3(side * 5.1f, 0f, -8f), Quaternion.Euler(0f, side > 0 ? 250f : 110f, 0f));
            soldier.GetComponent<TeamVisual>()?.Apply(side < 0 ? PlayerTeam.Blue : PlayerTeam.Red);
            var animator = soldier.GetComponentInChildren<Animator>();
            if (clip != null && animator != null) clip.SampleAnimation(animator.gameObject, clip.length * 0.3f);
        }

        var flashes = new MeshKit();
        for (int i = 0; i < 7; i++)
        {
            float x = -2.6f + i * 0.85f;
            flashes.Box(center + new Vector3(x, 2f + (i % 3) * 0.35f, -8f + (i % 2) * 0.5f), new Vector3(0.45f, 0.06f, 0.06f), Color.white);
        }
        flashes.Build("Tracers", map.transform, MeshKit.Glow(new Color(1f, 0.85f, 0.3f)));

        camera.backgroundColor = new Color(0.12f, 0.07f, 0.09f);
        camera.fieldOfView = 38f;
        camera.transform.position = center + new Vector3(0f, 5.2f, -20f);
        camera.transform.LookAt(center + new Vector3(0f, 1.9f, -7f));
        File.WriteAllBytes("Respaldo/menu_render.png", Render(camera, 1344, 768).EncodeToPNG());
    }

    private static Texture2D Render(Camera camera, int width, int height)
    {
        var target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        camera.targetTexture = null;
        RenderTexture.active = null;
        target.Release();
        return image;
    }
}
