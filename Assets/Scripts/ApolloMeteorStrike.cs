
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ApolloMeteorStrike : MonoBehaviour
{
    [Header("Visuals")]
    public Transform meteorVisual;
    public GameObject impactFX;

    [Header("Warning")]
    [Min(0.1f)] public float warningDuration = 2f;
    [Range(24, 128)] public int ringSegments = 64;
    [Min(0.02f)] public float ringWidth = 0.16f;
    public float ringHeight = 0.16f;

    public Color warningColor =
        new Color(1f, 0.65f, 0.1f);

    [Header("Meteor Impact")]
    [Min(0.2f)] public float impactRadius = 2.3f;
    [Min(0f)] public float damage = 25f;
    public LayerMask playerLayers = ~0;

    [Header("Diagonal Meteor Flight")]
    [Min(1f)] public float startHeight = 18f;
    [Min(0f)] public float horizontalOffset = 10f;
    [Min(0.05f)] public float fallDuration = 0.65f;
    public float impactHeight = 0.5f;

    [Header("After Impact")]
    [Min(0f)] public float meteorLinger = 1.5f;
    public bool hideMeteorOnImpact = true;

    [Header("Debug")]
    public bool logHits = false;

    private bool launched;
    private Vector3 impactPoint;
    private Vector3 approachDirection;

    private LineRenderer warningRing;
    private Material ringMaterial;

    private void Awake()
    {
        if (meteorVisual != null)
            meteorVisual.gameObject.SetActive(false);

        CreateRing();
    }

    public void Launch(Vector3 groundPosition)
    {
        if (launched)
            return;

        launched = true;
        impactPoint = groundPosition;
        transform.position = impactPoint;

        float angle = Random.Range(0f, 360f) *
                      Mathf.Deg2Rad;

        approachDirection = new Vector3(
            Mathf.Cos(angle),
            0f,
            Mathf.Sin(angle)
        );

        DrawRing();
        StartCoroutine(MeteorSequence());
    }

    private void CreateRing()
    {
        GameObject ring =
            new GameObject("SolarWarningRing");

        ring.transform.SetParent(transform, false);

        warningRing =
            ring.AddComponent<LineRenderer>();

        warningRing.useWorldSpace = false;
        warningRing.loop = true;
        warningRing.positionCount =
            Mathf.Max(24, ringSegments);
        warningRing.widthMultiplier = ringWidth;

        warningRing.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        warningRing.receiveShadows = false;

        Shader shader =
            Shader.Find("Sprites/Default");

        if (shader == null)
        {
            shader = Shader.Find(
                "Universal Render Pipeline/Unlit"
            );
        }

        if (shader != null)
        {
            ringMaterial = new Material(shader);
            warningRing.material = ringMaterial;
        }

        warningRing.enabled = false;
    }

    private void DrawRing()
    {
        if (warningRing == null)
            return;

        warningRing.widthMultiplier = ringWidth;

        int count = warningRing.positionCount;

        for (int i = 0; i < count; i++)
        {
            float angle =
                (float)i / count * Mathf.PI * 2f;

            warningRing.SetPosition(
                i,
                new Vector3(
                    Mathf.Cos(angle) * impactRadius,
                    ringHeight,
                    Mathf.Sin(angle) * impactRadius
                )
            );
        }

        warningRing.startColor = warningColor;
        warningRing.endColor = warningColor;
        warningRing.enabled = true;
    }

    private IEnumerator MeteorSequence()
    {
        // PHASE 1: TELEGRAPH
        yield return new WaitForSeconds(
            warningDuration
        );

        if (warningRing != null)
            warningRing.enabled = false;

        // PHASE 2: FALL FROM THE SKY
        Vector3 start =
            impactPoint +
            Vector3.up * startHeight +
            approachDirection * horizontalOffset;

        Vector3 end =
            impactPoint +
            Vector3.up * impactHeight;

        if (meteorVisual != null)
        {
            meteorVisual.position = start;
            meteorVisual.gameObject.SetActive(true);
        }

        float elapsed = 0f;

        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(0.05f, fallDuration)
            );

            // Accelerating fall.
            float progress = t * t;

            if (meteorVisual != null)
            {
                meteorVisual.position =
                    Vector3.Lerp(start, end, progress);
            }

            yield return null;
        }

        if (meteorVisual != null)
            meteorVisual.position = end;

        // PHASE 3: EXPLOSION
        if (hideMeteorOnImpact &&
            meteorVisual != null)
        {
            meteorVisual.gameObject.SetActive(false);
        }

        if (impactFX != null)
        {
            GameObject effect = Instantiate(
                impactFX,
                impactPoint,
                Quaternion.identity
            );

            Destroy(effect, 4f);
        }

        ApplyImpactDamage();

        // PHASE 4: CLEANUP
        yield return new WaitForSeconds(
            meteorLinger
        );

        Destroy(gameObject);
    }

    private void ApplyImpactDamage()
    {
        Vector3 center =
            impactPoint + Vector3.up * 0.5f;

        Collider[] hits = Physics.OverlapSphere(
            center,
            impactRadius,
            playerLayers,
            QueryTriggerInteraction.Collide
        );

        HashSet<PlayerDurability> damaged =
            new HashSet<PlayerDurability>();

        foreach (Collider hit in hits)
        {
            PlayerDurability player =
                hit.GetComponentInParent<
                    PlayerDurability>();

            if (player == null ||
                !damaged.Add(player))
                continue;

            PlayerDeathCauseTracker tracker =
                player.GetComponent<
                    PlayerDeathCauseTracker>();

            if (tracker == null)
            {
                tracker =
                    player.GetComponentInParent<
                        PlayerDeathCauseTracker>();
            }

            if (tracker != null)
            {
                tracker.RecordGodDamage(
                    PlayerDeathCauseTracker.God.Apollo
                );
            }

            player.TakeDamage(
                damage,
                Vector3.zero
            );

            if (logHits)
            {
                Debug.Log(
                    "Apollo meteor hit " + player.name,
                    this
                );
            }
        }
    }

    private void OnDestroy()
    {
        if (ringMaterial != null)
            Destroy(ringMaterial);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position + Vector3.up * 0.5f,
            impactRadius
        );
    }
}
