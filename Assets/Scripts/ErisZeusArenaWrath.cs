using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Standalone Zeus lightning for Eris's flat colosseum (Unity 6).
/// No NavMesh, original Zeus controller or prefab required.
/// Hook BeginWrath/StopWrath to the Zeus ErisArenaWrath UnityEvents.
/// </summary>
public class ErisZeusArenaWrath : MonoBehaviour
{
    [Header("Arena References")]
    public Transform arenaCenter;
    public Transform player;
    [Tooltip("Only the colosseum's walkable floor. Exclude spectator stands/ceilings.")]
    public LayerMask arenaGroundMask = ~0;
    [Tooltip("Half of playable arena X/Z dimensions, centered at Arena Center.")]
    public Vector2 arenaHalfExtents = new Vector2(32f, 32f);
    [Min(1f)] public float raycastHeight = 70f;
    [Min(1)] public int placementAttempts = 35;
    [Min(0f)] public float groundOffset = 0.12f;

    [Header("Lightning Rhythm")]
    [Min(0.2f)] public float secondsBetweenVolleys = 5f;
    [Range(1, 8)] public int strikesPerVolley = 3;
    [Range(1, 16)] public int maximumLiveStrikes = 6;
    [Range(0f, 1f)] public float targetPlayerChance = 0.55f;
    [Min(0f)] public float targetSpread = 6f;
    [Min(0f)] public float minSpacingFromPlayer = 1.5f;

    [Header("Telegraph & Damage")]
    [Min(.1f)] public float warningSeconds = 1.6f;
    [Min(.1f)] public float boltVisibleSeconds = .35f;
    [Min(.1f)] public float impactRadius = 2.7f;
    [Min(0f)] public float damage = 15f;
    [Min(2f)] public float boltHeight = 19f;
    [Range(3, 24)] public int boltSegments = 10;
    [Range(.05f, 2f)] public float boltWidth = .38f;
    [Min(0f)] public float boltJitter = 1.8f;

    [Header("Appearance")]
    public Color warningColor = new Color(1f, .86f, .22f, .88f);
    public Color lightningColor = new Color(.62f, .83f, 1f, 1f);
    public bool addFlashLight = true;
    [Min(0f)] public float flashIntensity = 9f;
    [Min(.1f)] public float flashRange = 15f;

    [Header("Debug")]
    public bool testWrathOnStart = false;
    public bool logSpawns = true;
    [SerializeField] private bool wrathActive;
    [SerializeField] private int strikesCreated;
    public bool WrathActive => wrathActive;

    private Coroutine loop;
    private readonly List<GameObject> activeStrikes = new List<GameObject>();
    private Material sharedMaterial;

    private void Start()
    {
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Zeus Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (player == null)
        {
            PlayerDurability found = FindFirstObjectByType<PlayerDurability>();
            if (found != null) player = found.transform;
        }
        wrathActive = true;
        loop = StartCoroutine(VolleyLoop());
        if (logSpawns) Debug.Log("[ERIS ZEUS] Zeus lightning started.", this);
    }

    [ContextMenu("TEST: Stop Zeus Wrath")]
    public void StopWrath()
    {
        wrathActive = false;
        if (loop != null) StopCoroutine(loop);
        loop = null;
        // Do not cancel lightning that has already been warned; it will finish naturally.
    }

    [ContextMenu("TEST: Spawn Zeus Volley")]
    public void SpawnTestVolley()
    {
        if (!Application.isPlaying) return;
        StartCoroutine(SpawnVolley());
    }

    private IEnumerator VolleyLoop()
    {
        yield return SpawnVolley();
        while (wrathActive)
        {
            yield return new WaitForSeconds(Mathf.Max(.2f, secondsBetweenVolleys));
            if (wrathActive) yield return SpawnVolley();
        }
    }

    private IEnumerator SpawnVolley()
    {
        for (int i = 0; i < strikesPerVolley; i++)
        {
            activeStrikes.RemoveAll(obj => obj == null);
            if (activeStrikes.Count < maximumLiveStrikes)
            {
                if (TryFindGround(out Vector3 point))
                {
                    GameObject root = new GameObject("Eris_Zeus_Lightning_Strike");
                    root.transform.SetParent(transform);
                    root.transform.position = point;
                    activeStrikes.Add(root);
                    strikesCreated++;
                    StartCoroutine(Strike(root, point));
                    if (logSpawns) Debug.Log("[ERIS ZEUS] Warning/strike placed at " + point, root);
                }
                else if (logSpawns)
                    Debug.LogWarning("[ERIS ZEUS] No valid floor position. Check Arena Center, Arena Ground Mask, bounds, and floor collider.", this);
            }
            if (i + 1 < strikesPerVolley) yield return new WaitForSeconds(.18f);
        }
    }

