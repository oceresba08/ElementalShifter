using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Attach once to a stationary level system. Creates its own emitter at runtime.
[DisallowMultipleComponent]
public class NyxGuidingMotes : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    [Tooltip("Assign NyxMoteGlow.shader here so the shader is included in builds.")]
    public Shader moteShader;

    [Header("Local star field (world units)")]
    public Vector3 fieldSize = new Vector3(26f, 7f, 26f);
    public float heightAbovePlayer = 3.5f;
    [Min(0.1f)] public float emissionRate = 95f;
    [Min(1)] public int maximumParticles = 1500;
    public Vector2 lifetimeRange = new Vector2(7f, 13f);
    public Vector2 sizeRange = new Vector2(.13f, .30f);
    [Min(0f)] public float driftSpeed = .22f;
    [Min(0f)] public float driftNoise = .18f;
    [Min(1f)] public float teleportResetDistance = 18f;

    [Header("Luminous appearance")]
    public Color silverColor = new Color(.86f, .93f, 1f, 1f);
    public Color lavenderColor = new Color(.61f, .48f, 1f, 1f);
    [Range(.1f, 12f)] public float glowBrightness = 3.5f;
    [Range(.05f, 1f)] public float coreSize = .24f;
    [Range(.02f, 1f)] public float haloStrength = .32f;
    [Range(.01f, .5f)] public float maximumScreenSize = .07f;

    [Header("Optional real illumination (off by default)")]
    public bool illuminateNearbyGround = false;
    [Min(.1f)] public float lightRange = 2.5f;
    [Min(0f)] public float lightIntensity = .65f;
    [Min(.5f)] public float lightSearchDistance = 7f;
    [Min(.1f)] public float lightFollowSpeed = 8f;

    [Header("Diagnostics")]
    [SerializeField] private int liveMotes;
    [SerializeField] private string status = "Waiting for Play Mode";
    private GameObject emitter;
    private ParticleSystem particles;
    private Material runtimeMaterial;
    private Light guideLight;
    private ParticleSystem.Particle[] buffer;
    private Vector3 previousPlayerPosition;
    private bool started;
    private bool lightHasTarget;
    private uint lightTargetSeed;

    private void Start()
    {
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found == null) found = GameObject.Find("Player");
            if (found != null) player = found.transform;
        }
        if (player == null)
        {
            status = "Assign the Player Transform";
            Debug.LogWarning("[NYX MOTES] " + status, this);
            return;
        }
        if (moteShader == null) moteShader = Shader.Find("Elemental Shifter/Nyx Mote Glow");
        if (moteShader == null || !moteShader.isSupported)
        {
            status = "Missing or unsupported NyxMoteGlow shader";
            Debug.LogError("[NYX MOTES] " + status + ". Import and assign the supplied shader.", this);
            return;
        }
        BuildEmitter();
        started = true;
        status = "Running: unlit guiding stars";
    }

    private Vector3 FieldCenter => player.position + Vector3.up * heightAbovePlayer;

    private void BuildEmitter()
    {
        emitter = new GameObject("Nyx_GuidingStars_Runtime");
        emitter.SetActive(false);
        emitter.transform.SetParent(transform, false);
        emitter.transform.SetPositionAndRotation(FieldCenter, Quaternion.identity);
        emitter.layer = gameObject.layer;
        particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 15f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(
            Mathf.Max(.1f, Mathf.Min(lifetimeRange.x, lifetimeRange.y)),
            Mathf.Max(.1f, Mathf.Max(lifetimeRange.x, lifetimeRange.y)));
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, Mathf.Max(0f, driftSpeed));
        main.startSize = new ParticleSystem.MinMaxCurve(
            Mathf.Max(.01f, Mathf.Min(sizeRange.x, sizeRange.y)),
            Mathf.Max(.01f, Mathf.Max(sizeRange.x, sizeRange.y)));
        main.startColor = new ParticleSystem.MinMaxGradient(silverColor, lavenderColor);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = Mathf.Max(1, maximumParticles);
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = emissionRate;
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Mathf.Max(.1f, fieldSize.x), Mathf.Max(.1f, fieldSize.y), Mathf.Max(.1f, fieldSize.z));
        shape.randomDirectionAmount = 1f;
        var noise = particles.noise;
        noise.enabled = driftNoise > 0f;
        noise.strength = driftNoise;
        noise.frequency = .25f;
        noise.scrollSpeed = .13f;
        noise.damping = true;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f),
                new GradientAlphaKey(.65f, .5f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);
        var render = emitter.GetComponent<ParticleSystemRenderer>();
        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.alignment = ParticleSystemRenderSpace.View;
        render.minParticleSize = 0f;
        render.maxParticleSize = maximumScreenSize;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
        runtimeMaterial = new Material(moteShader) { name = "Nyx Mote Glow (Runtime)" };
        render.sharedMaterial = runtimeMaterial;
        UpdateAppearance();
        emitter.SetActive(true);
        WarmStart();
        previousPlayerPosition = player.position;
    }

    private void WarmStart()
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        // Prepopulate instead of waiting for the stars to slowly appear.
        particles.Simulate(Mathf.Clamp(Mathf.Max(lifetimeRange.x, lifetimeRange.y), 1f, 15f), true, true, false);
        particles.Play(true);
        lightHasTarget = false;
    }

    private void UpdateAppearance()
    {
        if (runtimeMaterial == null) return;
        runtimeMaterial.SetFloat("_GlowBrightness", glowBrightness);
        runtimeMaterial.SetFloat("_CoreSize", coreSize);
        runtimeMaterial.SetFloat("_HaloStrength", haloStrength);
    }

    private void LateUpdate()
    {
        if (!started || player == null || particles == null) return;
        emitter.transform.SetPositionAndRotation(FieldCenter, Quaternion.identity);
        if ((player.position - previousPlayerPosition).sqrMagnitude > teleportResetDistance * teleportResetDistance)
            WarmStart();
        previousPlayerPosition = player.position;
        UpdateAppearance();
        liveMotes = particles.particleCount;
        UpdateGuideLight();
    }

    private void UpdateGuideLight()
    {
        if (!illuminateNearbyGround)
        {
            if (guideLight != null) guideLight.enabled = false;
            lightHasTarget = false;
            return;
        }
        if (guideLight == null)
        {
            GameObject obj = new GameObject("Nyx_OptionalMoteLight");
            obj.transform.SetParent(transform, false);
            guideLight = obj.AddComponent<Light>();
            guideLight.type = LightType.Point;
            guideLight.shadows = LightShadows.None;
            guideLight.color = lavenderColor;
            guideLight.enabled = false;
        }
        int capacity = particles.main.maxParticles;
        if (buffer == null || buffer.Length < capacity) buffer = new ParticleSystem.Particle[capacity];
        int count = particles.GetParticles(buffer);
        int best = -1;
        float bestDistance = lightSearchDistance * lightSearchDistance;
        for (int i = 0; i < count; i++)
        {
            var p = buffer[i];
            float distance = (p.position - player.position).sqrMagnitude;
            // Avoid choosing a nearly extinguished mote or one far above the ball.
            if (p.remainingLifetime < .6f || p.position.y > player.position.y + 2.5f ||
                p.position.y < player.position.y - .5f || distance > lightSearchDistance * lightSearchDistance) continue;
            if (lightHasTarget && p.randomSeed == lightTargetSeed) { best = i; break; }
            if (distance < bestDistance) { best = i; bestDistance = distance; }
        }
        if (best < 0) { guideLight.enabled = false; lightHasTarget = false; return; }
        Vector3 target = buffer[best].position;
        if (!guideLight.enabled) guideLight.transform.position = target;
        else guideLight.transform.position = Vector3.Lerp(guideLight.transform.position, target,
            1f - Mathf.Exp(-lightFollowSpeed * Time.deltaTime));
        lightTargetSeed = buffer[best].randomSeed;
        lightHasTarget = true;
        guideLight.range = lightRange;
        guideLight.intensity = lightIntensity;
        guideLight.enabled = true;
    }

    private void OnDisable()
    {
        if (emitter != null) emitter.SetActive(false);
        if (guideLight != null) guideLight.enabled = false;
    }
    private void OnEnable()
    {
        if (!started || emitter == null || player == null) return;
        emitter.transform.SetPositionAndRotation(FieldCenter, Quaternion.identity);
        emitter.SetActive(true);
        WarmStart();
        previousPlayerPosition = player.position;
    }
    private void OnDestroy()
    {
        if (emitter != null) Destroy(emitter);
        if (guideLight != null) Destroy(guideLight.gameObject);
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }
}
