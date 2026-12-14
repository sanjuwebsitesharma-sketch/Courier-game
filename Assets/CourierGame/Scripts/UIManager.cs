using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Drives every screen: HUD, main menu, pause, settings, garage/shop (with purchase confirmation) and day summary.
public class UIManager : MonoBehaviour
{
    enum UIScreen { None, Main, Pause, Summary, Shop, Settings }

    public CourierController courier;

    [Header("Roots")]
    public GameObject hudRoot, controlsRoot;

    [Header("HUD")]
    public TMP_Text coinsText, dayText, timerText, ratingText, cargoText, ordersText, fuelText, healthText, speedText, toastText, hintText;
    public Image fuelFill, healthFill;
    public Button pauseButton;

    [Header("Panels")]
    public GameObject mainMenuPanel, pausePanel, summaryPanel, shopPanel, settingsPanel, confirmPanel;
    public TMP_Text mainInfoText, playLabel, summaryText, shopCoinsText, confirmText;

    [Header("Main menu")]
    public Button playButton, menuShopButton, menuSettingsButton, menuExitButton;

    [Header("Pause")]
    public Button resumeButton, pauseRestartButton, pauseSettingsButton, pauseMenuButton;

    [Header("Day summary")]
    public Button nextDayButton, summaryShopButton, summaryMenuButton;

    [Header("Garage / shop")]
    public Button shopBackButton, speedButton, bagButton, tankButton;
    public TMP_Text speedLabel, bagLabel, tankLabel;
    public Button[] vehicleButtons;
    public TMP_Text[] vehicleTexts;

    [Header("Settings")]
    public Button settingsBackButton, soundButton, vibrationButton, fpsButton, controlsButton, qualityButton;
    public TMP_Text soundLabel, vibrationLabel, fpsLabel, controlsLabel, qualityLabel;

    [Header("Confirm dialog")]
    public Button confirmYes, confirmNo;

    GameManager gm;
    UIScreen current = UIScreen.None, shopBack = UIScreen.Main, settingsBack = UIScreen.Main;
    Action pendingConfirm;
    Coroutine toastRoutine;
    readonly StringBuilder sb = new StringBuilder();

    void Start()
    {
        gm = GameManager.Instance;
        if (gm == null) { Debug.LogError("UIManager: no GameManager in the scene."); enabled = false; return; }

        gm.OnToast += ShowToast;
        gm.OnDayEnded += SetSummary;
        gm.OnStateChanged += OnState;
        GameSettings.Changed += RefreshSettings;

        // main menu
        Bind(playButton, () => gm.PlayGame());
        Bind(menuShopButton, () => { shopBack = UIScreen.Main; Show(UIScreen.Shop); });
        Bind(menuSettingsButton, () => { settingsBack = UIScreen.Main; Show(UIScreen.Settings); });
        Bind(menuExitButton, QuitApp);
        if (menuExitButton != null && Application.platform == RuntimePlatform.IPhonePlayer) menuExitButton.gameObject.SetActive(false);

        // pause
        Bind(pauseButton, () => gm.Pause());
        Bind(resumeButton, () => gm.Resume());
        Bind(pauseRestartButton, () => Ask("Restart this day?\nYour progress today will be lost.", () => gm.RestartDay()));
        Bind(pauseSettingsButton, () => { settingsBack = UIScreen.Pause; Show(UIScreen.Settings); });
        Bind(pauseMenuButton, () => Ask("Quit to main menu?\nToday's progress will be lost.", () => gm.GoToMenu()));

        // summary
        Bind(nextDayButton, () => gm.StartNextDay());
        Bind(summaryShopButton, () => { shopBack = UIScreen.Summary; Show(UIScreen.Shop); });
        Bind(summaryMenuButton, () => gm.GoToMenu());

        // shop
        Bind(shopBackButton, () => Show(shopBack));
        Bind(speedButton, () => AskUpgrade(UpgradeKind.Speed, "Speed"));
        Bind(bagButton, () => AskUpgrade(UpgradeKind.Bag, "Bag"));
        Bind(tankButton, () => AskUpgrade(UpgradeKind.Tank, "Tank"));
        if (vehicleButtons != null)
            for (int i = 0; i < vehicleButtons.Length; i++) { int idx = i; Bind(vehicleButtons[i], () => AskVehicle(idx)); }

        // settings
        Bind(settingsBackButton, () => Show(settingsBack));
        Bind(soundButton, GameSettings.ToggleSound);
        Bind(vibrationButton, GameSettings.ToggleVibration);
        Bind(fpsButton, GameSettings.CycleFps);
        Bind(controlsButton, GameSettings.ToggleControls);
        Bind(qualityButton, GameSettings.ToggleQuality);

        // confirm
        Bind(confirmYes, () => { var a = pendingConfirm; CloseConfirm(); if (a != null) a(); });
        Bind(confirmNo, CloseConfirm);

        if (toastText != null) toastText.text = "";
        RefreshSettings();
        OnState(gm.State);
    }

