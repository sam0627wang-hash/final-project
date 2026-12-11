using System.Collections.Generic;
using UnityEngine;

// All of the game's sounds are synthesised in code when the game starts, so there are no audio
// files to import or license. SoundFx uses these for the UI / event sounds; GameAudio plays the
// background music, campus ambience, rain, footsteps, the scooter engine and positional sounds.
public static class Synth
{
    public const int Rate = 44100;
    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    static System.Random rng = new System.Random(1234);

    static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
    static float Midi(float note) => 440f * Mathf.Pow(2f, (note - 69f) / 12f);

    static AudioClip Make(string name, float[] data, int rate = Rate)
    {
        // keep a little headroom and remove clicks at the ends
        float peak = 0.0001f;
        foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        float gain = Mathf.Min(1f, 0.9f / peak);
        int fade = Mathf.Min(data.Length / 4, rate / 400);
        for (int i = 0; i < data.Length; i++)
        {
            float g = gain;
            if (i < fade) g *= i / (float)fade;
            if (i > data.Length - fade) g *= (data.Length - i) / (float)fade;
            data[i] *= g;
        }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Cached(string name, System.Func<AudioClip> build)
    {
        if (cache.TryGetValue(name, out AudioClip clip) && clip != null) return clip;
        return cache[name] = build();
    }

    // For loops: blends the extra tail back over the start so the loop point is seamless.
    static AudioClip MakeLoop(string name, float[] data, float crossfadeSeconds, int rate)
    {
        int fade = Mathf.RoundToInt(crossfadeSeconds * rate);
        int length = data.Length - fade;
        var loop = new float[length];
        for (int i = 0; i < length; i++)
        {
            float s = data[i];
            if (i < fade)
            {
                float t = i / (float)fade;
                s = data[i] * Mathf.Sqrt(t) + data[length + i] * Mathf.Sqrt(1f - t);
            }
            loop[i] = s;
        }
        float peak = 0.0001f;
        foreach (float s in loop) peak = Mathf.Max(peak, Mathf.Abs(s));
        for (int i = 0; i < length; i++) loop[i] *= 0.9f / peak;
        var clip = AudioClip.Create(name, length, 1, rate, false);
        clip.SetData(loop, 0);
        return clip;
    }

    // a plucked / struck tone: a few partials with an exponential decay
    static void AddTone(float[] buffer, int start, float freq, float length, float volume, float decay,
                        float[] partials = null, float attack = 0.004f, int rate = Rate)
    {
        partials = partials ?? new[] { 1f, 0.3f, 0.1f };
        int n = Mathf.Min(buffer.Length - start, Mathf.RoundToInt(length * rate));
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-decay * t);
            float s = 0f;
            for (int p = 0; p < partials.Length; p++)
                s += partials[p] * Mathf.Sin(2f * Mathf.PI * freq * (p + 1) * t);
            buffer[start + i] += s * env * volume;
        }
    }

    static float[] Buffer(float seconds, int rate = Rate) => new float[Mathf.CeilToInt(seconds * rate)];

    // ------------------------------------------------------------------ UI and event sounds

    public static AudioClip Click() => Cached("click", () =>
    {
        var b = Buffer(0.05f);
        AddTone(b, 0, 1800f, 0.05f, 0.5f, 90f, new[] { 1f, 0.2f });
        for (int i = 0; i < 300; i++) b[i] += Noise() * 0.25f * (1f - i / 300f);
        return Make("click", b);
    });

    public static AudioClip Pop() => Cached("pop", () =>
    {
        var b = Buffer(0.14f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float f = Mathf.Lerp(520f, 1100f, Mathf.Min(1f, t / 0.06f));
            b[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-28f * t);
        }
        return Make("pop", b);
    });

    public static AudioClip Good() => Cached("good", () =>
    {
        var b = Buffer(0.5f);
        AddTone(b, 0, Midi(76), 0.5f, 0.5f, 7f, new[] { 1f, 0.4f, 0.15f });
        AddTone(b, Rate / 10, Midi(83), 0.4f, 0.5f, 7f, new[] { 1f, 0.4f, 0.15f });
        return Make("good", b);
    });

    public static AudioClip Bad() => Cached("bad", () =>
    {
        var b = Buffer(0.55f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float f = t < 0.2f ? 330f : 247f;
            float env = Mathf.Exp(-4.5f * t) * Mathf.Min(1f, t / 0.01f);
            float saw = 2f * Mathf.Repeat(f * t, 1f) - 1f;
            b[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + saw * 0.25f) * env;
        }
        return Make("bad", b);
    });

    public static AudioClip Coin() => Cached("coin", () =>
    {
        var b = Buffer(0.4f);
        float[] square = { 1f, 0f, 0.33f, 0f, 0.2f };
        AddTone(b, 0, Midi(83), 0.09f, 0.4f, 10f, square);
        AddTone(b, Rate * 8 / 100, Midi(88), 0.32f, 0.4f, 9f, square);
        return Make("coin", b);
    });

    public static AudioClip Chime() => Cached("chime", () =>
    {
        var b = Buffer(1.3f);
        float[] bell = { 1f, 0f, 0.45f, 0f, 0.2f, 0.1f };
        int[] notes = { 84, 88, 91, 96 };
        for (int i = 0; i < notes.Length; i++)
            AddTone(b, i * Rate * 9 / 100, Midi(notes[i]), 1.0f, 0.35f, 4f, bell);
        return Make("chime", b);
    });

    public static AudioClip Win() => Cached("win", () =>
    {
        var b = Buffer(2.0f);
        float[] brass = { 1f, 0.6f, 0.4f, 0.25f, 0.15f };
        int[] notes = { 72, 76, 79, 84 };
        float[] at = { 0f, 0.15f, 0.3f, 0.5f };
        for (int i = 0; i < notes.Length; i++)
            AddTone(b, Mathf.RoundToInt(at[i] * Rate), Midi(notes[i]), i == 3 ? 1.5f : 0.4f, 0.3f, i == 3 ? 2f : 6f, brass, 0.02f);
        AddTone(b, Mathf.RoundToInt(0.5f * Rate), Midi(76), 1.5f, 0.2f, 2f, brass, 0.02f);
        AddTone(b, Mathf.RoundToInt(0.5f * Rate), Midi(79), 1.5f, 0.2f, 2f, brass, 0.02f);
        return Make("win", b);
    });

    public static AudioClip GameOver() => Cached("gameover", () =>
    {
        var b = Buffer(2.2f);
        float[] tone = { 1f, 0.5f, 0.2f };
        int[] notes = { 67, 66, 65, 64 };
        for (int i = 0; i < notes.Length; i++)
            AddTone(b, i * Rate * 35 / 100, Midi(notes[i]), i == 3 ? 1.2f : 0.4f, 0.4f, i == 3 ? 2.2f : 5f, tone, 0.02f);
        return Make("gameover", b);
    });

    public static AudioClip PhoneOpen() => Cached("phone_open", () =>
    {
        var b = Buffer(0.22f);
        AddTone(b, 0, Midi(81), 0.1f, 0.35f, 30f, new[] { 1f, 0.1f });
        AddTone(b, Rate * 7 / 100, Midi(88), 0.15f, 0.35f, 25f, new[] { 1f, 0.1f });
        return Make("phone_open", b);
    });

    public static AudioClip PhoneClose() => Cached("phone_close", () =>
    {
        var b = Buffer(0.22f);
        AddTone(b, 0, Midi(88), 0.1f, 0.3f, 30f, new[] { 1f, 0.1f });
        AddTone(b, Rate * 7 / 100, Midi(81), 0.15f, 0.3f, 25f, new[] { 1f, 0.1f });
        return Make("phone_close", b);
    });

    public static AudioClip Page() => Cached("page", () =>
    {
        var b = Buffer(0.45f);
        float low = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.4f)) * (0.6f + 0.4f * Mathf.Sin(t * 60f));
            float n = Noise();
            low += (n - low) * 0.35f;
            b[i] = (n - low) * env;   // high-passed noise: paper
        }
        return Make("page", b);
    });

    public static AudioClip Crash() => Cached("crash", () =>
    {
        var b = Buffer(0.9f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            b[i] += Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 45f, t * 4f) * t) * Mathf.Exp(-9f * t) * 0.9f;   // thud
            b[i] += Noise() * Mathf.Exp(-14f * t) * 0.5f;                                                       // scrape
        }
        float[] metal = { 1f, 0f, 0f, 0.6f, 0f, 0.4f };
        AddTone(b, Rate / 20, 820f, 0.6f, 0.18f, 9f, metal);
        AddTone(b, Rate / 8, 1240f, 0.5f, 0.12f, 11f, metal);
        return Make("crash", b);
    });

    public static AudioClip Bell() => Cached("bell", () =>
    {
        var b = Buffer(0.7f);
        float[] ring = { 1f, 0f, 0f, 0f, 0f, 0.5f };
        AddTone(b, 0, 2100f, 0.3f, 0.35f, 12f, ring, 0.002f);
        AddTone(b, Rate * 16 / 100, 2100f, 0.5f, 0.35f, 9f, ring, 0.002f);
        return Make("bell", b);
    });

    public static AudioClip Door() => Cached("door", () =>
    {
        var b = Buffer(0.8f);
        float low = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            low += (Noise() - low) * Mathf.Lerp(0.02f, 0.08f, Mathf.Sin(Mathf.PI * t / 0.8f));
            b[i] = low * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.75f)) * 3f;
        }
        AddTone(b, Mathf.RoundToInt(0.68f * Rate), 180f, 0.1f, 0.25f, 40f);
        return Make("door", b);
    });

    public static AudioClip Morning() => Cached("morning", () =>
    {
        // a campus bell: four notes of the Westminster quarters
        var b = Buffer(3.4f);
        float[] bell = { 1f, 0f, 0.6f, 0f, 0.35f, 0f, 0.2f };
        int[] notes = { 76, 72, 74, 67 };
        for (int i = 0; i < notes.Length; i++)
            AddTone(b, Mathf.RoundToInt(i * 0.55f * Rate), Midi(notes[i]), 1.8f, 0.3f, 2.2f, bell, 0.003f);
        return Make("morning", b);
    });

    public static AudioClip Thunder(int variant) => Cached("thunder" + variant, () =>
    {
        var b = Buffer(4f, 22050);
        float low = 0f, lower = 0f;
        var r = new System.Random(77 + variant);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / 22050f;
            float n = (float)(r.NextDouble() * 2.0 - 1.0);
            low += (n - low) * 0.06f;
            lower += (low - lower) * 0.08f;
            float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-1.1f * t) * (0.7f + 0.3f * Mathf.Sin(t * (5f + variant)));
            float crack = t < 0.25f ? n * Mathf.Exp(-14f * t) * 0.4f : 0f;
            b[i] = lower * 6f * env + crack;
        }
        return Make("thunder" + variant, b, 22050);
    });

    public static AudioClip Footstep(int variant, bool hard) => Cached("step" + variant + hard, () =>
    {
        var b = Buffer(0.12f);
        var r = new System.Random(variant * 13 + (hard ? 5 : 0));
        float low = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)(r.NextDouble() * 2.0 - 1.0);
            low += (n - low) * (hard ? 0.5f : 0.12f);
            float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp((hard ? -55f : -38f) * t);
            float thump = Mathf.Sin(2f * Mathf.PI * (hard ? 160f : 90f) * t) * Mathf.Exp(-45f * t);
            b[i] = (low * (hard ? 0.7f : 1f) + thump * 0.6f) * env;
        }
        return Make("step", b);
    });

    // ------------------------------------------------------------------ loops (22.05 kHz is plenty)

    public static AudioClip RainLoop() => Cached("rain", () =>
    {
        const int rate = 22050;
        var b = Buffer(6.5f, rate);
        var r = new System.Random(5);
        float pink = 0f, low = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float n = (float)(r.NextDouble() * 2.0 - 1.0);
            pink += (n - pink) * 0.25f;
            low += (pink - low) * 0.05f;
            b[i] = (pink - low * 0.6f) * 0.6f;
            if (r.Next(900) == 0)                                   // big drops
                for (int k = 0; k < 220 && i + k < b.Length; k++)
                    b[i + k] += Mathf.Sin(k * 0.6f) * Mathf.Exp(-k / 50f) * 0.35f;
        }
        return MakeLoop("rain", b, 0.5f, rate);
    });

    public static AudioClip BirdsLoop() => Cached("birds", () =>
    {
        const int rate = 22050;
        var b = Buffer(14.5f, rate);
        var r = new System.Random(9);
        float wind = 0f, wind2 = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)rate;
            float n = (float)(r.NextDouble() * 2.0 - 1.0);
            wind += (n - wind) * 0.01f;
            wind2 += (wind - wind2) * 0.02f;
            b[i] = wind2 * 3.5f * (0.6f + 0.4f * Mathf.Sin(t * 0.7f));   // a soft breeze under it
        }
        float time = 0.3f;
        while (time < 13.8f)
        {
            int chirps = 1 + r.Next(4);
            float baseF = 2600f + (float)r.NextDouble() * 2200f;
            for (int c = 0; c < chirps; c++)
            {
                int start = Mathf.RoundToInt((time + c * 0.11f) * rate);
                float len = 0.05f + (float)r.NextDouble() * 0.06f;
                float sweep = (float)r.NextDouble() * 1400f - 400f;
                int n = Mathf.RoundToInt(len * rate);
                float phase = 0f;
                for (int k = 0; k < n && start + k < b.Length; k++)
                {
                    float u = k / (float)n;
                    phase += 2f * Mathf.PI * (baseF + sweep * u) / rate;
                    b[start + k] += Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * u) * 0.22f;
                }
            }
            time += 0.4f + (float)r.NextDouble() * 1.4f;
        }
        return MakeLoop("birds", b, 0.5f, rate);
    });

    public static AudioClip CricketsLoop() => Cached("crickets", () =>
    {
        const int rate = 22050;
        var b = Buffer(8.5f, rate);
        var r = new System.Random(3);
        for (int voice = 0; voice < 3; voice++)
        {
            float f = 4200f + voice * 380f;
            float pulse = 0.55f + voice * 0.17f;      // seconds between trills
            float offset = (float)r.NextDouble() * pulse;
            float vol = 0.14f - voice * 0.03f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)rate;
                float inTrill = Mathf.Repeat(t + offset, pulse);
                if (inTrill > 0.18f) continue;
                float chirp = Mathf.Repeat(inTrill, 0.03f) < 0.018f ? 1f : 0f;
                b[i] += Mathf.Sin(2f * Mathf.PI * f * t) * chirp * vol * Mathf.Sin(Mathf.PI * inTrill / 0.18f);
            }
        }
        return MakeLoop("crickets", b, 0.5f, rate);
    });

    public static AudioClip RoomToneLoop() => Cached("roomtone", () =>
    {
        const int rate = 22050;
        var b = Buffer(5.5f, rate);
        var r = new System.Random(4);
        float low = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)rate;
            low += ((float)(r.NextDouble() * 2.0 - 1.0) - low) * 0.02f;
            b[i] = low * 2f + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.03f;   // air conditioning + lights
        }
        return MakeLoop("roomtone", b, 0.5f, rate);
    });

    public static AudioClip EngineLoop() => Cached("engine", () =>
    {
        const int rate = 22050;
        var b = Buffer(1.0f, rate);   // a whole number of cycles of 40 Hz: loops cleanly
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            for (int h = 1; h <= 8; h++) s += Mathf.Sin(2f * Mathf.PI * 40f * h * t) / h * (h % 2 == 0 ? 0.6f : 1f);
            s *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 20f * t);   // the 2-stroke putter
            b[i] = s;
        }
        float peak = 0.0001f;
        foreach (float s in b) peak = Mathf.Max(peak, Mathf.Abs(s));
        for (int i = 0; i < b.Length; i++) b[i] *= 0.9f / peak;
        var clip = AudioClip.Create("engine", b.Length, 1, rate, false);
        clip.SetData(b, 0);
        return clip;
    });

    // A relaxed lo-fi loop: Fmaj7 - Em7 - Dm7 - Cmaj7, electric piano, bass, soft drums.
    public static AudioClip MusicLoop() => Cached("music", () =>
    {
        const int rate = 22050;
        const float bpm = 78f;
        float beat = 60f / bpm;
        int bars = 8;
        float length = bars * 4 * beat;
        var b = new float[Mathf.CeilToInt((length + 2f) * rate)];
        var r = new System.Random(2026);
        int[][] chords =
        {
            new[] { 53, 57, 60, 64 },   // Fmaj7
            new[] { 52, 55, 59, 62 },   // Em7
            new[] { 50, 53, 57, 60 },   // Dm7
            new[] { 48, 52, 55, 59 },   // Cmaj7
        };
        float[] epiano = { 1f, 0.35f, 0.08f, 0.04f };
        for (int bar = 0; bar < bars; bar++)
        {
            int[] chord = chords[(bar / 2) % 4];
            float barStart = bar * 4 * beat;
            // chords: on 1, and a softer push on the "and" of 3
            foreach (float at in new[] { 0f, 2.5f })
                for (int n = 0; n < chord.Length; n++)
                    AddTone(b, Mathf.RoundToInt((barStart + at * beat + n * 0.012f) * rate), Midi(chord[n]),
                        at == 0f ? 3.2f : 1.4f, at == 0f ? 0.07f : 0.045f, 1.3f, epiano, 0.01f, rate);
            // bass: root on 1 and 3
            foreach (float at in new[] { 0f, 2f })
                AddTone(b, Mathf.RoundToInt((barStart + at * beat) * rate), Midi(chord[0] - 12), beat * 1.8f, 0.16f, 2.2f,
                    new[] { 1f, 0.25f }, 0.01f, rate);
            // drums: kick on 1 and the "and" of 2, snare-ish brush on 2 and 4, hats on eighths
            for (int e = 0; e < 8; e++)
            {
                int start = Mathf.RoundToInt((barStart + e * beat * 0.5f + (e % 2 == 1 ? beat * 0.06f : 0f)) * rate);   // a little swing
                bool kick = e == 0 || e == 3;
                bool snare = e == 2 || e == 6;
                for (int k = 0; k < rate / 4 && start + k < b.Length; k++)
                {
                    float t = k / (float)rate;
                    float s = (float)(r.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-90f * t) * 0.025f;   // hat
                    if (kick) s += Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 48f, Mathf.Min(1f, t * 12f)) * t) * Mathf.Exp(-14f * t) * 0.22f;
                    if (snare) s += (float)(r.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-22f * t) * 0.07f;
                    b[start + k] += s;
                }
            }
            // a sparse melody from the pentatonic scale
            int[] scale = { 72, 74, 76, 79, 81, 84 };
            for (int e = 0; e < 8; e++)
            {
                if (r.NextDouble() > (bar % 2 == 0 ? 0.32 : 0.22)) continue;
                int note = scale[r.Next(scale.Length)];
                AddTone(b, Mathf.RoundToInt((barStart + e * beat * 0.5f) * rate), Midi(note), 1.2f, 0.06f, 2.6f,
                    new[] { 1f, 0f, 0.2f, 0f, 0.05f }, 0.006f, rate);
            }
        }
        // warm it up: a gentle low-pass and tape-ish wobble
        float lp = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            lp += (b[i] - lp) * 0.32f;
            b[i] = lp;
        }
        return MakeLoop("music", b, 2f, rate);
    });
}

