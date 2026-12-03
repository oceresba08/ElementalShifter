
using System.Collections;
using UnityEngine;
using Unity.AI.Navigation;

[RequireComponent(typeof(NavMeshSurface))]
public class AthenaDynamicNavMesh : MonoBehaviour
{
    [Header("Runtime Navigation")]
    public bool updateDuringGameplay = true;

    [Min(0.5f)]
    public float updateInterval = 1.5f;

    [Header("Debug")]
    public bool logUpdates = false;

    private NavMeshSurface surface;
    private Coroutine updateRoutine;

    private void Awake()
    {
        surface = GetComponent<NavMeshSurface>();
    }

    private void Start()
    {
        if (surface == null)
            return;

        if (surface.navMeshData == null)
        {
            // Build an initial navigation surface
            // if no baked data exists.
            surface.BuildNavMesh();
        }

        if (updateDuringGameplay)
        {
            updateRoutine =
                StartCoroutine(UpdateNavigation());
        }
    }

    private IEnumerator UpdateNavigation()
    {
        while (true)
        {
            if (surface == null)
                yield break;

            if (surface.navMeshData != null)
            {
                AsyncOperation operation =
                    surface.UpdateNavMesh(
                        surface.navMeshData
                    );

                if (operation != null)
                    yield return operation;

                if (logUpdates)
                {
                    Debug.Log(
                        "Athena NavMesh updated.",
                        this
                    );
                }
            }

            yield return new WaitForSeconds(
                Mathf.Max(0.5f, updateInterval)
            );
        }
    }

    private void OnDisable()
    {
        if (updateRoutine != null)
        {
            StopCoroutine(updateRoutine);
            updateRoutine = null;
        }
    }
}
