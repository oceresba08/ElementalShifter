using UnityEngine;

/// <summary>
/// Optional scene volume. A blocked zone protects paths, spawn points and statues.
/// An allowed zone provides a REGION (not a fixed spawn point) for selected groups.
/// The object should have scale 1,1,1; use Radius / Rectangle Size for dimensions.
/// </summary>
public class UniversalDecorZone : MonoBehaviour
{
    public enum Shape { Circle, Rectangle }

    [Header("Use")]
    public bool blockAllDecoration = true;
    [Tooltip("When Block All Decoration is off, groups can target this ID.")]
    public string zoneId = "ForestGrove";
    public Shape shape = Shape.Circle;
    [Min(.5f)] public float radius = 12f;
    public Vector2 rectangleSize = new Vector2(24f, 24f);
    [Min(0f)] public float extraClearance = 1f;

    public bool Contains(Vector3 worldPosition, float additionalRadius = 0f)
    {
        Vector3 d = Quaternion.Inverse(transform.rotation) * (worldPosition - transform.position);
        float margin = Mathf.Max(0f, additionalRadius) + (blockAllDecoration ? extraClearance : 0f);
        if (shape == Shape.Circle)
            return d.x * d.x + d.z * d.z <= Mathf.Pow(Mathf.Max(.5f, radius) + margin, 2f);
        return Mathf.Abs(d.x) <= Mathf.Max(.5f, rectangleSize.x) * .5f + margin &&
               Mathf.Abs(d.z) <= Mathf.Max(.5f, rectangleSize.y) * .5f + margin;
    }

    public Vector3 RandomPoint(System.Random rng)
    {
        float x, z;
        if (shape == Shape.Circle)
        {
            double angle = rng.NextDouble() * 2.0 * System.Math.PI;
            float r = Mathf.Sqrt((float)rng.NextDouble()) * Mathf.Max(.5f, radius);
            x = Mathf.Cos((float)angle) * r;
            z = Mathf.Sin((float)angle) * r;
        }
        else
        {
            x = ((float)rng.NextDouble() - .5f) * Mathf.Max(1f, rectangleSize.x);
            z = ((float)rng.NextDouble() - .5f) * Mathf.Max(1f, rectangleSize.y);
        }
        return transform.position + transform.rotation * new Vector3(x, 0f, z);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = blockAllDecoration ? new Color(1f, .3f, .2f, .75f) : new Color(.3f, .9f, .5f, .75f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        if (shape == Shape.Rectangle)
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(rectangleSize.x, .1f, rectangleSize.y));
        else
        {
            const int segments = 32;
            Vector3 previous = Vector3.forward * radius;
            for (int i = 1; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 next = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
}
