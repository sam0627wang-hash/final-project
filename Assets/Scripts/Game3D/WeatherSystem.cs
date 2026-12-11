using System.Collections;
using UnityEngine;

// Daily weather for Minxiong, Chiayi. A new day's weather is rolled every morning, and the phone's
// Weather app shows tomorrow's forecast so you can plan (and order an umbrella in time).
//   Sunny / Heat wave / Cloudy / Afternoon showers (14:00 - 17:30) / Rainy / Thunderstorm
// While it rains: rain streaks around the camera, a grey sky and shorter view distance,
// lightning during thunderstorms, and the game makes roads slippery and lets you get soaked.
public class WeatherSystem : MonoBehaviour
{
    public enum Kind { Sunny, Hot, Cloudy, Showers, Rain, Storm }

    public Kind Today { get; private set; } = Kind.Sunny;
    public Kind Tomorrow { get; private set; } = Kind.Sunny;
    public int TodayTemp { get; private set; } = 28;
    public int TomorrowTemp { get; private set; } = 28;
    public bool RainingNow { get; private set; }

    Transform follow;      // the camera
    Light sun;
    ParticleSystem rain;
    Material rainMaterial;
    bool suppressed;       // e.g. while playing pool indoors
    float lightningTimer = 4f;
    Coroutine flashRoutine;

    // chance of each kind of day (out of 100)
    static readonly (Kind kind, int weight)[] Odds =
    {
        (Kind.Sunny, 30), (Kind.Hot, 18), (Kind.Cloudy, 20), (Kind.Showers, 16), (Kind.Rain, 10), (Kind.Storm, 6)
    };

    public static WeatherSystem Create(Transform camera, Light sun)
    {
        var go = new GameObject("Weather");
        var w = go.AddComponent<WeatherSystem>();
        w.follow = camera;
        w.sun = sun;
        w.BuildRain();
        return w;
    }

    // ------------------------------------------------------------------ days

    // A new game always starts on a nice sunny day
    public void StartNewGame()
    {
        Today = Kind.Sunny;
        TodayTemp = 28;
        Tomorrow = Kind.Sunny;
        TomorrowTemp = 28;
        RainingNow = false;
        UpdateRain();
    }

    // Call once every morning: tomorrow's forecast becomes today, and a new forecast is rolled
    public void NewDay()
    {
        Today = Tomorrow;
        TodayTemp = TomorrowTemp;
        int temp;
        Tomorrow = Roll(out temp);
        TomorrowTemp = temp;
    }

    // For testing / demos (Campus3DGame's right-click menu)
    public void DebugSetToday(Kind kind)
    {
        Today = kind;
        TodayTemp = kind == Kind.Storm ? 22 : kind == Kind.Rain ? 23 : 29;
    }

    static Kind Roll(out int temp)
    {
        int total = 0;
        foreach (var o in Odds) total += o.weight;
        int r = Random.Range(0, total);
        Kind kind = Kind.Sunny;
        foreach (var o in Odds)
        {
            r -= o.weight;
            if (r < 0) { kind = o.kind; break; }
        }
        switch (kind)
        {
            case Kind.Hot: temp = Random.Range(34, 37); break;
            case Kind.Sunny: temp = Random.Range(28, 32); break;
            case Kind.Cloudy: temp = Random.Range(25, 29); break;
            case Kind.Showers: temp = Random.Range(29, 32); break;
            case Kind.Rain: temp = Random.Range(22, 25); break;
            default: temp = Random.Range(21, 24); break;
        }
        return kind;
    }

    public static string Name(Kind k)
    {
        switch (k)
        {
            case Kind.Sunny: return "Sunny";
            case Kind.Hot: return "Heat wave";
            case Kind.Cloudy: return "Cloudy";
            case Kind.Showers: return "Afternoon showers";
            case Kind.Rain: return "Rainy";
            default: return "Thunderstorm";
        }
    }

    public static string Chinese(Kind k)
    {
        switch (k)
        {
            case Kind.Sunny: return "晴天";
            case Kind.Hot: return "高溫炎熱";
            case Kind.Cloudy: return "多雲";
            case Kind.Showers: return "午後雷陣雨";
            case Kind.Rain: return "下雨";
            default: return "雷雨";
        }
    }

    public static bool HasRain(Kind k) { return k == Kind.Showers || k == Kind.Rain || k == Kind.Storm; }

    public bool IsRainingAt(float hour)
    {
        if (Today == Kind.Rain || Today == Kind.Storm) return true;
        return Today == Kind.Showers && hour >= 14f && hour < 17.5f;
    }

    // What the weather does to you when you wake up
    public Effect MorningEffect()
    {
        switch (Today)
        {
            case Kind.Sunny: return new Effect { mood = 2 };
            case Kind.Hot: return new Effect { energy = -4 };
            case Kind.Rain: return new Effect { mood = -2 };
            case Kind.Storm: return new Effect { mood = -4 };
            default: return new Effect();
        }
    }

    public string Tip(Kind k)
    {
        switch (k)
        {
            case Kind.Sunny: return "Great day to be outside. (+2 Mood in the morning)";
            case Kind.Hot: return "Stay hydrated! The heat costs you 4 Energy in the morning.";
            case Kind.Cloudy: return "Mild and grey. Nothing to worry about.";
            case Kind.Showers: return "Dry in the morning, heavy rain from 14:00 to 17:30. Bring an umbrella.";
            case Kind.Rain: return "Rain all day (-2 Mood). Roads are slippery: ride carefully.";
            default: return "Thunder and heavy rain all day (-4 Mood). Umbrellas don't help much in the wind.";
        }
    }

