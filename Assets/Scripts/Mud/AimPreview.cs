using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Shows the player a dotted arc and a landing mark while they charge a throw.</summary>
[DefaultExecutionOrder(5)]
[RequireComponent(typeof(Guest))]
public class AimPreview : MonoBehaviour
{
    const float StepTime = 1f / 60f;
    const int StepsPerDot = 4;
    const int MaxSteps = 240;

    [SerializeField] Mesh dotMesh;
    [SerializeField] Mesh landingMesh;
    [SerializeField] Material material;
    [SerializeField] float dotSize = 0.035f;
    [SerializeField] float landingSize = 0.22f;
    [Tooltip("Smaller on people, so the mark does not hide who you are aiming at.")]
    [SerializeField] float landingSizeOnGuest = 0.08f;

    readonly List<Matrix4x4> dots = new();
    readonly List<Matrix4x4> landing = new();
    Guest guest;

    void Awake() => guest = GetComponent<Guest>();

    void Update()
    {
        if (!guest.Hands.IsCharging) return;

        dots.Clear();
        landing.Clear();
        Vector3 position = guest.Hands.ThrowOrigin;
        Vector3 velocity = guest.Hands.LaunchVelocity;

        for (int step = 1; step <= MaxSteps; step++)
        {
            Vector3 before = position;
            Ballistics.Step(ref position, ref velocity, StepTime);

            if (MudWorld.Sweep(before, position, guest, out RaycastHit hit))
            {
                Quaternion flat = Quaternion.FromToRotation(Vector3.up, hit.normal);
                // Lifted clear of the grass.
                float size = hit.transform.TryGetComponent(out Guest _) ? landingSizeOnGuest : landingSize;
                landing.Add(Matrix4x4.TRS(hit.point + hit.normal * 0.09f, flat, new Vector3(size, 1f, size)));
                break;
            }

            if (step % StepsPerDot == 0)
                dots.Add(Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * dotSize));
        }

        Draw(dotMesh, dots);
        Draw(landingMesh, landing);
    }

    void Draw(Mesh mesh, List<Matrix4x4> poses)
    {
        if (poses.Count == 0) return;
        var settings = new RenderParams(material)
        {
            worldBounds = new Bounds(transform.position, Vector3.one * 200f),
            shadowCastingMode = ShadowCastingMode.Off,
        };
        Graphics.RenderMeshInstanced(settings, mesh, 0, poses);
    }
}
