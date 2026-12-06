using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PoseidonWreckPrefabOption
{
    [Tooltip("Real prefab asset, such as a broken hull, oar, rope bundle or amphora.")]
    public GameObject prefab;
    [Min(1)] public int weight = 1;
    [Min(0.2f)] public float footprintRadius = 2f;
    public Vector2 uniformScaleRange = new Vector2(0.85f, 1.15f);
    public float verticalOffset = 0f;
    public bool randomYaw = true;
}

[CreateAssetMenu(fileName = "Poseidon_Shipwreck_Profile", menuName = "Elemental Shifter/Poseidon Shipwreck Profile")]
public class PoseidonShipwreckProfile : ScriptableObject
{
    [Header("Large cover (fixed in place for each play session)")]
    [Min(0)] public int coverCount = 5;
    public List<PoseidonWreckPrefabOption> coverPrefabs = new List<PoseidonWreckPrefabOption>();

    [Header("Loose driftwood / washed-up artifacts")]
    [Min(0)] public int washedUpCount = 12;
    public List<PoseidonWreckPrefabOption> washedUpPrefabs = new List<PoseidonWreckPrefabOption>();

    [Header("Floating pieces in the ocean")]
    [Min(0)] public int floatingCount = 14;
    public List<PoseidonWreckPrefabOption> floatingPrefabs = new List<PoseidonWreckPrefabOption>();

    [Header("Spawn constraints")]
    [Min(0f)] public float spawnSeparation = 2f;
    [Min(1)] public int attemptsPerObject = 80;
    [Tooltip("Only place ground wreckage where ground Y is between water level + min and water level + max.")]
    public Vector2 shoreHeightAboveWater = new Vector2(0.1f, 4f);
    [Min(0f)] public float keepClearOfPlayer = 12f;
    [Min(0f)] public float keepClearOfElements = 4f;

    [Header("Safety / Navigation")]
    public bool addWaveCoverToLargePieces = true;
    [Tooltip("Requires AI Navigation/UnityEngine.AI. Allows random stationary cover to obstruct agent paths.")]
    public bool addCarvingNavMeshObstacles = true;
    [Tooltip("Only uses the first prefab's own colliders when calculating a simple obstacle bound.")]
    [Min(0.1f)] public float fallbackObstacleHeight = 3f;

    [Header("Randomization")]
    public bool newSeedEachPlay = true;
    public int fixedSeed = 72107;
    public bool printSummary = true;
}
