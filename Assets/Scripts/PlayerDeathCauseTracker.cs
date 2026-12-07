using UnityEngine;

// Keep on the PlayerDurability object. Existing enum numeric values are unchanged.
public class PlayerDeathCauseTracker : MonoBehaviour
{
    public enum God { None, Demeter, Zeus, Poseidon, Hades, Artemis, Apollo, Athena, Nyx, Dionysus, Eris }
    public God LastGod { get; private set; } = God.None;
    int lastGodDamageFrame = -100;
    int lastVoidDamageFrame = -100;

    public void RecordGodDamage(God god)
    {
        LastGod = god;
        lastGodDamageFrame = Time.frameCount;
        lastVoidDamageFrame = -100;
    }
    public void RecordVoidDamage()
    {
        LastGod = God.None;
        lastGodDamageFrame = -100;
        lastVoidDamageFrame = Time.frameCount;
    }
    public bool WasJustDamagedByGod() => LastGod != God.None && Time.frameCount == lastGodDamageFrame;
    public bool WasJustDamagedByVoid() => Time.frameCount == lastVoidDamageFrame;
    public string GetGodDefeatReason() => LastGod == God.None ? "ELEMENTAL CONNECTION LOST" : LastGod.ToString().ToUpperInvariant() + "'S WRATH";
}
