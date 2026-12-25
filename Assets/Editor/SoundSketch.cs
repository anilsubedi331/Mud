using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Builds one short sound out of tones and filtered noise. Times are in seconds.</summary>
public class SoundSketch
{
    const int Rate = 44100;

    readonly float[] samples;
    readonly System.Random random;

    public SoundSketch(float length, int seed)
    {
        samples = new float[Mathf.CeilToInt(length * Rate)];
        random = new System.Random(seed);
    }

    public float Range(float low, float high) => low + (high - low) * (float)random.NextDouble();

    /// <summary>A pitched sound. Pitch and loudness change over its length, and overtones[0] is the main note.</summary>
    public void Tone(float start, float length, Func<float, float> pitch, Func<float, float> loudness, params float[] overtones)
    {
        double turn = 0.0;
        Fill(start, length, t =>
        {
            float hertz = pitch(t);
            turn += hertz / Rate;
            float sum = 0f;
            for (int i = 0; i < overtones.Length; i++)
                if (hertz * (i + 1) < Rate * 0.45f)
                    sum += overtones[i] * (float)Math.Sin(turn * (i + 1) * 2.0 * Math.PI);
            return sum * loudness(t);
        });
    }

    /// <summary>Noise around a moving pitch. A higher focus makes it narrower and more like a whistle.</summary>
    public void Hiss(float start, float length, Func<float, float> centre, float focus, Func<float, float> loudness) =>
        Filtered(start, length, centre, focus, loudness, false);

    /// <summary>Noise with everything above a moving pitch taken away, for thuds and rumbles.</summary>
    public void Rumble(float start, float length, Func<float, float> top, Func<float, float> loudness) =>
        Filtered(start, length, top, 0.7f, loudness, true);

    /// <summary>One wet pop, like a bubble bursting.</summary>
    public void Bubble(float start, float length, float hertz, float loudness) =>
        Tone(start, length, t => hertz * (1f + 1.1f * t / length), t => loudness * Mathf.Sin(Mathf.PI * Mathf.Sqrt(t / length)), 1f);

    void Filtered(float start, float length, Func<float, float> pitch, float focus, Func<float, float> loudness, bool keepLow)
    {
        // A state variable filter, which stays stable while its pitch moves.
        float a = 0f, b = 0f;
        Fill(start, length, t =>
        {
            float g = Mathf.Tan(Mathf.PI * Mathf.Clamp(pitch(t), 20f, Rate * 0.4f) / Rate);
            float k = 1f / focus;
            float input = Range(-1f, 1f);
            float band = (a + g * (input - b)) / (1f + g * (g + k));
            float low = b + g * band;
            a = 2f * band - a;
            b = 2f * low - b;
            return (keepLow ? low : band * k) * loudness(t);
        });
    }

    void Fill(float start, float length, Func<float, float> sound)
    {
        int first = Mathf.Max(0, Mathf.RoundToInt(start * Rate));
        int count = Mathf.RoundToInt(length * Rate);
        for (int i = 0; i < count && first + i < samples.Length; i++)
            samples[first + i] += sound(i / (float)Rate);
    }

    /// <summary>Writes a WAV file at full level, with tiny fades so it never clicks, and returns it as a clip.</summary>
    public AudioClip Save(string path)
    {
        float peak = 1e-5f;
        foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));

        const float FadeIn = 0.001f * Rate, FadeOut = 0.012f * Rate;
        using (var file = new BinaryWriter(File.Create(path)))
        {
            int bytes = samples.Length * 2;
            file.Write("RIFF".ToCharArray()); file.Write(36 + bytes); file.Write("WAVEfmt ".ToCharArray());
            file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(Rate); file.Write(Rate * 2); file.Write((short)2); file.Write((short)16);
            file.Write("data".ToCharArray()); file.Write(bytes);
            for (int i = 0; i < samples.Length; i++)
            {
                float fade = Mathf.Min(1f, Mathf.Min(i / FadeIn, (samples.Length - 1 - i) / FadeOut));
                file.Write((short)(samples[i] / peak * fade * 0.9f * short.MaxValue));
            }
        }

        AssetDatabase.ImportAsset(path);
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (!importer.forceToMono || settings.compressionFormat != AudioCompressionFormat.PCM)
        {
            // Short sounds stay uncompressed so that they start instantly.
            importer.forceToMono = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
