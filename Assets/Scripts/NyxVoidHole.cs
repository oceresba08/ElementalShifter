using System.Collections;
using UnityEngine;

// Fake abyss pit: visual warning + trigger damage; does NOT alter Terrain geometry.
public class NyxVoidHole : MonoBehaviour
{
    [Header("Visuals")]
    public Transform visualRoot;
    public Renderer warningRenderer;
    public Color warningColor = new Color(0.55f, 0.13f, 0.8f);
    [Min(0f)] public float warningSeconds = 1.8f;
    [Min(0.05f)] public float growthSeconds = 1.25f;
    public Vector3 fullScale = new Vector3(3f, 0.08f, 3f);

    [Header("Hazard")]
    public Collider damageTrigger;
    public float damage = 22f;
    public float hitCooldown = 1f;

    private bool opened;
    private float nextHit;
    private Coroutine routine;

    void Awake()
    {
        if (visualRoot == null) visualRoot = transform;
        if (damageTrigger != null) { damageTrigger.isTrigger = true; damageTrigger.enabled = false; }
        visualRoot.localScale = Vector3.zero;
        if (warningRenderer != null) warningRenderer.enabled = false;
    }

    public void Open()
    {
        if (opened || routine != null) return;
        routine = StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        if (warningRenderer != null)
        {
            warningRenderer.enabled = true;
            // MaterialPropertyBlock avoids editing shared prefab materials.
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            warningRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", warningColor);
            warningRenderer.SetPropertyBlock(block);
        }
        yield return new WaitForSeconds(warningSeconds);
        if (warningRenderer != null) warningRenderer.enabled = false;
        float elapsed = 0f;
        while (elapsed < growthSeconds)
        {
            elapsed += Time.deltaTime;
            visualRoot.localScale = fullScale * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / growthSeconds));
            yield return null;
        }
        visualRoot.localScale = fullScale;
        opened = true;
        if (damageTrigger != null) damageTrigger.enabled = true;
        routine = null;
    }

    public void TryDamage(Collider other)
    {
        if (!opened || Time.time < nextHit) return;
        PlayerDurability hp = other.GetComponentInParent<PlayerDurability>();
        if (hp == null) return;
        nextHit = Time.time + hitCooldown;
        hp.TakeDamage(damage, Vector3.zero);
    }
}
