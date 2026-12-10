using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Presentation only: reads the current mood; never triggers Wrath or changes gameplay.
[DisallowMultipleComponent]
[DefaultExecutionOrder(500)]
public class GodMoodHUD : MonoBehaviour
{
    public enum God { AutoFromScene, Demeter, Zeus, Poseidon, Hades, Artemis, Apollo, Athena, Nyx, Dionysus, Eris }
    [Header("Identity")]
    public God god = God.AutoFromScene;
    public bool correctTitle = true;
    [Header("Existing HUD")]
    public GameHUDController hud;
    public TMP_Text titleText;
    public TMP_Text descriptionText;
    public Image moodFill;
    public TMP_Text moodText;
    public TMP_Text percentageText;
    [Header("Mood Colors")]
    public bool colorMoodFill = true;
    public bool colorMoodText = true;
    public bool colorTitle = true;
    public bool colorDescription = true;
    public bool colorPercentage = true;
    [Range(0f, 1f)] public float textLightening = 0.22f;
    [SerializeField] private Color currentMoodColor = Color.white;
    [Header("Optional explicit sources")]
    public GodWrathController godWrath;
    public EnvironmentWrathDirector levelDirector;
    public ForestWrathDirector forestDirector;
    public DionysusWrathController dionysus;
    public ErisAngerDirector erisAnger;
    public ErisWrathRegistry erisRegistry;
    [Header("Debug")]
    public bool previewMood;
    [Range(0, 1)] public float previewProgress;
    public bool previewWrath;
    [SerializeField] private God resolvedGod;
    [SerializeField] private float currentProgress;

