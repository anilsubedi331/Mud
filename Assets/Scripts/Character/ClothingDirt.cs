using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts mud on a guest exactly where it hits, and measures how much clothing is still clean.
/// The mud is kept in a small 3D picture of the body standing at rest, so it bends with the cloth
/// and there is no limit to how much can land. Mud on skin, hair and shoes shows up but does not
/// count against the score.
/// </summary>
public class ClothingDirt : MonoBehaviour
{
    const float VoxelSize = 0.018f;
    const float Margin = 0.03f;
    /// <summary>How far beyond a splat's radius its specks can reach. The shader expects this value.</summary>
    const float SpeckReach = 1.6f;

    static readonly int VolumeId = Shader.PropertyToID("_MudVolume");
    static readonly int FromId = Shader.PropertyToID("_MudFrom");
    static readonly int SizeId = Shader.PropertyToID("_MudSize");
    static readonly int HasMudId = Shader.PropertyToID("_HasMud");

    [SerializeField] SkinnedMeshRenderer body;
    [SerializeField] Transform headBone;
    [Tooltip("The face, hair and anything else fixed to the head.")]
    [SerializeField] Renderer[] headParts;
    [Tooltip("Materials that count as clothing for the cleanliness score.")]
    [SerializeField] Material[] clothing;

    /// <summary>The space around one bone on the body at rest.</summary>
    class Limb
    {
        public Transform Bone;
        public Matrix4x4 BoneToRest;
        public Bounds Space;
        public bool Used;

        public void Include(Vector3 point)
        {
            if (Used) Space.Encapsulate(point);
            else Space = new Bounds(point, Vector3.zero);
            Used = true;
        }
    }

    struct Patch
    {
        public Vector3 Position;
        public float Area;
    }

    readonly List<Limb> limbs = new();
    readonly List<Patch> cleanPatches = new();
    readonly List<Vector3> landed = new();
    Patch[] allPatches;
    Texture3D volume;
    byte[] voxels;
    Vector3Int resolution;
    Bounds space;
    MaterialPropertyBlock block;
    bool needsUpload;
    readonly List<Renderer> copies = new();
    float totalArea;
    float dirtyArea;

    /// <summary>1 is spotless and 0 is completely covered.</summary>
    public float Cleanliness => totalArea > 0f ? Mathf.Clamp01(1f - dirtyArea / totalArea) : 1f;

    public event Action Changed;

    bool HasMud { get; set; }

