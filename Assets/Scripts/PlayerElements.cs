
using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerElements : MonoBehaviour
{
    [Header("Element Setup")]
    public ElementDatabase database;
    public ElementData startingElement;
    public Renderer[] visualRenderers;
    public Transform visualMount;
    public Transform effectsAnchor;

    public ElementData Current { get; private set; }
    public bool MixingEnabled { get; private set; }

    [Header("Transformation Permissions")]
    public bool shiftingEnabledAtStart = true;
    public bool ShiftingEnabled { get; private set; }

    public event Action<ElementData> ElementChanged;
    public event Action<string> Feedback;

    private GameObject activeAura;
    private GameObject activeVisual;

    [Header("Transformation Burst Settings")]
    [Min(0.1f)]
    public float transformationBurstLifetime = 3f;

    // ==========================================
    // ELEMENTAL CHARGE
    // ==========================================

    [Header("Elemental Charge Settings")]
    [Min(1)]
    public int maxElementalCharge = 6;

    [Min(0)]
    public int startingElementalCharge = 0;

    public int CurrentElementalCharge { get; private set; }

    public int MaxElementalCharge =>
        Mathf.Max(1, maxElementalCharge);

    public float ElementalChargeFraction =>
        (float)CurrentElementalCharge / MaxElementalCharge;

    public event Action<int, int> ChargeChanged;

    private void Start()
    {
        ShiftingEnabled = shiftingEnabledAtStart;

        CurrentElementalCharge = Mathf.Clamp(
            startingElementalCharge,
            0,
            MaxElementalCharge
        );

        if (startingElement != null)
        {
            ApplyElement(startingElement);
        }

        NotifyChargeChanged();
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            ShiftingEnabled = !ShiftingEnabled;

            Feedback?.Invoke(
                ShiftingEnabled
                    ? "SHIFTING: ON"
                    : "SHIFTING: OFF"
            );
        }

        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            MixingEnabled = !MixingEnabled;

            Feedback?.Invoke(
                MixingEnabled
                    ? "FUSION MODE: ON"
                    : "FUSION MODE: OFF"
            );
        }
    }

    // ==========================================
    // ELEMENT ABSORPTION
    // ==========================================

    public bool Absorb(ElementData incoming)
    {
        if (incoming == null || !ShiftingEnabled)
            return false;

        // Prevent duplicate collection.
        if (Current != null && Current.id == incoming.id)
            return false;

        // Normal transformation
        if (Current == null || !MixingEnabled)
        {
            ApplyElement(incoming);
            AddElementalCharge(1);
            return true;
        }

        // Fusion transformation
        if (database != null &&
            database.TryFuse(
                Current,
                incoming,
                out ElementData fused))
        {
            if (fused == null)
                return false;

            // Do not consume a source if the fusion
            // would leave the form unchanged.
            if (Current != null &&
                Current.id == fused.id)
                return false;

            ApplyElement(fused);
            AddElementalCharge(1);

            Feedback?.Invoke(
                "FUSION: " +
                fused.name.ToUpperInvariant()
            );

            return true;
        }

        Feedback?.Invoke("NO MATCHING FUSION");
        return false;
    }

    // ==========================================
    // CHARGE MANAGEMENT
    // ==========================================

    public void AddElementalCharge(int amount)
    {
        if (amount <= 0)
            return;

        int previous = CurrentElementalCharge;

        CurrentElementalCharge = Mathf.Clamp(
            CurrentElementalCharge + amount,
            0,
            MaxElementalCharge
        );

        if (previous != CurrentElementalCharge)
            NotifyChargeChanged();
    }

    public bool TrySpendElementalCharge(int amount)
    {
        if (amount < 0 ||
            CurrentElementalCharge < amount)
        {
            return false;
        }

        if (amount == 0)
            return true;

        CurrentElementalCharge -= amount;

        NotifyChargeChanged();
        return true;
    }

    public void ResetElementalCharge()
    {
        CurrentElementalCharge = 0;
        NotifyChargeChanged();
    }

    private void NotifyChargeChanged()
    {
        ChargeChanged?.Invoke(
            CurrentElementalCharge,
            MaxElementalCharge
        );
    }

    // ==========================================
    // ELEMENT TRANSFORMATION
    // ==========================================

    public void ApplyElement(ElementData next)
    {
        if (next == null)
            return;

        bool changedForm =
            Current == null ||
            Current.id != next.id;

        Current = next;

        // Remove previous custom model.
        if (activeVisual != null)
        {
            Destroy(activeVisual);
            activeVisual = null;
        }

        bool usesCustomMesh =
            next.visualPrefab != null;

        if (visualRenderers != null)
        {
            foreach (Renderer r in visualRenderers)
            {
                if (r == null)
                    continue;

                r.enabled = !usesCustomMesh;

                if (!usesCustomMesh &&
                    next.appearanceMaterial != null)
                {
                    r.sharedMaterial =
                        next.appearanceMaterial;
                }
            }
        }

        // Spawn the elemental ball model.
        if (usesCustomMesh)
        {
            activeVisual = Instantiate(
                next.visualPrefab,
                visualMount != null
                    ? visualMount
                    : transform
            );

            activeVisual.transform.localPosition =
                Vector3.zero;

            activeVisual.transform.localRotation =
                Quaternion.identity;

            foreach (Collider collider in
                activeVisual.GetComponentsInChildren<Collider>())
            {
                collider.enabled = false;
            }
        }

        // Replace looping aura.
        if (activeAura != null)
        {
            Destroy(activeAura);
            activeAura = null;
        }

        if (next.loopingAuraPrefab != null)
        {
            activeAura = Instantiate(
                next.loopingAuraPrefab,
                effectsAnchor != null
                    ? effectsAnchor
                    : transform
            );

            activeAura.transform.localPosition =
                Vector3.zero;
        }

        // Play transformation burst.
        if (changedForm &&
            next.transformationBurstPrefab != null)
        {
            Vector3 position =
                effectsAnchor != null
                    ? effectsAnchor.position
                    : transform.position;

            GameObject burst = Instantiate(
                next.transformationBurstPrefab,
                position,
                Quaternion.identity
            );

            Destroy(
                burst,
                transformationBurstLifetime
            );
        }

        // Save discovered element.
        PlayerPrefs.SetInt(
            "ElementUnlocked_" + next.id,
            1
        );

        PlayerPrefs.Save();

        ElementChanged?.Invoke(next);

        Feedback?.Invoke(
            "ABSORBED: " +
            next.id.ToString().ToUpperInvariant()
        );
    }

    public bool HasDiscovered(ElementData element)
    {
        return element != null &&
            PlayerPrefs.GetInt(
                "ElementUnlocked_" + element.id,
                0
            ) == 1;
    }
}
/*using TMPro;
using UnityEngine;

public class VoidScreenUI : MonoBehaviour
{
    [SerializeField] private EnemyLayers enemy;
    [SerializeField] private PlayerElements playerElements;
    public VoidWorldUI voidWorldUI;

    [Header("GHUD UI")]
    [SerializeField] private TMP_Text currentVoidElement;
    [SerializeField] private TMP_Text elementNameText;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (enemy == null) enemy = GetComponentInParent<EnemyLayers>();
    }

    private void LateUpdate()
    {
        RefreshUI();
    }

    private void RefreshUI()
    {
        ElementData outer = enemy.CurrentLayer;
        ElementData current = playerElements.Current;
        currentVoidElement.text = NameOf(outer);
        currentVoidElement.color = ColorOf(outer);
        elementNameText.text = NameOf(current);
        elementNameText.color = ColorOf(current);
    }
    // Update is called once per frame
    void Update()
    {
        if (voidWorldUI.activelyAbsorbing)
        {

        }
    }
    private static string NameOf(ElementData e)
    {
        if (e == null) return "NONE";
        string name = e.name;
        if (name.StartsWith("E_")) name = name.Substring(2);
        return name.ToUpperInvariant();
    }

    private static Color ColorOf(ElementData e)
    {
        if (e == null || e.appearanceMaterial == null)
            return new Color(0.72f, 0.6f, 1f);
        Material m = e.appearanceMaterial;
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }
}*/

