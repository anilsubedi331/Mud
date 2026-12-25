using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Makes every sound in the game from tones and noise, with a few variations of the ones heard most.</summary>
public static class SoundBuilder
{
    const string Folder = "Assets/Sounds";

    // Notes used by the countdown and the fanfare, all from the same C major chord.
    const float LowG = 392f, C = 523.25f, E = 659.25f, G = 783.99f, HighC = 1046.5f;

    static readonly float[] Mallet = { 1f, 0f, 0f, 0.28f, 0f, 0f, 0f, 0f, 0f, 0.06f };
    static readonly float[] Brass = { 1f, 0.75f, 0.6f, 0.42f, 0.3f, 0.2f, 0.13f, 0.08f, 0.05f };

    [MenuItem("Clean White Shirt/Build Sounds")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(Folder);
        Make("Splat", 5, 0.5f, Splat);
        Make("Smack", 4, 0.4f, Smack);
        Make("Grass Step", 5, 0.16f, GrassStep);
        Make("Mud Step", 4, 0.26f, MudStep);
        Make("Throw", 3, 0.3f, Throw);
        Make("Count", 1, 0.45f, (s, i) => Note(s, 0f, C, 0.4f, 1f));
        Make("Go", 1, 0.9f, Go);
        Make("Tick", 1, 0.09f, Tick);
        Make("Whistle", 1, 1f, Whistle);
        Make("Cheer", 1, 3.6f, Cheer);
    }

    /// <summary>Every variation of a sound, by name.</summary>
    public static AudioClip[] Load(string name) => AssetDatabase.FindAssets($"\"{name}\" t:AudioClip", new[] { Folder })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(path => System.IO.Path.GetFileNameWithoutExtension(path).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ') == name)
        .OrderBy(path => path)
        .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
        .ToArray();

    /// <summary>A source heard from its place in the garden: full volume close by and fading with distance.</summary>
    public static AudioSource Speaker(string name, Transform parent, Vector3 position)
    {
        var source = new GameObject(name).AddComponent<AudioSource>();
        source.transform.SetParent(parent, false);
        source.transform.localPosition = position;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 4.5f;
        source.maxDistance = 40f;
        return source;
    }

    /// <summary>Fills in a component's SoundSets by sound name, along with any other links it needs.</summary>
    public static Component Connect(Component component, (string property, string sound)[] sets, params (string property, UnityEngine.Object value)[] links)
    {
        var serialized = new SerializedObject(component);
        foreach (var (property, sound) in sets)
        {
            AudioClip[] clips = Load(sound);
            SerializedProperty takes = serialized.FindProperty(property + ".takes");
            takes.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++)
                takes.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }
        foreach (var (property, value) in links)
            serialized.FindProperty(property).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return component;
    }

    static void Make(string name, int variations, float length, Action<SoundSketch, int> compose)
    {
        for (int i = 0; i < variations; i++)
        {
            var sketch = new SoundSketch(length, name.Length * 1000 + i);
            compose(sketch, i);
            sketch.Save(variations == 1 ? $"{Folder}/{name}.wav" : $"{Folder}/{name} {i + 1}.wav");
        }
    }

    static Func<float, float> Decay(float loudness, float speed) => t => loudness * Mathf.Exp(-speed * t);

    // Rises and falls once over a length, peaking part of the way through.
    static Func<float, float> Swell(float loudness, float length, float peak) => t =>
        loudness * Mathf.SmoothStep(0f, 1f, t < peak ? t / peak : (length - t) / (length - peak));

    // ---------------------------------------------------------------- Mud

    /// <summary>Mud hitting something hard: a slap, a sloppy squelch, then drips.</summary>
    static void Splat(SoundSketch s, int i)
    {
        float size = s.Range(0.85f, 1.2f);
        s.Rumble(0f, 0.05f, t => 5200f, Decay(1.3f, 90f));
        s.Tone(0f, 0.16f, t => (60f + 130f * Mathf.Exp(-t * 34f)) / size, Decay(0.45f, 32f), 1f);
        s.Hiss(0.008f, 0.26f, t => (480f + 1700f * Mathf.Exp(-t * 17f)) / size, 2.4f, Decay(1.9f, 14f));
        s.Hiss(0.05f, 0.22f, t => 700f + 900f * t / 0.22f, 5f, Swell(1.3f, 0.22f, 0.05f));
        for (int drip = 0; drip < 8; drip++)
            s.Bubble(s.Range(0.05f, 0.32f), s.Range(0.014f, 0.034f), s.Range(380f, 1150f), s.Range(0.06f, 0.16f));
    }

