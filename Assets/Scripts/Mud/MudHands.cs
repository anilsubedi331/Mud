using System;
using UnityEngine;

/// <summary>
/// Scoops mud out of puddles and throws it. Like CharacterMotor it only knows about intentions,
/// so players and bots use exactly the same rules.
/// </summary>
[DefaultExecutionOrder(-5)]
public class MudHands : MonoBehaviour
{
    [Header("Scooping")]
    [SerializeField] int maxHandfuls = 5;
    [SerializeField] float scoopTime = 0.4f;
    [Tooltip("Size of the mark each scoop leaves on the cuffs.")]
    [SerializeField] float cuffMud = 0.045f;

    [Header("Throwing")]
    [SerializeField] float chargeTime = 0.6f;
    [Tooltip("Speed of a quick throw and of one held back to full power.")]
    [SerializeField] Vector2 throwSpeed = new(20f, 32f);
    [Tooltip("Seconds after a throw before the next handful is ready.")]
    [SerializeField] float recovery = 0.32f;
    [Tooltip("Share of normal speed while getting ready to throw.")]
    [SerializeField, Range(0f, 1f)] float chargingPace = 0.75f;

    [Header("Body")]
    [SerializeField] Transform hand;
    [SerializeField] Transform heldMud;

    Guest guest;
    float readyTime;
    bool frozen;

    /// <summary>Hold to scoop, when near mud.</summary>
    public bool Scoop { get; set; }
    /// <summary>Hold to charge a throw, and let go to throw it.</summary>
    public bool Charge { get; set; }
    /// <summary>World-space point to throw at. The throw allows for gravity, so it lands exactly there.</summary>
    public Vector3 AimPoint { get; set; }

    /// <summary>Stops all scooping and throwing. A throw being charged is dropped, not thrown.</summary>
    public bool Frozen
    {
        get => frozen;
        set
        {
            frozen = value;
            PutDown();
        }
    }

    public int Handfuls { get; private set; }
    public int MaxHandfuls => maxHandfuls;
    public bool IsScooping { get; private set; }
    public float ScoopProgress { get; private set; }
    public bool IsCharging { get; private set; }
    public float ChargeAmount { get; private set; }
    public float ThrowSpeed => Mathf.Lerp(throwSpeed.x, throwSpeed.y, ChargeAmount);
    public Vector3 ThrowOrigin => transform.TransformPoint(new Vector3(0.2f, guest.Motor.EyeHeight - 0.12f, 0.24f));
    public Vector3 LaunchVelocity => Ballistics.Aim(ThrowOrigin, AimPoint, ThrowSpeed);

    /// <summary>True when there is mud in the hand, ready to throw.</summary>
    public bool IsReady => Handfuls > 0 && Time.time >= readyTime;

    public event Action Threw;
    /// <summary>Raised when a handful comes out of the mud.</summary>
    public event Action Scooped;

    void Awake()
    {
        guest = GetComponent<Guest>();
        ShowHeldMud();
    }

    void Update()
    {
        ShowHeldMud();
        if (Frozen) return;

        UpdateScoop();
        UpdateThrow();

        guest.Motor.PaceLimit = IsScooping ? 0f : IsCharging ? chargingPace : 1f;
        guest.Motor.FaceDirection = IsCharging ? AimPoint - transform.position : Vector3.zero;
    }

    void UpdateScoop()
    {
        IsScooping = Scoop && !Charge && Handfuls < maxHandfuls && guest.Motor.Grounded
            && MudPuddle.InReach(transform.position);

        if (!IsScooping)
        {
            ScoopProgress = 0f;
            return;
        }

        ScoopProgress += Time.deltaTime / scoopTime;
        if (ScoopProgress < 1f) return;

        ScoopProgress = 0f;
        Handfuls++;
        guest.Dirt.AddMud(hand.position, cuffMud);
        MudWorld.Instance.Splash(hand.position, Vector3.up, 7);
        Scooped?.Invoke();
    }

    void UpdateThrow()
    {
        if (IsCharging && !Charge)
        {
            MudWorld.Instance.Throw(guest, ThrowOrigin, LaunchVelocity);
            Handfuls--;
            IsCharging = false;
            ChargeAmount = 0f;
            readyTime = Time.time + recovery;
            Threw?.Invoke();
        }
        else if (Charge && Handfuls > 0 && Time.time >= readyTime)
        {
            ChargeAmount = IsCharging ? Mathf.Min(1f, ChargeAmount + Time.deltaTime / chargeTime) : 0f;
            IsCharging = true;
        }
    }

    public void InterruptScoop() => ScoopProgress = 0f;

    public void Empty()
    {
        Handfuls = 0;
        PutDown();
    }

    void PutDown()
    {
        IsCharging = IsScooping = false;
        ChargeAmount = ScoopProgress = 0f;
        guest.Motor.PaceLimit = 1f;
        guest.Motor.FaceDirection = Vector3.zero;
    }

    void ShowHeldMud()
    {
        if (heldMud.gameObject.activeSelf != IsReady) heldMud.gameObject.SetActive(IsReady);
        heldMud.localScale = Vector3.one * Mathf.Lerp(0.06f, 0.1f, (Handfuls - 1f) / (maxHandfuls - 1f));
    }
}
