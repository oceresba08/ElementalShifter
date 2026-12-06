using UnityEngine;

/// <summary>
/// Only marks prefabs instantiated by UniversalDecorGenerator.
/// Allows future rerolls to respect the original generated large scenery.
/// </summary>
public class DecorGeneratedFootprint : MonoBehaviour
{
    [Min(.1f)] public float radius = 1f;
    public UniversalDecorKind kind = UniversalDecorKind.NormalScenery;
}
