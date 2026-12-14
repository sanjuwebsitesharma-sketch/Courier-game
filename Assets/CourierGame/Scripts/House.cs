using System.Collections.Generic;
using UnityEngine;

// Sits on the DropZone (trigger) in front of each house door.
public class House : MonoBehaviour
{
    public static readonly List<House> All = new List<House>();

    public string houseName = "House";
    public GameObject marker;
    public Renderer markerRenderer;
    public Order CurrentOrder { get; private set; }

    Vector3 markerBasePos, markerBaseScale;

    public static Color ColorFor(ParcelType t)
    {
        switch (t)
        {
            case ParcelType.Express: return new Color(1f, 0.25f, 0.25f);
            case ParcelType.Fragile: return new Color(1f, 0.45f, 1f);
            default: return new Color(1f, 0.9f, 0.2f);
        }
    }

    void Awake()
    {
        if (marker != null) { markerBasePos = marker.transform.localPosition; markerBaseScale = marker.transform.localScale; }
    }
    void OnEnable()  { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }
    void Start()     { Refresh(); }

    public void SetOrder(Order o) { CurrentOrder = o; Refresh(); }
    public void ClearOrder()      { CurrentOrder = null; Refresh(); }

    public void Refresh()
    {
        if (marker == null) return;
        bool active = CurrentOrder != null && !CurrentOrder.done;
        marker.SetActive(active);
        if (!active) return;
        Color c = ColorFor(CurrentOrder.type);
        if (!CurrentOrder.pickedUp) { c.r *= 0.55f; c.g *= 0.55f; c.b *= 0.55f; }
        if (markerRenderer != null) markerRenderer.material.color = c;
        marker.transform.localScale = markerBaseScale * (CurrentOrder.pickedUp ? 1.7f : 1f);
    }

    void Update()
    {
        if (marker != null && marker.activeSelf)
            marker.transform.localPosition = markerBasePos + Vector3.up * Mathf.Sin(Time.time * 3f) * 0.3f;
    }

    void OnTriggerEnter(Collider other)
    {
        var c = other.GetComponentInParent<CourierController>();
        if (c != null) c.TryDeliver(this);
    }
}
