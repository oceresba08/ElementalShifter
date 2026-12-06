using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Optional Play-mode debug monitor for EVERY UniversalWaterGameplay body in this scene.
/// Attach to WaterSystem, press F8 to toggle a compact count display.
/// No UI canvas or text assets required. Disable this component for shipping.
/// </summary>
public class UniversalWaterChargeMonitor : MonoBehaviour
{
    public Key toggleKey = Key.F8;
    public bool visibleAtStart = false;
    [Min(.25f)] public float scanInterval = 1f;
    public Vector2 topLeft = new Vector2(12f, 12f);
    [Range(230f, 520f)] public float panelWidth = 345f;
    public bool showUndepletedOnly = false;

    private bool visible;
    private float nextScan;
    private readonly List<UniversalWaterGameplay> bodies = new List<UniversalWaterGameplay>();
    private GUIStyle lineStyle;
    private GUIStyle headerStyle;

    private void Start() { visible = visibleAtStart; Scan(); }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
            visible = !visible;
        if (visible && Time.unscaledTime >= nextScan) Scan();
    }

    private void Scan()
    {
        nextScan = Time.unscaledTime + scanInterval;
        bodies.Clear();
        foreach (UniversalWaterGameplay g in FindObjectsByType<UniversalWaterGameplay>(FindObjectsSortMode.None))
            if (g != null && g.gameObject.scene == gameObject.scene) bodies.Add(g);
        bodies.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
    }

    [ContextMenu("DEBUG: Print Every Water Charge Count")]
    public void PrintAll()
    {
        Scan();
        foreach (UniversalWaterGameplay g in bodies) g.PrintEnergyStatus();
    }

    private void OnGUI()
    {
        if (!visible || !Application.isPlaying) return;
        if (lineStyle == null)
        {
            lineStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            lineStyle.normal.textColor = Color.white;
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            headerStyle.normal.textColor = new Color(.77f, .9f, 1f);
        }
        int rows = 0;
        foreach (UniversalWaterGameplay g in bodies)
            if (g != null && (!showUndepletedOnly || !g.IsDepleted)) rows++;
        float height = 46f + Mathf.Min(rows, 26) * 22f;
        GUI.Box(new Rect(topLeft.x, topLeft.y, panelWidth, height), "");
        GUI.Label(new Rect(topLeft.x + 10, topLeft.y + 5, panelWidth - 20, 24), "Water Energy (F8)", headerStyle);
        float y = topLeft.y + 31;
        int drawn = 0;
        foreach (UniversalWaterGameplay g in bodies)
        {
            if (g == null || (showUndepletedOnly && g.IsDepleted)) continue;
            if (drawn++ >= 26) break;
            string status = g.IsDepleted ? "EXHAUSTED" : g.IsFrozen ? "ICE" : "WATER";
            string energy = g.finiteElementEnergy ? g.RemainingGrants + "/" + g.StartingGrants : "INFINITE";
            GUI.Label(new Rect(topLeft.x + 10, y, panelWidth - 20, 21), g.name + " : " + energy + "  [" + status + "]", lineStyle);
            y += 22f;
        }
    }
}
