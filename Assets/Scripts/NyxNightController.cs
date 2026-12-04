
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1000)]
public class NyxNightController : MonoBehaviour
{
    [Header("Night Sky")]
    public Material nightSkybox;
    public Camera gameplayCamera;

    [Header("Darkness")]
    public Color ambientColor =
        new Color(0.003f, 0.005f, 0.015f);

    public bool disableSun = true;
    public Light sunLight;

    [Header("Fog")]
    public bool enableFog = true;

    public Color fogColor =
        new Color(0.004f, 0.007f, 0.02f);

    [Range(0f, 0.2f)]
    public float fogDensity = 0.065f;

    [Header("Background")]
    public bool useSolidColorBackground = true;

    public Color backgroundColor =
        new Color(0.002f, 0.003f, 0.01f);

    [Header("Weather Override")]
    public bool maintainNight = true;

    void Start()
    {
        if (gameplayCamera == null)
            gameplayCamera = Camera.main;

        ApplyNight();
    }

    void LateUpdate()
    {
        // Reapply after other weather scripts
        // have updated the environment.
        if (maintainNight)
            ApplyNight();
    }

    [ContextMenu("Apply Nyx Night")]
    public void ApplyNight()
    {
        if (nightSkybox != null)
            RenderSettings.skybox = nightSkybox;

        RenderSettings.ambientMode =
            AmbientMode.Flat;

        RenderSettings.ambientLight =
            ambientColor;

        RenderSettings.ambientIntensity = 0f;
        RenderSettings.reflectionIntensity = 0f;

        RenderSettings.fog = enableFog;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;

        if (disableSun && sunLight != null)
            sunLight.enabled = false;

        if (gameplayCamera != null)
        {
            if (useSolidColorBackground)
            {
                gameplayCamera.clearFlags =
                    CameraClearFlags.SolidColor;

                gameplayCamera.backgroundColor =
                    backgroundColor;
            }
            else
            {
                gameplayCamera.clearFlags =
                    CameraClearFlags.Skybox;
            }
        }
    }
}
