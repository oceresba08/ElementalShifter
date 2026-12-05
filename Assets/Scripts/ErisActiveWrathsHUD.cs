using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Displays the gods whose ErisArenaWrath adapters are currently active.
/// Attach to a scene GameObject (for example GHUD) and assign the existing
/// top-left 'Voids Remaining' TMP_Text. Do not let GameHUDController also write
/// to that same text: clear GameHUDController.Voids Text in the Inspector.
/// </summary>
public class ErisActiveWrathsHUD : MonoBehaviour
{
    [Header("References")]
    public ErisWrathRegistry wrathRegistry;
    public TMP_Text activeWrathsText;

    [Header("Display")]
    public string heading = "ACTIVE GOD WRATHS";
    public string noWrathsLabel = "NONE";
    public bool showEris = true;
    public bool eachGodOnNewLine = false;
    [Min(0.05f)] public float updateInterval = 0.2f;

    private float nextUpdate;
    private readonly StringBuilder builder = new StringBuilder(128);

    private void Start()
    {
        if (wrathRegistry == null)
            wrathRegistry = FindFirstObjectByType<ErisWrathRegistry>();
        Refresh();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextUpdate) return;
        nextUpdate = Time.unscaledTime + Mathf.Max(0.05f, updateInterval);
        Refresh();
    }

    [ContextMenu("Refresh Active Wraths")]
    public void Refresh()
    {
        if (activeWrathsText == null) return;
        if (wrathRegistry == null)
        {
            activeWrathsText.text = heading + ":\n" + noWrathsLabel;
            return;
        }

        builder.Clear();
        builder.Append(heading).Append(":\n");
        int count = 0;
        ErisArenaWrath[] adapters = wrathRegistry.wrathAdapters;
        if (adapters != null)
        {
            for (int i = 0; i < adapters.Length; i++)
            {
                ErisArenaWrath adapter = adapters[i];
                if (adapter == null || !adapter.active || !adapter.isActiveAndEnabled ||
                    !adapter.gameObject.activeInHierarchy) continue;
                if (!showEris && adapter.god == ErisArenaWrath.God.Eris) continue;
                if (count > 0) builder.Append(eachGodOnNewLine ? "\n" : "  •  ");
                builder.Append(adapter.god.ToString().ToUpperInvariant());
                count++;
            }
        }
        if (count == 0) builder.Append(noWrathsLabel);
        activeWrathsText.text = builder.ToString();
    }
}
