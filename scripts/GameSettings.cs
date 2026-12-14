using System;
using UnityEngine;

public enum ControlMode { Simple = 0, Drive = 1 }

// Player options (sound, vibration, FPS, controls, graphics). Saved separately from game progress.
public static class GameSettings
{
    public static event Action Changed;

    static bool loaded, soundOn = true, vibrationOn = true, highQuality = true;
    static int fps = 60;
    static ControlMode control = ControlMode.Drive;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        soundOn = SaveSystem.GetInt("set_sound", 1, 0, 1) == 1;
        vibrationOn = SaveSystem.GetInt("set_vib", 1, 0, 1) == 1;
        fps = SaveSystem.GetInt("set_fps", 60, 30, 60) >= 45 ? 60 : 30;
        control = (ControlMode)SaveSystem.GetInt("set_ctl", 1, 0, 1);
        highQuality = SaveSystem.GetInt("set_q", Application.isMobilePlatform ? 0 : 1, 0, 1) == 1;
    }

    public static bool SoundOn { get { Load(); return soundOn; } }
    public static bool VibrationOn { get { Load(); return vibrationOn; } }
    public static int Fps { get { Load(); return fps; } }
    public static ControlMode Control { get { Load(); return control; } }
    public static bool HighQuality { get { Load(); return highQuality; } }

    public static void ToggleSound()     { Load(); soundOn = !soundOn; Store(); }
    public static void ToggleVibration() { Load(); vibrationOn = !vibrationOn; Store(); }
    public static void CycleFps()        { Load(); fps = fps == 60 ? 30 : 60; Store(); }
    public static void ToggleControls()  { Load(); control = control == ControlMode.Drive ? ControlMode.Simple : ControlMode.Drive; Store(); }
    public static void ToggleQuality()   { Load(); highQuality = !highQuality; Store(); }

    static void Store()
    {
        PlayerPrefs.SetInt("set_sound", soundOn ? 1 : 0);
        PlayerPrefs.SetInt("set_vib", vibrationOn ? 1 : 0);
        PlayerPrefs.SetInt("set_fps", fps);
        PlayerPrefs.SetInt("set_ctl", (int)control);
        PlayerPrefs.SetInt("set_q", highQuality ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
        if (Changed != null) Changed();
    }

    public static void Apply()
    {
        Load();
        AudioListener.volume = soundOn ? 1f : 0f;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = fps;
        QualitySettings.shadows = highQuality ? ShadowQuality.All : ShadowQuality.Disable;
        QualitySettings.antiAliasing = highQuality ? 2 : 0;
        QualitySettings.pixelLightCount = highQuality ? 2 : 1;
    }

    public static void Vibrate()
    {
        Load();
        if (!vibrationOn) return;
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }
}
