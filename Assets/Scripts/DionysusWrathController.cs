using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Long reversed controls + shifting color grades.
// Wrath can begin from either the level director or player toxicity.
public class DionysusWrathController : MonoBehaviour
{
    [System.Serializable]
    public class ColorMood
    {
        public string name = "Dream";
        public Color filter = new Color(1f, .65f, .85f);
        [Range(-100f, 100f)] public float saturation = 55f;
        [Range(-100f, 100f)] public float contrast = 12f;
        [Range(-5f, 5f)] public float exposure = 0f;
        [Range(-180f, 180f)] public float hueShift = 0f;
        [Min(.1f)] public float holdSeconds = 5f;
    }

    [Header("References")]
    public BallMotor playerMotor;
    public MonoBehaviour levelDirector;
    public DionysusDrunkManager drunkManager;
    public TMP_Text warningText;

    [Header("Wrath Activation")]
    public bool automaticallyFollowDirector = true;
    public bool testWrathOnStart = false;
    public bool wrathActive;

    [Header("Toxicity Triggers Wrath")]
    [Tooltip("Any normal Wrath trigger immediately raises toxicity to this minimum.")]
    [Range(0f, 100f)] public float minimumToxicityOnWrath = 60f;
    [Tooltip("If toxicity reaches this level first, Wrath begins early.")]
    public bool triggerWrathFromToxicity = true;
    [Range(0f, 100f)] public float toxicityWrathThreshold = 60f;
    [Tooltip("Once toxicity triggers Wrath, lowering toxicity will not stop it.")]
    public bool keepToxicityTriggeredWrathActive = true;
    [Header("Control Reversal")]
    public bool reverseControlsDuringWrath = true;
    [Min(0f)] public float minSecondsBetweenReversals = 1f;
    [Min(0f)] public float maxSecondsBetweenReversals = 2.5f;
    [Min(.5f)] public float reversedSeconds = 12f;
    [Min(0f)] public float toxicityPerReversal = 3f;

    [Header("Environment Color Cycling")]
    public bool cycleColors = true;
    public ColorMood[] colorMoods;
    [Min(.05f)] public float fadeSeconds = 2.5f;
    [Range(0f, 1f)] public float colorVolumeWeight = 1f;
    [Min(0f)] public float toxicityPerColorChange = 2f;
    public float volumePriority = 200f;
    public int volumeLayer = 0;
    public bool chooseRandomMood = true;

    [Header("Warnings")]
    [Min(0f)] public float warningLeadSeconds = .45f;
    [Min(0f)] public float warningHoldSeconds = 1.7f;
    public bool logEvents = false;

    [Header("Debug")]
    public string activeColorMood = "None";
    public bool startedByToxicity;
    public bool ControlsReversed { get; private set; }

    private bool toxicityWrathLatched;
    private bool explicitlyStopped;
    private float originalInputMultiplier = 1f;
    private bool capturedMovement;
    private Coroutine controlLoop, colorLoop, messageLoop;
    private Volume wrathVolume;
    private VolumeProfile wrathProfile;
    private ColorAdjustments grading;
    private int lastMoodIndex = -1;

    private void Reset() => InstallDefaultMoods();

    private void Awake()
    {
        FindPlayer();
        if (colorMoods == null || colorMoods.Length == 0) InstallDefaultMoods();
    }

    private void Start()
    {
        if (testWrathOnStart) BeginWrath();
    }

    private void Update()
    {
        if (drunkManager == null || playerMotor == null) FindPlayer();

        // Early Wrath is latched. Water recovery cannot undo divine anger.
        if (triggerWrathFromToxicity && !explicitlyStopped && drunkManager != null &&
            drunkManager.Drunkenness >= toxicityWrathThreshold)
        {
            if (!toxicityWrathLatched) startedByToxicity = !wrathActive;
            toxicityWrathLatched = true;
        }

        bool directorActive = false;
        bool directorKnown = automaticallyFollowDirector && levelDirector != null &&
            ReadDirectorFlag(levelDirector, "WrathActive", out directorActive);
        bool directorWantsWrath = directorKnown && directorActive;
        bool toxicityWantsWrath = toxicityWrathLatched && keepToxicityTriggeredWrathActive;

        if (!wrathActive && !explicitlyStopped && (directorWantsWrath || toxicityWantsWrath))
            BeginWrath();
        else if (wrathActive && directorKnown && !directorWantsWrath && !toxicityWantsWrath)
            StopWrathInternal(false);
    }

