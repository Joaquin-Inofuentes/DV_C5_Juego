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
            var rig = Redes.Art.SoldierRig.Of(soldier);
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
