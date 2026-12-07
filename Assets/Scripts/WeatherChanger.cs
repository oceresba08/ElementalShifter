using UnityEngine;

[RequireComponent(typeof(Collider))]
public class WeatherChanger : MonoBehaviour
{
    public WeatherType newWeather = WeatherType.Storm;
    [Min(0f)] public float lastsSeconds = 45f;
    [Min(0f)] public float pickupCooldown = 2f;
    private float nextAllowedTime;

    private void Awake() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        WeatherManager manager = WeatherManager.Instance;
        if (other.GetComponentInParent<PlayerElements>() == null ||
            Time.time < nextAllowedTime || manager == null) return;

        nextAllowedTime = Time.time + Mathf.Max(0.05f, pickupCooldown);
        // Clouds always use the temporary layer, even if Duration was accidentally set to zero.
        manager.SetCloudOverride(newWeather, lastsSeconds > 0f ? lastsSeconds : 15f);
    }
}