    [ContextMenu("TEST: Begin Dionysus Wrath")]
    public void BeginWrath()
    {
        if (!Application.isPlaying || wrathActive) return;
        FindPlayer();
        if (playerMotor == null)
        {
            Debug.LogWarning("[DIONYSUS] Player BallMotor not found.", this);
            return;
        }
        explicitlyStopped = false;
        originalInputMultiplier = playerMotor.externalInputMultiplier;
        capturedMovement = true;
        wrathActive = true;

        // A genuine Wrath never reduces toxicity if it's already above 60.
        if (drunkManager != null && drunkManager.Drunkenness < minimumToxicityOnWrath)
            drunkManager.SetDrunkenness(minimumToxicityOnWrath);

        SetControlsReversed(false);
        EnsureColorVolume();
        if (wrathVolume != null) wrathVolume.weight = 0f;
        ShowWarning(startedByToxicity
            ? "TOO INTOXICATED TO BE OF USE! DIONYSUS'S WRATH!"
            : "DIONYSUS'S WRATH: REALITY UNRAVELS!", 2.4f);
        controlLoop = StartCoroutine(ControlLoop());
        colorLoop = StartCoroutine(ColorLoop());
        if (logEvents) Debug.Log("[DIONYSUS] Wrath started. Toxicity: " +
            (drunkManager != null ? drunkManager.Drunkenness.ToString("F1") : "unknown"), this);
    }

    [ContextMenu("TEST: Stop Dionysus Wrath")]
    public void StopWrath() => StopWrathInternal(true);

    private void StopWrathInternal(bool manual)
    {
        if (manual) explicitlyStopped = true;
        if (!wrathActive && !capturedMovement) return;
        wrathActive = false;
        if (controlLoop != null) StopCoroutine(controlLoop);
        if (colorLoop != null) StopCoroutine(colorLoop);
        if (messageLoop != null) StopCoroutine(messageLoop);
        controlLoop = colorLoop = messageLoop = null;
        ControlsReversed = false;
        if (capturedMovement && playerMotor != null)
            playerMotor.externalInputMultiplier = originalInputMultiplier;
        capturedMovement = false;
        if (warningText != null) warningText.text = "";
        if (wrathVolume != null) wrathVolume.weight = 0f;
        activeColorMood = "None";
        if (logEvents) Debug.Log("[DIONYSUS] Wrath stopped.", this);
    }

    private IEnumerator ControlLoop()
    {
        while (wrathActive)
        {
            yield return new WaitForSeconds(Random.Range(
                Mathf.Max(0f, minSecondsBetweenReversals),
                Mathf.Max(minSecondsBetweenReversals, maxSecondsBetweenReversals)));
            if (!wrathActive || !reverseControlsDuringWrath) continue;
            ShowWarning("YOUR PATH HAS TURNED AGAINST YOU!", warningLeadSeconds);
            if (warningLeadSeconds > 0f) yield return new WaitForSeconds(warningLeadSeconds);
            if (!wrathActive) yield break;
            SetControlsReversed(true);
            if (drunkManager != null && toxicityPerReversal > 0f)
                drunkManager.AddDrunkenness(toxicityPerReversal);
            ShowWarning("CONTROLS REVERSED!", warningHoldSeconds);
            yield return new WaitForSeconds(Mathf.Max(.5f, reversedSeconds));
            if (!wrathActive) yield break;
            SetControlsReversed(false);
        }
    }

    private IEnumerator ColorLoop()
    {
        if (!cycleColors || grading == null) yield break;
        while (wrathActive)
        {
            int next = ChooseMood();
            if (next < 0) yield break;
            ColorMood mood = colorMoods[next];
            activeColorMood = mood.name;
            if (drunkManager != null && toxicityPerColorChange > 0f)
                drunkManager.AddDrunkenness(toxicityPerColorChange);

            float duration = Mathf.Max(.05f, fadeSeconds);
            Color fromColor = grading.colorFilter.value;
            float fromSat = grading.saturation.value;
            float fromContrast = grading.contrast.value;
            float fromExposure = grading.postExposure.value;
            float fromHue = grading.hueShift.value;
            float fromWeight = wrathVolume.weight;
            for (float elapsed = 0f; elapsed < duration && wrathActive; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                grading.colorFilter.value = Color.Lerp(fromColor, mood.filter, t);
                grading.saturation.value = Mathf.Lerp(fromSat, mood.saturation, t);
                grading.contrast.value = Mathf.Lerp(fromContrast, mood.contrast, t);
                grading.postExposure.value = Mathf.Lerp(fromExposure, mood.exposure, t);
                grading.hueShift.value = Mathf.LerpAngle(fromHue, mood.hueShift, t);
                wrathVolume.weight = Mathf.Lerp(fromWeight, colorVolumeWeight, t);
                yield return null;
            }
            if (!wrathActive) yield break;
            grading.colorFilter.value = mood.filter;
            grading.saturation.value = mood.saturation;
            grading.contrast.value = mood.contrast;
            grading.postExposure.value = mood.exposure;
            grading.hueShift.value = mood.hueShift;
            wrathVolume.weight = colorVolumeWeight;
            yield return new WaitForSeconds(Mathf.Max(.1f, mood.holdSeconds));
        }
    }

