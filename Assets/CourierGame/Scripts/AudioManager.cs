using System.Collections.Generic;
using UnityEngine;

public enum Sfx { Click, Coin, Deliver, Hit, Error, Pickup, Fuel }

// No audio files needed: all sound effects and the engine loop are generated in code.
// Replace a clip later by assigning it to the 'overrides' array in the Inspector of the AudioManager object.
public class AudioManager : MonoBehaviour
{
    const int Rate = 22050;
    static AudioManager inst;
    static bool quitting;

    public static AudioManager Instance
    {
        get
        {
            if (inst == null && !quitting)
            {
                var go = new GameObject("AudioManager");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<AudioManager>();
            }
            return inst;
        }
    }

    AudioSource sfx, engine;
    readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();

    void Awake()
    {
        if (inst != null && inst != this) { Destroy(gameObject); return; }
        inst = this;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        engine = gameObject.AddComponent<AudioSource>();
        engine.playOnAwake = false;
        engine.loop = true;
        engine.volume = 0.18f;
        engine.clip = MakeEngine();

        clips[Sfx.Click] = Notes("click", 0.06f, 0.35f, 900f);
        clips[Sfx.Coin] = Notes("coin", 0.22f, 0.4f, 988f, 1319f);
        clips[Sfx.Deliver] = Notes("deliver", 0.45f, 0.4f, 523f, 659f, 784f, 1047f);
        clips[Sfx.Pickup] = Notes("pickup", 0.25f, 0.4f, 440f, 660f);
        clips[Sfx.Fuel] = Notes("fuel", 0.3f, 0.35f, 330f, 440f, 554f);
        clips[Sfx.Error] = Notes("error", 0.25f, 0.4f, 160f, 130f);
        clips[Sfx.Hit] = Noise("hit", 0.28f, 0.7f);
    }

    void OnApplicationQuit() { quitting = true; }

    public static void Play(Sfx s)
    {
        var a = Instance;
        if (a == null) return;
        AudioClip c;
        if (a.clips.TryGetValue(s, out c) && c != null) a.sfx.PlayOneShot(c, 0.8f);
    }

    // Call every frame. on=false stops the engine; speed01 is 0..1+ of top speed.
    public static void Engine(bool on, float speed01)
    {
        var a = Instance;
        if (a == null || a.engine == null) return;
        if (!on) { if (a.engine.isPlaying) a.engine.Stop(); return; }
        if (!a.engine.isPlaying) a.engine.Play();
        a.engine.pitch = Mathf.Lerp(0.65f, 2.1f, Mathf.Clamp01(speed01));
        a.engine.volume = Mathf.Lerp(0.10f, 0.26f, Mathf.Clamp01(speed01));
    }

    // ---------- tiny synthesizer ----------
    static AudioClip Notes(string name, float dur, float vol, params float[] freqs)
    {
        int n = Mathf.Max(1, (int)(Rate * dur));
        var data = new float[n];
        int per = Mathf.Max(1, n / freqs.Length);
        for (int i = 0; i < n; i++)
        {
            int note = Mathf.Min(i / per, freqs.Length - 1);
            float local = (i % per) / (float)per;
            float env = (1f - local) * Mathf.Min(1f, (i % per) / 200f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freqs[note] * i / Rate) * env * vol;
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Noise(string name, float dur, float vol)
    {
        int n = (int)(Rate * dur);
        var data = new float[n];
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float env = 1f - i / (float)n;
            prev = prev * 0.75f + (Random.value * 2f - 1f) * 0.25f;   // crude low-pass = dull thud
            data[i] = prev * env * env * vol * 2.5f;
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeEngine()
    {
        int n = Rate;                                   // exactly 1 second = whole number of cycles => seamless loop
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float v = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.15f
                    + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.06f;
            data[i] = v * 0.6f;
        }
        var clip = AudioClip.Create("engine", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
