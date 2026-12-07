using System.Collections;
using UnityEngine;

public class ZeusWrathSpawnerBridge : MonoBehaviour
{
    [Header("References")]
    public ZeusLightningSpawner lightningSpawner;

    [Header("Lightning Timing")]
    [Min(0f)]
    public float initialDelay = 0.5f;

    [Min(0.1f)]
    public float secondsBetweenWaves = 4f;

    [Header("Debug")]
    public bool wrathActive;
    public bool logEvents = true;

    private Coroutine spawnRoutine;

    public void StartSpawning()
    {
        if (wrathActive)
            return;

        if (lightningSpawner == null)
            lightningSpawner =
                GetComponent<ZeusLightningSpawner>();

        if (lightningSpawner == null)
        {
            Debug.LogError(
                "[ZEUS] Lightning spawner is missing."
            );

            return;
        }

        wrathActive = true;
        spawnRoutine = StartCoroutine(LightningLoop());

        if (logEvents)
            Debug.Log("[ZEUS] Lightning Wrath started.");
    }

    private IEnumerator LightningLoop()
    {
        yield return new WaitForSeconds(initialDelay);

        while (wrathActive)
        {
            lightningSpawner.TestSpawnWave();

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, secondsBetweenWaves)
            );
        }
    }

    public void StopSpawning()
    {
        wrathActive = false;

        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }

        if (logEvents)
            Debug.Log("[ZEUS] Lightning Wrath stopped.");
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}