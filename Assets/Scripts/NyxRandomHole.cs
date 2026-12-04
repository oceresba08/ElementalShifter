using System.Collections;
using UnityEngine;

public class NyxRandomHole : MonoBehaviour
{
    [Header("Visuals")]
    public Transform blackDisc;
    public Renderer warningRenderer;
    public GameObject warningObject;
    public float finalDiameter = 0.91f;
    public float discSurfaceOffset = -0.05f;

    [Header("Timing")]
    public float warningSeconds = 1.8f;
    public float expandSeconds = 0.75f;
    public bool remainOpen = true;
    public float openLifetime = 30f;

    [Header("Sink Trap")]
    public float centerTriggerRadius = 0.4f;
    public float hitHeight = 1.6f;
    public float sinkDuration = 1.2f;
    public float sinkDepth = 2.5f;
    public float fatalDamage = 100000f;
    [Tooltip("Assign the component that normally follows/moves the Main Camera (NOT the Camera component itself).")]
    public Behaviour cameraFollowController;
    [Tooltip("Optional: player motor and any other scripts that write to the Rigidbody.")]
    public Behaviour[] playerMovementScripts;
    public NyxWrathDeathPresentation deathPresentation;

    [Header("Debug")]
    public bool isOpen;
    public bool playerTrapped;

    private PlayerDurability player;
    private Vector3 baseDiscScale;
    private Coroutine opening;

    private void Awake()
    {
        player = FindFirstObjectByType<PlayerDurability>();
        if (blackDisc != null)
        {
            baseDiscScale = blackDisc.localScale;
            blackDisc.gameObject.SetActive(false);
        }
        SetWarning(false);
    }

    private void Start()
    {
        if (deathPresentation == null)
            deathPresentation = FindFirstObjectByType<NyxWrathDeathPresentation>();
    }

    [ContextMenu("TEST: Open Hole")]
    public void BeginOpening()
    {
        if (!Application.isPlaying || playerTrapped) return;
        if (opening != null) StopCoroutine(opening);
        opening = StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        isOpen = false;
        if (blackDisc != null) blackDisc.gameObject.SetActive(false);
        SetWarning(true);
        yield return new WaitForSeconds(Mathf.Max(0f, warningSeconds));
        SetWarning(false);
        if (blackDisc != null)
        {
            blackDisc.gameObject.SetActive(true);
            blackDisc.localPosition = new Vector3(0f, discSurfaceOffset, 0f);
            float duration = Mathf.Max(0.05f, expandSeconds);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float diameter = Mathf.SmoothStep(0.01f, finalDiameter, t / duration);
                blackDisc.localScale = new Vector3(diameter, baseDiscScale.y, diameter);
                yield return null;
            }
            blackDisc.localScale = new Vector3(finalDiameter, baseDiscScale.y, finalDiameter);
        }
        isOpen = true;
        if (!remainOpen)
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, openLifetime));
            if (!playerTrapped) Destroy(gameObject);
        }
    }

    private void Update()
    {
        if (!isOpen || playerTrapped) return;
        if (player == null) player = FindFirstObjectByType<PlayerDurability>();
        if (player == null) return;
        Vector3 delta = player.transform.position - transform.position;
        float horizontal = new Vector2(delta.x, delta.z).magnitude;
        if (horizontal <= centerTriggerRadius && Mathf.Abs(delta.y) <= hitHeight)
        {
            playerTrapped = true;
            StartCoroutine(SinkPlayer());
        }
    }

    private IEnumerator SinkPlayer()
    {
        if (player == null) yield break;
        Transform vessel = player.transform;
        Rigidbody body = player.GetComponent<Rigidbody>();

        // Scene-owned presentation freezes the camera without disabling the Camera.
        if (deathPresentation == null)
            deathPresentation = FindFirstObjectByType<NyxWrathDeathPresentation>();
        if (deathPresentation != null)
            deathPresentation.LockCameraAboveGround();

        // Stop the camera follow SCRIPT, not the camera itself. Capture its world pose.
        Camera cam = Camera.main;
        Vector3 cameraPosition = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion cameraRotation = cam != null ? cam.transform.rotation : Quaternion.identity;
        if (cameraFollowController == null && cam != null)
        {
            // Prefab assets cannot store scene-component references.
            // Try the existing gameplay camera script automatically.
            cameraFollowController = cam.GetComponent("OrbitCombatCamera") as Behaviour;
        }
        if (cameraFollowController != null) cameraFollowController.enabled = false;
        if (cam != null)
        {
            cam.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
        }

        if (playerMovementScripts != null)
            foreach (Behaviour script in playerMovementScripts)
                if (script != null) script.enabled = false;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        foreach (Collider collider in player.GetComponentsInChildren<Collider>())
            collider.enabled = false;

        Vector3 start = vessel.position;
        Vector3 end = new Vector3(transform.position.x, start.y - sinkDepth, transform.position.z);
        float duration = Mathf.Max(0.05f, sinkDuration);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, t / duration);
            vessel.position = Vector3.Lerp(start, end, progress);
            if (cam != null) cam.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            yield return null;
        }
        vessel.position = end;

        if (deathPresentation != null) deathPresentation.MarkHoleDeath();
        player.TakeDamage(fatalDamage, Vector3.zero);
        if (deathPresentation != null) deathPresentation.NotifyFatalHole();
    }

    private void SetWarning(bool show)
    {
        if (warningObject != null) warningObject.SetActive(show);
        else if (warningRenderer != null) warningRenderer.enabled = show;
    }
}
