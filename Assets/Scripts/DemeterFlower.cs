
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public class DemeterFlower : MonoBehaviour
{
    [Header("Random Flower Models")]
    [Tooltip("Drag your different flower visual prefabs here.")]
    public GameObject[] flowerModelPrefabs;

    [Tooltip("Optional. Automatically created if empty.")]
    public Transform flowerModelMount;

    [Header("Random Flower Colors")]
    public bool randomizeColor = true;

    [Tooltip("If checked, only renderers with Petal, Bloom, or FlowerHead in their names change color.")]
    public bool tintOnlyNamedPetals = false;

    public Color[] possibleColors = new Color[]
    {
        new Color(1f, 0.35f, 0.65f),    // Pink
        new Color(0.65f, 0.45f, 1f),    // Purple
        new Color(1f, 0.8f, 0.2f),      // Yellow
        new Color(0.35f, 0.85f, 1f),   // Cyan
        new Color(1f, 0.25f, 0.3f),    // Red
        new Color(0.45f, 1f, 0.6f)     // Mint
    };

    [Header("Touch Explosion")]
    public bool explodeOnPlayerTouch = true;

    [Tooltip("Leave OFF so flowers stay until touched.")]
    public bool explodeAutomatically = false;

    [Min(0.1f)]
    public float automaticExplosionDelay = 5f;

    [Header("Explosion Damage")]
    [Min(0f)]
    public float damage = 8f;

    [Tooltip("Only used if automatic explosions are enabled.")]
    [Min(0.1f)]
    public float blastRadius = 1.5f;

    [Header("Player Knockback")]
    [Min(0f)]
    public float horizontalLaunchSpeed = 12f;

    [Min(0f)]
    public float upwardLaunchSpeed = 15f;

    [Header("Particle Effects")]
    public GameObject warningVFX;
    public GameObject burstVFX;

    [Min(0.1f)]
    public float effectsLifetime = 3f;

    [Header("Debug")]
    public bool logEvents = false;

    private Color selectedColor = Color.magenta;
    private GameObject activeFlowerModel;
    private GameObject activeWarningVFX;
    private MaterialPropertyBlock colorBlock;
    private bool exploded;

    public Color SelectedColor => selectedColor;

    private void Awake()
    {
        SphereCollider trigger =
            GetComponent<SphereCollider>();

        trigger.isTrigger = true;

        colorBlock = new MaterialPropertyBlock();

        // Automatically make the mount if missing.
        if (flowerModelMount == null)
        {
            GameObject mount = new GameObject(
                "FlowerModelMount"
            );

            mount.transform.SetParent(
                transform,
                false
            );

            flowerModelMount = mount.transform;
        }

        ChooseRandomColor();
    }

    private void Start()
    {
        SpawnRandomFlowerModel();
        SpawnWarningEffect();

        // No countdown unless explicitly enabled.
        if (explodeAutomatically)
        {
            StartCoroutine(AutomaticExplosion());
        }
    }

    private void ChooseRandomColor()
    {
        if (randomizeColor &&
            possibleColors != null &&
            possibleColors.Length > 0)
        {
            int index = Random.Range(
                0,
                possibleColors.Length
            );

            selectedColor = possibleColors[index];
        }
    }

    private void SpawnRandomFlowerModel()
    {
        if (flowerModelPrefabs == null ||
            flowerModelPrefabs.Length == 0)
        {
            Debug.LogWarning(
                "DemeterFlower: No flower models assigned!",
                this
            );
            return;
        }

        // Choose from valid assigned prefabs.
        List<GameObject> validModels =
            new List<GameObject>();

        foreach (GameObject prefab in flowerModelPrefabs)
        {
            if (prefab != null)
                validModels.Add(prefab);
        }

        if (validModels.Count == 0)
            return;

        int randomIndex = Random.Range(
            0,
            validModels.Count
        );

        GameObject selectedPrefab =
            validModels[randomIndex];

        activeFlowerModel = Instantiate(
            selectedPrefab,
            flowerModelMount,
            false
        );

        activeFlowerModel.transform.localPosition =
            Vector3.zero;

        activeFlowerModel.transform.localRotation =
            Quaternion.identity;

        // The model is decorative.
        // Only the root hazard trigger should detect touch.
        Collider[] modelColliders =
            activeFlowerModel
                .GetComponentsInChildren<Collider>(true);

        foreach (Collider col in modelColliders)
        {
            col.enabled = false;
        }

        ApplyColorToModel(activeFlowerModel);

        if (logEvents)
        {
            Debug.Log(
                "Demeter spawned model: " +
                selectedPrefab.name,
                this
            );
        }
    }

    private void ApplyColorToModel(GameObject model)
    {
        Renderer[] renderers =
            model.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer renderer in renderers)
        {
            if (renderer is ParticleSystemRenderer)
                continue;

            if (tintOnlyNamedPetals)
            {
                string objectName =
                    renderer.gameObject.name.ToLowerInvariant();

                bool isPetal =
                    objectName.Contains("petal") ||
                    objectName.Contains("bloom") ||
                    objectName.Contains("flowerhead");

                if (!isPetal)
                    continue;
            }

            renderer.GetPropertyBlock(colorBlock);

            // Unity URP Lit material color.
            colorBlock.SetColor(
                "_BaseColor",
                selectedColor
            );

            // Compatibility with other shaders.
            colorBlock.SetColor(
                "_Color",
                selectedColor
            );

            renderer.SetPropertyBlock(colorBlock);
        }
    }

    private void SpawnWarningEffect()
    {
        if (warningVFX == null)
            return;

        activeWarningVFX = Instantiate(
            warningVFX,
            transform.position,
            Quaternion.identity,
            transform
        );

        ColorParticleSystems(activeWarningVFX);
    }

    private void ColorParticleSystems(GameObject effect)
    {
        if (effect == null)
            return;

        ParticleSystem[] systems =
            effect.GetComponentsInChildren<
                ParticleSystem>(true);

        foreach (ParticleSystem system in systems)
        {
            system.Stop(
                true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear
            );

            ParticleSystem.MainModule main =
                system.main;

            main.startColor = selectedColor;
        }

        foreach (ParticleSystem system in systems)
        {
            system.Play();
        }
    }

    private IEnumerator AutomaticExplosion()
    {
        yield return new WaitForSeconds(
            Mathf.Max(0.1f, automaticExplosionDelay)
        );

        if (!exploded)
            Explode(null);
    }

    private void OnTriggerEnter(Collider other)
    {
        CheckPlayerTouch(other);
    }

    private void OnTriggerStay(Collider other)
    {
        CheckPlayerTouch(other);
    }

    private void CheckPlayerTouch(Collider other)
    {
        if (exploded || !explodeOnPlayerTouch)
            return;

        PlayerDurability player =
            other.GetComponentInParent<PlayerDurability>();

        if (player == null)
            return;

        Explode(player);
    }

    private void Explode(PlayerDurability touchingPlayer)
    {
        if (exploded)
            return;

        exploded = true;

        // Damage and launch immediately.
        if (touchingPlayer != null)
        {
            HitPlayer(touchingPlayer);
        }
        else
        {
            // Optional automatic area explosion.
            Collider[] hits = Physics.OverlapSphere(
                transform.position,
                blastRadius,
                ~0,
                QueryTriggerInteraction.Collide
            );

            HashSet<PlayerDurability> hitPlayers =
                new HashSet<PlayerDurability>();

            foreach (Collider hit in hits)
            {
                PlayerDurability player =
                    hit.GetComponentInParent<PlayerDurability>();

                if (player != null &&
                    hitPlayers.Add(player))
                {
                    HitPlayer(player);
                }
            }
        }

        // Matching-color explosion effect.
        if (burstVFX != null)
        {
            GameObject burst = Instantiate(
                burstVFX,
                transform.position,
                Quaternion.identity
            );

            ColorParticleSystems(burst);

            Destroy(
                burst,
                Mathf.Max(0.1f, effectsLifetime)
            );
        }

        // Remove the looping warning effect.
        if (activeWarningVFX != null)
        {
            activeWarningVFX.SetActive(false);
            Destroy(activeWarningVFX);
        }

        if (logEvents)
        {
            Debug.Log(
                "Demeter flower exploded: " + name,
                this
            );
        }

        // Flower disappears ONLY after exploding.
        Destroy(gameObject);
    }

    private void HitPlayer(PlayerDurability player)
    {
        if (player == null)
            return;

        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb == null)
            rb = player.GetComponentInParent<Rigidbody>();

        if (rb == null)
            rb = player.GetComponentInChildren<Rigidbody>();

        // Preserve existing damage.
        player.TakeDamage(damage, Vector3.zero);

        if (rb == null || rb.isKinematic)
            return;

        Vector3 away =
            rb.worldCenterOfMass - transform.position;

        away.y = 0f;

        if (away.sqrMagnitude < 0.001f)
        {
            away = player.transform.forward;
            away.y = 0f;
        }

        if (away.sqrMagnitude < 0.001f)
            away = Vector3.forward;

        away.Normalize();

        // Instant physical launch.
        rb.WakeUp();

        rb.linearVelocity = new Vector3(
            away.x * horizontalLaunchSpeed,
            Mathf.Max(
                rb.linearVelocity.y,
                upwardLaunchSpeed
            ),
            away.z * horizontalLaunchSpeed
        );
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;

        Gizmos.DrawWireSphere(
            transform.position,
            blastRadius
        );
    }
}