// Background music, ambience, rain, footsteps, the scooter engine and positional one-shots.
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    [Range(0f, 1f)] public float musicVolume = 0.22f;
    [Range(0f, 1f)] public float ambienceVolume = 0.35f;
    [Range(0f, 1f)] public float effectsVolume = 0.8f;
    public bool musicOn = true;

    // set by the game each frame
    [System.NonSerialized] public Transform player;
    [System.NonSerialized] public bool indoors, raining, storm, riding, walking, night;
    [System.NonSerialized] public float playerSpeed, rideSpeed;

    AudioSource music, birds, crickets, room, rain, engine, steps;
    float stepDistance;
    Vector3 lastPos;
    int stepVariant;

    public static GameAudio Create()
    {
        var go = new GameObject("Game Audio");
        var audio = go.AddComponent<GameAudio>();
        Instance = audio;
        return audio;
    }

    void Awake()
    {
        Instance = this;
        music = Loop("Music", Synth.MusicLoop());
        birds = Loop("Birds", Synth.BirdsLoop());
        crickets = Loop("Crickets", Synth.CricketsLoop());
        room = Loop("Room tone", Synth.RoomToneLoop());
        rain = Loop("Rain", Synth.RainLoop());
        engine = Loop("Scooter engine", Synth.EngineLoop());
        steps = gameObject.AddComponent<AudioSource>();
        steps.playOnAwake = false;
        // warm up the one-shot clips now rather than on first use
        for (int i = 0; i < 3; i++) { Synth.Footstep(i, false); Synth.Footstep(i, true); }
        Synth.Thunder(0); Synth.Thunder(1); Synth.Bell(); Synth.Door(); Synth.Crash();
    }

    AudioSource Loop(string name, AudioClip clip)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = 0f;
        source.Play();
        return source;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float k = 1f - Mathf.Exp(-2.5f * dt);
        bool outside = !indoors;

        Fade(music, musicOn ? musicVolume : 0f, k);
        Fade(birds, outside && !night && !raining ? ambienceVolume * 0.8f : 0f, k);
        Fade(crickets, outside && night && !raining ? ambienceVolume * 0.7f : 0f, k);
        Fade(room, indoors ? ambienceVolume * 0.5f : 0f, k);
        Fade(rain, raining ? ambienceVolume * (indoors ? 0.35f : storm ? 1.25f : 0.9f) : 0f, k);
        if (rain != null) rain.pitch = Mathf.Lerp(rain.pitch, indoors ? 0.7f : 1f, k);   // muffled through the walls

        // scooter: pitch follows the speed
        float rideTarget = riding ? effectsVolume * Mathf.Lerp(0.18f, 0.34f, Mathf.Clamp01(rideSpeed / 16f)) : 0f;
        Fade(engine, rideTarget, 1f - Mathf.Exp(-6f * dt));
        if (engine != null) engine.pitch = Mathf.Lerp(engine.pitch, 0.8f + Mathf.Clamp01(rideSpeed / 16f) * 1.1f, 1f - Mathf.Exp(-5f * dt));

        // footsteps by distance walked
        if (player == null) return;
        Vector3 pos = player.position;
        float moved = new Vector2(pos.x - lastPos.x, pos.z - lastPos.z).magnitude;
        lastPos = pos;
        if (!walking || riding || moved > 2f || playerSpeed < 0.4f) { stepDistance = 0f; return; }
        stepDistance += moved;
        float stride = playerSpeed > 3.5f ? 1.45f : 0.78f;   // one footfall per half cycle
        if (stepDistance >= stride)
        {
            stepDistance -= stride;
            stepVariant = (stepVariant + 1 + Random.Range(0, 2)) % 3;
            steps.pitch = Random.Range(0.92f, 1.08f);
            steps.PlayOneShot(Synth.Footstep(stepVariant, indoors), effectsVolume * (playerSpeed > 3.5f ? 0.5f : 0.35f));
        }
    }

    static void Fade(AudioSource source, float target, float k)
    {
        if (source == null) return;
        source.volume = Mathf.Lerp(source.volume, target, k);
    }

    // A sound at a place in the world (a bell, the library doors). Quieter the further from the camera.
    public void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("Sound " + clip.name);
        go.transform.position = position;
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 8f;
        source.maxDistance = 45f;
        source.dopplerLevel = 0f;
        source.volume = volume * effectsVolume;
        source.Play();
        Destroy(go, clip.length + 0.1f);
    }

    public void Thunder()
    {
        StartCoroutine(ThunderAfter(Random.Range(0.4f, 2.2f)));
    }

    System.Collections.IEnumerator ThunderAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (steps != null) steps.PlayOneShot(Synth.Thunder(Random.Range(0, 2)), effectsVolume * (indoors ? 0.45f : 0.9f));
    }
}
