using UnityEngine;

[CreateAssetMenu(fileName = "ElementalWeatherRules", menuName = "Elemental Shifter/Elemental Weather Rules")]
public class ElementalWeatherRules : ScriptableObject
{
    public ElementData mud;
    public ElementData bloom;
    public ElementData ice;
    [Header("Optional replacement effects (otherwise uses ElementData aura)")]
    public GameObject mudAura;
    public GameObject bloomAura;
    public GameObject iceAura;

    public ElementData GetReplacement(ElementData original, WeatherType weather, out GameObject aura)
    {
        aura = null;
        if (original == null) return null;
        if (weather == WeatherType.Rain || weather == WeatherType.Storm)
        {
            if (original.id == ElementId.Earth) { aura = mudAura; return mud; }
            if (original.id == ElementId.Nature) { aura = bloomAura; return bloom; }
        }
        if (weather == WeatherType.Snow && original.id == ElementId.Water)
        { aura = iceAura; return ice; }
        return null;
    }
}
