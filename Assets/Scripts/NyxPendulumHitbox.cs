using UnityEngine;

// Place on the pendulum head, which should have an Is Trigger collider.
[RequireComponent(typeof(Collider))]
public class NyxPendulumHitbox : MonoBehaviour
{
    public NyxShadowPendulum pendulum;
    void Awake()
    {
        if (pendulum == null) pendulum = GetComponentInParent<NyxShadowPendulum>();
        GetComponent<Collider>().isTrigger = true;
    }
    void OnTriggerEnter(Collider other) { if (pendulum != null) pendulum.Hit(other); }
    void OnTriggerStay(Collider other) { if (pendulum != null) pendulum.Hit(other); }
}
