using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays a guest. It fetches mud when it runs out, hunts whoever is cleanest or hit it last,
/// circles at throwing range, leads moving targets, and sidesteps throws aimed at it.
/// It presses the same "buttons" as a player, so it cannot break the rules.
/// </summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Guest))]
public class GuestBot : MonoBehaviour
{
    [Tooltip("0 is hopeless and 1 is a sharpshooter.")]
    [SerializeField, Range(0f, 1f)] float skill = 0.5f;
    [SerializeField] Vector2 fightingRange = new(4f, 7.5f);
    [SerializeField] float longestThrow = 13f;

    const float ThinkInterval = 0.25f;

    Guest guest;
    NavMeshPath path;
    readonly Vector3[] corners = new Vector3[24];
    int cornerCount;
    int nextCorner;

    Guest target;
    bool fetchingMud = true;
    int wantedHandfuls = 2;
    bool canSeeTarget;
    float nextThink;
    float nextThrow;
    float circling = 1f;
    float nextTurnAround;
    float stuckTime;
    Vector2 aimError;
    float extraPower;

    void Awake()
    {
        guest = GetComponent<Guest>();
        path = new NavMeshPath();
        nextThink = Random.value * ThinkInterval;
        PlanNextThrow();
    }

    void OnDisable()
    {
        guest.Motor.MoveInput = Vector3.zero;
        guest.Motor.Sprint = false;
        guest.Hands.Scoop = guest.Hands.Charge = false;
    }

    void Update()
    {
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + ThinkInterval;
            Think();
        }

