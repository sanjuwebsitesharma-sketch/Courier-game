using UnityEngine;
using UnityEngine.EventSystems;

// On-screen hold button. One component per button; Kind says what it does.
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum Kind { Boost, Accelerate, Brake }

    public Kind kind;
    public static bool Boost, Accelerate, Brake;

    Vector3 baseScale = Vector3.one;

    void Awake() { baseScale = transform.localScale; }

    static void Set(Kind k, bool v)
    {
        switch (k)
        {
            case Kind.Boost: Boost = v; break;
            case Kind.Accelerate: Accelerate = v; break;
            case Kind.Brake: Brake = v; break;
        }
    }

    // Release stays with this button even if the finger slides off it (Unity delivers pointer-up to the pressed object).
    public void OnPointerDown(PointerEventData e) { Set(kind, true); transform.localScale = baseScale * 0.92f; }
    public void OnPointerUp(PointerEventData e)   { Set(kind, false); transform.localScale = baseScale; }
    void OnDisable() { Set(kind, false); transform.localScale = baseScale; }

    public static void ReleaseAll() { Boost = false; Accelerate = false; Brake = false; }
}
