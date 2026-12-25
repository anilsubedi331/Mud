using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Several takes of one sound. Each play uses a different take and pitch, so repeats do not sound mechanical.</summary>
[Serializable]
public class SoundSet
{
    [SerializeField] AudioClip[] takes = Array.Empty<AudioClip>();
    [SerializeField, Range(0f, 1f)] float volume = 1f;
    [Tooltip("How far the pitch may stray up or down. 0.1 is ten percent.")]
    [SerializeField, Range(0f, 0.5f)] float pitchSpread;

    int last = -1;

    public SoundSet() { }

    public SoundSet(float volume, float pitchSpread = 0f)
    {
        this.volume = volume;
        this.pitchSpread = pitchSpread;
    }

    public void Play(AudioSource source, float loudness = 1f)
    {
        if (takes.Length == 0) return;

        int take = takes.Length == 1 || last < 0
            ? Random.Range(0, takes.Length)
            : (last + Random.Range(1, takes.Length)) % takes.Length;
        last = take;

        source.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
        source.PlayOneShot(takes[take], volume * loudness);
    }
}
