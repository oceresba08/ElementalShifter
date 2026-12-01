using TMPro;
using UnityEngine;

public class VoidScreenUI : MonoBehaviour
{
    [SerializeField] private EnemyLayers enemy;
    public VoidWorldUI voidWorldUI;
   
    [Header("GHUD UI")]
    [SerializeField] private TMP_Text currentVoidElement;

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

        currentVoidElement.text = NameOf(outer);
        currentVoidElement.color = ColorOf(outer);

    }
        // Update is called once per frame
    void Update()
    {
        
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
}
