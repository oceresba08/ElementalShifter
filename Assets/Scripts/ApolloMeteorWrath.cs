using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eris colosseum imitation of Apollo's meteor shower.
/// Spawns warning rings and falling meteors; no floor edits or NavMesh rebuilds.
/// Connect BeginWrath/StopWrath to the Apollo ErisArenaWrath UnityEvents.
/// </summary>
public class ErisApolloMeteorWrath : MonoBehaviour
{
    [Header("Arena")]
    public Transform arenaCenter;
    public Transform player;
    public Transform hazardParent;
    public LayerMask arenaGroundMask = ~0;
    public Vector2 arenaHalfExtents = new Vector2(32f, 32f);
    [Min(5f)] public float raycastHeight = 80f;
    [Range(0f, 1f)] public float targetPlayerChance = 0.55f;
    [Min(0f)] public float targetedScatterRadius = 6f;
    [Min(1)] public int placementAttempts = 25;

    [Header("Meteor Shower")]
    [Min(1)] public int meteorsPerVolley = 4;
    [Min(.1f)] public float secondsBetweenVolleys = 5.5f;
    [Min(0f)] public float staggerBetweenMeteors = .28f;
    [Min(.1f)] public float warningSeconds = 1.8f;
    [Min(.1f)] public float fallSeconds = .85f;
    [Min(2f)] public float meteorStartHeight = 24f;
    [Min(.1f)] public float meteorDiameter = 2.4f;
    [Min(.1f)] public float blastRadius = 3.2f;
    [Min(0f)] public float impactDamage = 16f;
    [Min(1)] public int maxSimultaneousMeteors = 12;

    [Header("Appearance")]
    public Color warningColor = new Color(1f, .32f, .05f, 1f);
    public Color meteorColor = new Color(1f, .63f, .12f, 1f);
    public Color impactColor = new Color(1f, .87f, .42f, 1f);
    [Min(.01f)] public float warningLineWidth = .18f;
    [Min(0f)] public float warningLightIntensity = 8f;
    [Min(0f)] public float impactLightIntensity = 14f;
    [Min(.1f)] public float impactFlashSeconds = .45f;
    public bool removeMeteorsOnStop = true;

    [Header("Debug")]
    public bool testWrathOnStart;
    public bool wrathActive;
    public bool logEvents;

    private Coroutine showerRoutine;
    private readonly List<GameObject> activeAttacks = new List<GameObject>();
    private Material warningMaterial;
    private Material meteorMaterial;
    private Material impactMaterial;

    private void Start()
    {
        if (testWrathOnStart) BeginWrath();
    }