    // Each ordinary god: 0-24%, 25-49%, 50-74%, 75-99%, active Wrath.
    private static readonly string[] Names = { "", "DEMETER", "ZEUS", "POSEIDON", "HADES", "ARTEMIS", "APOLLO", "ATHENA", "NYX", "DIONYSUS", "ERIS" };
    private static readonly string[,] Lines = {
        {"The god watches in silence.","Patience is thinning.","The domain grows restless.","Judgment draws near.","The god's Wrath has awakened."},
        {"The forest breathes peacefully.","The roots sense a disturbance.","Her grove mourns what was taken.","Every thorn awaits her command.","Nature has turned against you."},
        {"The heavens watch in silence.","Thunder murmurs above the peaks.","The clouds gather in judgment.","The sky trembles with his fury.","The heavens strike without mercy."},
        {"The tides are gentle for now.","The sea grows restless.","The currents answer his anger.","A terrible tide is gathering.","The ocean demands your surrender."},
        {"The dead rest undisturbed.","Whispers rise from the graves.","The souls grow hungry for company.","The underworld reaches for you.","The dead will not let you leave."},
        {"The hunt has not yet begun.","She follows your every movement.","Her bow is drawn in warning.","You are now her chosen quarry.","The hunt begins. Do not stand still."},
        {"The sun offers its warmth.","The daylight grows oppressive.","His radiance begins to burn.","The very heavens feel ablaze.","The sun descends in judgment."},
        {"The labyrinth awaits your wisdom.","She questions your strategy.","The walls conspire against you.","Her judgment is nearly decided.","The labyrinth becomes your sentence."},
        {"The night shelters you in silence.","Shadows gather at your feet.","The darkness learns your shape.","Even the stars turn away.","Night itself has come to claim you."},
        {"The vineyard welcomes its guest.","The revelry begins to distort reality.","He tires of your careless indulgence.","The feast descends into madness.","Reality unravels at his command."},
        {"Eris awaits the first fallen Void.","Your struggle entertains her.","The games are getting interesting.","She craves one final act of chaos.","Discord reigns. All order is broken."}
    };
    // Colors follow the same five stages as the descriptions. Each god keeps
    // its own visual identity even during Wrath. Row zero is the fallback.
    private static readonly Color32[,] MoodColors = {
        {new Color32(155, 169, 183, 255), new Color32(181, 176, 160, 255), new Color32(211, 173, 117, 255), new Color32(223, 132, 89, 255), new Color32(241, 91, 105, 255)},
        {new Color32(142, 219, 131, 255), new Color32(181, 206, 99, 255), new Color32(208, 185, 76, 255), new Color32(217, 136, 70, 255), new Color32(233, 88, 68, 255)},
        {new Color32(148, 211, 255, 255), new Color32(134, 185, 252, 255), new Color32(164, 165, 250, 255), new Color32(188, 138, 247, 255), new Color32(220, 192, 255, 255)},
        {new Color32(118, 224, 207, 255), new Color32(82, 204, 215, 255), new Color32(75, 169, 243, 255), new Color32(98, 140, 247, 255), new Color32(112, 223, 255, 255)},
        {new Color32(155, 215, 170, 255), new Color32(116, 201, 167, 255), new Color32(79, 194, 160, 255), new Color32(58, 185, 156, 255), new Color32(126, 255, 192, 255)},
        {new Color32(200, 225, 243, 255), new Color32(184, 201, 247, 255), new Color32(163, 173, 235, 255), new Color32(195, 151, 229, 255), new Color32(240, 167, 205, 255)},
        {new Color32(249, 222, 137, 255), new Color32(245, 191, 93, 255), new Color32(244, 163, 68, 255), new Color32(244, 120, 57, 255), new Color32(255, 91, 53, 255)},
        {new Color32(215, 195, 155, 255), new Color32(215, 180, 119, 255), new Color32(212, 160, 92, 255), new Color32(220, 130, 74, 255), new Color32(242, 186, 99, 255)},
        {new Color32(180, 181, 233, 255), new Color32(166, 160, 231, 255), new Color32(162, 139, 233, 255), new Color32(167, 123, 235, 255), new Color32(199, 140, 255, 255)},
        {new Color32(218, 165, 205, 255), new Color32(220, 133, 192, 255), new Color32(231, 106, 170, 255), new Color32(240, 95, 154, 255), new Color32(255, 128, 205, 255)},
        {new Color32(188, 167, 223, 255), new Color32(203, 146, 233, 255), new Color32(220, 116, 228, 255), new Color32(233, 99, 186, 255), new Color32(255, 92, 156, 255)}
    };
    private float nextFind;
    private void Start() { Resolve(); }
    private void Resolve()
    {
        var scene = gameObject.scene;
        int chapter = WrathFinalMinute.Chapter(scene.name);
        resolvedGod = god != God.AutoFromScene ? god : (God)chapter;
        if (hud == null) hud = GetComponentInParent<GameHUDController>();
        if (hud == null) hud = WrathFinalMinute.FindInScene<GameHUDController>(scene);
        // Eris uses a dedicated emotion HUD. Prefer its references for any
        // fields not manually assigned, before falling back to the shared HUD.
        if (resolvedGod == God.Eris)
        {
            var erisHUD = WrathFinalMinute.FindInScene<ErisAngerHUD>(scene);
            if (erisHUD != null)
            {
                if (moodText == null) moodText = erisHUD.emotionLabel;
                if (percentageText == null) percentageText = erisHUD.percentageText;
                if (descriptionText == null) descriptionText = erisHUD.descriptionText;
                if (moodFill == null) moodFill = erisHUD.emotionFill;
            }
        }
        if (hud != null)
        {
            if (titleText == null) titleText = hud.godEmotionTitleText;
            if (moodFill == null) moodFill = hud.godEmotionFill;
            if (moodText == null) moodText = hud.godEmotionStatusText;
            if (percentageText == null) percentageText = hud.godEmotionPercentText;
            if (godWrath == null) godWrath = hud.godWrathController;
            if (forestDirector == null) forestDirector = hud.forestDirector;
        }
        if (levelDirector == null) levelDirector = WrathFinalMinute.FindInScene<EnvironmentWrathDirector>(scene);
        if (godWrath == null && levelDirector != null) godWrath = levelDirector.godWrath;
        if (godWrath == null) godWrath = WrathFinalMinute.FindInScene<GodWrathController>(scene);
        if (resolvedGod == God.AutoFromScene && godWrath != null &&
            System.Enum.TryParse(godWrath.GodName, true, out God parsed)) resolvedGod = parsed;
        if (resolvedGod == God.Demeter && forestDirector == null) forestDirector = WrathFinalMinute.FindInScene<ForestWrathDirector>(scene);
        if (resolvedGod == God.Dionysus && dionysus == null) dionysus = WrathFinalMinute.FindInScene<DionysusWrathController>(scene);
        if (resolvedGod == God.Eris)
        {
            if (erisAnger == null) erisAnger = WrathFinalMinute.FindInScene<ErisAngerDirector>(scene);
            if (erisRegistry == null) erisRegistry = WrathFinalMinute.FindInScene<ErisWrathRegistry>(scene);
        }
        // Existing HUD hierarchy uses DemeterDescriptionText even in other levels.
        if (descriptionText == null)
        {
            Transform root = hud != null ? hud.transform : transform;
            foreach (TMP_Text txt in root.GetComponentsInChildren<TMP_Text>(true))
                if (txt.name == "DemeterDescriptionText" || txt.name == "GodEmotionDescriptionText")
                { descriptionText = txt; break; }
        }
    }
    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 1f; Resolve(); }
        int index = Mathf.Clamp((int)resolvedGod, 0, 10);
        bool active = (levelDirector != null && levelDirector.WrathActive) || (godWrath != null && godWrath.WrathActive);
        float p = moodFill != null ? moodFill.fillAmount : 0f;
        if (godWrath != null) p = godWrath.Anger01;
        if (resolvedGod == God.Demeter && levelDirector == null && forestDirector != null)
        { p = forestDirector.StatueAnger01; active |= forestDirector.WrathActive; }
        if (resolvedGod == God.Dionysus && dionysus != null) active |= dionysus.wrathActive;
        if (resolvedGod == God.Eris)
        {
            if (erisAnger != null) p = erisAnger.Anger01;
            // Eris has her own 50%/100% phases; only her own final Wrath gets the final line.
            if (erisRegistry != null && erisRegistry.wrathAdapters != null)
            {
                active = false;
                foreach (var a in erisRegistry.wrathAdapters)
                    if (a != null && a.isActiveAndEnabled && a.active && a.god == ErisArenaWrath.God.Eris) { active = true; break; }
            }
        }
        if (previewMood) { p = previewProgress; active = previewWrath; }
        currentProgress = Mathf.Clamp01(p);
        int stage = active ? 4 : Mathf.Min(3, Mathf.FloorToInt(currentProgress * 4f));
        if (resolvedGod == God.Eris && currentProgress >= 1f) stage = 4;
        if (correctTitle && titleText != null && index > 0)
            titleText.text = Names[index] + "'S EMOTION";
        if (descriptionText != null) descriptionText.text = Lines[index, stage];

        // LateUpdate runs after the existing HUD Update methods so their
        // default colors cannot immediately overwrite the god palette.
        currentMoodColor = MoodColors[index, stage];
        Color fontColor = Color.Lerp(currentMoodColor, Color.white, textLightening);
        if (colorMoodFill && moodFill != null) moodFill.color = currentMoodColor;
        if (colorMoodText && moodText != null) moodText.color = fontColor;
        if (colorTitle && titleText != null) titleText.color = fontColor;
        if (colorDescription && descriptionText != null) descriptionText.color = fontColor;
        if (colorPercentage && percentageText != null) percentageText.color = fontColor;
    }
}