    void OnDestroy()
    {
        if (gm != null)
        {
            gm.OnToast -= ShowToast;
            gm.OnDayEnded -= SetSummary;
            gm.OnStateChanged -= OnState;
        }
        GameSettings.Changed -= RefreshSettings;
    }

    void Bind(Button b, Action a)
    {
        if (b == null) return;
        b.onClick.AddListener(() => { AudioManager.Play(Sfx.Click); a(); });
    }

    static void SetActive(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

    // ---------- screens ----------
    void OnState(GameState st)
    {
        SetActive(hudRoot, st == GameState.Playing || st == GameState.Paused);
        SetActive(controlsRoot, st == GameState.Playing);
        if (st != GameState.Playing) HoldButton.ReleaseAll();
        switch (st)
        {
            case GameState.Menu: Show(UIScreen.Main); break;
            case GameState.Playing: Show(UIScreen.None); break;
            case GameState.Paused: Show(UIScreen.Pause); break;
            case GameState.DayEnded: Show(UIScreen.Summary); break;
        }
    }

    void Show(UIScreen s)
    {
        current = s;
        SetActive(mainMenuPanel, s == UIScreen.Main);
        SetActive(pausePanel, s == UIScreen.Pause);
        SetActive(summaryPanel, s == UIScreen.Summary);
        SetActive(shopPanel, s == UIScreen.Shop);
        SetActive(settingsPanel, s == UIScreen.Settings);
        CloseConfirm();
        if (s == UIScreen.Main) RefreshMain();
        if (s == UIScreen.Shop) RefreshShop();
    }

    void RefreshMain()
    {
        if (mainInfoText != null)
            mainInfoText.text = "Day " + gm.Day + "     Coins " + gm.Coins + "     Rating " + gm.RatingAvg.ToString("0.0") + " / 5\nVehicle: " + gm.Vehicle.name;
        if (playLabel != null) playLabel.text = "PLAY  -  Day " + gm.Day;
    }

    void SetSummary(string s) { if (summaryText != null) summaryText.text = s; }

    void QuitApp()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- confirm dialog ----------
    void Ask(string msg, Action yes)
    {
        if (confirmPanel == null) { if (yes != null) yes(); return; }
        pendingConfirm = yes;
        if (confirmText != null) confirmText.text = msg;
        confirmPanel.SetActive(true);
        confirmPanel.transform.SetAsLastSibling();
        if (toastText != null) toastText.transform.SetAsLastSibling();
    }

    void CloseConfirm()
    {
        pendingConfirm = null;
        SetActive(confirmPanel, false);
    }

    void AskUpgrade(UpgradeKind kind, string label)
    {
        int lvl = gm.GetLevel(kind), cost = gm.GetCost(kind);
        if (lvl >= GameManager.MaxLevel || gm.Coins < cost) { gm.BuyUpgrade(kind); return; }   // shows the reason as a toast
        Ask("Upgrade " + label + " to Lv " + (lvl + 1) + "\nfor " + cost + " coins?", () => gm.BuyUpgrade(kind));
    }

    void AskVehicle(int i)
    {
        if (i < 0 || i >= gm.vehicles.Length) return;
        var v = gm.vehicles[i];
        if (gm.Owns(i) || gm.Coins < v.cost) { gm.BuyOrSelectVehicle(i); return; }
        Ask("Buy " + v.name + "\nfor " + v.cost + " coins?", () => gm.BuyOrSelectVehicle(i));
    }

    // ---------- per-frame ----------
    void Update()
    {
        if (gm == null) return;
        HandleBack();
        if (hudRoot != null && hudRoot.activeSelf) UpdateHud();
        if (current == UIScreen.Shop) RefreshShop();
    }

    void HandleBack()
    {
        if (!GameInput.BackPressed()) return;
        if (confirmPanel != null && confirmPanel.activeSelf) { CloseConfirm(); return; }
        switch (current)
        {
            case UIScreen.Settings: Show(settingsBack); break;
            case UIScreen.Shop: Show(shopBack); break;
            case UIScreen.None: gm.Pause(); break;
            case UIScreen.Pause: gm.Resume(); break;
        }
    }

    void UpdateHud()
    {
        if (coinsText != null) coinsText.text = "Coins: " + gm.Coins;
        if (dayText != null) dayText.text = "Day " + gm.Day + "    Delivered " + gm.Delivered + "/" + gm.TotalOrders;
        int t = Mathf.CeilToInt(gm.TimeLeft);
        if (timerText != null) timerText.text = (t / 60) + ":" + (t % 60).ToString("00");
        if (ratingText != null) ratingText.text = "Rating " + gm.RatingAvg.ToString("0.0") + " / 5";

        if (courier != null)
        {
            if (cargoText != null) cargoText.text = "Bag: " + courier.cargo.Count + "/" + courier.Capacity;
            float fp = courier.MaxFuel > 0f ? Mathf.Clamp01(courier.Fuel / courier.MaxFuel) : 0f;
            SetBar(fuelFill, fp, fp > 0.25f ? new Color(0.3f, 0.85f, 0.3f) : new Color(1f, 0.3f, 0.2f));
            if (fuelText != null) fuelText.text = "Fuel " + Mathf.CeilToInt(courier.Fuel) + (fp <= 0.25f ? "  - go to FUEL station!" : "");
            float hp = Mathf.Clamp01(courier.Health / CourierController.MaxHealth);
            SetBar(healthFill, hp, hp > 0.3f ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.3f, 0.2f));
            if (healthText != null) healthText.text = "Vehicle " + Mathf.CeilToInt(hp * 100f) + "%" + (hp <= 0.3f ? "  - repair at DEPOT" : "");
            if (speedText != null) speedText.text = Mathf.RoundToInt(Mathf.Abs(courier.Speed) * 6f) + " km/h";
        }
        BuildOrderList();
        if (hintText != null)
        {
            bool show = !Application.isMobilePlatform;
            if (hintText.gameObject.activeSelf != show) hintText.gameObject.SetActive(show);
            hintText.text = GameSettings.Control == ControlMode.Drive
                ? "W / UP: accelerate   S / DOWN: brake   A D: steer   SHIFT: boost   ESC: pause"
                : "WASD / arrows: move   CTRL: brake   SHIFT: boost   ESC: pause";
        }
    }