    private int ChooseMood()
    {
        if (colorMoods == null || colorMoods.Length == 0) return -1;
        int index;
        if (chooseRandomMood && colorMoods.Length > 1)
        {
            index = Random.Range(0, colorMoods.Length - 1);
            if (index >= lastMoodIndex) index++;
        }
        else index = (lastMoodIndex + 1) % colorMoods.Length;
        lastMoodIndex = index;
        return index;
    }

    private void EnsureColorVolume()
    {
        if (wrathVolume != null) return;
        GameObject root = new GameObject("Dionysus_Wrath_Color_Only_Volume");
        root.transform.SetParent(transform, false);
        root.layer = Mathf.Clamp(volumeLayer, 0, 31);
        wrathVolume = root.AddComponent<Volume>();
        wrathVolume.isGlobal = true;
        wrathVolume.priority = volumePriority;
        wrathVolume.weight = 0f;
        wrathProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        wrathProfile.name = "Dionysus_Wrath_Runtime_Profile";
        wrathVolume.profile = wrathProfile;
        grading = wrathProfile.Add<ColorAdjustments>(true);
        grading.colorFilter.Override(Color.white);
        grading.saturation.Override(0f);
        grading.contrast.Override(0f);
        grading.postExposure.Override(0f);
        grading.hueShift.Override(0f);
    }

    private void SetControlsReversed(bool reversed)
    {
        ControlsReversed = reversed;
        if (playerMotor != null)
            playerMotor.externalInputMultiplier = reversed
                ? -Mathf.Abs(originalInputMultiplier) : originalInputMultiplier;
    }

    private void ShowWarning(string message, float seconds)
    {
        if (warningText == null)
        {
            if (logEvents) Debug.Log("[DIONYSUS] " + message, this);
            return;
        }
        if (messageLoop != null) StopCoroutine(messageLoop);
        warningText.text = message;
        messageLoop = StartCoroutine(ClearWarning(Mathf.Max(.05f, seconds)));
    }

    private IEnumerator ClearWarning(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (warningText != null) warningText.text = "";
        messageLoop = null;
    }

    private void FindPlayer()
    {
        if (playerMotor == null) playerMotor = FindFirstObjectByType<BallMotor>();
        if (drunkManager == null) drunkManager = FindFirstObjectByType<DionysusDrunkManager>();
    }

    private static bool ReadDirectorFlag(MonoBehaviour director, string name, out bool value)
    {
        value = false;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        System.Type type = director.GetType();
        PropertyInfo p = type.GetProperty(name, flags);
        if (p != null && p.PropertyType == typeof(bool))
        {
            value = (bool)p.GetValue(director);
            return true;
        }
        FieldInfo f = type.GetField(name, flags);
        if (f == null || f.FieldType != typeof(bool)) return false;
        value = (bool)f.GetValue(director);
        return true;
    }

    private void InstallDefaultMoods()
    {
        colorMoods = new ColorMood[]
        {
            new ColorMood { name = "Wine Fever", filter = new Color(1f, .40f, .73f), saturation = 80f, contrast = 20f, exposure = .05f, hueShift = 10f, holdSeconds = 5f },
            new ColorMood { name = "Bleached Memory", filter = new Color(.80f, .92f, 1f), saturation = -85f, contrast = -30f, exposure = .30f, hueShift = -20f, holdSeconds = 4f },
            new ColorMood { name = "Electric Vineyard", filter = new Color(.65f, 1f, .50f), saturation = 95f, contrast = 32f, exposure = -.05f, hueShift = 85f, holdSeconds = 5f },
            new ColorMood { name = "Royal Delirium", filter = new Color(.66f, .45f, 1f), saturation = 55f, contrast = 15f, exposure = -.15f, hueShift = -65f, holdSeconds = 6f },
            new ColorMood { name = "Sunset Mirage", filter = new Color(1f, .65f, .34f), saturation = 30f, contrast = -5f, exposure = .25f, hueShift = 40f, holdSeconds = 5f }
        };
    }

    private void OnDisable() => StopWrathInternal(false);

    private void OnDestroy()
    {
        if (wrathVolume != null) Destroy(wrathVolume.gameObject);
        if (wrathProfile != null) Destroy(wrathProfile);
    }
}
