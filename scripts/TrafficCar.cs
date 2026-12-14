using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class TrafficCar : MonoBehaviour
{
    public Vector3 direction = Vector3.forward;
    public float speed = 6f;
    public float limit = 52f;
    Rigidbody rb;

    void Awake() { rb = GetComponent<Rigidbody>(); rb.isKinematic = true; }

    void FixedUpdate()
    {
        Vector3 p = rb.position + direction * speed * Time.fixedDeltaTime;
        if (Vector3.Dot(p, direction) > limit) p -= direction * limit * 2f; // wrap around
        rb.MovePosition(p);
    }
}
