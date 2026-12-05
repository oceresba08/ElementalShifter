
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ElementSource))]
public class DionysusFakeSource : MonoBehaviour
{
    public enum FakeEffect
    {
        ElementalCorruption,
        Slippery,
        AirTeleport,
        Heavy,
        Launch,
        Confusion
    }

    [Serializable]
    public class RandomEffect
    {
        public FakeEffect effect;

        [Min(0f)]
        public float weight = 1f;

        [Header("Effect Settings")]
        public float duration = 5f;
        public float strength = 5f;
    }

    [Header("Drunkenness")]
    public float drunkIncrease = 20f;

    [Header("Random Effects")]
    public List<RandomEffect> possibleEffects =
        new List<RandomEffect>();

    [Header("Teleport")]
    public LayerMask groundMask = ~0;
    public float teleportRadius = 25f;
    public float teleportHeight = 9f;
    public int teleportAttempts = 20;

    [Header("Visual Effects")]
    public GameObject fakeEffectVFX;
    public float vfxLifetime = 3f;

    [Header("Debug")]
    public bool logResults = true;

    private ElementSource source;

    void Awake()
    {
        source = GetComponent<ElementSource>();
    }

    void OnEnable()
    {
        if (source == null)
            source = GetComponent<ElementSource>();

        source.CollectedByPlayer += OnCollected;
    }

    void OnDisable()
    {
        if (source != null)
            source.CollectedByPlayer -= OnCollected;
    }

    void OnCollected(
        PlayerElements player,
        ElementData element)
    {
        if (player == null)
            return;

        DionysusDrunkManager drunk =
            player.GetComponent<DionysusDrunkManager>();

        if (drunk != null)
            drunk.AddDrunkenness(drunkIncrease);

        RandomEffect selected = ChooseEffect();

        if (selected == null)
            return;

        if (logResults)
        {
            Debug.Log(
                "[DIONYSUS] Fake " +
                (element != null ? element.name : "Element") +
                " activated " + selected.effect,
                this);
        }

        if (fakeEffectVFX != null)
        {
            GameObject vfx = Instantiate(
                fakeEffectVFX,
                player.transform.position,
                Quaternion.identity);

            Destroy(vfx, vfxLifetime);
        }

        DionysusDivineDeath divineDeath =
    player.GetComponent<DionysusDivineDeath>();

        if (divineDeath != null)
        {
            divineDeath.MarkFakeEffect(
                selected.effect.ToString());
        }

        StartCoroutine(ApplyEffect(player, selected));
    }

    RandomEffect ChooseEffect()
    {
        float totalWeight = 0f;

        foreach (RandomEffect entry in possibleEffects)
        {
            if (entry != null)
                totalWeight += Mathf.Max(0f, entry.weight);
        }

        if (totalWeight <= 0f)
            return null;

        float roll = UnityEngine.Random.Range(
            0f, totalWeight);

        foreach (RandomEffect entry in possibleEffects)
        {
            if (entry == null || entry.weight <= 0f)
                continue;

            roll -= entry.weight;

            if (roll <= 0f)
                return entry;
        }

        return possibleEffects[possibleEffects.Count - 1];
    }

    IEnumerator ApplyEffect(
        PlayerElements player,
        RandomEffect effect)
    {
        switch (effect.effect)
        {
            case FakeEffect.ElementalCorruption:
                yield return ApplyElementalCorruption(player, effect);
                break;

            case FakeEffect.Slippery:
                yield return Slippery(player, effect);
                break;

            case FakeEffect.AirTeleport:
                Teleport(player, effect);
                break;

            case FakeEffect.Heavy:
                yield return Heavy(player, effect);
                break;

            case FakeEffect.Launch:
                Launch(player, effect);
                break;

            case FakeEffect.Confusion:
                yield return Confusion(player, effect);
                break;
        }
    }

    // ---------------------------------
    // ELEMENTAL CORRUPTION
    // ---------------------------------


