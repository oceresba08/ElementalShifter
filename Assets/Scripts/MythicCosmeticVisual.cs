using System;
using UnityEngine;

[Serializable]
public class MythicCosmeticVisual
{
    [Tooltip("Must exactly match a TycheShopItem.id in the Hub catalog.")]
    public string shopItemId;
    public MythicCosmeticSlot slot;
    [Tooltip("Optional material swap (use for ball or hands).")]
    public Material replacementMaterial;
    public Renderer[] targetRenderers;
    [Tooltip("Optional cosmetic prefab instantiated when equipped (e.g. trail or aura).")]
    public GameObject visualPrefab;
    public Transform visualMount;
}

// Optional on Player. Own/equip state already saves without this script;
// visual application starts working after you assign actual art assets here.
public class MythicCosmeticApplicator : MonoBehaviour
{
    public MythicCosmeticVisual[] cosmetics = new MythicCosmeticVisual[0];
    void Start()
    {
        foreach (var option in cosmetics)
        {
            if (option == null || string.IsNullOrWhiteSpace(option.shopItemId)) continue;
            if (!MythicHubSave.Owns(option.shopItemId) ||
                MythicHubSave.Equipped(option.slot) != option.shopItemId) continue;
            if (option.replacementMaterial != null && option.targetRenderers != null)
                foreach (var r in option.targetRenderers)
                    if (r != null) r.material = option.replacementMaterial;
            if (option.visualPrefab != null)
            {
                Transform mount = option.visualMount != null ? option.visualMount : transform;
                var instance = Instantiate(option.visualPrefab, mount);
                instance.name = "Equipped_" + option.shopItemId;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
            }
        }
    }
}
