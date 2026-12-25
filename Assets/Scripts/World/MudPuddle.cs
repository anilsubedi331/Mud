using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// A place to scoop mud from. It also splashes the legs of anyone who moves through it,
/// and landing a jump in it splashes higher.
/// </summary>
[RequireComponent(typeof(Collider))]
public class MudPuddle : MonoBehaviour
{
    [Tooltip("Average seconds between splashes while someone moves through the mud.")]
    [SerializeField] float splashInterval = 0.3f;
    [SerializeField] float minimumSpeed = 1f;
    [SerializeField] Vector2 splatSize = new(0.07f, 0.12f);
    [SerializeField] float stepSplashHeight = 0.45f;
    [SerializeField] float jumpSplashHeight = 1.15f;
    [SerializeField] int jumpSplats = 9;

    const float ArmReach = 0.9f;

    static readonly List<MudPuddle> all = new();

    Collider area;

    readonly Dictionary<CharacterMotor, Action<float>> landings = new();

    public static IReadOnlyList<MudPuddle> All => all;

    /// <summary>True if someone standing here could scoop mud, even from just beside a puddle.</summary>
    public static bool InReach(Vector3 position)
    {
        foreach (MudPuddle puddle in all)
            if ((puddle.ClosestPoint(position) - position).sqrMagnitude < ArmReach * ArmReach)
                return true;
        return false;
    }

    /// <summary>True if someone standing here has their feet in the mud.</summary>
    public static bool IsUnderfoot(Vector3 position)
    {
        foreach (MudPuddle puddle in all)
            if ((puddle.ClosestPoint(position) - position).sqrMagnitude < 0.01f)
                return true;
        return false;
    }

    public Vector3 ClosestPoint(Vector3 position) => area.ClosestPoint(position);

    void Awake() => area = GetComponent<Collider>();

    void OnEnable() => all.Add(this);

    void OnTriggerEnter(Collider other)
    {
        if (!TryGetGuest(other, out CharacterMotor motor, out ClothingDirt dirt) || landings.ContainsKey(motor))
            return;

        void OnLanded(float speed)
        {
            for (int i = 0; i < jumpSplats; i++)
                Splash(dirt, jumpSplashHeight);
        }

        landings.Add(motor, OnLanded);
        motor.Landed += OnLanded;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out CharacterMotor motor) && landings.Remove(motor, out Action<float> onLanded))
            motor.Landed -= onLanded;
    }

    void OnTriggerStay(Collider other)
    {
        if (Random.value > Time.fixedDeltaTime / splashInterval) return;
        if (!TryGetGuest(other, out CharacterMotor motor, out ClothingDirt dirt)) return;
        if (motor.Grounded && motor.HorizontalVelocity.magnitude > minimumSpeed)
            Splash(dirt, stepSplashHeight);
    }

    void OnDisable()
    {
        all.Remove(this);
        foreach ((CharacterMotor motor, Action<float> onLanded) in landings)
            if (motor != null) motor.Landed -= onLanded;
        landings.Clear();
    }

    void Splash(ClothingDirt dirt, float height)
    {
        Vector2 around = Random.insideUnitCircle.normalized * 0.2f;
        Vector3 offset = new(around.x, Random.Range(0.05f, height), around.y);
        dirt.AddMud(dirt.transform.position + offset, Random.Range(splatSize.x, splatSize.y));
    }

    static bool TryGetGuest(Collider other, out CharacterMotor motor, out ClothingDirt dirt)
    {
        dirt = null;
        return other.TryGetComponent(out motor) && other.TryGetComponent(out dirt);
    }
}
