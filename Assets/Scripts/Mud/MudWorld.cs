using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

/// <summary>Flies every thrown ball of mud, works out what it hits, and keeps the mess it leaves behind.</summary>
public class MudWorld : MonoBehaviour
{
    const float BallRadius = 0.09f;
    const int MaxSplats = 300;
    const float MaxFlightTime = 6f;

    [SerializeField] Mesh ballMesh;
    [SerializeField] Mesh splatMesh;
    [SerializeField] Material mud;
    [SerializeField] ParticleSystem droplets;
    [SerializeField] MuddyGround ground;
    [SerializeField] Vector2 splatSize = new(0.32f, 0.5f);

    struct Ball
    {
        public Guest Thrower;
        public Vector3 Position, Velocity;
        public float Age;
    }

    static readonly RaycastHit[] hits = new RaycastHit[16];

    readonly List<Ball> balls = new();
    readonly List<Matrix4x4> ballPoses = new();
    readonly Matrix4x4[] splats = new Matrix4x4[MaxSplats];
    int splatCount;
    int oldestSplat;

    public static MudWorld Instance { get; private set; }

    /// <summary>Raised where thrown mud lands, with the guest it hit or null.</summary>
    public event Action<Vector3, Guest> Landed;

    public bool IsMudFlying => balls.Count > 0;

    void OnEnable() => Instance = this;

    void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    public void Throw(Guest thrower, Vector3 from, Vector3 velocity) =>
        balls.Add(new Ball { Thrower = thrower, Position = from, Velocity = velocity });

    public void StopFlyingMud() => balls.Clear();

    public void Clear()
    {
        StopFlyingMud();
        droplets.Clear();
        ground.Clear();
        splatCount = oldestSplat = 0;
    }

    /// <summary>Scatters loose droplets, thrown outwards along a direction.</summary>
    public void Splash(Vector3 point, Vector3 outwards, int count)
    {
        for (int i = 0; i < count; i++)
        {
            droplets.Emit(new ParticleSystem.EmitParams
            {
                position = point,
                velocity = outwards * Random.Range(0.8f, 2.6f) + Random.insideUnitSphere * 2.2f,
                startSize = Random.Range(0.035f, 0.1f),
                startLifetime = Random.Range(0.3f, 0.65f),
            }, 1);
        }
    }

    /// <summary>Finds the first thing a ball would touch between two points, ignoring whoever threw it.</summary>
    public static bool Sweep(Vector3 from, Vector3 to, Guest thrower, out RaycastHit nearest)
    {
        Vector3 travel = to - from;
        float distance = travel.magnitude;
        int count = Physics.SphereCastNonAlloc(from, BallRadius, travel / Mathf.Max(distance, 1e-5f), hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        nearest = default;
        nearest.distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.distance >= nearest.distance || (thrower != null && hit.transform == thrower.transform)) continue;

            // Already touching at the start: Unity leaves the contact point empty.
            if (hit.distance <= 0f)
            {
                hit.point = from;
                hit.normal = -travel.normalized;
            }
            nearest = hit;
        }
        return nearest.distance < float.PositiveInfinity;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        ballPoses.Clear();

        for (int i = balls.Count - 1; i >= 0; i--)
        {
            Ball ball = balls[i];
            Vector3 before = ball.Position;
            Ballistics.Step(ref ball.Position, ref ball.Velocity, dt);
            ball.Age += dt;

            bool landed = Sweep(before, ball.Position, ball.Thrower, out RaycastHit hit);
            if (landed) Land(ball, hit);

            if (landed || ball.Age > MaxFlightTime)
            {
                balls[i] = balls[^1];
                balls.RemoveAt(balls.Count - 1);
                continue;
            }

            balls[i] = ball;
            Quaternion along = Quaternion.LookRotation(ball.Velocity);
            float stretch = 1f + ball.Velocity.magnitude * 0.03f;
            ballPoses.Add(Matrix4x4.TRS(ball.Position, along, new Vector3(1f, 1f, stretch) * BallRadius));
        }

        Draw(ballMesh, ballPoses, true);
        if (splatCount > 0)
            Graphics.RenderMeshInstanced(DrawSettings(false), splatMesh, 0, splats, splatCount);
    }

    void Land(Ball ball, RaycastHit hit)
    {
        Vector3 direction = ball.Velocity.normalized;
        Splash(hit.point, hit.normal, 14);

        if (hit.transform.TryGetComponent(out Guest victim))
            victim.TakeMud(hit.point, direction, ball.Thrower);
        else if (hit.transform == ground.transform)
            ground.Splat(hit.point, Random.Range(splatSize.x, splatSize.y));
        else
            AddSplat(hit.point, hit.normal);
        Landed?.Invoke(hit.point, victim);
    }

    void AddSplat(Vector3 point, Vector3 normal)
    {
        // Shrink splats near an edge so they never hang over thin air.
        Quaternion flat = Quaternion.FromToRotation(Vector3.up, normal);
        float size = Random.Range(splatSize.x, splatSize.y);
        while (size > 0.08f && !FitsOnSurface(point, normal, flat, size))
            size *= 0.7f;

        // A tiny random height stops overlapping splats from flickering.
        Vector3 position = point + normal * Random.Range(0.002f, 0.008f);
        var pose = Matrix4x4.TRS(position, flat * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), new Vector3(size, 1f, size));

        if (splatCount < MaxSplats)
        {
            splats[splatCount++] = pose;
        }
        else
        {
            splats[oldestSplat] = pose;
            oldestSplat = (oldestSplat + 1) % MaxSplats;
        }
    }

    static bool FitsOnSurface(Vector3 point, Vector3 normal, Quaternion flat, float size)
    {
        for (int i = 0; i < 6; i++)
        {
            Vector3 edge = point + flat * Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * size;
            if (!Physics.Raycast(edge + normal * 0.05f, -normal, 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
        }
        return true;
    }

    void Draw(Mesh mesh, List<Matrix4x4> poses, bool shadows)
    {
        if (poses.Count > 0)
            Graphics.RenderMeshInstanced(DrawSettings(shadows), mesh, 0, poses);
    }

    RenderParams DrawSettings(bool shadows) => new(mud)
    {
        worldBounds = new Bounds(Vector3.zero, Vector3.one * 200f),
        shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
        receiveShadows = true,
    };
}