    static void SetBar(Image fill, float pct, Color c)
    {
        if (fill == null) return;
        var prt = (RectTransform)fill.rectTransform.parent;
        fill.rectTransform.sizeDelta = new Vector2(prt.rect.width * pct, prt.rect.height);
        fill.color = c;
    }

    void BuildOrderList()
    {
        if (ordersText == null) return;
        sb.Length = 0;
        int shown = 0;
        foreach (var o in gm.Orders)
        {
            if (o.done) continue;
            if (shown++ >= 8) { sb.Append("...\n"); break; }
            string tag = o.type == ParcelType.Express ? "<color=#FF5555>EXPRESS</color>"
                       : o.type == ParcelType.Fragile ? "<color=#FF77FF>FRAGILE</color>"
                       : "<color=#FFE066>PARCEL</color>";
            sb.Append(tag).Append("  ").Append(o.house.houseName);
            if (o.pickedUp)
            {
                sb.Append("  <color=#66FF99>carrying</color>");
                if (o.type == ParcelType.Express) sb.Append("  ").Append(Mathf.CeilToInt(o.timeLeft)).Append("s");
                if (o.type == ParcelType.Fragile) sb.Append("  ").Append(Mathf.RoundToInt(o.health)).Append("%");
            }
            else sb.Append("  (at depot)");
            sb.Append('\n');
        }
        ordersText.text = sb.ToString();
    }