    void Awake()
    {
        MeasureBody();
        MeasureClothing();

        resolution = Vector3Int.CeilToInt(space.size / VoxelSize);
        voxels = new byte[resolution.x * resolution.y * resolution.z];
        volume = new Texture3D(resolution.x, resolution.y, resolution.z, TextureFormat.R8, false)
        {
            name = "Mud on " + name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        block = new MaterialPropertyBlock();
        Upload(false);
    }

    void OnDestroy() => Destroy(volume);

    void LateUpdate()
    {
        if (needsUpload) Upload(true);
    }

    /// <summary>Splats mud on every part of the body within the radius of a world-space point.</summary>
    /// <returns>True if the mud touched the guest.</returns>
    public bool AddMud(Vector3 worldPoint, float radius)
    {
        landed.Clear();
        foreach (Limb limb in limbs)
        {
            Vector3 rest = limb.BoneToRest.MultiplyPoint3x4(limb.Bone.InverseTransformPoint(worldPoint));
            if (limb.Space.SqrDistance(rest) > radius * radius) continue;

            // Neighbouring bones agree about the same spot unless the joint between them is bent.
            bool repeated = false;
            foreach (Vector3 other in landed)
                if ((other - rest).sqrMagnitude < 0.0004f) repeated = true;
            if (repeated) continue;

            landed.Add(rest);
            Fill(rest, radius);
            Cover(rest, radius);
        }

        if (landed.Count == 0) return false;
        needsUpload = true;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Removes every trace of mud.</summary>
    public void Wash()
    {
        dirtyArea = 0f;
        cleanPatches.Clear();
        cleanPatches.AddRange(allPatches);
        Array.Clear(voxels, 0, voxels.Length);
        Upload(false);
        needsUpload = false;
        Changed?.Invoke();
    }

    /// <summary>Shows the same mud on another copy of part of the body, such as the arms seen in first person.</summary>
    public void AlsoShowOn(Renderer copy)
    {
        copies.Add(copy);
        Show(copy, HasMud);
    }

    void Fill(Vector3 centre, float radius)
    {
        float reach = radius * SpeckReach;
        Vector3 scale = new(resolution.x / space.size.x, resolution.y / space.size.y, resolution.z / space.size.z);
        Vector3 middle = Vector3.Scale(centre - space.min, scale) - Vector3.one * 0.5f;
        Vector3Int low = Vector3Int.Max(Vector3Int.zero, Vector3Int.CeilToInt(middle - scale * reach));
        Vector3Int high = Vector3Int.Min(resolution - Vector3Int.one, Vector3Int.FloorToInt(middle + scale * reach));

        for (int z = low.z; z <= high.z; z++)
            for (int y = low.y; y <= high.y; y++)
            {
                int row = resolution.x * (y + resolution.y * z);
                float dy = (y - middle.y) / scale.y, dz = (z - middle.z) / scale.z;
                if (dy < 0f) dy *= 0.8f; // Mud sags downwards.
                float side = dy * dy + dz * dz;
                for (int x = low.x; x <= high.x; x++)
                {
                    float dx = (x - middle.x) / scale.x;
                    float depth = 1f - Mathf.Sqrt(dx * dx + side) / radius;
                    float stored = (depth + SpeckReach - 1f) / SpeckReach;
                    if (stored <= 0f) continue;
                    byte value = (byte)(stored * 255f);
                    if (value > voxels[row + x]) voxels[row + x] = value;
                }
            }
    }

    void Cover(Vector3 centre, float radius)
    {
        for (int i = cleanPatches.Count - 1; i >= 0; i--)
        {
            Patch patch = cleanPatches[i];
            if ((patch.Position - centre).sqrMagnitude > radius * radius) continue;
            dirtyArea += patch.Area;
            cleanPatches[i] = cleanPatches[^1];
            cleanPatches.RemoveAt(cleanPatches.Count - 1);
        }
    }

    void Upload(bool hasMud)
    {
        HasMud = hasMud;
        needsUpload = false;
        volume.SetPixelData(voxels, 0);
        volume.Apply(false);
        Show(body, hasMud);
        foreach (Renderer part in headParts) Show(part, hasMud);
        foreach (Renderer copy in copies) Show(copy, hasMud);
    }

    void Show(Renderer part, bool hasMud)
    {
        part.GetPropertyBlock(block);
        block.SetTexture(VolumeId, volume);
        block.SetVector(FromId, space.min);
        block.SetVector(SizeId, space.size);
        block.SetFloat(HasMudId, hasMud ? 1f : 0f);
        part.SetPropertyBlock(block);
    }

    void MeasureBody()
    {
        Mesh mesh = body.sharedMesh;
        Matrix4x4[] bindposes = mesh.bindposes;
        for (int i = 0; i < bindposes.Length; i++)
            limbs.Add(new Limb { Bone = body.bones[i], BoneToRest = bindposes[i].inverse });

        Vector3[] vertices = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        for (int i = 0; i < vertices.Length; i++)
            limbs[weights[i].boneIndex0].Include(vertices[i]);

        // The face and hair are separate solid pieces, and remember where they sit on the resting body.
        var rest = new List<Vector3>();
        Limb head = limbs.Find(limb => limb.Bone == headBone);
        foreach (Renderer part in headParts)
        {
            part.GetComponent<MeshFilter>().sharedMesh.GetUVs(1, rest);
            foreach (Vector3 point in rest) head.Include(point);
        }

        limbs.RemoveAll(limb => !limb.Used);
        space = limbs[0].Space;
        foreach (Limb limb in limbs) space.Encapsulate(limb.Space);
        space.Expand(Margin * 2f);
    }

    /// <summary>Records the size of each clothing triangle, so cleanliness is a true share of the fabric.</summary>
    void MeasureClothing()
    {
        Mesh mesh = body.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        Material[] materials = body.sharedMaterials;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            if (Array.IndexOf(clothing, materials[submesh]) < 0) continue;

            int[] triangles = mesh.GetTriangles(submesh);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                cleanPatches.Add(new Patch { Position = (a + b + c) / 3f, Area = area });
                totalArea += area;
            }
        }
        allPatches = cleanPatches.ToArray();
    }
}
