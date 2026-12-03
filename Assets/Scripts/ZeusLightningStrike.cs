
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class ZeusLightningStrike : MonoBehaviour
{
    [Header("Attack Timing")]
    [Min(0.1f)] public float warningDuration = 1.5f;
    [Min(0.05f)] public float boltVisibleTime = 0.25f;

    [Header("Damage")]
    [Min(0f)] public float damage = 15f;
    [Min(0.1f)] public float damageRadius = 2.5f;
    [Min(0f)] public float knockbackForce = 7f;

    [Header("Bolt Appearance")]
    [Min(1f)] public float boltHeight = 18f;
    [Range(5, 30)] public int boltSegments = 14;
    public float boltJaggedness = 1.5f;
    public float boltWidth = 0.2f;

    [Header("Colors")]
    public Color warningColor =
        new Color(1f, 0.8f, 0.15f, 1f);

    public Color boltColor =
        new Color(1f, 0.95f, 0.5f, 1f);

    [Header("Optional Visual Assets")]
    public Material lightningMaterial;
    public GameObject warningVFX;
    public GameObject impactVFX;

    [Header("Debug")]
    public bool logHits = false;

    private LineRenderer warningRing;
    private LineRenderer lightningBolt;
    private Material generatedMaterial;
    private bool activated;

    public void BeginStrike(Vector3 groundPosition)
    {
        if (activated)
            return;

        activated = true;
        transform.position = groundPosition;

        CreateVisuals();

        StartCoroutine(StrikeSequence());
    }

    private void CreateVisuals()
    {
        warningRing = CreateLine(
            "LightningWarningRing",
            0.12f,
            warningColor,
            true
        );

        lightningBolt = CreateLine(
            "LightningBolt",
            boltWidth,
            boltColor,
            false
        );

        DrawWarningRing();

        warningRing.enabled = true;
        lightningBolt.enabled = false;
    }

    private LineRenderer CreateLine(
        string objectName,
        float width,
        Color color,
        bool loop)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(transform, false);

        LineRenderer line =
            child.AddComponent<LineRenderer>();

        line.useWorldSpace = true;
        line.loop = loop;

        line.startWidth = width;
        line.endWidth = width;

        line.startColor = color;
        line.endColor = color;

        line.numCornerVertices = 3;
        line.numCapVertices = 3;

        line.shadowCastingMode =
            ShadowCastingMode.Off;

        line.receiveShadows = false;

        if (lightningMaterial != null)
        {
            line.sharedMaterial = lightningMaterial;
        }
        else
        {
            if (generatedMaterial == null)
            {
                Shader shader = Shader.Find(
                    "Universal Render Pipeline/Unlit"
                );

                if (shader == null)
                    shader = Shader.Find("Sprites/Default");

                if (shader != null)
                {
                    generatedMaterial = new Material(shader);

                    if (generatedMaterial.HasProperty(
                        "_BaseColor"))
                    {
                        generatedMaterial.SetColor(
                            "_BaseColor",
                            Color.white
                        );
                    }

                    if (generatedMaterial.HasProperty(
                        "_Color"))
                    {
                        generatedMaterial.SetColor(
                            "_Color",
                            Color.white
                        );
                    }
                }
            }

            if (generatedMaterial != null)
                line.sharedMaterial = generatedMaterial;
        }

        return line;
    }

    private void DrawWarningRing()
    {
        const int points = 64;

        warningRing.positionCount = points;

        for (int i = 0; i < points; i++)
        {
            float angle =
                (float)i / points *
                Mathf.PI * 2f;

            float x =
                Mathf.Cos(angle) * damageRadius;

            float z =
                Mathf.Sin(angle) * damageRadius;

            warningRing.SetPosition(
                i,
                transform.position +
                new Vector3(x, 0.12f, z)
            );
        }
    }

    private IEnumerator StrikeSequence()
    {
        GameObject activeWarning = null;

        if (warningVFX != null)
        {
            activeWarning = Instantiate(
                warningVFX,
                transform.position,
                Quaternion.identity
            );
        }

        // Give the player time to dodge.
        yield return new WaitForSeconds(
            warningDuration
        );

        if (activeWarning != null)
            Destroy(activeWarning);

        warningRing.enabled = false;

        DrawLightningBolt();
        lightningBolt.enabled = true;

        HitPlayers();

        if (impactVFX != null)
        {
            GameObject effect = Instantiate(
                impactVFX,
                transform.position,
                Quaternion.identity
            );

            Destroy(effect, 3f);
        }

        yield return new WaitForSeconds(
            boltVisibleTime
        );

        Destroy(gameObject);
    }

    private void DrawLightningBolt()
    {
        int count = Mathf.Max(5, boltSegments);

        lightningBolt.positionCount = count;

        Vector3 ground = transform.position;

        Vector3 top =
            ground + Vector3.up * boltHeight;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / (count - 1);

            Vector3 point =
                Vector3.Lerp(top, ground, t);

            if (i != 0 && i != count - 1)
            {
                point.x += Random.Range(
                    -boltJaggedness,
                    boltJaggedness
                );

                point.z += Random.Range(
                    -boltJaggedness,
                    boltJaggedness
                );
            }

            lightningBolt.SetPosition(i, point);
        }
    }

    private void HitPlayers()
    {
        // Raise the damage check slightly above
        // the ground to catch the player's ball.
        Vector3 damageCenter =
            transform.position + Vector3.up * 0.5f;

        Collider[] hits = Physics.OverlapSphere(
            damageCenter,
            damageRadius,
            ~0,
            QueryTriggerInteraction.Collide
        );

        HashSet<PlayerDurability> damagedPlayers =
            new HashSet<PlayerDurability>();

        foreach (Collider hit in hits)
        {
            PlayerDurability player =
                hit.GetComponentInParent<
                    PlayerDurability>();

            if (player == null ||
                !damagedPlayers.Add(player))
            {
                continue;
            }

            // Mark Zeus BEFORE applying damage.
            // A fatal hit can trigger Game Over
            // during TakeDamage().
            PlayerDeathCauseTracker tracker =
                player.GetComponent<
                    PlayerDeathCauseTracker>();

            if (tracker == null)
            {
                tracker =
                    player.GetComponentInParent<
                        PlayerDeathCauseTracker>();
            }

            if (tracker != null && damage > 0f)
            {
                tracker.RecordGodDamage(
                    PlayerDeathCauseTracker.God.Zeus
                );
            }

            if (damage > 0f)
                player.TakeDamage(damage, Vector3.zero);

            Rigidbody rb =
                player.GetComponent<Rigidbody>();

            if (rb == null)
                rb = player.GetComponentInParent<Rigidbody>();

            if (rb != null &&
                !rb.isKinematic &&
                knockbackForce > 0f)
            {
                Vector3 direction =
                    player.transform.position -
                    transform.position;

                direction.y = 0f;

                if (direction.sqrMagnitude < 0.01f)
                    direction = Vector3.forward;

                direction.Normalize();

                rb.AddForce(
                    (direction + Vector3.up * 0.35f) *
                    knockbackForce,
                    ForceMode.Impulse
                );
            }

            if (logHits)
            {
                Debug.Log(
                    "Zeus lightning struck " +
                    player.name,
                    this
                );
            }
        }
    }

    private void OnDestroy()
    {
        if (generatedMaterial != null)
            Destroy(generatedMaterial);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            damageRadius
        );

        Gizmos.DrawLine(
            transform.position,
            transform.position +
            Vector3.up * boltHeight
        );
    }
}