        Vector3 move = fetchingMud ? FetchMud() : Fight();
        move += KeepApart();
        guest.Motor.MoveInput = Vector3.ClampMagnitude(move, 1f);
        GetUnstuck(move);
    }

    // ---------------------------------------------------------------- Deciding

    void Think()
    {
        target = ChooseTarget();
        canSeeTarget = target != null && HasClearThrow(target);

        MudHands hands = guest.Hands;
        if (hands.Handfuls == 0 && !hands.IsCharging)
        {
            if (!fetchingMud) wantedHandfuls = Random.Range(1, hands.MaxHandfuls + 1);
            fetchingMud = true;
        }
        else if (hands.Handfuls >= wantedHandfuls || (hands.Handfuls > 0 && IsThreatened()))
        {
            fetchingMud = false;
        }

        if (fetchingMud)
            FindPath(NearestMud());
        else if (target != null && !IsComfortable())
            FindPath(target.transform.position);

        DodgeIfAimedAt();
    }

    Guest ChooseTarget()
    {
        Guest best = null;
        float bestScore = float.NegativeInfinity;
        foreach (Guest other in Guest.All)
        {
            if (other == guest) continue;

            float score = other.Dirt.Cleanliness * 9f - Vector3.Distance(transform.position, other.transform.position);
            if (other == guest.LastHitBy && Time.time - guest.LastHitTime < 5f) score += 5f;
            if (other == target) score += 2f;

            // Nobody enjoys being everyone's target at once.
            foreach (Guest rival in Guest.All)
                if (rival != guest && rival.TryGetComponent(out GuestBot bot) && bot.target == other) score -= 3f;

            if (score <= bestScore) continue;
            bestScore = score;
            best = other;
        }
        return best;
    }

    bool IsThreatened() => Time.time - guest.LastHitTime < 0.6f
        || (target != null && canSeeTarget && Vector3.Distance(transform.position, target.transform.position) < 3.5f);

    bool IsComfortable() => canSeeTarget
        && Vector3.Distance(transform.position, target.transform.position) < fightingRange.y;

    void DodgeIfAimedAt()
    {
        foreach (Guest other in Guest.All)
        {
            if (other == guest || !other.Hands.IsCharging || other.Hands.ChargeAmount < 0.4f) continue;
            Vector3 toMe = transform.position - other.transform.position;
            if (toMe.magnitude > longestThrow || Vector3.Angle(other.transform.forward, toMe) > 12f) continue;

            if (Random.value < 0.35f * skill + 0.1f) circling = -circling;
            if (Random.value < 0.18f * skill) guest.Motor.Jump();
            return;
        }
    }

    // ---------------------------------------------------------------- Doing

    Vector3 FetchMud()
    {
        guest.Hands.Charge = false;
        guest.Hands.Scoop = MudPuddle.InReach(transform.position);
        guest.Motor.Sprint = true;
        return guest.Hands.Scoop ? Vector3.zero : FollowPath();
    }

    Vector3 Fight()
    {
        guest.Hands.Scoop = false;
        if (target == null)
        {
            guest.Hands.Charge = false;
            return Vector3.zero;
        }

        TryThrow();
        guest.Motor.Sprint = !canSeeTarget;
        return IsComfortable() ? Circle() : FollowPath();
    }

    Vector3 Circle()
    {
        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        Vector3 towards = toTarget / Mathf.Max(distance, 0.01f);
        Vector3 sideways = Vector3.Cross(Vector3.up, towards) * circling;

        if (Time.time > nextTurnAround || IsBlocked(sideways))
        {
            circling = -circling;
            nextTurnAround = Time.time + Random.Range(0.8f, 2.6f);
        }

        float middle = (fightingRange.x + fightingRange.y) * 0.5f;
        Vector3 closer = towards * Mathf.Clamp((distance - middle) / 2f, -1f, 1f);
        if (IsBlocked(closer)) closer = Vector3.zero;
        return sideways * 0.85f + closer * 0.7f;
    }

    void TryThrow()
    {
        MudHands hands = guest.Hands;
        if (hands.Handfuls == 0 || Time.time < nextThrow)
        {
            hands.Charge = false;
            return;
        }

        Vector3 from = hands.ThrowOrigin;
        float distance = Vector3.Distance(from, target.Chest);
        if (!hands.IsCharging && (!canSeeTarget || distance > longestThrow)) return;

        // Aim at where the target will be, as well as this bot can judge it.
        float flight = Ballistics.FlightTime(from, target.Chest, hands.LaunchVelocity);
        Vector3 lead = target.Motor.HorizontalVelocity * (Mathf.Min(flight, 1.2f) * Mathf.Lerp(0.35f, 1f, skill));
        Vector3 aim = target.Chest + lead;
        Vector3 side = Vector3.Cross(Vector3.up, aim - from).normalized;
        hands.AimPoint = aim + (side * aimError.x + Vector3.up * aimError.y) * distance;

        float power = Mathf.Min(Ballistics.SpeedToReach(from, hands.AimPoint) + extraPower, hands.MaxThrowSpeed);
        bool ready = hands.IsCharging && hands.ThrowSpeed >= power;
        hands.Charge = !ready;
        if (ready) PlanNextThrow();
    }

    void PlanNextThrow()
    {
        float wobble = Mathf.Lerp(0.17f, 0.03f, skill);
        aimError = new Vector2(Random.Range(-wobble, wobble), Random.Range(-wobble, wobble) * 0.6f);
        extraPower = Random.Range(1.5f, 5f);
        nextThrow = Time.time + Mathf.Lerp(2.8f, 1.1f, skill) * Random.Range(0.7f, 1.4f);
    }

    // ---------------------------------------------------------------- Getting around

    Vector3 NearestMud()
    {
        Vector3 best = transform.position;
        float bestCost = float.PositiveInfinity;
        foreach (MudPuddle puddle in MudPuddle.All)
        {
            Vector3 point = puddle.ClosestPoint(transform.position);
            float cost = Vector3.Distance(point, transform.position);
            foreach (Guest other in Guest.All)
                if (other != guest && Vector3.Distance(other.transform.position, point) < 3f) cost += 5f;

            if (cost >= bestCost) continue;
            bestCost = cost;
            best = point;
        }
        return best;
    }

    void FindPath(Vector3 destination)
    {
        cornerCount = 0;
        nextCorner = 1;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit start, 2f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(destination, out NavMeshHit end, 3f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path))
            cornerCount = path.GetCornersNonAlloc(corners);
    }

    Vector3 FollowPath()
    {
        while (nextCorner < cornerCount)
        {
            Vector3 toCorner = corners[nextCorner] - transform.position;
            toCorner.y = 0f;
            if (toCorner.magnitude > 0.35f) return toCorner.normalized;
            nextCorner++;
        }
        return Vector3.zero;
    }

    bool IsBlocked(Vector3 direction) => direction.sqrMagnitude > 0.01f
        && NavMesh.SamplePosition(transform.position, out NavMeshHit here, 1f, NavMesh.AllAreas)
        && NavMesh.Raycast(here.position, here.position + direction.normalized * 1.2f, out _, NavMesh.AllAreas);

    Vector3 KeepApart()
    {
        Vector3 push = Vector3.zero;
        foreach (Guest other in Guest.All)
        {
            Vector3 away = transform.position - other.transform.position;
            away.y = 0f;
            float distance = away.magnitude;
            if (other != guest && distance < 1.3f && distance > 0.01f)
                push += away / distance * (1.3f - distance);
        }
        return push;
    }

    void GetUnstuck(Vector3 move)
    {
        bool stuck = move.magnitude > 0.5f && guest.Motor.PaceLimit > 0f && guest.Motor.HorizontalVelocity.magnitude < 0.5f;
        stuckTime = stuck ? stuckTime + Time.deltaTime : 0f;
        if (stuckTime < 0.5f) return;

        stuckTime = 0f;
        circling = -circling;
        guest.Motor.Jump();
    }

    bool HasClearThrow(Guest other)
    {
        Vector3 from = guest.Hands.ThrowOrigin;
        return !Physics.Linecast(from, other.Chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.transform == other.transform || hit.transform.TryGetComponent(out Guest _);
    }
}
