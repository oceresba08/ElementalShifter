using UnityEngine;

/// <summary>Standalone glow ring, small light and rising wisps for a Nyx hole.
/// Added by NyxShadowSystem; no changes to NyxRandomHole required.</summary>
public class NyxHoleGlowFX : MonoBehaviour
{
    public Color glowColor = new Color(.6f, .36f, 1f, 1f);
    public float radius = .8f;
    public float lightIntensity = 5f;
    public float lightRange = 5f;
    [Min(.01f)] public float ringThickness = .1f;
    public bool pulseRing = true;

    private GameObject visualRoot;
    private LineRenderer ring;
    private Light glowLight;
    private float phase;
    private Material fxMaterial;

    public void Build()
    {
        if (visualRoot != null) return;
        visualRoot = new GameObject("Nyx_Hole_Visible_Warning_Runtime");
        visualRoot.transform.SetParent(transform, false);
        visualRoot.transform.localPosition = new Vector3(0f, .10f, 0f);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader != null) fxMaterial = new Material(shader);
        if (fxMaterial != null)
        {
            if (fxMaterial.HasProperty("_BaseColor")) fxMaterial.SetColor("_BaseColor", glowColor);
            if (fxMaterial.HasProperty("_Color")) fxMaterial.SetColor("_Color", glowColor);
        }

        GameObject ringGO = new GameObject("Warning_Ring");
        ringGO.transform.SetParent(visualRoot.transform, false);
        ring = ringGO.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 48;
        ring.startWidth = ringThickness;
        ring.endWidth = ringThickness;
        ring.startColor = glowColor;
        ring.endColor = glowColor;
        ring.numCornerVertices = 3;
        if (fxMaterial != null) ring.sharedMaterial = fxMaterial;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float a = 2f * Mathf.PI * i / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }

        GameObject lightGO = new GameObject("Hole_Purple_Light");
        lightGO.transform.SetParent(visualRoot.transform, false);
        lightGO.transform.localPosition = Vector3.up * .6f;
        glowLight = lightGO.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glowColor;
        glowLight.range = lightRange;
        glowLight.intensity = lightIntensity;
        glowLight.shadows = LightShadows.None;

        GameObject particlesGO = new GameObject("Rising_Shadow_Wisps");
        particlesGO.transform.SetParent(visualRoot.transform, false);
        ParticleSystem ps = particlesGO.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .9f);
        main.startSize = new ParticleSystem.MinMaxCurve(.09f, .24f);
        main.startColor = glowColor;
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = ps.emission;
        emission.rateOverTime = 28f;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * .85f;
        shape.rotation = new Vector3(90f, 0f, 0f); // circle lies flat on the ground
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] {
            new GradientColorKey(glowColor, 0f),
            new GradientColorKey(glowColor, 1f)
        }, new[] {
            new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(.85f, .2f),
            new GradientAlphaKey(.7f, .65f),
            new GradientAlphaKey(0f, 1f)
        });
        col.color = gradient;
        ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
        if (fxMaterial != null) psr.sharedMaterial = fxMaterial;
        ps.Play();
    }

    private void Update()
    {
        if (!pulseRing || ring == null) return;
        phase += Time.deltaTime * 3f;
        float t = .65f + .35f * Mathf.Sin(phase);
        ring.startWidth = ringThickness * (1f + .35f * t);
        ring.endWidth = ring.startWidth;
        if (glowLight != null) glowLight.intensity = lightIntensity * (.8f + .2f * t);
    }

    private void OnDestroy()
    {
        if (fxMaterial != null) Destroy(fxMaterial);
    }
}
