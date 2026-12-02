
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class DivineChargeAbility : MonoBehaviour
{
    public enum DivinePatron
    {
        Demeter,
        Zeus,
        Poseidon
    }

    [Header("Level's God")]
    public DivinePatron patron = DivinePatron.Demeter;

    [Header("Player References")]
    public PlayerElements elements;
    public PlayerDurability durability;
    public Rigidbody ballRigidbody;

    [Header("Divine Charge")]
    [Min(1)] public int activationCost = 3;
    [Min(0.1f)] public float blessingDuration = 10f;

    [Header("Demeter's Blessing")]
    [Min(0f)] public float demeterInstantHeal = 20f;
    [Min(0f)] public float demeterHealPerSecond = 2f;

    [Header("Zeus's Blessing")]
    [Min(0f)] public float zeusAcceleration = 9f;
    [Min(0.1f)] public float zeusMaxHorizontalSpeed = 16f;

    [Header("Poseidon's Blessing")]
    [Min(0f)] public float poseidonInstantHeal = 10f;
    [Min(0f)] public float poseidonHealPerSecond = 3f;

    [Header("Optional Visuals")]
    public Transform effectsAnchor;
    public GameObject activationBurstPrefab;
    public GameObject blessingAuraPrefab;
    public float burstLifetime = 3f;

    [Header("Optional HUD")]
    public TMP_Text blessingStatusText;

    public bool IsBlessingActive { get; private set; }
    public float TimeRemaining { get; private set; }

    public float BlessingProgress =>
        blessingDuration > 0f
        ? Mathf.Clamp01(TimeRemaining / blessingDuration)
        : 0f;

    private GameObject activeAura;
    private float healingAccumulator;

    private void Awake()
    {
        if (elements == null)
            elements = GetComponent<PlayerElements>();

        if (durability == null)
            durability = GetComponent<PlayerDurability>();

        if (ballRigidbody == null)
            ballRigidbody = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        UpdateHUD();
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            TryActivateBlessing();
        }

        if (IsBlessingActive)
        {
            TimeRemaining -= Time.deltaTime;

            if (patron == DivinePatron.Demeter ||
                patron == DivinePatron.Poseidon)
            {
                healingAccumulator += Time.deltaTime;

                while (healingAccumulator >= 1f)
                {
                    healingAccumulator -= 1f;

                    if (durability != null)
                    {
                        float amount =
                            patron == DivinePatron.Demeter
                            ? demeterHealPerSecond
                            : poseidonHealPerSecond;

                        durability.Heal(amount);
                    }
                }
            }

            if (TimeRemaining <= 0f)
                EndBlessing();
        }

        UpdateHUD();
    }

    private void FixedUpdate()
    {
        if (!IsBlessingActive ||
            patron != DivinePatron.Zeus ||
            ballRigidbody == null)
        {
            return;
        }

        Vector3 horizontalVelocity =
            ballRigidbody.linearVelocity;

        horizontalVelocity.y = 0f;

        // Boost existing movement without
        // launching the player upward.
        if (horizontalVelocity.sqrMagnitude < 0.01f)
            return;

        if (horizontalVelocity.magnitude >=
            zeusMaxHorizontalSpeed)
        {
            return;
        }

        ballRigidbody.AddForce(
            horizontalVelocity.normalized *
                zeusAcceleration,
            ForceMode.Acceleration
        );
    }

    public bool TryActivateBlessing()
    {
        if (IsBlessingActive || elements == null)
            return false;

        // Avoid spending energy on a blessing
        // that cannot work.
        if (patron == DivinePatron.Zeus &&
            ballRigidbody == null)
        {
            Debug.LogWarning(
                "Zeus's Blessing requires a Rigidbody.",
                this
            );
            return false;
        }

        if (patron != DivinePatron.Zeus &&
            durability == null)
        {
            Debug.LogWarning(
                "Healing blessings require PlayerDurability.",
                this
            );
            return false;
        }

        if (!elements.TrySpendElementalCharge(
            activationCost))
        {
            Debug.Log(
                "Not enough elemental charge for Demigod Mode.",
                this
            );
            return false;
        }

        IsBlessingActive = true;
        TimeRemaining = blessingDuration;
        healingAccumulator = 0f;

        if (patron == DivinePatron.Demeter)
            durability.Heal(demeterInstantHeal);

        else if (patron == DivinePatron.Poseidon)
            durability.Heal(poseidonInstantHeal);

        SpawnBlessingVisuals();

        Debug.Log(
            patron + "'s Blessing activated!",
            this
        );

        UpdateHUD();
        return true;
    }

    private void SpawnBlessingVisuals()
    {
        Transform anchor =
            effectsAnchor != null
            ? effectsAnchor
            : transform;

        if (activationBurstPrefab != null)
        {
            GameObject burst = Instantiate(
                activationBurstPrefab,
                anchor.position,
                Quaternion.identity
            );

            Destroy(burst, burstLifetime);
        }

        if (blessingAuraPrefab != null)
        {
            activeAura = Instantiate(
                blessingAuraPrefab,
                anchor,
                false
            );

            activeAura.transform.localPosition =
                Vector3.zero;
        }
    }

    private void EndBlessing()
    {
        IsBlessingActive = false;
        TimeRemaining = 0f;
        healingAccumulator = 0f;

        if (activeAura != null)
        {
            Destroy(activeAura);
            activeAura = null;
        }

        UpdateHUD();
    }

    private void UpdateHUD()
    {
        if (blessingStatusText == null)
            return;

        string blessingName = GetBlessingName();

        if (IsBlessingActive)
        {
            blessingStatusText.text =
                blessingName + "  " +
                Mathf.CeilToInt(TimeRemaining) + "s";
        }
        else if (elements != null &&
                 elements.CurrentElementalCharge >=
                 activationCost)
        {
            blessingStatusText.text =
                "E: " + blessingName + " READY";
        }
        else
        {
            blessingStatusText.text =
                "E: DIVINE CHARGE " +
                (elements != null
                    ? elements.CurrentElementalCharge
                    : 0) +
                "/" + activationCost;
        }
    }

    private string GetBlessingName()
    {
        switch (patron)
        {
            case DivinePatron.Demeter:
                return "VERDANT GRACE";
            case DivinePatron.Zeus:
                return "THUNDERSTRIDE";
            case DivinePatron.Poseidon:
                return "OCEAN'S FAVOR";
            default:
                return "DIVINE BLESSING";
        }
    }

    private void OnDisable()
    {
        if (IsBlessingActive)
            EndBlessing();
    }
}
