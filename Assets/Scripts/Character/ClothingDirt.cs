using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts mud on a guest exactly where it hits, and measures how much clothing is still clean.
/// Mud on skin, hair and shoes shows up but does not count against the score.
/// </summary>
public class ClothingDirt : MonoBehaviour
{
    // Must match MAX_SPLATS in MuddySurface.shader.
    const int MaxSplatsPerPart = 32;

    static readonly int SplatsId = Shader.PropertyToID("_Splats");
    static readonly int SplatCountId = Shader.PropertyToID("_SplatCount");

    [Tooltip("Every body part that mud can stick to.")]
    [SerializeField] MeshRenderer[] parts;
    [Tooltip("Materials that count as clothing for the cleanliness score.")]
    [SerializeField] Material[] clothing;

    class Part
    {
        public MeshRenderer Renderer;
        public Bounds Bounds;
        public readonly Vector4[] Splats = new Vector4[MaxSplatsPerPart];
        public int SplatCount;
        public Sample[] AllSamples;
        public readonly List<Sample> CleanSamples = new();
    }

    struct Sample
    {
        public Vector3 Position;
        public float Area;
    }

    readonly List<Part> surfaces = new();
    MaterialPropertyBlock block;
    float totalArea;
    float dirtyArea;

    /// <summary>1 is spotless and 0 is completely covered.</summary>
    public float Cleanliness => totalArea > 0f ? Mathf.Clamp01(1f - dirtyArea / totalArea) : 1f;

    public event Action Changed;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        foreach (MeshRenderer part in parts)
            surfaces.Add(Measure(part));
    }

    /// <summary>Splats mud on every body part within the radius of a world-space point.</summary>
    /// <returns>True if the mud touched the guest.</returns>
    public bool AddMud(Vector3 worldPoint, float radius)
    {
        bool hit = false;
        foreach (Part part in surfaces)
        {
            Vector3 local = part.Renderer.transform.InverseTransformPoint(worldPoint);
            if (part.Bounds.SqrDistance(local) > radius * radius) continue;

            AddSplat(part, local, radius);
            CoverSamples(part, local, radius);
            hit = true;
        }

        if (hit) Changed?.Invoke();
        return hit;
    }

    /// <summary>Removes every trace of mud.</summary>
    public void Wash()
    {
        dirtyArea = 0f;
        foreach (Part part in surfaces)
        {
            part.SplatCount = 0;
            part.CleanSamples.Clear();
            part.CleanSamples.AddRange(part.AllSamples);
            Show(part);
        }
        Changed?.Invoke();
    }

    void AddSplat(Part part, Vector3 local, float radius)
    {
        int nearest = -1;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < part.SplatCount; i++)
        {
            float distance = Vector3.Distance(part.Splats[i], local);
            if (distance + radius < part.Splats[i].w) return; // Already under mud.
            if (distance >= nearestDistance) continue;
            nearest = i;
            nearestDistance = distance;
        }

        if (part.SplatCount < MaxSplatsPerPart)
        {
            part.Splats[part.SplatCount++] = new Vector4(local.x, local.y, local.z, radius);
        }
        else
        {
            // No room left, so blend the new mud into the closest splat, adding up their areas.
            Vector4 old = part.Splats[nearest];
            float oldArea = old.w * old.w, newArea = radius * radius;
            float overlap = Mathf.Clamp01(1f - nearestDistance / (old.w + radius));
            float size = Mathf.Sqrt(oldArea + newArea * (1f - overlap));
            Vector3 centre = Vector3.Lerp(old, local, newArea / (oldArea + newArea));
            part.Splats[nearest] = new Vector4(centre.x, centre.y, centre.z, size);
            CoverSamples(part, centre, size);
        }

        Show(part);
    }

    void Show(Part part)
    {
        part.Renderer.GetPropertyBlock(block);
        block.SetVectorArray(SplatsId, part.Splats);
        block.SetFloat(SplatCountId, part.SplatCount);
        part.Renderer.SetPropertyBlock(block);
    }

    void CoverSamples(Part part, Vector3 local, float radius)
    {
        for (int i = part.CleanSamples.Count - 1; i >= 0; i--)
        {
            Sample sample = part.CleanSamples[i];
            if ((sample.Position - local).sqrMagnitude > radius * radius) continue;

            dirtyArea += sample.Area;
            part.CleanSamples[i] = part.CleanSamples[^1];
            part.CleanSamples.RemoveAt(part.CleanSamples.Count - 1);
        }
    }

    /// <summary>Records the size of each clothing triangle, so cleanliness is a true share of the fabric.</summary>
    Part Measure(MeshRenderer renderer)
    {
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        var part = new Part { Renderer = renderer, Bounds = mesh.bounds };
        Vector3[] vertices = mesh.vertices;
        Material[] materials = renderer.sharedMaterials;

        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            if (Array.IndexOf(clothing, materials[submesh]) < 0) continue;

            int[] triangles = mesh.GetTriangles(submesh);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                part.CleanSamples.Add(new Sample { Position = (a + b + c) / 3f, Area = area });
                totalArea += area;
            }
        }

        part.AllSamples = part.CleanSamples.ToArray();
        return part;
    }
}