    // ---------- garage / shop ----------
    static readonly Color Affordable = Color.white;
    static readonly Color TooExpensive = new Color(1f, 1f, 1f, 0.45f);

    void UpgradeLabel(TMP_Text label, string name, UpgradeKind k)
    {
        if (label == null) return;
        int lvl = gm.GetLevel(k);
        if (lvl >= GameManager.MaxLevel) { label.text = name + " MAX"; label.color = Affordable; return; }
        int cost = gm.GetCost(k);
        label.text = name + "  Lv " + lvl + "\n" + cost + " coins";
        label.color = gm.Coins >= cost ? Affordable : TooExpensive;
    }

    void RefreshShop()
    {
        if (shopCoinsText != null) shopCoinsText.text = "Coins: " + gm.Coins;
        UpgradeLabel(speedLabel, "Speed", UpgradeKind.Speed);
        UpgradeLabel(bagLabel, "Bag", UpgradeKind.Bag);
        UpgradeLabel(tankLabel, "Tank", UpgradeKind.Tank);
        if (vehicleTexts == null) return;
        for (int i = 0; i < vehicleTexts.Length && i < gm.vehicles.Length; i++)
        {
            var v = gm.vehicles[i];
            string state = gm.SelectedVehicle == i ? "IN USE" : gm.Owns(i) ? "Tap to select" : v.cost + " coins";
            vehicleTexts[i].text = v.name + "\nSpd " + v.speed + "  Bag " + v.capacity + "  Fuel " + v.fuel + "\n" + state;
            vehicleTexts[i].color = (gm.Owns(i) || gm.Coins >= v.cost) ? Affordable : TooExpensive;
        }
    }

    // ---------- settings ----------
    void RefreshSettings()
    {
        if (soundLabel != null) soundLabel.text = "Sound: " + (GameSettings.SoundOn ? "ON" : "OFF");
        if (vibrationLabel != null) vibrationLabel.text = "Vibration: " + (GameSettings.VibrationOn ? "ON" : "OFF");
        if (fpsLabel != null) fpsLabel.text = "Frame rate: " + GameSettings.Fps + " FPS";
        if (controlsLabel != null) controlsLabel.text = "Controls: " + (GameSettings.Control == ControlMode.Drive ? "DRIVE (steer + gas)" : "SIMPLE (joystick)");
        if (qualityLabel != null) qualityLabel.text = "Graphics: " + (GameSettings.HighQuality ? "HIGH" : "LOW (faster)");
    }

    // ---------- toast ----------
    void ShowToast(string msg)
    {
        if (toastText == null) return;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(Toast(msg));
    }

    IEnumerator Toast(string msg)
    {
        toastText.text = msg;
        yield return new WaitForSecondsRealtime(1.8f);   // realtime: still works while the game is paused
        toastText.text = "";
    }
}
