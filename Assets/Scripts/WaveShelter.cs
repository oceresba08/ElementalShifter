
using UnityEngine;

public class WaveShelter : MonoBehaviour
{
    [Header("Wave Protection")]
    public bool blocksWaves = true;

    [Header("Debug")]
    public bool logProtection = false;

    public bool CanProtect()
    {
        return blocksWaves && isActiveAndEnabled;
    }
}
