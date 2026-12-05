using UnityEngine;

/// <summary>One moving water wall. Uses its own swept-position hit check,
/// so physics collider changes and NavMesh baking are unnecessary.</summary>
public class ErisPoseidonWave : MonoBehaviour
{
    private Transform player;
    private Vector3 direction;
    private Vector3 start;
    private float width, distance, height, thickness, speed;
    private float damage, push, lift, playerHitHeight;
    private GameObject customVisualInstance;
    private bool alreadyHit;
    private float traveled;

    public void Initialize(Transform target, Vector3 travelDirection, float waveWidth,
        float travelDistance, float waveHeight, float waveThickness, float waveSpeed,
        float waveDamage, float pushVelocity, float liftVelocity, float hitHeight,
        Color color, GameObject visualPrefab)
    {
        player = target;
        direction = travelDirection.normalized;
        start = transform.position;
        width = waveWidth;
        distance = travelDistance;
        height = waveHeight;
        thickness = waveThickness;
        speed = waveSpeed;
        damage = waveDamage;
        push = pushVelocity;
        lift = liftVelocity;
        playerHitHeight = hitHeight;

        if (visualPrefab != null)
        {
            GameObject vfx = Instantiate(visualPrefab, transform);
            vfx.transform.localPosition = Vector3.zero;
            vfx.transform.localRotation = Quaternion.identity;
            customVisualInstance = vfx;
        }
        else CreateProceduralWave(color);
    }

    public void SetCustomVisualRotation(Vector3 eulerOffset)
    {
        if (customVisualInstance != null)
            customVisualInstance.transform.localRotation = Quaternion.Euler(eulerOffset);
    }

    private void Update()
    {
        float moved = speed * Time.deltaTime;
        float previous = traveled;
        traveled += moved;
        transform.position = start + direction * traveled;

        if (!alreadyHit && player != null)
        {
            Vector3 relative = player.position - start;
            float along = Vector3.Dot(relative, direction);
            float across = Vector3.Dot(relative, transform.right);
            float vertical = Mathf.Abs(player.position.y - start.y);
            // Swept check catches fast waves passing through the player between frames.
            if (along >= previous - thickness * .5f &&
                along <= traveled + thickness * .5f &&
                Mathf.Abs(across) <= width * .5f && vertical <= playerHitHeight)
            {
                alreadyHit = true;
                PlayerDurability durability = player.GetComponent<PlayerDurability>();
                if (durability == null) durability = player.GetComponentInParent<PlayerDurability>();
                if (durability != null) durability.TakeDamage(damage, Vector3.zero);
                Rigidbody body = player.GetComponent<Rigidbody>();
                if (body == null) body = player.GetComponentInParent<Rigidbody>();
                if (body != null && !body.isKinematic)
                    body.AddForce(direction * push + Vector3.up * lift, ForceMode.VelocityChange);
            }
        }
        if (traveled >= distance + thickness + 3f) Destroy(gameObject);
    }

    private void CreateProceduralWave(Color color)
    {
        // A slightly scalloped vertical water surface, stretched across the arena.
        GameObject surface = new GameObject("ProceduralWaterWall");
        surface.transform.SetParent(transform, false);
        var filter = surface.AddComponent<MeshFilter>();
        var renderer = surface.AddComponent<MeshRenderer>();
        int segments = 24;
        Vector3[] vertices = new Vector3[(segments + 1) * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] tris = new int[segments * 12];
        for (int i = 0; i <= segments; i++)
        {
            float u = (float)i / segments;
            float x = (u - .5f) * width;
            float crest = Mathf.Sin(u * Mathf.PI * 8f) * height * .13f;
            vertices[i * 2] = new Vector3(x, 0f, 0f);
            vertices[i * 2 + 1] = new Vector3(x, height + crest, .2f);
            uvs[i * 2] = new Vector2(u, 0);
            uvs[i * 2 + 1] = new Vector2(u, 1);
            if (i == segments) continue;
            int a = i * 2;
            int t = i * 12;
            tris[t] = a; tris[t + 1] = a + 1; tris[t + 2] = a + 2;
            tris[t + 3] = a + 1; tris[t + 4] = a + 3; tris[t + 5] = a + 2;
            tris[t + 6] = a + 2; tris[t + 7] = a + 1; tris[t + 8] = a;
            tris[t + 9] = a + 2; tris[t + 10] = a + 3; tris[t + 11] = a + 1;
        }
        Mesh mesh = new Mesh();
        mesh.name = "ErisPoseidonWaterWallMesh";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        filter.sharedMesh = mesh;
        ApplyColor(renderer, color);
    }

    public static void ApplyColor(Renderer renderer, Color color)
    {
        if (renderer == null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        Material material = new Material(shader);
        // URP unlit transparent setup. Fallback shader also supports _Color.
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        renderer.material = material;
    }
}