    private bool TryFindGround(out Vector3 point)
    {
        Transform centerTransform = arenaCenter != null ? arenaCenter : transform;
        Vector3 center = centerTransform.position;
        for (int attempt = 0; attempt < placementAttempts; attempt++)
        {
            Vector3 guess;
            if (player != null && Random.value < targetPlayerChance)
                guess = player.position + new Vector3(Random.Range(-targetSpread, targetSpread), 0f, Random.Range(-targetSpread, targetSpread));
            else
                guess = center + new Vector3(Random.Range(-arenaHalfExtents.x, arenaHalfExtents.x), 0f,
                                            Random.Range(-arenaHalfExtents.y, arenaHalfExtents.y));

            if (Mathf.Abs(guess.x - center.x) > arenaHalfExtents.x ||
                Mathf.Abs(guess.z - center.z) > arenaHalfExtents.y) continue;

            if (player != null && Vector2.Distance(new Vector2(guess.x, guess.z),
                new Vector2(player.position.x, player.position.z)) < minSpacingFromPlayer) continue;

            Vector3 origin = new Vector3(guess.x, center.y + raycastHeight, guess.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                raycastHeight * 2f + 30f, arenaGroundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < .75f) continue;
            point = hit.point + Vector3.up * groundOffset;
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    private IEnumerator Strike(GameObject root, Vector3 point)
    {
        if (root == null) yield break;
        LineRenderer ring = MakeWarning(root.transform, point);
        float warning = Mathf.Max(.1f, warningSeconds);
        for (float t = 0f; t < warning; t += Time.deltaTime)
        {
            if (ring != null)
            {
                float pulse = .82f + .18f * Mathf.Sin(t * 16f);
                ring.startColor = new Color(warningColor.r, warningColor.g, warningColor.b, warningColor.a * pulse);
                ring.endColor = ring.startColor;
            }
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (root == null) yield break;

        LineRenderer bolt = root.AddComponent<LineRenderer>();
        bolt.useWorldSpace = true;
        bolt.material = GetMaterial();
        bolt.startColor = lightningColor;
        bolt.endColor = Color.white;
        bolt.startWidth = boltWidth;
        bolt.endWidth = boltWidth * .55f;
        bolt.numCornerVertices = 3;
        bolt.numCapVertices = 2;
        bolt.positionCount = boltSegments + 1;
        for (int i = 0; i <= boltSegments; i++)
        {
            float f = (float)i / boltSegments;
            float wobble = (i == 0 || i == boltSegments) ? 0f : boltJitter;
            bolt.SetPosition(i, point + Vector3.up * (boltHeight * (1f - f)) +
                new Vector3(Random.Range(-wobble, wobble), 0f, Random.Range(-wobble, wobble)));
        }

        GameObject flashRoot = null;
        if (addFlashLight)
        {
            flashRoot = new GameObject("LightningFlash");
            flashRoot.transform.SetParent(root.transform);
            flashRoot.transform.position = point + Vector3.up * 2f;
            Light light = flashRoot.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = lightningColor;
            light.intensity = flashIntensity;
            light.range = flashRange;
            light.shadows = LightShadows.None;
        }

        // Check player independently of the collider layers so player masking is not required.
        PlayerDurability[] players = FindObjectsByType<PlayerDurability>(FindObjectsSortMode.None);
        foreach (PlayerDurability p in players)
        {
            if (p == null) continue;
            float horizontal = Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z),
                new Vector2(point.x, point.z));
            if (horizontal <= impactRadius && Mathf.Abs(p.transform.position.y - point.y) < 4f)
                p.TakeDamage(damage, Vector3.zero);
        }
        yield return new WaitForSeconds(Mathf.Max(.1f, boltVisibleSeconds));
        if (root != null) Destroy(root);
    }

    private LineRenderer MakeWarning(Transform parent, Vector3 point)
    {
        GameObject obj = new GameObject("LightningWarningCircle");
        obj.transform.SetParent(parent);
        // Circle drawn with LineRenderer so it can be seen even if there's no mesh collider.
        LineRenderer ring = obj.AddComponent<LineRenderer>();
        ring.useWorldSpace = true;
        ring.loop = true;
        ring.positionCount = 49;
        ring.material = GetMaterial();
        ring.startWidth = .13f;
        ring.endWidth = .13f;
        ring.startColor = warningColor;
        ring.endColor = warningColor;
        for (int i = 0; i < 49; i++)
        {
            float a = i * Mathf.PI * 2f / 48f;
            ring.SetPosition(i, point + new Vector3(Mathf.Cos(a) * impactRadius, .1f,
                                                      Mathf.Sin(a) * impactRadius));
        }
        // Ring positions already use world coords, don't scale this object.
        return ring;
    }

    private Material GetMaterial()
    {
        if (sharedMaterial != null) return sharedMaterial;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        sharedMaterial = new Material(shader);
        sharedMaterial.name = "Eris_Zeus_Runtime_Line";
        return sharedMaterial;
    }

    private void OnDisable()
    {
        if (Application.isPlaying) StopWrath();
    }

    private void OnDestroy()
    {
        if (sharedMaterial != null) Destroy(sharedMaterial);
    }
}
