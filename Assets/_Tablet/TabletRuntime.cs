using UnityEngine;

/// <summary>Ajustes de rendimiento del build web: sin sombras, sin luces por pixel y batching de lo estatico.</summary>
public static class TabletRuntime
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.pixelLightCount = 0;
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        QualitySettings.skinWeights = SkinWeights.OneBone;
        QualitySettings.softParticles = false;
        QualitySettings.realtimeReflectionProbes = false;
        Application.targetFrameRate = -1;   // ritmo del navegador (requestAnimationFrame)
        Physics.autoSyncTransforms = false;
        Time.fixedDeltaTime = 0.1f;   // fisica a 10 Hz: solo mueve escombros y cuerpos caidos
        Time.maximumDeltaTime = 0.1f;   // tras un tiron no se intentan recuperar todos los pasos de fisica
        foreach (var cam in Camera.allCameras)
        {
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.farClipPlane = 55f;
            cam.useOcclusionCulling = false;   // no hay datos de oclusion: era trabajo sin resultado
        }
#endif
    }
}
