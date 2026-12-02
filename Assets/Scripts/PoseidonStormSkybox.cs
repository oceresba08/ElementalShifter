
using UnityEngine;

public class PoseidonStormSkybox : MonoBehaviour
{
    [Header("References")]
    public PoseidonWrathController poseidonWrath;

    [Header("Skyboxes")]
    public Material calmSkybox;
    public Material wrathSkybox;

    [Header("Settings")]
    public bool restoreSkyboxOnDisable = true;
    public bool logChanges = true;

    private Material originalSkybox;
    private bool initialized;

    private void Start()
    {
        if (poseidonWrath == null)
        {
            poseidonWrath =
                FindFirstObjectByType<PoseidonWrathController>();
        }

        originalSkybox = RenderSettings.skybox;

        if (calmSkybox == null)
            calmSkybox = originalSkybox;

        initialized = true;
        RefreshSkybox();
    }

    private void LateUpdate()
    {
        if (!initialized)
            return;

        RefreshSkybox();
    }

    private void RefreshSkybox()
    {
        bool wrathActive =
            poseidonWrath != null &&
            poseidonWrath.WrathActive;

        Material desired =
            wrathActive ? wrathSkybox : calmSkybox;

        if (desired == null)
            return;

        // Only change the skybox when necessary.
        if (RenderSettings.skybox == desired)
            return;

        RenderSettings.skybox = desired;
        DynamicGI.UpdateEnvironment();

        if (logChanges)
        {
            Debug.Log(
                "Poseidon skybox changed to: " +
                desired.name,
                this
            );
        }
    }

    private void OnDisable()
    {
        if (!initialized ||
            !restoreSkyboxOnDisable)
            return;

        if (originalSkybox != null)
        {
            RenderSettings.skybox = originalSkybox;
            DynamicGI.UpdateEnvironment();
        }
    }

    [ContextMenu("TEST: Set Wrath Skybox")]
    public void TestWrathSkybox()
    {
        if (!Application.isPlaying || wrathSkybox == null)
            return;

        RenderSettings.skybox = wrathSkybox;
        DynamicGI.UpdateEnvironment();
    }

    [ContextMenu("TEST: Set Calm Skybox")]
    public void TestCalmSkybox()
    {
        if (!Application.isPlaying || calmSkybox == null)
            return;

        RenderSettings.skybox = calmSkybox;
        DynamicGI.UpdateEnvironment();
    }
}