    IEnumerator ApplyElementalCorruption(
        PlayerElements player,
        RandomEffect effect)
    {
        PlayerDurability health =
            player.GetComponent<PlayerDurability>();

        if (health == null)
            yield break;

        float elapsed = 0f;
        float tick = 0f;

        while (elapsed < effect.duration)
        {
            elapsed += Time.deltaTime;
            tick += Time.deltaTime;

            if (tick >= 1f)
            {
                health.TakeDamage(
                    effect.strength,
                    Vector3.zero
                );

                tick = 0f;
            }

            yield return null;
        }
    }


    // ---------------------------------
    // SLIPPERY MOVEMENT
    // ---------------------------------

    IEnumerator Slippery(
        PlayerElements player,
        RandomEffect effect)
    {
        BallMotor motor =
            player.GetComponent<BallMotor>();

        if (motor == null)
            yield break;

        float originalAcceleration = motor.acceleration;
        float originalTorque = motor.rollingTorque;

        float multiplier =
            Mathf.Clamp01(effect.strength / 100f);

        motor.acceleration =
            originalAcceleration * multiplier;

        motor.rollingTorque =
            originalTorque * multiplier;

        yield return new WaitForSeconds(
            Mathf.Max(0f, effect.duration));

        if (motor != null)
        {
            motor.acceleration = originalAcceleration;
            motor.rollingTorque = originalTorque;
        }
    }

    // ---------------------------------
    // AIR TELEPORT
    // ---------------------------------

    void Teleport(
        PlayerElements player,
        RandomEffect effect)
    {
        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb == null)
            return;

        Vector3 origin = transform.position;

        for (int i = 0; i < teleportAttempts; i++)
        {
            Vector2 random =
                UnityEngine.Random.insideUnitCircle *
                teleportRadius;

            Vector3 rayOrigin = new Vector3(
                origin.x + random.x,
                origin.y + 100f,
                origin.z + random.y);

            if (!Physics.Raycast(
                rayOrigin,
                Vector3.down,
                out RaycastHit hit,
                250f,
                groundMask,
                QueryTriggerInteraction.Ignore))
                continue;

            Vector3 destination =
                hit.point +
                Vector3.up * teleportHeight;

            // Avoid teleporting into solid objects.
            if (Physics.CheckSphere(
                destination,
                0.7f,
                groundMask,
                QueryTriggerInteraction.Ignore))
                continue;

            rb.position = destination;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            return;
        }

        Debug.LogWarning(
            "[DIONYSUS] No valid teleport location.",
            this);
    }

    // ---------------------------------
    // HEAVY BALL
    // ---------------------------------

    IEnumerator Heavy(
        PlayerElements player,
        RandomEffect effect)
    {
        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb == null)
            yield break;

        float originalDrag = rb.linearDamping;
        bool originalGravity = rb.useGravity;

        rb.linearDamping =
            originalDrag + effect.strength;

        rb.useGravity = true;

        yield return new WaitForSeconds(
            Mathf.Max(0f, effect.duration));

        if (rb != null)
        {
            rb.linearDamping = originalDrag;
            rb.useGravity = originalGravity;
        }
    }

    // ---------------------------------
    // RANDOM LAUNCH
    // ---------------------------------

    void Launch(
        PlayerElements player,
        RandomEffect effect)
    {
        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb == null)
            return;

        Vector3 random =
            UnityEngine.Random.onUnitSphere;

        random.y = Mathf.Abs(random.y) + 0.6f;
        random.Normalize();

        rb.AddForce(
            random * effect.strength,
            ForceMode.VelocityChange);
    }

    // ---------------------------------
    // CONFUSION
    // ---------------------------------

    IEnumerator Confusion(
        PlayerElements player,
        RandomEffect effect)
    {
        BallMotor motor =
            player.GetComponent<BallMotor>();

        if (motor == null)
            yield break;

        // Temporarily reverse rolling acceleration
        // while retaining the normal movement system.
        float originalAcceleration =
            motor.acceleration;

        motor.acceleration =
            -Mathf.Abs(originalAcceleration);

        yield return new WaitForSeconds(
            Mathf.Max(0f, effect.duration));

        if (motor != null)
            motor.acceleration = originalAcceleration;
    }
}
