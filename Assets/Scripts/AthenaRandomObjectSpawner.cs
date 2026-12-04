
using UnityEngine;

public class AthenaRandomObjectSpawner : MonoBehaviour
{
    [Header("Spawn Location")]
    [Tooltip("Where the random object will appear.")]
    public Transform objectAnchor;

    [Header("Possible Objects")]
    [Tooltip("Drag your object prefabs here.")]
    public GameObject[] possibleObjects;

    [Header("Spawn Settings")]
    public bool spawnOnStart = true;

    [Tooltip("Chance to spawn something (0-100).")]
    [Range(0f, 100f)]
    public float spawnChance = 100f;

    [Tooltip("Randomly rotate the spawned object.")]
    public bool randomRotation = true;

    [Tooltip("Random scale multiplier.")]
    public Vector2 randomScale = new Vector2(1f, 1f);

    private GameObject spawnedObject;

    void Start()
    {
        if (spawnOnStart)
            SpawnRandomObject();
    }

    [ContextMenu("Spawn Random Object")]
    public void SpawnRandomObject()
    {
        if (objectAnchor == null)
        {
            Debug.LogWarning("No Object Anchor assigned!", this);
            return;
        }

        if (possibleObjects == null ||
            possibleObjects.Length == 0)
        {
            Debug.LogWarning("No prefabs assigned!", this);
            return;
        }

        // Remove the previous spawned object.
        if (spawnedObject != null)
        {
            Destroy(spawnedObject);
            spawnedObject = null;
        }

        // Chance of spawning nothing.
        if (Random.Range(0f, 100f) > spawnChance)
            return;

        // Choose a random prefab.
        int index = Random.Range(0, possibleObjects.Length);

        GameObject selectedPrefab = possibleObjects[index];

        if (selectedPrefab == null)
            return;

        // Spawn as a child of the anchor.
        spawnedObject = Instantiate(
            selectedPrefab,
            objectAnchor.position,
            objectAnchor.rotation,
            objectAnchor
        );

        // Optional random rotation.
        if (randomRotation)
        {
            float angle = Random.Range(0f, 360f);

            spawnedObject.transform.Rotate(
                0f,
                angle,
                0f,
                Space.Self
            );
        }

        // Optional random scale.
        float scale = Random.Range(
            randomScale.x,
            randomScale.y
        );

        spawnedObject.transform.localScale *= scale;
    }

    public void ClearSpawnedObject()
    {
        if (spawnedObject != null)
        {
            Destroy(spawnedObject);
            spawnedObject = null;
        }
    }
}
