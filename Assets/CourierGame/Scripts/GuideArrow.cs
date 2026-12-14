using UnityEngine;

// Floating arrow above the courier pointing at the next stop (nearest parcel house, or the depot).
public class GuideArrow : MonoBehaviour
{
    public CourierController courier;
    public Transform depot;
    public GameObject visual;
    public float height = 3.5f;

    void LateUpdate()
    {
        var gm = GameManager.Instance;
        if (visual == null) return;
        if (gm == null || courier == null || gm.State != GameState.Playing) { visual.SetActive(false); return; }

        Transform target = null;
        float best = float.MaxValue;
        foreach (var o in courier.cargo)
        {
            float d = (o.house.transform.position - courier.transform.position).sqrMagnitude;
            if (o.type == ParcelType.Express) d *= 0.25f;
            if (d < best) { best = d; target = o.house.transform; }
        }
        if (target == null && gm.PendingCount > 0) target = depot;

        visual.SetActive(target != null);
        if (target == null) return;

        transform.position = courier.transform.position + Vector3.up * height;
        Vector3 dir = target.position - courier.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }
}
