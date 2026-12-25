using UnityEngine;

/// <summary>
/// Remembers where thrown mud has landed on the lawn, as a picture of the garden from above.
/// The ground and grass shaders read it, so mud soaks into the grass instead of floating on it.
/// </summary>
[DefaultExecutionOrder(-60)]
public class MuddyGround : MonoBehaviour
{
    const int Resolution = 512;
    const float SpeckReach = 1.6f;

    static readonly int MapId = Shader.PropertyToID("_GroundMud");
    static readonly int AreaId = Shader.PropertyToID("_GroundMudArea");

    [Tooltip("Width of the square around this object that can get muddy, in metres.")]
    [SerializeField] float width = 32f;

    readonly byte[] pixels = new byte[Resolution * Resolution];
    Texture2D map;
    bool changed;

    void OnEnable()
    {
        map = new Texture2D(Resolution, Resolution, TextureFormat.R8, false, true) { name = "Mud on the lawn", wrapMode = TextureWrapMode.Clamp };
        Vector3 corner = transform.position - new Vector3(width, 0f, width) * 0.5f;
        Shader.SetGlobalTexture(MapId, map);
        Shader.SetGlobalVector(AreaId, new Vector4(corner.x, corner.z, width, width));
        Clear();
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(AreaId, Vector4.zero);
        Destroy(map);
    }

    void LateUpdate()
    {
        if (!changed) return;
        changed = false;
        map.SetPixelData(pixels, 0);
        map.Apply(false);
    }

    public void Splat(Vector3 point, float radius)
    {
        float scale = Resolution / width, reach = radius * SpeckReach;
        Vector3 local = (point - transform.position) * scale + Vector3.one * (Resolution * 0.5f - 0.5f);
        int lowX = Mathf.Max(0, Mathf.CeilToInt(local.x - reach * scale)), highX = Mathf.Min(Resolution - 1, Mathf.FloorToInt(local.x + reach * scale));
        int lowZ = Mathf.Max(0, Mathf.CeilToInt(local.z - reach * scale)), highZ = Mathf.Min(Resolution - 1, Mathf.FloorToInt(local.z + reach * scale));

        for (int z = lowZ; z <= highZ; z++)
            for (int x = lowX; x <= highX; x++)
            {
                float distance = new Vector2(x - local.x, z - local.z).magnitude / scale;
                float stored = (SpeckReach - distance / radius) / SpeckReach;
                if (stored <= 0f) continue;
                byte value = (byte)(stored * 255f);
                int i = z * Resolution + x;
                if (value > pixels[i]) pixels[i] = value;
            }
        changed = true;
    }

    public void Clear()
    {
        System.Array.Clear(pixels, 0, pixels.Length);
        changed = true;
    }
}
