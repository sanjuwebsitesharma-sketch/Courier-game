using UnityEngine;

// Sun moves across the sky during the day; evening gets darker and orange.
public class DayNight : MonoBehaviour
{
    public Light sun;
    public Color dawn = new Color(1f, 0.65f, 0.4f);
    public Color noon = Color.white;

    void OnEnable()  { GameSettings.Changed += ApplyShadows; ApplyShadows(); }
    void OnDisable() { GameSettings.Changed -= ApplyShadows; }

    void ApplyShadows()
    {
        if (sun != null) sun.shadows = GameSettings.HighQuality ? LightShadows.Soft : LightShadows.None;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || sun == null) return;
        float t;
        switch (gm.State)
        {
            case GameState.Playing:
            case GameState.Paused: t = 1f - gm.TimeLeft / Mathf.Max(1f, gm.CurrentDayLength); break;
            case GameState.DayEnded: t = 1f; break;
            default: t = 0.4f; break;   // menu: bright morning
        }
        t = Mathf.Clamp01(t);
        sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(20f, 160f, t), -30f, 0f);
        float k = Mathf.Sin(t * Mathf.PI);
        sun.color = Color.Lerp(dawn, noon, k);
        sun.intensity = Mathf.Lerp(0.5f, 1.2f, k);
        RenderSettings.ambientLight = Color.Lerp(new Color(0.25f, 0.25f, 0.35f), new Color(0.6f, 0.6f, 0.65f), k);
    }
}