    /// <summary>Mud hitting clothes: a duller, meatier slap with less spray.</summary>
    static void Smack(SoundSketch s, int i)
    {
        float size = s.Range(0.9f, 1.15f);
        s.Rumble(0f, 0.06f, t => 2600f, Decay(1.6f, 70f));
        s.Tone(0f, 0.2f, t => (78f + 150f * Mathf.Exp(-t * 28f)) / size, Decay(0.8f, 24f), 1f, 0.35f);
        s.Hiss(0.006f, 0.2f, t => (300f + 1000f * Mathf.Exp(-t * 20f)) / size, 2f, Decay(1.5f, 17f));
        s.Hiss(0.07f, 0.17f, t => 520f + 700f * t / 0.17f, 6f, Swell(1.2f, 0.17f, 0.06f));
        for (int drip = 0; drip < 4; drip++)
            s.Bubble(s.Range(0.08f, 0.3f), s.Range(0.016f, 0.036f), s.Range(320f, 800f), s.Range(0.08f, 0.18f));
    }

    // ---------------------------------------------------------------- Guests

    /// <summary>A soft thud with the brush of grass blades around it.</summary>
    static void GrassStep(SoundSketch s, int i)
    {
        s.Tone(0f, 0.08f, t => 62f + 60f * Mathf.Exp(-t * 50f), Decay(0.35f, 55f), 1f);
        s.Rumble(0f, 0.07f, t => 900f, Decay(1.4f, 48f));
        for (int blade = 0; blade < 7; blade++)
        {
            float pitch = s.Range(1500f, 4200f);
            s.Hiss(s.Range(0f, 0.075f), 0.035f, t => pitch, 1.4f, Decay(s.Range(0.3f, 0.7f), 100f));
        }
    }

    /// <summary>A foot going into mud and sucking back out.</summary>
    static void MudStep(SoundSketch s, int i)
    {
        s.Rumble(0f, 0.08f, t => 900f, Decay(1.2f, 45f));
        s.Hiss(0f, 0.1f, t => 1000f - 5500f * t, 2.5f, Decay(0.9f, 30f));
        float pull = s.Range(1100f, 1600f);
        s.Hiss(0.08f, 0.14f, t => 350f + pull * t / 0.14f, 6f, Swell(1f, 0.14f, 0.09f));
        for (int pop = 0; pop < 4; pop++)
            s.Bubble(s.Range(0.05f, 0.2f), s.Range(0.014f, 0.03f), s.Range(300f, 750f), s.Range(0.08f, 0.18f));
    }

