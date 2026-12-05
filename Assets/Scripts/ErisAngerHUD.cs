using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Connect to existing God Emotion UI or a new Eris-only panel.</summary>
public class ErisAngerHUD : MonoBehaviour
{
    [Header("References")]
    public ErisAngerDirector director;
    public Image emotionFill;
    public TMP_Text emotionLabel;
    public TMP_Text percentageText;
    public TMP_Text enemiesDefeatedText;
    public TMP_Text descriptionText;

    [Header("Appearance")]
    public Color amusedColor = new Color(0.46f, 0.36f, 0.58f);
    public Color delightedColor = new Color(0.70f, 0.31f, 0.71f);
    public Color ecstaticColor = new Color(0.95f, 0.23f, 0.49f);
    [Min(0.1f)] public float animationSpeed = 4f;

    private float displayedFraction;

    private void Awake()
    {
        if (director == null) director = FindFirstObjectByType<ErisAngerDirector>();
        if (emotionFill != null) emotionFill.type = Image.Type.Filled;
    }

    private void Update()
    {
        if (director == null)
        {
            director = FindFirstObjectByType<ErisAngerDirector>();
            if (director == null) return;
        }
        float amount = director.Anger01;
        displayedFraction = Mathf.MoveTowards(displayedFraction, amount,
            Mathf.Max(0.1f, animationSpeed) * Time.deltaTime);

        if (emotionFill != null)
        {
            emotionFill.fillAmount = displayedFraction;
            emotionFill.color = amount >= 1f ? ecstaticColor :
                amount >= 0.5f ? delightedColor : amusedColor;
        }
        if (emotionLabel != null)
            emotionLabel.text = director.CurrentEmotion.ToString().ToUpperInvariant();
        if (percentageText != null)
            percentageText.text = Mathf.RoundToInt(amount * 100f) + "%";
        if (enemiesDefeatedText != null)
            enemiesDefeatedText.text = director.OriginalDefeated + "/" +
                director.OriginalEnemyCount + " DEFEATED";
        if (descriptionText != null)
            descriptionText.text = director.CurrentEmotion == ErisAngerDirector.Emotion.Ecstatic
                ? "Discord reigns."
                : director.CurrentEmotion == ErisAngerDirector.Emotion.Delighted
                    ? "The games are getting interesting."
                    : "Eris awaits more fallen enemies.";
    }
}
