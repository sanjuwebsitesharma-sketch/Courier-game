using UnityEngine;

// Keeps the HUD inside the phone's safe area (notches, rounded corners, gesture bars).
public class SafeArea : MonoBehaviour
{
    RectTransform rt;
    Rect last;
    int lw, lh;

    void Awake() { rt = (RectTransform)transform; Apply(); }

    void Update()
    {
        if (Screen.safeArea != last || Screen.width != lw || Screen.height != lh) Apply();
    }

    void Apply()
    {
        if (rt == null || Screen.width <= 0 || Screen.height <= 0) return;
        last = Screen.safeArea; lw = Screen.width; lh = Screen.height;
        Vector2 min = last.position, max = last.position + last.size;
        min.x /= lw; min.y /= lh; max.x /= lw; max.y /= lh;
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}
