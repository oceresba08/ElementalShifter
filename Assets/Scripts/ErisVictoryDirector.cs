using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Eris finale: victory requires ALL original and reinforced EnemyLayers defeated,
/// after the final Wrath has started and reinforcement spawning has finished.
/// Does not replace the existing ErisAngerDirector or enemy death logic.
/// </summary>
public class ErisVictoryDirector : MonoBehaviour
{
    [Header("References")]
    public ErisAngerDirector angerDirector;

    [Header("Battle State")]
    [Tooltip("Set true from Eris's final-Wrath spawner after it has summoned every planned reinforcement.")]
    public bool reinforcementsComplete = false;
    [Tooltip("Only allow victory after all original enemies are defeated and the final phase has begun.")]
    public bool requireMaximumAnger = true;
    [Tooltip("Optional: also require this flag to be set by the Eris final-Wrath director.")]
    public bool requireFinalWrathStarted = true;

    [Header("Victory")]
    [Tooltip("Connect this event to your existing level Win() or victory-screen method.")]
    public UnityEvent onVictory;
    [SerializeField] private int enemiesRemaining;
    [SerializeField] private bool finalWrathStarted;
    [SerializeField] private bool battleFinished;
    [SerializeField] private bool playerDefeated;

    public int EnemiesRemaining => enemiesRemaining;
    public bool BattleFinished => battleFinished;

    private void Start()
    {
        if (angerDirector == null)
            angerDirector = FindFirstObjectByType<ErisAngerDirector>();
    }

    private void Update()
    {
        if (battleFinished || playerDefeated) return;

        // Both standard Elemental Voids and Eris's Shadow Voids carry EnemyLayers.
        // This includes active reinforcements created at any time.
        enemiesRemaining = FindObjectsByType<EnemyLayers>(FindObjectsSortMode.None).Length;

        if (requireMaximumAnger &&
            (angerDirector == null || !angerDirector.TrackingReady ||
             angerDirector.OriginalEnemyCount == 0 || !angerDirector.MaximumReached))
            return;

        if (requireFinalWrathStarted && !finalWrathStarted) return;
        if (!reinforcementsComplete) return;
        if (enemiesRemaining != 0) return;

        battleFinished = true;
        Debug.Log("[ERIS] All Elemental and Shadow Voids defeated. Victory!", this);
        onVictory?.Invoke();
    }

    // Call when Eris's final Wrath actually begins.
    public void NotifyFinalWrathStarted()
    {
        finalWrathStarted = true;
        reinforcementsComplete = false;
    }

    // Call only AFTER the last reinforcement has been instantiated.
    public void NotifyAllReinforcementsSpawned()
    {
        reinforcementsComplete = true;
    }

    // Call when the player loses so the victory event can't fire afterward.
    public void NotifyPlayerDefeated() => playerDefeated = true;
}
