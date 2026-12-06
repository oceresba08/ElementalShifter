using UnityEngine;

/// <summary>
/// Attach once to WaterSystem. Applies a shared Rules asset to all existing
/// permanent water bodies, without touching other scenes or changing TerrainData.
/// Runtime ponds receive Rules through UniversalRandomPondSpawner.
/// </summary>
public class UniversalWaterSceneSetup : MonoBehaviour
{
    [Header("Shared settings")]
    public UniversalWaterRules rules;
    public Terrain terrainForDepth;
    public bool autoConfigureChildrenAtStart = true;
    public bool configurePondSpawners = true;

    [Header("Options")]
    [Tooltip("When TRUE, automatically adds missing water gameplay on permanent bodies. Already configured values are kept.")]
    public bool addMissingGameplay = true;
    public bool logSummary = true;

    private void Start()
    {
        if (autoConfigureChildrenAtStart) ConfigureWater();
    }

    [ContextMenu("SETUP: Add Gameplay To All Water Bodies")]
    public void ConfigureWater()
    {
        int added = 0, updated = 0;
        foreach (UniversalWaterBody water in GetComponentsInChildren<UniversalWaterBody>(true))
        {
            if (water == null) continue;
            UniversalWaterGameplay gameplay = water.GetComponent<UniversalWaterGameplay>();
            bool isNew = gameplay == null;
            if (isNew && !addMissingGameplay) continue;
            if (isNew)
            {
                gameplay = water.gameObject.AddComponent<UniversalWaterGameplay>();
                gameplay.body = water;
                gameplay.rules = rules;
                gameplay.startingGrants = water.shape == UniversalWaterBody.WaterShape.Ocean
                    ? rules != null ? rules.oceanGrants : 40
                    : water.shape == UniversalWaterBody.WaterShape.River
                        ? rules != null ? rules.riverGrants : 14
                        : rules != null ? rules.permanentLakeGrants : 8;
                gameplay.depthMode = water.shape == UniversalWaterBody.WaterShape.Ocean
                    ? UniversalWaterGameplay.DepthMode.Deep
                    : UniversalWaterGameplay.DepthMode.SampleTerrain;
                gameplay.solidWhenFrozen = false;
                added++;
            }
            else updated++;
            if (gameplay.body == null) gameplay.body = water;
            if (gameplay.rules == null) gameplay.rules = rules;
            if (gameplay.depthTerrain == null) gameplay.depthTerrain = terrainForDepth;
        }

        int pondCount = 0;
        if (configurePondSpawners)
        {
            foreach (UniversalRandomPondSpawner spawner in GetComponentsInChildren<UniversalRandomPondSpawner>(true))
            {
                if (spawner == null) continue;
                if (spawner.waterRules == null) spawner.waterRules = rules;
                if (spawner.terrain == null) spawner.terrain = terrainForDepth;
                spawner.enableWaterGameplayOnPonds = true;
                pondCount++;
            }
        }

        if (logSummary)
            Debug.Log("[WATER PHASE 2] Setup: " + added + " gameplay components added, " + updated +
                " already configured, " + pondCount + " random-pond spawners linked. " +
                "Assign Water/Ice ElementData to Water Rules. Existing per-water overrides are preserved.", this);

#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("TEST: Freeze All Water (Play Mode)")]
    public void FreezeAll()
    {
        if (!Application.isPlaying) return;
        foreach (UniversalWaterGameplay g in GetComponentsInChildren<UniversalWaterGameplay>(true))
            if (g != null) g.SetFrozen(true);
    }

    [ContextMenu("TEST: Thaw All Water (Play Mode)")]
    public void ThawAll()
    {
        if (!Application.isPlaying) return;
        foreach (UniversalWaterGameplay g in GetComponentsInChildren<UniversalWaterGameplay>(true))
            if (g != null) g.SetFrozen(false);
    }
}
