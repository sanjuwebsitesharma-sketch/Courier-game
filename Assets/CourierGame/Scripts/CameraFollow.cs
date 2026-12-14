using UnityEngine;

// Smooth chase camera. In Drive mode it swings behind the vehicle; in Simple mode it stays top-down.
public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; private set; }

    public Transform target;
    public Vector3 topDownOffset = new Vector3(0f, 14f, -10f);
    public Vector3 chaseOffset = new Vector3(0f, 4.8f, -8.5f);
    public float positionSmoothTime = 0.12f;
    public float yawSmoothTime = 0.3f;

    float yaw, yawVel;
    Vector3 posVel, blend;
    bool snap = true;
    float shakeLeft, shakeDur = 1f, shakeMag;

    void Awake() { Instance = this; blend = topDownOffset; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Shake(float magnitude, float duration)
    {
        if (Instance == null) return;
        Instance.shakeMag = magnitude; Instance.shakeDur = Mathf.Max(0.05f, duration); Instance.shakeLeft = duration;
    }

    public void Snap() { snap = true; }

    void LateUpdate()
    {
        if (target == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f && !snap) return;     // paused

        bool chase = GameSettings.Control == ControlMode.Drive;
        Vector3 wantOffset = chase ? chaseOffset : topDownOffset;
        float targetYaw = chase ? target.eulerAngles.y : 0f;

        if (snap) { yaw = targetYaw; yawVel = 0f; posVel = Vector3.zero; blend = wantOffset; }
        blend = Vector3.Lerp(blend, wantOffset, 1f - Mathf.Exp(-6f * dt));
        yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVel, yawSmoothTime, Mathf.Infinity, dt);

        Vector3 desired = target.position + Quaternion.Euler(0f, yaw, 0f) * blend;
        transform.position = snap ? desired : Vector3.SmoothDamp(transform.position, desired, ref posVel, positionSmoothTime, Mathf.Infinity, dt);
        transform.LookAt(target.position + Vector3.up * 1.2f);

        if (shakeLeft > 0f)
        {
            shakeLeft -= dt;
            float k = Mathf.Clamp01(shakeLeft / shakeDur) * shakeMag * 4f;   // degrees of jitter, fades out
            transform.rotation *= Quaternion.Euler(Random.Range(-k, k), Random.Range(-k, k), 0f);
        }
        snap = false;
    }
}
