
using UnityEngine;

public class PlayerDeathCauseTracker : MonoBehaviour
{
    public enum God
    {
        None,
        Demeter,
        Zeus,
        Poseidon,
        Hades,
        Artemis,
        Apollo,
        Athena,
        Nyx
    }

    public God LastGod { get; private set; } = God.None;

    private int lastGodDamageFrame = -100;

    // Called immediately before damage from a god hazard.
    public void RecordGodDamage(God god)
    {
        LastGod = god;
        lastGodDamageFrame = Time.frameCount;
    }

    // True only if the player was damaged by a god
    // in the same frame as the defeat event.
    public bool WasJustDamagedByGod()
    {
        return LastGod != God.None &&
               Time.frameCount == lastGodDamageFrame;
    }

    public string GetGodDefeatReason()
    {
        switch (LastGod)
        {
            case God.Demeter:
                return "DEMETER'S WRATH";

            case God.Zeus:
                return "ZEUS'S WRATH";

            case God.Poseidon:
                return "POSEIDON'S WRATH";

            case God.Artemis:
                return "ARTEMIS'S WRATH";

            case God.Apollo:
                return "APOLLO'S WRATH";

            default:
                return "ELEMENTAL CONNECTION LOST";
        }
    }

    public void ClearDamageSource()
    {
        LastGod = God.None;
        lastGodDamageFrame = -100;
    }
}
