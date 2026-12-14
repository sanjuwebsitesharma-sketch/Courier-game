using UnityEngine;
using UnityEngine.EventSystems;

// Touch joystick: multi-touch safe (ignores other fingers), dead zone, resets when hidden.
public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public static Vector2 Value;
    public RectTransform handle;
    public float radius = 105f;
    public float deadZone = 0.12f;

    RectTransform rt;
    int activePointer = int.MinValue;

    void Awake() { rt = (RectTransform)transform; }

    public void OnPointerDown(PointerEventData e)
    {
        if (activePointer != int.MinValue) return;
        activePointer = e.pointerId;
        Move(e);
    }

    public void OnDrag(PointerEventData e) { if (e.pointerId == activePointer) Move(e); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == activePointer) Release(); }
    void OnDisable() { Release(); }

    void Release()
    {
        activePointer = int.MinValue;
        Value = Vector2.zero;
        if (handle != null) handle.anchoredPosition = Vector2.zero;
    }

    void Move(PointerEventData e)
    {
        if (rt == null) rt = (RectTransform)transform;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return;
        Vector2 v = Vector2.ClampMagnitude(local / radius, 1f);
        if (handle != null) handle.anchoredPosition = v * radius;
        float m = v.magnitude;
        Value = m < deadZone ? Vector2.zero : v * ((m - deadZone) / (1f - deadZone) / m);
    }
}
