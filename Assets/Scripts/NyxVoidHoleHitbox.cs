using UnityEngine;

[RequireComponent(typeof(Collider))]
public class NyxVoidHoleHitbox : MonoBehaviour
{
    public NyxVoidHole hole;
    void Awake()
    {
        if (hole == null) hole = GetComponentInParent<NyxVoidHole>();
        GetComponent<Collider>().isTrigger = true;
    }
    void OnTriggerEnter(Collider other) { if (hole != null) hole.TryDamage(other); }
    void OnTriggerStay(Collider other) { if (hole != null) hole.TryDamage(other); }
}
