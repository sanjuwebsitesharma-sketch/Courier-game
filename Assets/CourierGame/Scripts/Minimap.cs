using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Top-down camera picture + live markers: courier (with heading), depot (D), fuel (F) and parcel houses.
// Markers that are off the map stick to the edge, parcels you carry pulse so they are easy to spot.
public class Minimap : MonoBehaviour
{
    public Camera cam;
    public RectTransform mapRect;
    public Transform courier, depot, fuel;
    public Sprite dotSprite;
    public float worldHalf = 55f;
    public float refreshSeconds = 0.25f;     // the map picture is redrawn 4x per second (saves battery on phones)

    readonly List<Image> houseDots = new List<Image>();
    Image courierDot, depotDot, fuelDot;
    RenderTexture rt;
    float nextRender;

    void Start()
    {
        if (cam == null || mapRect == null) { enabled = false; return; }
        var raw = mapRect.GetComponent<RawImage>();
        rt = new RenderTexture(256, 256, 16);
        cam.targetTexture = rt;
        cam.enabled = false;                 // we call cam.Render() ourselves
        if (raw != null) raw.texture = rt;

        depotDot = Marker(new Color(0.25f, 0.55f, 1f), 30f, "D");
        fuelDot = Marker(new Color(1f, 0.6f, 0f), 30f, "F");
        courierDot = Marker(Color.white, 26f, null);
        var nose = Dot(courierDot.transform, new Color(1f, 0.15f, 0.15f), 12f);
        nose.rectTransform.anchoredPosition = new Vector2(0f, 11f);   // red dot = which way you face
    }

    void OnDestroy() { if (rt != null) rt.Release(); }

    Image Dot(Transform parent, Color c, float size)
    {
        var go = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var im = go.GetComponent<Image>();
        im.sprite = dotSprite;
        im.color = c;
        im.raycastTarget = false;
        ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
        return im;
    }

    Image Marker(Color c, float size, string letter)
    {
        var im = Dot(mapRect, c, size);
        if (!string.IsNullOrEmpty(letter))
        {
            var go = new GameObject("Letter", typeof(RectTransform));
            go.transform.SetParent(im.transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = letter; t.fontSize = size * 0.75f; t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white; t.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
        }
        return im;
    }

    Vector2 P(Vector3 w, float margin)
    {
        float half = mapRect.rect.width * 0.5f;
        float lim = half - margin;
        Vector2 p = new Vector2(w.x / worldHalf * half, w.z / worldHalf * half);
        p.x = Mathf.Clamp(p.x, -lim, lim);
        p.y = Mathf.Clamp(p.y, -lim, lim);
        return p;
    }

    void Update()
    {
        if (courier == null || courierDot == null) return;

        if (Time.unscaledTime >= nextRender) { nextRender = Time.unscaledTime + refreshSeconds; cam.Render(); }

        courierDot.rectTransform.anchoredPosition = P(courier.position, 14f);
        courierDot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -courier.eulerAngles.y);
        if (depot != null) depotDot.rectTransform.anchoredPosition = P(depot.position, 16f);
        if (fuel != null) fuelDot.rectTransform.anchoredPosition = P(fuel.position, 16f);

        var all = House.All;
        while (houseDots.Count < all.Count) houseDots.Add(Dot(mapRect, Color.yellow, 16f));
        float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
        for (int i = 0; i < houseDots.Count; i++)
        {
            bool on = false;
            if (i < all.Count)
            {
                var o = all[i].CurrentOrder;
                on = o != null && !o.done;
                if (on)
                {
                    houseDots[i].color = House.ColorFor(o.type);
                    houseDots[i].rectTransform.anchoredPosition = P(all[i].transform.position, 10f);
                    houseDots[i].rectTransform.localScale = Vector3.one * (o.pickedUp ? 1.25f * pulse : 1f);
                }
            }
            houseDots[i].gameObject.SetActive(on);
        }
        courierDot.transform.SetAsLastSibling();   // courier always drawn on top
    }
}
