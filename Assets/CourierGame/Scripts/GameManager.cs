using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class VehicleDef
{
    public string name;
    public float speed;
    public int capacity;
    public float fuel;
    public int cost;
    public Color color = Color.red;
    public Vector3 bodyScale = new Vector3(0.9f, 0.6f, 2f);
    [Tooltip("Optional imported 3D model. When set, it replaces the primitive shapes for this vehicle.")]
    public GameObject modelPrefab;
}

public enum GameState { Menu, Playing, Paused, DayEnded }
public enum UpgradeKind { Speed, Bag, Tank }
public enum BuyResult { Ok, MaxLevel, NotEnoughCoins, Invalid }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    public const int MaxLevel = 8;

    [Header("References")]
    public CourierController courier;
    public Transform depot;
    public Transform courierSpawn;

    [Header("Day")]
    public bool startInMenu = true;
    public float dayLength = 180f;          // day 1; grows a little every day (see CurrentDayLength)
    public int baseOrders = 4;
    public int extraOrdersPerDay = 1;
    public int maxOrders = 18;

    [Header("Rewards")]
    public int coinsPerParcel = 10;
    public float coinsPerMeter = 0.25f;
    public float fragileMultiplier = 1.6f;
    public float expressMultiplier = 2.2f;
    public int fastBonus = 5;
    public int perfectDayBonus = 30;

    public VehicleDef[] vehicles = DefaultVehicles();

    static VehicleDef[] DefaultVehicles()
    {
        return new VehicleDef[]
        {
            new VehicleDef { name = "Bike",    speed = 7f,  capacity = 3,  fuel = 60f,  cost = 0,   color = new Color(0.9f, 0.2f, 0.2f), bodyScale = new Vector3(0.7f, 0.5f, 2f) },
            new VehicleDef { name = "Scooter", speed = 9f,  capacity = 5,  fuel = 90f,  cost = 300, color = new Color(0.2f, 0.6f, 1f),   bodyScale = new Vector3(0.9f, 0.6f, 2f) },
            new VehicleDef { name = "Van",     speed = 11f, capacity = 10, fuel = 140f, cost = 800, color = new Color(1f, 0.7f, 0.1f),   bodyScale = new Vector3(1.6f, 1.1f, 3f) }
        };
    }

    public int Coins { get; private set; }
    public int Day { get; private set; }
    public int SpeedLevel { get; private set; }
    public int BagLevel { get; private set; }
    public int TankLevel { get; private set; }
    public int SelectedVehicle { get; private set; }
    int ownedMask = 1;
    float ratingTotal;
    int ratingCount;

    // snapshot taken when a day starts, so Restart / Quit cannot be used to farm coins
    int dayStartCoins;
    float dayStartRatingTotal;
    int dayStartRatingCount;

    public GameState State { get; private set; }
    public bool IsPaused { get { return State == GameState.Paused; } }
    public bool DayRunning { get { return State == GameState.Playing || State == GameState.Paused; } }
    public bool DayEnded { get { return State == GameState.DayEnded; } }
    public float TimeLeft { get; private set; }
    public int Delivered { get; private set; }
    public readonly List<Order> Orders = new List<Order>();

    public event Action<string> OnToast;
    public event Action<string> OnDayEnded;
    public event Action<GameState> OnStateChanged;

    public int TotalOrders { get { return Orders.Count; } }
    public VehicleDef Vehicle { get { return vehicles[Mathf.Clamp(SelectedVehicle, 0, vehicles.Length - 1)]; } }
    public float MaxSpeed { get { return Vehicle.speed + 0.7f * SpeedLevel; } }
    public int Capacity { get { return Vehicle.capacity + 2 * BagLevel; } }
    public float MaxFuel { get { return Vehicle.fuel + 20f * TankLevel; } }
    public float RatingAvg { get { return ratingCount == 0 ? 5f : ratingTotal / ratingCount; } }
    float RatingMult { get { return 0.8f + 0.1f * RatingAvg; } }

    // ---- balancing ----
    // Days get a little longer (max +60s), rewards grow 5% per day (max x2), upgrades get 35% dearer per level.
    public float CurrentDayLength { get { return dayLength + Mathf.Min(60f, (Day - 1) * 4f); } }
    float DayRewardMult { get { return 1f + Mathf.Min(1f, (Day - 1) * 0.05f); } }
    static int Price(int basePrice, int level) { return Mathf.RoundToInt(basePrice * Mathf.Pow(1.35f, level) / 5f) * 5; }
    public int SpeedCost { get { return Price(60, SpeedLevel); } }
    public int BagCost   { get { return Price(80, BagLevel); } }
    public int TankCost  { get { return Price(60, TankLevel); } }

    public int PendingCount
    {
        get { int n = 0; foreach (var o in Orders) if (!o.done && !o.pickedUp) n++; return n; }
    }

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        if (vehicles == null || vehicles.Length == 0) vehicles = DefaultVehicles();

        SaveData d = SaveSystem.Load(vehicles.Length, MaxLevel);   // validated + clamped
        Coins = d.coins; Day = d.day;
        SpeedLevel = d.speedLvl; BagLevel = d.bagLvl; TankLevel = d.tankLvl;
        SelectedVehicle = d.vehicle; ownedMask = d.ownedMask;
        ratingTotal = d.ratingTotal; ratingCount = d.ratingCount;
        State = GameState.Menu;
    }

    IEnumerator Start()
    {
        yield return null; // let houses/UI register first
        if (startInMenu) EnterMenu(); else StartDay();
    }

    void OnDestroy()
    {
        if (Instance == this) { Instance = null; Time.timeScale = 1f; }
    }

    // Phone call / home button / app switch: pause, never lose a running game by surprise.
    void OnApplicationPause(bool paused)
    {
        if (paused && State == GameState.Playing) Pause();
    }

    void SetState(GameState s)
    {
        State = s;
        Time.timeScale = s == GameState.Paused ? 0f : 1f;
        if (OnStateChanged != null) OnStateChanged(s);
    }

    void Update()
    {
        if (State != GameState.Playing) return;
        float dt = Time.deltaTime;
        TimeLeft -= dt;
        foreach (var o in Orders)
            if (o.type == ParcelType.Express && o.pickedUp && !o.done)
                o.timeLeft = Mathf.Max(0f, o.timeLeft - dt);
        if (TimeLeft <= 0f) { TimeLeft = 0f; EndDay(); }
    }

    // ---------- flow ----------
    public void PlayGame() { if (State == GameState.Menu) StartDay(); }
    public void StartNextDay() { if (State == GameState.DayEnded) StartDay(); }
    public void Pause()  { if (State == GameState.Playing) SetState(GameState.Paused); }
    public void Resume() { if (State == GameState.Paused) SetState(GameState.Playing); }

    public void RestartDay()
    {
        if (!DayRunning) return;
        RestoreDaySnapshot();
        StartDay();
    }

    public void GoToMenu()
    {
        if (DayRunning) RestoreDaySnapshot();   // abandoned day: no coins, no rating change
        EnterMenu();
    }

    void EnterMenu()
    {
        Orders.Clear();
        Delivered = 0;
        foreach (var h in House.All) h.ClearOrder();
        if (courier != null) courier.ResetForNewDay(courierSpawn != null ? courierSpawn.position : new Vector3(0f, 0.1f, 0f));
        SetState(GameState.Menu);
    }

    void SnapshotDay()
    {
        dayStartCoins = Coins; dayStartRatingTotal = ratingTotal; dayStartRatingCount = ratingCount;
    }

    void RestoreDaySnapshot()
    {
        Coins = dayStartCoins; ratingTotal = dayStartRatingTotal; ratingCount = dayStartRatingCount;
        Save();
    }

    void StartDay()
    {
        SnapshotDay();
        TimeLeft = CurrentDayLength;
        Delivered = 0;
        Orders.Clear();
        foreach (var h in House.All) h.ClearOrder();

        int count = Mathf.Min(baseOrders + (Day - 1) * extraOrdersPerDay, maxOrders, House.All.Count);
        var pool = new List<House>(House.All);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            House tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
        }
        for (int i = 0; i < count; i++) Orders.Add(MakeOrder(pool[i]));

        if (courier != null) courier.ResetForNewDay(courierSpawn != null ? courierSpawn.position : new Vector3(0f, 0.1f, 0f));
        SetState(GameState.Playing);
        if (count == 0) Toast("No houses found in the scene - run Tools > Courier Game > Build Full 3D Scene");
        else Toast("Day " + Day + ": " + count + " parcels waiting at the depot!");
    }

    Order MakeOrder(House h)
    {
        float r = UnityEngine.Random.value;
        ParcelType t = ParcelType.Standard;
        if (Day >= 3 && r < 0.2f) t = ParcelType.Express;
        else if (Day >= 2 && r < 0.5f) t = ParcelType.Fragile;

        float dist = depot != null ? Vector3.Distance(depot.position, h.transform.position) : 20f;
        float reward = (coinsPerParcel + dist * coinsPerMeter) * DayRewardMult;
        if (t == ParcelType.Fragile) reward *= fragileMultiplier;
        if (t == ParcelType.Express) reward *= expressMultiplier;

        var o = new Order { house = h, type = t, baseReward = Mathf.RoundToInt(reward) };
        if (t == ParcelType.Express)
        {
            float tight = Mathf.Lerp(1f, 0.75f, Mathf.Clamp01((Day - 3) / 15f)); // express gets stricter over time
            o.timeLimit = (20f + dist * 0.8f) * tight;
            o.timeLeft = o.timeLimit;
        }
        h.SetOrder(o);
        return o;
    }

    public List<Order> SortedPending()
    {
        var l = Orders.FindAll(o => !o.done && !o.pickedUp);
        l.Sort((a, b) => ((int)b.type).CompareTo((int)a.type)); // express first
        return l;
    }

    public void CompleteOrder(Order o)
    {
        if (o == null || State != GameState.Playing || o.done) return;
        float r = o.baseReward;
        int stars = 5;
        switch (o.type)
        {
            case ParcelType.Fragile:
            {
                float h = o.health / 100f;
                r *= Mathf.Lerp(0.3f, 1f, h);
                if (h < 0.5f) stars -= 2; else if (h < 0.8f) stars -= 1;
                break;
            }
            case ParcelType.Express:
            {
                if (o.Late) { r *= 0.5f; stars -= 2; }
                else if (o.timeLeft > o.timeLimit * 0.5f) r *= 1.25f;
                break;
            }
            default:
                if (TimeLeft > CurrentDayLength * 0.5f) r += fastBonus;
                break;
        }
        r *= RatingMult;
        int coins = Mathf.Max(1, Mathf.RoundToInt(r));
        stars = Mathf.Clamp(stars, 1, 5);

        o.done = true;
        o.house.ClearOrder();
        Delivered++;
        Coins += coins;
        AddRating(stars);
        AudioManager.Play(Sfx.Deliver);
        Toast("+" + coins + " coins  (" + stars + " stars)");
        // progress is written when the day ends, so a force-quit mid-day cannot be used to replay it
        if (AllDone()) EndDay();
    }

    bool AllDone() { foreach (var o in Orders) if (!o.done) return false; return true; }
    void AddRating(int stars) { ratingTotal += stars; ratingCount++; }

    void EndDay()
    {
        if (State != GameState.Playing) return;
        int finished = Day;
        int missed = 0;
        foreach (var o in Orders) if (!o.done) { missed++; AddRating(1); }
        int bonus = missed == 0 && Orders.Count > 0 ? perfectDayBonus : 0;
        Coins += bonus;
        foreach (var h in House.All) h.ClearOrder();
        Day++;                       // next day is unlocked the moment this one ends (no replaying by quitting)
        Save();

        string s = "DAY " + finished + " COMPLETE\nDelivered " + Delivered + " / " + Orders.Count;
        if (missed > 0) s += "\nMissed " + missed + "  (rating drops)";
        if (bonus > 0) s += "\nPerfect day bonus +" + bonus;
        s += "\nRating " + RatingAvg.ToString("0.0") + " / 5     Coins " + Coins;
        SetState(GameState.DayEnded);
        if (OnDayEnded != null) OnDayEnded(s);
    }

    // ---------- shop ----------
    public bool TrySpend(int c)
    {
        if (c <= 0) return true;
        if (Coins < c) return false;
        Coins -= c;
        return true;
    }

    public int GetLevel(UpgradeKind k)
    {
        switch (k) { case UpgradeKind.Speed: return SpeedLevel; case UpgradeKind.Bag: return BagLevel; default: return TankLevel; }
    }

    public int GetCost(UpgradeKind k)
    {
        switch (k) { case UpgradeKind.Speed: return SpeedCost; case UpgradeKind.Bag: return BagCost; default: return TankCost; }
    }

    public BuyResult BuyUpgrade(UpgradeKind k)
    {
        if (DayRunning) return BuyResult.Invalid;
        int lvl = GetLevel(k);
        if (lvl >= MaxLevel) { Toast(k + " is already at max level"); AudioManager.Play(Sfx.Error); return BuyResult.MaxLevel; }
        int cost = GetCost(k);
        if (Coins < cost) { Toast("Not enough coins - need " + (cost - Coins) + " more"); AudioManager.Play(Sfx.Error); return BuyResult.NotEnoughCoins; }
        Coins -= cost;
        switch (k)
        {
            case UpgradeKind.Speed: SpeedLevel++; break;
            case UpgradeKind.Bag: BagLevel++; break;
            default: TankLevel++; break;
        }
        Save();
        AudioManager.Play(Sfx.Coin);
        Toast(k + " upgraded to Lv " + (lvl + 1) + "!");
        return BuyResult.Ok;
    }

    public bool Owns(int i) { return i >= 0 && i < 30 && (ownedMask & (1 << i)) != 0; }

    public BuyResult BuyOrSelectVehicle(int i)
    {
        if (DayRunning || i < 0 || i >= vehicles.Length) return BuyResult.Invalid;
        var v = vehicles[i];
        if (!Owns(i))
        {
            if (Coins < v.cost) { Toast("Not enough coins - need " + (v.cost - Coins) + " more"); AudioManager.Play(Sfx.Error); return BuyResult.NotEnoughCoins; }
            Coins -= v.cost;
            ownedMask |= 1 << i;
            AudioManager.Play(Sfx.Coin);
            Toast("Bought " + v.name + "!");
        }
        else Toast(v.name + " selected");
        SelectedVehicle = i;
        if (courier != null) courier.ApplyVehicle();
        Save();
        return BuyResult.Ok;
    }

    public void Toast(string s) { if (OnToast != null) OnToast(s); }

    void Save()
    {
        var d = new SaveData
        {
            coins = Coins, day = Day, speedLvl = SpeedLevel, bagLvl = BagLevel, tankLvl = TankLevel,
            vehicle = SelectedVehicle, ownedMask = ownedMask, ratingTotal = ratingTotal, ratingCount = ratingCount
        };
        d.Validate(vehicles.Length, MaxLevel);
        SaveSystem.Save(d);
    }
}
