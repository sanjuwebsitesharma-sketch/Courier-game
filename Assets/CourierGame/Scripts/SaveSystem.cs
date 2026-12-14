using System;
using UnityEngine;

// All persistent game progress. Stored as one JSON string with a checksum plus a backup of the
// previous good save, so corrupted / edited PlayerPrefs can never crash the game or give illegal values.
[Serializable]
public class SaveData
{
    public int version = 2;
    public int coins;
    public int day = 1;
    public int speedLvl, bagLvl, tankLvl;
    public int vehicle;
    public int ownedMask = 1;
    public float ratingTotal;
    public int ratingCount;
    public int checksum;

    public int ComputeChecksum()
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + version;
            h = h * 31 + coins;
            h = h * 31 + day;
            h = h * 31 + speedLvl;
            h = h * 31 + bagLvl;
            h = h * 31 + tankLvl;
            h = h * 31 + vehicle;
            h = h * 31 + ownedMask;
            h = h * 31 + Mathf.RoundToInt(Mathf.Clamp(ratingTotal * 10f, 0f, 1e9f));
            h = h * 31 + ratingCount;
            return h ^ 0x5A17C0DE;
        }
    }

    // Forces every value into a legal range.
    public void Validate(int vehicleCount, int maxLevel)
    {
        vehicleCount = Mathf.Clamp(vehicleCount, 1, 30);
        coins = Mathf.Clamp(coins, 0, 99999999);
        day = Mathf.Clamp(day, 1, 9999);
        speedLvl = Mathf.Clamp(speedLvl, 0, maxLevel);
        bagLvl = Mathf.Clamp(bagLvl, 0, maxLevel);
        tankLvl = Mathf.Clamp(tankLvl, 0, maxLevel);
        int all = (1 << vehicleCount) - 1;
        ownedMask = (ownedMask & all) | 1;                 // the first vehicle is always owned
        vehicle = Mathf.Clamp(vehicle, 0, vehicleCount - 1);
        if ((ownedMask & (1 << vehicle)) == 0) vehicle = 0; // never select a vehicle you do not own
        ratingCount = Mathf.Clamp(ratingCount, 0, 1000000);
        if (float.IsNaN(ratingTotal) || float.IsInfinity(ratingTotal)) ratingTotal = 0f;
        ratingTotal = ratingCount == 0 ? 0f : Mathf.Clamp(ratingTotal, ratingCount, ratingCount * 5f);
    }
}

public static class SaveSystem
{
    const string Key = "courier_save_v2";
    const string BackupKey = "courier_save_v2_bak";

    public static SaveData Load(int vehicleCount, int maxLevel)
    {
        SaveData d = TryParse(SafeGetString(Key));
        if (d == null)
        {
            d = TryParse(SafeGetString(BackupKey));
            if (d != null) Debug.LogWarning("Courier save was damaged - restored from backup.");
        }
        if (d == null) d = MigrateLegacy(maxLevel);
        if (d == null) d = new SaveData();
        d.Validate(vehicleCount, maxLevel);
        return d;
    }

    public static void Save(SaveData d)
    {
        try
        {
            d.version = 2;
            d.checksum = d.ComputeChecksum();
            string json = JsonUtility.ToJson(d);
            string old = SafeGetString(Key);
            if (TryParse(old) != null) PlayerPrefs.SetString(BackupKey, old); // keep the last GOOD save
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }
        catch (Exception e) { Debug.LogWarning("Could not save: " + e.Message); }
    }

    static string SafeGetString(string key)
    {
        try { return PlayerPrefs.GetString(key, ""); } catch { return ""; }
    }

    static SaveData TryParse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var d = JsonUtility.FromJson<SaveData>(json);
            if (d == null || d.checksum != d.ComputeChecksum()) return null;
            return d;
        }
        catch { return null; }
    }

    // Progress saved by v1.0 used one PlayerPrefs key per value.
    static SaveData MigrateLegacy(int maxLevel)
    {
        if (!PlayerPrefs.HasKey("coins") && !PlayerPrefs.HasKey("day")) return null;
        var d = new SaveData();
        d.coins = GetInt("coins", 0, 0, 99999999);
        d.day = GetInt("day", 1, 1, 9999);
        d.speedLvl = GetInt("speedLvl", 0, 0, maxLevel);
        d.bagLvl = GetInt("bagLvl", 0, 0, maxLevel);
        d.tankLvl = GetInt("tankLvl", 0, 0, maxLevel);
        d.vehicle = GetInt("vehicle", 0, 0, 29);
        d.ownedMask = GetInt("owned", 1, 1, int.MaxValue);
        d.ratingTotal = GetFloat("ratingTotal", 0f, 0f, 5000000f);
        d.ratingCount = GetInt("ratingCount", 0, 0, 1000000);
        return d;
    }

    // Safe PlayerPrefs readers (used for settings too).
    public static int GetInt(string key, int def, int min, int max)
    {
        try { return Mathf.Clamp(PlayerPrefs.GetInt(key, def), min, max); } catch { return def; }
    }

    public static float GetFloat(string key, float def, float min, float max)
    {
        try
        {
            float v = PlayerPrefs.GetFloat(key, def);
            if (float.IsNaN(v) || float.IsInfinity(v)) return def;
            return Mathf.Clamp(v, min, max);
        }
        catch { return def; }
    }
}
