using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class TabletBuild
{
    // Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod TabletBuild.Build [-testbot]
    public static void Build()
    {
        bool bot = Environment.GetCommandLineArgs().Contains("-testbot");
        ExtractModelMaterials();
        OptimizeAssets();
        ReplaceBuiltinMaterials();
        MergeMaterials();
        MarkStatic();
        EnsureMapMaterial();
        ConfigurePlayer(bot);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Redes/Scenes/Game.unity" },
            locationPathName = bot ? "Builds/WebGL_Test" : "Builds/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        Debug.Log($"[TABLET] build {report.summary.result} size={report.summary.totalSize} errors={report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Los mapas armados por codigo cargan este material desde Resources (asi el shader entra en el build).
    private static void EnsureMapMaterial()
    {
        const string path = "Assets/_Tablet/Resources/MapSolid.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        System.IO.Directory.CreateDirectory("Assets/_Tablet/Resources");
        AssetDatabase.Refresh();
        AssetDatabase.CreateAsset(new Material(Shader.Find("Tablet/VertexColor")), path);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigurePlayer(bool bot)
    {
        PlayerSettings.colorSpace = ColorSpace.Gamma;                       // WebGL1 no admite Linear
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES2 }); // WebGL1: la tablet no tiene WebGL2
        PlayerSettings.WebGL.template = "PROJECT:Tablet";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // el servidor LAN comprime
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
        PlayerSettings.WebGL.initialMemorySize = 128;
        PlayerSettings.WebGL.maximumMemorySize = 512;
        PlayerSettings.stripEngineCode = true;
        var batching = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        batching?.Invoke(null, new object[] { BuildTarget.WebGL, 0, 0 });   // sin batching de Unity: la ciudad la une CityMeshMerger
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTargetWebGL, ManagedStrippingLevel.Low); // Fusion usa reflexion
        // El codigo compilado mas chico: es lo que mas pesa en la descarga inicial.
        var settings = Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions");
        var optimization = settings?.GetProperty("codeOptimization");
        optimization?.SetValue(null, Enum.Parse(optimization.PropertyType, "DiskSizeLTO"));
        Debug.Log($"[TABLET] codigo: {optimization?.GetValue(null)}");
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTargetWebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTargetWebGL,
            string.Join(";", PlayerSettings.GetScriptingDefineSymbols(NamedBuildTargetWebGL).Split(';')
                .Where(d => d != "REDES_AUTOTEST").Concat(bot ? new[] { "REDES_AUTOTEST" } : Array.Empty<string>())));
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.WebGL.debugSymbolMode = Environment.GetCommandLineArgs().Contains("-symbols")
            ? WebGLDebugSymbolMode.Embedded : WebGLDebugSymbolMode.Off;
    }

    private static UnityEditor.Build.NamedBuildTarget NamedBuildTargetWebGL => UnityEditor.Build.NamedBuildTarget.WebGL;

    private static string[] SceneDependencies() =>
        AssetDatabase.GetDependencies("Assets/_Redes/Scenes/Game.unity", true)
            .Concat(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Redes", "Assets/Photon/Fusion/Resources" }).Select(AssetDatabase.GUIDToAssetPath))
            .Distinct().ToArray();

    // Los materiales embebidos en los FBX no se pueden editar: se extraen a archivos.
    private static void ExtractModelMaterials()
    {
        foreach (var path in SceneDependencies())
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter)) continue;
            var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
            if (embedded.Length == 0) continue;
            System.IO.Directory.CreateDirectory("Assets/_Tablet/Extracted");
            AssetDatabase.Refresh();
            foreach (var m in embedded)
            {
                var error = AssetDatabase.ExtractAsset(m, AssetDatabase.GenerateUniqueAssetPath($"Assets/_Tablet/Extracted/{m.name}.mat"));
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"[TABLET] extract {path}: {error}");
            }
            AssetDatabase.WriteImportSettingsIfDirty(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }

    // Default-Material de Unity (primitivas) usa Standard: se cambia por uno propio en prefabs y escena.
    private static void ReplaceBuiltinMaterials()
    {
        const string fallbackPath = "Assets/_Tablet/TabletDefault.mat";
        var fallback = AssetDatabase.LoadAssetAtPath<Material>(fallbackPath);
        if (fallback == null) { fallback = new Material(Shader.Find("Tablet/VertexLit")); AssetDatabase.CreateAsset(fallback, fallbackPath); }

        bool Fix(GameObject root)
        {
            bool changed = false;
            foreach (var audio in root.GetComponentsInChildren<AudioSource>(true))
                if (audio.spatialBlend > 0f) { audio.spatialBlend = 0f; audio.dopplerLevel = 0f; changed = true; }  // sin audio 3D
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].shader.name == "Standard" && !AssetDatabase.GetAssetPath(mats[i]).StartsWith("Assets/"))
                    { mats[i] = fallback; changed = true; }
                r.sharedMaterials = mats;
            }
            return changed;
        }

        foreach (var path in SceneDependencies().Where(d => d.EndsWith(".prefab")))
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            if (Fix(root)) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
        bool dirty = false;
        foreach (var go in scene.GetRootGameObjects()) dirty |= Fix(go);
        if (dirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

        foreach (var path in SceneDependencies())
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                if (m.shader.name.StartsWith("Standard")) Debug.Log($"[TABLET] queda Standard: {path} :: {m.name} queue={m.renderQueue}");
    }

    // La ciudad son cientos de objetos sueltos: batching estatico para bajar draw calls (lo destructible queda fuera).
    private static void MarkStatic()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
        int marked = 0, total = 0;
        foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
        {
            total++;
            if (r.GetComponentsInParent<Component>(true).Any(c => c != null && (c is Rigidbody || c is Animator
                || c.GetType().Name.Contains("Destructible") || c.GetType().Name == "NetworkObject"))) continue;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.BatchingStatic);
            marked++;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        Debug.Log($"[TABLET] static={marked}/{total}");
    }

    // El pack trae cientos de materiales repetidos (misma textura y color). Sin unificarlos el batching no junta nada.
    private static void MergeMaterials()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
        var canon = new System.Collections.Generic.Dictionary<string, Material>();
        var used = new System.Collections.Generic.HashSet<Material>();
        int renderers = 0;
        foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || !m.shader.name.StartsWith("Tablet/")) continue;
                used.Add(m);
                var tex = m.mainTexture;
                string key = $"{m.shader.name}|{(tex ? AssetDatabase.GetAssetPath(tex) : "-")}|{(ColorUtility.ToHtmlStringRGBA(m.color))}|{m.mainTextureScale}|{m.mainTextureOffset}|{ColorUtility.ToHtmlStringRGB(m.GetColor("_EmissionColor"))}";
                if (!canon.TryGetValue(key, out var same)) canon[key] = same = m;
                mats[i] = same;
            }
            r.sharedMaterials = mats;
            renderers++;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        Debug.Log($"[TABLET] materiales en escena {used.Count} -> {canon.Count} ({renderers} renderers)");
    }

    private static void OptimizeAssets()
    {
        var shader = Shader.Find("Tablet/VertexLit");
        int mats = 0, texs = 0, clips = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Redes", "Assets/POLYGON city pack", "Assets/_Tablet" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.shader == null || m.shader.name != "Standard") continue;
            bool glass = m.renderQueue >= (int)RenderQueue.Transparent;
            Color emission = m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
            m.shader = glass ? Shader.Find("Tablet/VertexLitAlpha") : shader;
            m.SetColor("_EmissionColor", emission);
            m.shaderKeywords = Array.Empty<string>();
            EditorUtility.SetDirty(m);
            mats++;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Redes", "Assets/POLYGON city pack" }))
        {
            if (!(AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter t)) continue;
            int max = t.textureType == TextureImporterType.Sprite ? 512 : 256;
            var p = t.GetPlatformTextureSettings("WebGL");
            // La GPU no soporta DXT (se descomprimia a 32 bits al cargar): 16 bits, directo.
            var format = t.DoesSourceTextureHaveAlpha() ? TextureImporterFormat.ARGB16 : TextureImporterFormat.RGB16;
            if (p.overridden && p.maxTextureSize == max && p.format == format) continue;
            p.overridden = true; p.maxTextureSize = max; p.format = format;
            t.SetPlatformTextureSettings(p);
            t.SaveAndReimport();
            texs++;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Redes" }))
        {
            if (!(AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is AudioImporter a)) continue;
            var s = a.defaultSampleSettings;
            // Los efectos cortos se decodifican una vez al cargar, no en cada disparo.
            s.loadType = AssetDatabase.GUIDToAssetPath(guid).Contains("/Sfx/") ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.AAC; s.quality = 0.1f;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate; s.sampleRateOverride = 22050;
            a.SetOverrideSampleSettings(BuildTargetGroup.WebGL, s);
            a.forceToMono = true;
            a.SaveAndReimport();
            clips++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TABLET] materials={mats} textures={texs} audio={clips}");
    }
}