    [ContextMenu("TEST: Begin Apollo Meteor Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        if (arenaCenter == null) arenaCenter = transform;
        if (player == null)
        {
            PlayerDurability found = FindFirstObjectByType<PlayerDurability>();
            if (found != null) player = found.transform;
        }
        EnsureMaterials();
        wrathActive = true;
        showerRoutine = StartCoroutine(ShowerLoop());
        if (logEvents) Debug.Log("[ERIS/APOLLO] Meteor shower began.", this);
    }

    [ContextMenu("TEST: Stop Apollo Meteor Wrath")]
    public void StopWrath()
    {
        wrathActive = false;
        if (showerRoutine != null) StopCoroutine(showerRoutine);
        showerRoutine = null;
        if (removeMeteorsOnStop)
        {
            // Coroutines run on this controller; stopping them here prevents delayed impacts.
            StopAllCoroutines();
            foreach (GameObject attack in activeAttacks)
                if (attack != null) Destroy(attack);
            activeAttacks.Clear();
        }
    }

    private IEnumerator ShowerLoop()
    {
        while (wrathActive)
        {
            for (int i = 0; i < meteorsPerVolley && wrathActive; i++)
            {
                activeAttacks.RemoveAll(x => x == null);
                if (activeAttacks.Count < maxSimultaneousMeteors && TryChooseGround(out Vector3 ground))
                    StartCoroutine(MeteorSequence(ground));
                if (staggerBetweenMeteors > 0f)
                    yield return new WaitForSeconds(staggerBetweenMeteors);
            }
            yield return new WaitForSeconds(Mathf.Max(.1f, secondsBetweenVolleys));
        }
    }

    private bool TryChooseGround(out Vector3 position)
    {
        position = default;
        Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
        for (int i = 0; i < placementAttempts; i++)
        {
            Vector3 sample;
            if (player != null && Random.value < targetPlayerChance)
            {
                Vector2 offset = Random.insideUnitCircle * targetedScatterRadius;
                sample = player.position + new Vector3(offset.x, 0f, offset.y);
            }
            else
            {
                sample = center + new Vector3(
                    Random.Range(-arenaHalfExtents.x, arenaHalfExtents.x), 0f,
                    Random.Range(-arenaHalfExtents.y, arenaHalfExtents.y));
            }
            if (Mathf.Abs(sample.x - center.x) > arenaHalfExtents.x ||
                Mathf.Abs(sample.z - center.z) > arenaHalfExtents.y) continue;
            Vector3 origin = new Vector3(sample.x, center.y + raycastHeight, sample.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                    raycastHeight * 2f + 15f, arenaGroundMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < .8f) continue;
            position = hit.point;
            return true;
        }
        return false;
    }

    private IEnumerator MeteorSequence(Vector3 ground)
    {
        GameObject root = new GameObject("Eris_Apollo_MeteorAttack");
        root.transform.SetParent(hazardParent != null ? hazardParent : transform, true);
        root.transform.position = ground;
        activeAttacks.Add(root);

        LineRenderer ring = MakeRing(root.transform, blastRadius, warningMaterial);
        GameObject lightObject = new GameObject("WarningLight");
        lightObject.transform.SetParent(root.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, .9f, 0f);
        Light warningLight = lightObject.AddComponent<Light>();
        warningLight.type = LightType.Point;
        warningLight.shadows = LightShadows.None;
        warningLight.color = warningColor;
        warningLight.range = blastRadius * 2.4f;
        warningLight.intensity = warningLightIntensity;

        float t = 0f;
        while (t < warningSeconds)
        {
            if (root == null) yield break;
            t += Time.deltaTime;
            float pulse = .75f + .25f * Mathf.Sin(t * 13f);
            ring.startWidth = warningLineWidth * pulse;
            ring.endWidth = ring.startWidth;
            yield return null;
        }
        if (ring != null) ring.enabled = false;
        if (warningLight != null) warningLight.intensity = 0f;

        GameObject meteor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        meteor.name = "FallingMeteor";
        meteor.transform.SetParent(root.transform, true);
        Collider meteorCollider = meteor.GetComponent<Collider>();
        if (meteorCollider != null) Destroy(meteorCollider);
        Renderer renderer = meteor.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = meteorMaterial;
        meteor.transform.localScale = Vector3.one * meteorDiameter;
        Vector3 start = ground + Vector3.up * meteorStartHeight;
        Vector3 finish = ground + Vector3.up * (meteorDiameter * .35f);
        t = 0f;
        while (t < fallSeconds)
        {
            if (meteor == null) yield break;
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / fallSeconds);
            meteor.transform.position = Vector3.Lerp(start, finish, u * u);
            yield return null;
        }
        if (meteor != null) Destroy(meteor);

        // Apply damage once at the moment of impact, regardless of collider setup.
        HashSet<PlayerDurability> hitPlayers = new HashSet<PlayerDurability>();
        foreach (Collider c in Physics.OverlapSphere(ground + Vector3.up * .8f,
                     blastRadius, ~0, QueryTriggerInteraction.Collide))
        {
            if (c == null) continue;
            PlayerDurability health = c.GetComponentInParent<PlayerDurability>();
            if (health != null && hitPlayers.Add(health))
                health.TakeDamage(impactDamage, Vector3.zero);
        }

        // Fast warning-colored flash. The circle stays visible even when Nyx is active,
        // although Color Adjustments can dim 3D world-space indicators.
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        flash.name = "ImpactFlash";
        flash.transform.SetParent(root.transform, false);
        flash.transform.localPosition = Vector3.up * .04f;
        flash.transform.localScale = new Vector3(blastRadius * 2f, .025f, blastRadius * 2f);
        Collider flashCollider = flash.GetComponent<Collider>();
        if (flashCollider != null) Destroy(flashCollider);
        Renderer flashRenderer = flash.GetComponent<Renderer>();
        if (flashRenderer != null) flashRenderer.sharedMaterial = impactMaterial;
        if (warningLight != null) warningLight.intensity = impactLightIntensity;
        t = 0f;
        while (t < impactFlashSeconds)
        {
            t += Time.deltaTime;
            if (flash != null)
                flash.transform.localScale = new Vector3(blastRadius * 2f * (1f + t), .025f,
                    blastRadius * 2f * (1f + t));
            if (warningLight != null)
                warningLight.intensity = impactLightIntensity * (1f - Mathf.Clamp01(t / impactFlashSeconds));
            yield return null;
        }
        activeAttacks.Remove(root);
        if (root != null) Destroy(root);
    }

    private LineRenderer MakeRing(Transform root, float radius, Material material)
    {
        GameObject go = new GameObject("Meteor_Warning_Ring");
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * .10f;
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 48;
        lr.material = material;
        lr.startWidth = warningLineWidth;
        lr.endWidth = warningLineWidth;
        lr.numCornerVertices = 4;
        lr.numCapVertices = 4;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * Mathf.PI * 2f / 48f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f,
                Mathf.Sin(angle) * radius));
        }
        return lr;
    }

    private void EnsureMaterials()
    {
        if (warningMaterial != null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            Debug.LogError("[ERIS/APOLLO] Couldn't find a URP Unlit shader.", this);
            return;
        }
        warningMaterial = MakeMaterial(shader, warningColor, "ApolloWarning");
        meteorMaterial = MakeMaterial(shader, meteorColor, "ApolloMeteor");
        impactMaterial = MakeMaterial(shader, impactColor, "ApolloImpact");
    }

    private static Material MakeMaterial(Shader shader, Color color, string title)
    {
        Material m = new Material(shader);
        m.name = "Runtime_" + title;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        return m;
    }

    private void OnDisable()
    {
        if (Application.isPlaying) StopWrath();
    }

    private void OnDestroy()
    {
        if (warningMaterial != null) Destroy(warningMaterial);
        if (meteorMaterial != null) Destroy(meteorMaterial);
        if (impactMaterial != null) Destroy(impactMaterial);
    }
}
