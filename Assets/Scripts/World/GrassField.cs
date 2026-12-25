using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Grows grass all over the green parts of the ground, and draws only the patches in view.
/// Red in the ground's vertex colours says how thickly it grows.
/// </summary>
[ExecuteAlways]
public class GrassField : MonoBehaviour
{
    const int MaxFeet = 16;
    const int TuftsPerDraw = 500;

    static readonly int FeetId = Shader.PropertyToID("_Feet");
    static readonly int FeetCountId = Shader.PropertyToID("_FeetCount");

    [SerializeField] MeshFilter ground;
    [SerializeField] Mesh tuft;
    [SerializeField] Material material;
    [Tooltip("Tufts in each square metre.")]
    [SerializeField] float density = 42f;
    [Tooltip("Height of the shortest and tallest tufts, in metres.")]
    [SerializeField] Vector2 height = new(0.075f, 0.14f);
    [Tooltip("Grass grows this far from the middle, in metres.")]
    [SerializeField] float halfWidth = 14.2f;
    [SerializeField] float patchSize = 3f;

    class Patch
    {
        public readonly List<Matrix4x4> Growing = new();
        public Matrix4x4[] Tufts;
        public Bounds Bounds;
    }

    readonly List<Patch> patches = new();
    readonly Plane[] view = new Plane[6];
    readonly Vector4[] feet = new Vector4[MaxFeet];

    void OnEnable()
    {
        if (ground != null) Grow();
        RenderPipelineManager.beginCameraRendering += Draw;
    }

    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

    void LateUpdate()
    {
        int count = Mathf.Min(Guest.All.Count, MaxFeet);
        for (int i = 0; i < count; i++)
        {
            Vector3 position = Guest.All[i].transform.position;
            feet[i] = new Vector4(position.x, position.y, position.z, 1f);
        }
        Shader.SetGlobalVectorArray(FeetId, feet);
        Shader.SetGlobalFloat(FeetCountId, count);
    }

    void Grow()
    {
        patches.Clear();
        Mesh mesh = ground.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        Color32[] paint = mesh.colors32;
        int[] triangles = mesh.triangles;
        Transform place = ground.transform;
        var random = new System.Random(1);
        float Next() => (float)random.NextDouble();
        var grid = new Dictionary<Vector2Int, Patch>();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            int ia = triangles[i], ib = triangles[i + 1], ic = triangles[i + 2];
            Vector3 a = place.TransformPoint(vertices[ia]);
            if (Mathf.Abs(a.x) > halfWidth || Mathf.Abs(a.z) > halfWidth) continue;
            Vector3 b = place.TransformPoint(vertices[ib]), c = place.TransformPoint(vertices[ic]);
            float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            float expected = area * density;

            for (int tries = Mathf.FloorToInt(expected + Next()); tries > 0; tries--)
            {
                float u = Next(), v = Next();
                if (u + v > 1f) (u, v) = (1f - u, 1f - v);
                float lushness = Mathf.Lerp(paint[ia].r, (paint[ib].r + paint[ic].r) * 0.5f, 0.66f) / 255f;
                if (Next() > lushness) continue;

                Vector3 root = a + (b - a) * u + (c - a) * v;
                var key = new Vector2Int(Mathf.FloorToInt(root.x / patchSize), Mathf.FloorToInt(root.z / patchSize));
                if (!grid.TryGetValue(key, out Patch patch))
                {
                    grid.Add(key, patch = new Patch { Bounds = new Bounds(root, Vector3.zero) });
                    patches.Add(patch);
                }
                float tall = Mathf.Lerp(height.x, height.y, Next() * Next() + 0.35f * Mathf.PerlinNoise(root.x * 0.6f + 50f, root.z * 0.6f + 50f)) * Mathf.Lerp(0.55f, 1f, lushness);
                patch.Growing.Add(Matrix4x4.TRS(root, Quaternion.Euler(0f, Next() * 360f, 0f), new Vector3(1f, tall, 1f)));
                patch.Bounds.Encapsulate(root + Vector3.up * tall);
            }
        }

        foreach (Patch patch in patches)
        {
            patch.Tufts = patch.Growing.ToArray();
            patch.Growing.Clear();
            patch.Growing.TrimExcess();
            patch.Bounds.Expand(0.4f);
        }
    }

    void Draw(ScriptableRenderContext context, Camera viewer)
    {
        if (tuft == null || material == null || viewer.cameraType == CameraType.Preview) return;

        GeometryUtility.CalculateFrustumPlanes(viewer, view);
        var settings = new RenderParams(material)
        {
            camera = viewer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = true,
            layer = gameObject.layer,
        };
        foreach (Patch patch in patches)
        {
            if (!GeometryUtility.TestPlanesAABB(view, patch.Bounds)) continue;
            settings.worldBounds = patch.Bounds;
            for (int start = 0; start < patch.Tufts.Length; start += TuftsPerDraw)
                Graphics.RenderMeshInstanced(settings, tuft, 0, patch.Tufts, Mathf.Min(TuftsPerDraw, patch.Tufts.Length - start), start);
        }
    }
}
