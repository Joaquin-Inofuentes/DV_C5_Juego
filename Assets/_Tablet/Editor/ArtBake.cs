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

        // Todos los mapas vistos desde arriba, sin perspectiva: la miniatura es el plano real.
        camera.orthographic = true;
        for (int n = 0; n < MapDefs.Choices; n++)
        {
            int i = MapDefs.Choice(n);
            MapDirector map = Build((MapId)i);
            Vector3 center = MapDefs.Center((MapId)i);
            Redes.Maps.Weather.Create(map, center);
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            camera.orthographicSize = i == 0 ? 16.5f : 17f;
            camera.transform.SetPositionAndRotation(center + new Vector3(0f, 60f, i == 0 ? 3f : 0f), Quaternion.Euler(90f, 0f, 0f));
            File.WriteAllBytes($"Assets/_Tablet/Resources/Thumbs/map{i}.jpg", Render(camera, 256, 192).EncodeToJPG(86));
            Object.DestroyImmediate(map.gameObject);
        }
        camera.orthographic = false;

        Menu(camera);
        AssetDatabase.Refresh();
        for (int n = 0; n < MapDefs.Choices; n++) Import($"Assets/_Tablet/Resources/Thumbs/map{MapDefs.Choice(n)}.jpg", 256, TextureImporterFormat.RGB16);
        for (int i = 0; i < 9; i++) Import($"Assets/_Tablet/Resources/ModeIcons/mode{i}.png", 256, TextureImporterFormat.RGBA32);
        Debug.Log("[ART] listo");
    }

    private static void Import(string path, int size, TextureImporterFormat format)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) return;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        var web = importer.GetPlatformTextureSettings("WebGL");
        web.overridden = true;
        web.maxTextureSize = size;
        web.format = format;
        importer.SetPlatformTextureSettings(web);
        importer.SaveAndReimport();
    }

    private static MapDirector Build(MapId id)
    {
        var map = new GameObject("BakeMap").AddComponent<MapDirector>();
        typeof(MapDirector).GetProperty("Id").SetValue(map, id);
        typeof(MapDirector).GetField("_center", Any).SetValue(map, MapDefs.Center(id));
        Redes.Art.LightRig.Day();
        typeof(MapDirector).GetMethod("Build", Any).Invoke(map, null);
        MapProps.Build(map, MapDefs.Center(id), new System.Collections.Generic.List<MapProp>());
        var train = (Transform)typeof(MapDirector).GetField("_train", Any).GetValue(map);
        if (train != null)
        {
            train.gameObject.SetActive(true);
            train.position = MapDefs.Center(id) + new Vector3(4f, 0f, 0f);
        }
        return map;
    }

    // Dos equipos frente a frente en el campo, con globos y honguitos; los bordes quedan libres para el titulo y los botones.
    private static void Menu(Camera camera)
    {
        MapDirector map = Build(MapId.Fields);
        Vector3 center = MapDefs.Center(MapId.Fields);
        for (int i = 0; i < 4; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            var soldier = new GameObject("soldier");
            soldier.transform.SetPositionAndRotation(center + new Vector3(side * (i < 2 ? 4.6f : 7.4f), 0f, i < 2 ? -8f : -5.5f), Quaternion.Euler(0f, side > 0 ? 232f : 128f, 0f));
            var rig = Redes.Art.SoldierAnimators.Of(soldier);
            rig.Dress(side > 0, i);
            rig.Animate(0.03f);
            if (i >= 2) for (int f = 0; f < 14; f++) rig.Animate(0.03f, soldier.transform.forward * 7f);
        }

        camera.backgroundColor = new Color(0.55f, 0.58f, 0.88f);
        camera.fieldOfView = 38f;
        camera.nearClipPlane = 10.5f;   // sin lo que quede pegado a la camara
        camera.transform.position = center + new Vector3(0f, 5.6f, -20f);
        camera.transform.LookAt(center + new Vector3(0f, 1.9f, -7f));
        File.WriteAllBytes("Assets/_Redes/Art/UI/UI_MenuBackground.png", Render(camera, 1344, 768).EncodeToPNG());
        Object.DestroyImmediate(map.gameObject);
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
