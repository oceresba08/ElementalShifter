
using System;
using UnityEngine;

public class DionysusDrunkManager : MonoBehaviour
{
    [Header("Drunkenness")]
    [Range(0f, 100f)]
    public float startingDrunkenness = 0f;

    [SerializeField, Range(0f, 100f)]
    private float currentDrunkenness;

    [Header("Fake Sources")]
    public float drunkPerFakeSource = 20f;

    [Header("Recovery")]
    public bool recoverNaturally = true;
    public float recoveryDelay = 12f;
    public float recoveryPerSecond = 0.4f;

    [Header("Debug")]
    public int fakeSourcesCollected;
    public bool logChanges = false;

    public float Drunkenness => currentDrunkenness;
    public float Drunkenness01 => currentDrunkenness / 100f;

    public event Action<float> DrunkennessChanged;

    private float lastDrunkIncreaseTime;

    void Start()
    {
        currentDrunkenness =
            Mathf.Clamp(startingDrunkenness, 0f, 100f);

        lastDrunkIncreaseTime = Time.time;
        NotifyChanged();
    }

    void Update()
    {
        if (!recoverNaturally ||
            currentDrunkenness <= 0f)
            return;

        if (Time.time - lastDrunkIncreaseTime
            < recoveryDelay)
            return;

        SetDrunkenness(
            currentDrunkenness -
            recoveryPerSecond * Time.deltaTime);
    }

    public void AddDrunkenness(float amount)
    {
        if (amount <= 0f)
            return;

        lastDrunkIncreaseTime = Time.time;

        SetDrunkenness(
            currentDrunkenness + amount);
    }

    public void CollectFakeSource()
    {
        fakeSourcesCollected++;
        AddDrunkenness(drunkPerFakeSource);
    }

    public void ReduceDrunkenness(float amount)
    {
        if (amount <= 0f)
            return;

        SetDrunkenness(
            currentDrunkenness - amount);
    }

    public void SetDrunkenness(float amount)
    {
        float next = Mathf.Clamp(amount, 0f, 100f);

        if (Mathf.Approximately(
            next, currentDrunkenness))
            return;

        currentDrunkenness = next;
        NotifyChanged();
    }

    public void ClearDrunkenness()
    {
        SetDrunkenness(0f);
    }

    public string GetDrunkState()
    {
        if (currentDrunkenness < 25f)
            return "SOBER";

        if (currentDrunkenness < 50f)
            return "TIPSY";

        if (currentDrunkenness < 75f)
            return "DISORIENTED";

        return "DELIRIOUS";
    }

    void NotifyChanged()
    {
        DrunkennessChanged?.Invoke(
            currentDrunkenness);

        if (logChanges)
        {
            Debug.Log(
                "[DIONYSUS] Drunkenness: " +
                currentDrunkenness.ToString("F1") +
                "% (" + GetDrunkState() + ")",
                this);
        }
    }

    [ContextMenu("TEST: Collect Fake Source")]
    public void TestFakeSource()
    {
        CollectFakeSource();
    }

    [ContextMenu("TEST: Reset Drunkenness")]
    public void TestReset()
    {
        ClearDrunkenness();
    }
}
