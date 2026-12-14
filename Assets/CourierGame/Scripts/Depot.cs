using UnityEngine;

// Pick up parcels (also while waiting inside the zone with a free bag slot) and repair the vehicle.
public class Depot : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.PickUpParcels();
    }

    void OnTriggerStay(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c == null) return;
        c.PickUpParcels();               // has its own cooldown
        c.Repair(Time.fixedDeltaTime);
    }

    void OnTriggerExit(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.LeaveDepot();
    }
}
