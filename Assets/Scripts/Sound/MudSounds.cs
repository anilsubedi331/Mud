using UnityEngine;

/// <summary>Plays a splat wherever thrown mud lands, and a duller smack when it lands on someone.</summary>
[RequireComponent(typeof(MudWorld))]
public class MudSounds : MonoBehaviour
{
    [Tooltip("Sources to take turns with, so that several splats can overlap.")]
    [SerializeField] AudioSource[] sources;
    [SerializeField] SoundSet splats = new(0.7f, 0.12f);
    [SerializeField] SoundSet smacks = new(1f, 0.1f);

    MudWorld world;
    int next;

    void Awake() => world = GetComponent<MudWorld>();
    void OnEnable() => world.Landed += OnLanded;
    void OnDisable() => world.Landed -= OnLanded;

    void OnLanded(Vector3 point, Guest victim)
    {
        AudioSource source = sources[next];
        next = (next + 1) % sources.Length;
        source.transform.position = point;
        (victim != null ? smacks : splats).Play(source);
    }
}
