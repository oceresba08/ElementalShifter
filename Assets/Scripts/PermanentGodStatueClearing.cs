using UnityEngine;

/// <summary>
/// Add to the EXISTING permanent GreekStatue GameObject.
/// Provides a protected circular footprint for UniversalDecorGenerator,
/// and an optional editor-only recenter action.
/// Does not animate, parent, instantiate, delete, or move the statue during Play Mode.
/// </summary>
[DisallowMultipleComponent]
public class PermanentGodStatueClearing : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("The real forest Terrain, NOT a generated decoration prefab.")]
    public Terrain forestTerrain;

    [Tooltip("Automatically recenter this statue whenever static editor decor is generated. Never changes the statue during Play Mode.")]
    public bool centerWhenGeneratingEditorDecor = true;

    [Tooltip("Vertical pivot offset above the terrain surface, for statues whose root/pedestal pivot is not at the base.")]
    public float baseHeightOffset = 0f;

    [Header("Protected Clearing")]
    [Tooltip("Free space around the statue, in Unity units, BEFORE adding the footprint radius of any generated decoration.")]
    [Min(1f)] public float clearanceRadius = 28f;

    [Header("Scene View")]
    public bool showClearingGizmo = true;
    public Color gizmoColor = new Color(0.40f, 0.95f, 0.62f, 0.85f);

    [ContextMenu("PLACE: Center Permanent Statue On Terrain (Edit Mode)")]
    public void CenterOnTerrain()
    {
        // Strictly editor-time: do not fight GodStatueVisual's animated shaking.
        if (Application.isPlaying)
        {
            Debug.LogWarning("[STATUE] Center the statue outside Play Mode.", this);
            return;
        }
        if (forestTerrain == null)
            forestTerrain = Terrain.activeTerrain;

        if (forestTerrain == null || forestTerrain.terrainData == null)
        {
            Debug.LogWarning("[STATUE] Assign the forest Terrain first.", this);
            return;
        }
        // TerrainData dimensions and its interpolated height are in terrain-local units.
        // The actual world center can be different from (0, 0, 0).
        TerrainData data = forestTerrain.terrainData;
        Vector3 origin = forestTerrain.transform.position;
        float worldX = origin.x + data.size.x * 0.5f;
        float worldZ = origin.z + data.size.z * 0.5f;
        float worldY = origin.y + data.GetInterpolatedHeight(0.5f, 0.5f)
                       + baseHeightOffset;

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(transform, "Center Permanent God Statue");
#endif
        transform.position = new Vector3(worldX, worldY, worldZ);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(transform);
        if (gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        Debug.Log("[STATUE] Positioned permanent " + name + " at terrain center " +
                  transform.position + ". Clearing radius: " + clearanceRadius + "m.", this);
    }

    [ContextMenu("DEBUG: Print Permanent Clearing Info")]
    private void PrintInfo()
    {
        Debug.Log("[STATUE] " + name + " | Position: " + transform.position +
                  " | Protected radius: " + clearanceRadius +
                  " | Recenter on editor generation: " + centerWhenGeneratingEditorDecor, this);
    }

    private void OnDrawGizmosSelected()
    {
        if (!showClearingGizmo) return;
        Gizmos.color = gizmoColor;
        const int segments = 72;
        Vector3 center = transform.position;
        float r = Mathf.Max(1f, clearanceRadius);
        Vector3 previous = center + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (Mathf.PI * 2f / segments);
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * r,
                                                 0f, Mathf.Sin(angle) * r);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
        Gizmos.DrawWireSphere(center, 0.5f);
    }
}