    // ------------------------------------------------------------------ visuals

    // How grey the sky is at this hour (0 = clear, 1 = dark storm clouds)
    public float Overcast(float hour)
    {
        switch (Today)
        {
            case Kind.Cloudy: return 0.45f;
            case Kind.Showers: return IsRainingAt(hour) ? 0.68f : 0.22f;
            case Kind.Rain: return 0.72f;
            case Kind.Storm: return 0.9f;
            default: return 0f;
        }
    }

    // Adjusts the time-of-day lighting for today's weather
    public void Tint(float hour, ref Color horizon, ref Color zenith, ref Color ambient, ref float intensity,
                     ref float clouds, out float fogStart, out float fogEnd)
    {
        float o = Overcast(hour);
        if (Today == Kind.Hot)
        {
            horizon = Color.Lerp(horizon, new Color(1f, 0.9f, 0.76f), 0.12f);
            intensity *= 1.06f;
        }
        float lh = horizon.grayscale;
        Color greyHorizon = new Color(lh * 0.95f, lh * 0.98f, lh * 1.03f);
        horizon = Color.Lerp(horizon, greyHorizon, o);
        float lz = zenith.grayscale;
        Color greyZenith = Color.Lerp(new Color(lz, lz * 1.02f, lz * 1.08f), greyHorizon, 0.5f);
        zenith = Color.Lerp(zenith, greyZenith, o);
        ambient *= Mathf.Lerp(1f, 0.82f, o);
        intensity *= 1f - 0.62f * o;
        clouds = Mathf.Lerp(clouds, 1f, o);
        fogStart = Mathf.Lerp(55f, 18f, o);
        fogEnd = Mathf.Lerp(150f, 90f, o);
    }

    // Call whenever the time of day changes
    public void Apply(float hour)
    {
        RainingNow = IsRainingAt(hour);
        UpdateRain();
    }

    // Hide the rain while the camera is somewhere indoors (the pool table)
    public System.Action onLightning;   // for the thunder sound

    public void Suppress(bool hide)
    {
        suppressed = hide;
        UpdateRain();
    }

    void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // the emitter's +Z points straight down
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var collision = rain.collision;
        collision.enabled = false;

        var main = rain.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.6f;
        main.startSpeed = 24f;
        main.startSize = 0.035f;
        main.startColor = new Color(0.82f, 0.87f, 0.93f, 0.5f);
        main.maxParticles = 4000;

        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(38f, 38f, 0.5f);

        var emission = rain.emission;
        emission.rateOverTime = 1500f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var shader = Resources.Load<Shader>("Campus3D/FountainSpray");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader != null)
        {
            rainMaterial = new Material(shader) { name = "Rain streaks" };
            renderer.sharedMaterial = rainMaterial;
        }
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1f;
        renderer.velocityScale = 0.05f;
        renderer.maxParticleSize = 0.006f;   // drops right in front of the lens would otherwise fill the screen
        renderer.cameraVelocityScale = 0f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        go.SetActive(false);
    }

    bool rainOn;

    void UpdateRain()
    {
        if (rain == null) return;
        bool on = RainingNow && !suppressed;
        var emission = rain.emission;
        emission.enabled = on;
        emission.rateOverTime = Today == Kind.Storm ? 2600f : 1500f;
        if (on == rainOn) return;
        rainOn = on;
        if (on)
        {
            Follow();
            rain.gameObject.SetActive(true);
            rain.Play(true);
        }
        else
        {
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rain.gameObject.SetActive(false);
        }
    }

    void Follow()
    {
        if (follow == null) return;
        Vector3 ahead = follow.forward;
        ahead.y = 0f;
        ahead = ahead.sqrMagnitude > 0.001f ? ahead.normalized : Vector3.zero;
        // start the drops just below the camera and mostly in front of it, so none fall past the lens
        transform.position = follow.position + ahead * 14f - Vector3.up * 0.5f;
    }

    void LateUpdate()
    {
        Follow();
        // safety net: make sure the rain really is running while it should be
        if (rainOn && rain != null && !rain.isEmitting) rain.Play(true);

        // lightning
        if (Today != Kind.Storm || !RainingNow || suppressed || sun == null) return;
        lightningTimer -= Time.deltaTime;
        if (lightningTimer <= 0f)
        {
            lightningTimer = Random.Range(5f, 14f);
            if (flashRoutine == null)
            {
                flashRoutine = StartCoroutine(Flash());
                onLightning?.Invoke();
            }
        }
    }

    IEnumerator Flash()
    {
        for (int i = 0; i < 2; i++)
        {
            float baseIntensity = sun.intensity;
            Color baseAmbient = RenderSettings.ambientLight;
            float boosted = baseIntensity + (i == 0 ? 2.4f : 1.5f);
            sun.intensity = boosted;
            RenderSettings.ambientLight = baseAmbient * 2.2f;
            yield return new WaitForSeconds(i == 0 ? 0.07f : 0.05f);
            // only restore if the lighting wasn't changed in the meantime (a new time of day)
            if (Mathf.Approximately(sun.intensity, boosted))
            {
                sun.intensity = baseIntensity;
                RenderSettings.ambientLight = baseAmbient;
            }
            yield return new WaitForSeconds(0.09f);
        }
        flashRoutine = null;
    }

    void OnDestroy()
    {
        if (rainMaterial != null) Destroy(rainMaterial);
    }
}
