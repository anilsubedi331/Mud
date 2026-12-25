using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Someone at the party. Keeps the list of everyone present and handles being hit by mud.</summary>
[DefaultExecutionOrder(-100)] // Everything else about a guest is found through here, so it is ready first.
[RequireComponent(typeof(CharacterMotor), typeof(ClothingDirt), typeof(MudHands))]
public class Guest : MonoBehaviour
{
    [SerializeField] string displayName = "Guest";
    [SerializeField] Color color = Color.white;
    [SerializeField] float hitPush = 4.5f;
    [Tooltip("How far mud spreads from where it lands, in metres.")]
    [SerializeField] float hitSize = 0.122f;

    static readonly List<Guest> all = new();

    /// <summary>Raised when everyone is washed and sent back to the start.</summary>
    public static event Action AllStartedOver;

    Vector3 startPosition;
    Quaternion startRotation;

    public static IReadOnlyList<Guest> All => all;

    /// <summary>Raised when thrown mud hits someone: who threw it, who it hit, and how many points of cleanliness it cost them.</summary>
    public static event Action<Guest, Guest, int> Splatted;

    public string DisplayName => displayName;
    public Color Color => color;
    public CharacterMotor Motor { get; private set; }
    public ClothingDirt Dirt { get; private set; }
    public MudHands Hands { get; private set; }
    public Vector3 Chest => transform.position + Vector3.up * 0.95f;

    public Guest LastHitBy { get; private set; }
    public float LastHitTime { get; private set; } = float.NegativeInfinity;

    /// <summary>How clean they are as shown to players, from 0 to 100.</summary>
    public int CleanPercent => Mathf.CeilToInt(Dirt.Cleanliness * 100f);
    /// <summary>Makes them celebrate.</summary>
    public bool IsCheering { get; set; }

    void Awake()
    {
        Motor = GetComponent<CharacterMotor>();
        Dirt = GetComponent<ClothingDirt>();
        Hands = GetComponent<MudHands>();
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    public void TakeMud(Vector3 point, Vector3 direction, Guest thrower)
    {
        LastHitBy = thrower;
        LastHitTime = Time.time;
        int before = CleanPercent;

        // The collider is a little wider than the body, so carry the mud on to the clothes.
        Vector3 centre = point + direction * 0.12f;
        Dirt.AddMud(centre, hitSize);
        for (int i = 0; i < 4; i++)
            Dirt.AddMud(centre + Random.insideUnitSphere * 0.3f, Random.Range(0.05f, 0.075f));

        // Mud in the face runs down on to the shirt, so aiming high is worth it too.
        if (point.y > transform.position.y + Motor.EyeHeight - 0.27f)
        {
            Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, flat) * Random.Range(-0.13f, 0.13f);
            float drop = Random.Range(0.42f, 0.64f);
            Dirt.AddMud(transform.position + Vector3.up * (Motor.EyeHeight - drop) - flat * 0.13f + across, hitSize);
        }

        Motor.Shove(new Vector3(direction.x, 0f, direction.z).normalized * hitPush);
        Hands.InterruptScoop();
        Splatted?.Invoke(thrower, this, before - CleanPercent);
    }

    /// <summary>Holds them still, dropping whatever they were about to do. Gravity still applies.</summary>
    public void SetFrozen(bool frozen)
    {
        Motor.Frozen = frozen;
        Hands.Frozen = frozen;
    }

    /// <summary>Clears all mud from the garden and sends everyone back to the start.</summary>
    public static void StartAllOver()
    {
        MudWorld.Instance.Clear();
        foreach (Guest guest in all)
            guest.StartOver();
        AllStartedOver?.Invoke();
    }

    /// <summary>Fills a list with everyone present, cleanest first.</summary>
    public static void RankByCleanliness(List<Guest> ranked)
    {
        ranked.Clear();
        ranked.AddRange(all);
        ranked.Sort((a, b) => b.Dirt.Cleanliness.CompareTo(a.Dirt.Cleanliness));
    }

    /// <summary>Back to the starting spot in spotless clothes.</summary>
    public void StartOver()
    {
        Motor.Teleport(startPosition, startRotation);
        Dirt.Wash();
        Hands.Empty();
        IsCheering = false;
        LastHitBy = null;
        LastHitTime = float.NegativeInfinity;
    }
}
