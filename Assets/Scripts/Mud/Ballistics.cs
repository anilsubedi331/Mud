using UnityEngine;

/// <summary>The maths of throwing mud in an arc.</summary>
public static class Ballistics
{
    public const float Gravity = 14f;

    /// <summary>
    /// The launch velocity that lands on the target with the flattest arc. If the target is out
    /// of reach at this speed, throws as far as possible towards it.
    /// </summary>
    public static Vector3 Aim(Vector3 from, Vector3 target, float speed)
    {
        Vector3 offset = target - from;
        var flat = new Vector3(offset.x, 0f, offset.z);
        float distance = flat.magnitude;
        if (distance < 0.01f) return offset.normalized * speed;

        float squared = speed * speed;
        float reachable = squared * squared - Gravity * (Gravity * distance * distance + 2f * offset.y * squared);
        float slope = reachable < 0f ? 1f : (squared - Mathf.Sqrt(reachable)) / (Gravity * distance);
        return (flat / distance + Vector3.up * slope).normalized * speed;
    }

    /// <summary>The slowest throw that can still reach the target.</summary>
    public static float SpeedToReach(Vector3 from, Vector3 target)
    {
        Vector3 offset = target - from;
        return Mathf.Sqrt(Gravity * (offset.y + offset.magnitude));
    }

    public static float FlightTime(Vector3 from, Vector3 target, Vector3 velocity)
    {
        float across = new Vector2(velocity.x, velocity.z).magnitude;
        float distance = new Vector2(target.x - from.x, target.z - from.z).magnitude;
        return across > 0.01f ? distance / across : 0f;
    }

    /// <summary>Moves a ball of mud through one slice of time.</summary>
    public static void Step(ref Vector3 position, ref Vector3 velocity, float dt)
    {
        position += velocity * dt + Vector3.down * (0.5f * Gravity * dt * dt);
        velocity += Vector3.down * (Gravity * dt);
    }
}
