
using UnityEngine;

[RequireComponent(typeof(Light))]
public class NyxPlayerHalo : MonoBehaviour
{
    [Header("Visibility")]
    [Min(0.5f)] public float haloRange = 5f;
    [Min(0f)] public float brightness = 2f;

    [Header("Flicker")]
    public bool enableFlicker = true;
    [Range(0f, 0.5f)]
    public float flickerAmount = 0.08f;
    public float flickerSpeed = 2f;

    [Header("Color")]
    public Color haloColor =
        new Color(0.65f, 0.85f, 1f);

    private Light halo;
    private float randomOffset;

    void Awake()
    {
        halo = GetComponent<Light>();
        halo.type = LightType.Point;
        randomOffset = Random.Range(0f, 100f);
    }

    void LateUpdate()
    {
        halo.range = Mathf.Max(0.5f, haloRange);
        halo.color = haloColor;

        float flicker = 1f;

        if (enableFlicker)
        {
            float noise = Mathf.PerlinNoise(
                Time.time * flickerSpeed,
                randomOffset);

            flicker +=
                (noise * 2f - 1f) * flickerAmount;
        }

        halo.intensity =
            Mathf.Max(0f, brightness * flicker);
    }
}
