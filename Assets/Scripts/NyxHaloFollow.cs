
using UnityEngine;

public class NyxHaloFollow : MonoBehaviour
{
    [Header("Follow")]
    public Transform player;

    public Vector3 offset =
        new Vector3(0f, 0.8f, 0f);

    public float followSpeed = 20f;

    void LateUpdate()
    {
        if (player == null)
            return;

        Vector3 target = player.position + offset;

        transform.position = Vector3.Lerp(
            transform.position,
            target,
            1f - Mathf.Exp(
                -followSpeed * Time.deltaTime));

        // Stay upright while the ball rolls.
        transform.rotation = Quaternion.identity;
    }
}
