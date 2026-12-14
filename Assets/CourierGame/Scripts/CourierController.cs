using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class CourierController : MonoBehaviour
{
    public const float MaxHealth = 100f;

    [Header("Visuals")]
    public Renderer bodyRenderer;
    public Transform bodyVisual;
    public GameObject primitiveVisual;      // parent of all primitive shapes (hidden when a vehicle model prefab is used)

    [Header("Driving")]
    public float acceleration = 22f;
    public float brakeDeceleration = 45f;
    public float coastDeceleration = 8f;
    public float turnSpeed = 150f;          // degrees per second at full steering (Drive mode)
    public float boostMultiplier = 1.6f;

    [Header("Fuel and repair")]
    public float fuelBurnPerSecond = 0.7f;
    public float refuelPerSecond = 25f;
    public float fuelPricePerUnit = 0.3f;
    public float repairPerSecond = 20f;
    public float repairPricePerPoint = 0.4f;

    public readonly List<Order> cargo = new List<Order>();
    public float Fuel { get; private set; }
    public float Health { get; private set; }
    public float Speed { get; private set; }   // signed speed along the vehicle's forward direction (m/s)
    public int Capacity { get { var gm = GameManager.Instance; return gm != null ? gm.Capacity : 3; } }
    public float MaxFuel { get { var gm = GameManager.Instance; return gm != null ? gm.MaxFuel : 60f; } }

    Rigidbody rb;
    BoxCollider box;
    DriveInput input;
    GameObject modelInstance;
    ControlMode lastMode;
    float yaw, slowTimer, hitCooldown;
    float nextPickup;
    bool fullToastShown, wreckedWarned;

    // refuel / repair "visits" (so the player gets one clear summary message instead of spam)
    float fuelCostAcc, fuelGained; int fuelSpent; bool fuelBroke;
    float repairCostAcc, repairGained; int repairSpent; bool repairBroke;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // no tunnelling through walls when boosting
        ApplySlippery();
        yaw = transform.eulerAngles.y;
        lastMode = GameSettings.Control;
        Health = MaxHealth;
    }

    // Zero friction so the vehicle slides along walls and houses instead of sticking to them.
    void ApplySlippery()
    {
        if (box == null) return;
#if UNITY_6000_0_OR_NEWER
        var m = new PhysicsMaterial("CourierSlip");
        m.frictionCombine = PhysicsMaterialCombine.Minimum;
#else
        var m = new PhysicMaterial("CourierSlip");
        m.frictionCombine = PhysicMaterialCombine.Minimum;
#endif
        m.dynamicFriction = 0f;
        m.staticFriction = 0f;
        box.material = m;
    }

    void Start()
    {
        ApplyVehicle();
        Fuel = MaxFuel;
    }

    Vector3 GetVel()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    void SetVel(Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    public void ApplyVehicle()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        var v = gm.Vehicle;

        if (modelInstance != null) { Destroy(modelInstance); modelInstance = null; }
        if (v.modelPrefab != null)
        {
            modelInstance = Instantiate(v.modelPrefab, transform);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            foreach (var c in modelInstance.GetComponentsInChildren<Collider>()) Destroy(c);   // physics uses our own box
            if (primitiveVisual != null) primitiveVisual.SetActive(false);
        }
        else
        {
            if (primitiveVisual != null) primitiveVisual.SetActive(true);
            if (bodyVisual != null) bodyVisual.localScale = v.bodyScale;
            if (bodyRenderer != null) bodyRenderer.material.color = v.color;
        }
        if (box != null)
        {
            box.size = new Vector3(v.bodyScale.x + 0.2f, 1.2f, v.bodyScale.z + 0.2f);
            box.center = new Vector3(0f, 0.6f, 0f);
        }
        Fuel = Mathf.Min(Fuel, MaxFuel);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        bool active = gm != null && gm.State == GameState.Playing;
        input = active ? GameInput.Read() : default(DriveInput);
        if (hitCooldown > 0f) hitCooldown -= Time.deltaTime;

        if (GameSettings.Control != lastMode) { lastMode = GameSettings.Control; yaw = transform.eulerAngles.y; }

        float top = gm != null ? gm.MaxSpeed * boostMultiplier : 10f;
        AudioManager.Engine(active, Mathf.Abs(Speed) / Mathf.Max(0.1f, top));
    }

    void FixedUpdate()
    {
        var gm = GameManager.Instance;
        Vector3 v = GetVel();
        if (gm == null || gm.State != GameState.Playing)
        {
            SetVel(new Vector3(0f, v.y, 0f));
            Speed = 0f;
            return;
        }
        float dt = Time.fixedDeltaTime;
        Vector3 flat = new Vector3(v.x, 0f, v.z);

        float maxSpeed = gm.MaxSpeed * Mathf.Lerp(0.45f, 1f, Health / MaxHealth);   // damage slows you down
        if (Fuel <= 0f) maxSpeed *= 0.35f;
        if (slowTimer > 0f) { maxSpeed *= 0.4f; slowTimer -= dt; }
        bool wantsMove = input.accelerate || input.move.sqrMagnitude > 0.01f;
        bool boosting = input.boost && Fuel > 0f && wantsMove && !input.brake;
        if (boosting) maxSpeed *= boostMultiplier;

        bool burning;
        if (GameSettings.Control == ControlMode.Drive) burning = DriveStep(flat, v.y, maxSpeed, dt);
        else burning = SimpleStep(flat, v.y, maxSpeed, dt);

        if (burning) Fuel = Mathf.Max(0f, Fuel - fuelBurnPerSecond * (boosting ? 3f : 1f) * dt);
    }

    // Car-like: steer with joystick / A-D, ACCELERATE or W to go, BRAKE or S to stop / reverse.
    bool DriveStep(Vector3 flat, float vy, float maxSpeed, float dt)
    {
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        float speed = Vector3.Dot(flat, fwd);                   // measured, so walls and cars really stop you

        bool throttle = input.accelerate || input.move.y > 0.3f;
        bool brake = input.brake || input.move.y < -0.3f;
        float target, accel;
        if (brake)
        {
            if (speed > 0.5f) { target = 0f; accel = brakeDeceleration; }
            else { target = -maxSpeed * 0.35f; accel = acceleration; }   // then reverse
        }
        else if (throttle) { target = maxSpeed; accel = acceleration; }
        else { target = 0f; accel = coastDeceleration; }
        speed = Mathf.MoveTowards(speed, target, accel * dt);

        float grip = Mathf.Clamp01(Mathf.Abs(speed) / 3f);       // cannot turn on the spot
        float dir = speed >= 0f ? 1f : -1f;
        yaw += input.move.x * turnSpeed * grip * dir * dt;
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        rb.MoveRotation(rot);

        Vector3 nf = rot * Vector3.forward;
        SetVel(new Vector3(nf.x * speed, vy, nf.z * speed));
        Speed = speed;
        return throttle && !brake && Mathf.Abs(speed) > 0.1f;
    }

    // Original arcade controls: the joystick direction is the world direction. BRAKE stops, ACCELERATE drives forward.
    bool SimpleStep(Vector3 flat, float vy, float maxSpeed, float dt)
    {
        Vector3 dirIn = new Vector3(input.move.x, 0f, input.move.y);
        if (dirIn.sqrMagnitude < 0.01f && input.accelerate && !input.brake) dirIn = transform.forward;
        dirIn = Vector3.ClampMagnitude(dirIn, 1f);
        bool moving = dirIn.sqrMagnitude > 0.01f && !input.brake;

        Vector3 desired = moving ? dirIn * maxSpeed : Vector3.zero;
        float accel = input.brake ? brakeDeceleration : acceleration;
        flat = Vector3.MoveTowards(flat, desired, accel * dt);
        SetVel(new Vector3(flat.x, vy, flat.z));

        if (moving)
        {
            Quaternion rot = Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(dirIn), 0.2f);
            rb.MoveRotation(rot);
            yaw = rot.eulerAngles.y;
        }
        Speed = Vector3.Dot(flat, transform.forward);
        return moving;
    }

    // ---------- depot ----------
    public void PickUpParcels()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || Time.time < nextPickup) return;
        nextPickup = Time.time + 0.4f;
        int picked = 0;
        foreach (var o in gm.SortedPending())
        {
            if (cargo.Count >= Capacity) break;
            o.pickedUp = true;
            if (o.type == ParcelType.Express) o.timeLeft = o.timeLimit;
            cargo.Add(o);
            if (o.house != null) o.house.Refresh();
            picked++;
        }
        if (picked > 0) { gm.Toast("Picked up " + picked + " parcel(s)"); AudioManager.Play(Sfx.Pickup); }
        else if (cargo.Count >= Capacity && gm.PendingCount > 0 && !fullToastShown) { fullToastShown = true; gm.Toast("Bag full - deliver first!"); }
    }

    public void LeaveDepot() { fullToastShown = false; EndRepair(); }

    public void TryDeliver(House h)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing) return;
        for (int i = 0; i < cargo.Count; i++)
        {
            if (cargo[i].house == h)
            {
                var o = cargo[i];
                cargo.RemoveAt(i);
                gm.CompleteOrder(o);
                return;
            }
        }
    }

    // ---------- repair (at the depot) ----------
    public void Repair(float dt)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || Health >= MaxHealth - 0.01f) return;
        float amount = Mathf.Min(repairPerSecond * dt, MaxHealth - Health);
        float cost = amount * repairPricePerPoint;
        repairCostAcc += cost;
        int whole = Mathf.FloorToInt(repairCostAcc);
        if (whole > 0)
        {
            if (gm.Coins < whole)
            {
                repairCostAcc -= cost;
                if (!repairBroke) { repairBroke = true; gm.Toast("Not enough coins for more repairs"); AudioManager.Play(Sfx.Error); }
                return;
            }
            gm.TrySpend(whole);
            repairCostAcc -= whole;
            repairSpent += whole;
        }
        Health += amount;
        repairGained += amount;
        if (Health > 30f) wreckedWarned = false;
    }

    public void EndRepair()
    {
        var gm = GameManager.Instance;
        if (gm != null && repairGained > 0.5f)
        {
            gm.Toast("Repaired +" + Mathf.RoundToInt(repairGained) + "%" + (repairSpent > 0 ? "  (-" + repairSpent + " coins)" : ""));
            AudioManager.Play(Sfx.Fuel);
        }
        repairGained = 0f; repairSpent = 0; repairCostAcc = 0f; repairBroke = false;
    }

    // ---------- fuel station ----------
    public void EnterFuelStation()
    {
        var gm = GameManager.Instance;
        if (gm != null && gm.State == GameState.Playing && Fuel >= MaxFuel - 0.5f) gm.Toast("Tank is already full");
    }

    public void Refuel(float dt)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || Fuel >= MaxFuel - 0.01f) return;
        float amount = Mathf.Min(refuelPerSecond * dt, MaxFuel - Fuel);
        float cost = amount * fuelPricePerUnit;
        fuelCostAcc += cost;
        int whole = Mathf.FloorToInt(fuelCostAcc);
        if (whole > 0)
        {
            if (gm.Coins >= whole)
            {
                gm.TrySpend(whole);
                fuelCostAcc -= whole;
                fuelSpent += whole;
            }
            else if (Fuel < MaxFuel * 0.25f)
            {
                // cannot pay: free emergency fuel up to a quarter tank, so you can never get stuck
                fuelCostAcc -= cost;
                if (!fuelBroke) { fuelBroke = true; gm.Toast("No coins - free emergency fuel"); }
            }
            else
            {
                fuelCostAcc -= cost;
                if (!fuelBroke) { fuelBroke = true; gm.Toast("Not enough coins to refuel more"); AudioManager.Play(Sfx.Error); }
                return;
            }
        }
        Fuel += amount;
        fuelGained += amount;
    }

    public void EndRefuel()
    {
        var gm = GameManager.Instance;
        if (gm != null && fuelGained > 0.5f)
        {
            gm.Toast("Refuelled +" + Mathf.RoundToInt(fuelGained) + (fuelSpent > 0 ? "  (-" + fuelSpent + " coins)" : "  (free)"));
            AudioManager.Play(Sfx.Fuel);
        }
        fuelGained = 0f; fuelSpent = 0; fuelCostAcc = 0f; fuelBroke = false;
    }

    // ---------- day reset ----------
    public void ResetForNewDay(Vector3 pos)
    {
        if (rb == null) Awake();
        cargo.Clear();
        SetVel(Vector3.zero);
        rb.position = pos;
        transform.position = pos;
        rb.rotation = Quaternion.identity;
        transform.rotation = Quaternion.identity;
        yaw = 0f;
        Speed = 0f;
        slowTimer = 0f;
        hitCooldown = 0f;
        wreckedWarned = false;
        fullToastShown = false;
        fuelGained = 0f; fuelSpent = 0; fuelCostAcc = 0f; fuelBroke = false;
        repairGained = 0f; repairSpent = 0; repairCostAcc = 0f; repairBroke = false;
        ApplyVehicle();
        Fuel = MaxFuel;
        Health = MaxHealth;
        if (CameraFollow.Instance != null) CameraFollow.Instance.Snap();
    }

    // ---------- collisions ----------
    void OnCollisionEnter(Collision c)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing) return;
        float impact = c.relativeVelocity.magnitude;
        if (impact < 3f || hitCooldown > 0f) return;
        hitCooldown = 0.4f;

        bool car = c.collider.GetComponentInParent<TrafficCar>() != null;
        if (car) slowTimer = 1.2f;

        // vehicle damage (capped per hit so one bump never wrecks you)
        Health = Mathf.Max(0f, Health - Mathf.Min(35f, impact * 1.5f + (car ? 6f : 0f)));

        // parcel damage
        float dmg = impact * 2.5f + (car ? 10f : 0f);
        bool hurt = false;
        foreach (var o in cargo)
            if (o.type == ParcelType.Fragile) { o.health = Mathf.Max(0f, o.health - dmg); hurt = true; }

        CameraFollow.Shake(Mathf.Clamp(impact * 0.03f, 0.1f, 0.6f), 0.3f);
        AudioManager.Play(Sfx.Hit);
        GameSettings.Vibrate();

        if (Health <= 30f && !wreckedWarned) { wreckedWarned = true; gm.Toast("Vehicle badly damaged - repair at the DEPOT"); }
        else if (hurt) gm.Toast("Careful! Fragile parcel damaged");
    }
}