    /// <summary>An arm swinging through the air.</summary>
    static void Throw(SoundSketch s, int i)
    {
        float top = s.Range(1300f, 1800f);
        s.Hiss(0f, 0.26f, t => 420f + top * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.26f)), 1.7f, Swell(1f, 0.26f, 0.1f));
        s.Hiss(0.02f, 0.2f, t => 3400f, 1f, Swell(0.16f, 0.2f, 0.07f));
    }

    // ---------------------------------------------------------------- Round

    static void Note(SoundSketch s, float start, float hertz, float length, float loudness)
    {
        s.Tone(start, length, t => hertz, Decay(loudness, 9f), Mallet);
        s.Hiss(start, 0.02f, t => 2400f, 1f, Decay(loudness * 0.3f, 220f));
    }

    static void Go(SoundSketch s, int i)
    {
        Note(s, 0f, C, 0.8f, 0.7f);
        Note(s, 0f, E, 0.8f, 0.6f);
        Note(s, 0f, G, 0.8f, 0.6f);
        Note(s, 0.07f, HighC, 0.8f, 1f);
    }

    static void Tick(SoundSketch s, int i)
    {
        s.Tone(0f, 0.08f, t => 1050f, Decay(1f, 70f), 1f, 0f, 0.3f);
        s.Hiss(0f, 0.01f, t => 3000f, 1f, Decay(0.4f, 400f));
    }

    /// <summary>A referee's whistle, with the rattle of the ball inside.</summary>
    static void Whistle(SoundSketch s, int i)
    {
        Func<float, float> blow = t => Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.95f - t) / 0.1f)
            * (0.62f + 0.38f * Mathf.Sin(t * 2f * Mathf.PI * 36f));
        s.Tone(0f, 0.95f, t => 2150f + 45f * Mathf.Sin(t * 2f * Mathf.PI * 36f), t => 0.6f * blow(t), 1f, 0.08f);
        s.Tone(0f, 0.95f, t => 2390f + 45f * Mathf.Sin(t * 2f * Mathf.PI * 36f), t => 0.42f * blow(t), 1f, 0.05f);
        s.Hiss(0f, 0.95f, t => 2300f, 2f, t => 0.22f * blow(t));
    }

    /// <summary>A short fanfare over a small clapping, cheering crowd.</summary>
    static void Cheer(SoundSketch s, int i)
    {
        Trumpet(s, 0f, LowG, 0.13f);
        Trumpet(s, 0.15f, C, 0.13f);
        Trumpet(s, 0.3f, E, 0.13f);
        Trumpet(s, 0.45f, G, 0.95f);
        Trumpet(s, 0.45f, E, 0.95f);
        Trumpet(s, 0.45f, C, 0.95f);

        for (int guest = 0; guest < 14; guest++)
        {
            float beat = s.Range(0.17f, 0.24f), pitch = s.Range(950f, 1900f), loudness = s.Range(0.7f, 1.6f);
            for (float time = s.Range(0.3f, 0.6f); time < 3.4f; time += beat * s.Range(0.88f, 1.12f))
            {
                float fading = Mathf.Clamp01((3.5f - time) / 1.5f);
                s.Hiss(time, 0.05f, t => pitch, 1.6f, Decay(loudness * fading, 95f));
            }
        }

        for (int guest = 0; guest < 9; guest++)
            Voice(s, s.Range(0.4f, 0.75f), s.Range(1.4f, 2.3f), s.Range(170f, 390f));
    }

    static void Trumpet(SoundSketch s, float start, float hertz, float length) =>
        s.Tone(start, length + 0.08f,
            t => hertz * (1f + 0.006f * Mathf.Sin(t * 34f) * Mathf.Clamp01((t - 0.2f) * 4f)),
            t => 0.2f * Mathf.Clamp01(t / 0.018f) * Mathf.Clamp01((length + 0.08f - t) / 0.08f) * (0.75f + 0.25f * Mathf.Exp(-t * 12f)), Brass);

    /// <summary>One guest shouting "yeah", heard as a pitch that jumps up and slowly falls.</summary>
    static void Voice(SoundSketch s, float start, float length, float hertz)
    {
        // A voice's overtones are strongest around the resonances of the mouth.
        var overtones = new float[16];
        for (int i = 0; i < overtones.Length; i++)
        {
            float overtone = hertz * 1.25f * (i + 1);
            overtones[i] = (Mouth(overtone, 700f, 170f) + 0.6f * Mouth(overtone, 1650f, 230f) + 0.3f * Mouth(overtone, 2700f, 320f) + 0.03f) / Mathf.Sqrt(i + 1f);
        }

        float wobble = s.Range(4.5f, 6.5f), offset = s.Range(0f, 6f);
        s.Tone(start, length,
            t => hertz * (1f + 0.4f * Mathf.Sin(Mathf.PI * Mathf.Pow(t / length, 0.55f)) + 0.018f * Mathf.Sin(t * wobble * 2f * Mathf.PI + offset)),
            t => 0.42f * Mathf.Clamp01(t / 0.09f) * Mathf.Pow(Mathf.Clamp01((length - t) / (length * 0.65f)), 1.3f), overtones);
        s.Hiss(start, length, t => 1500f, 1.2f, t => 0.05f * Mathf.Clamp01(t / 0.09f) * Mathf.Clamp01((length - t) / length));
    }

    static float Mouth(float hertz, float centre, float width) => Mathf.Exp(-Mathf.Pow((hertz - centre) / width, 2f));
}
