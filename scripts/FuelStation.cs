using UnityEngine;

public class FuelStation : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.EnterFuelStation();
    }

    void OnTriggerStay(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.Refuel(Time.fixedDeltaTime);
    }

    void OnTriggerExit(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.EndRefuel();
    }
}
