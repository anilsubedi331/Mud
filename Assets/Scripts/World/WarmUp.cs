using UnityEngine;

/// <summary>
/// Draws the whole garden once, out of sight, before the first frame anyone sees. Without this Unity
/// paints many things in another material's colour for one frame, such as bright red hedges.
/// </summary>
public class WarmUp : MonoBehaviour
{
    void Start()
    {
        var hidden = new GameObject("Warm Up Camera").AddComponent<Camera>();
        hidden.enabled = false;
        hidden.transform.position = new Vector3(0f, 30f, -30f);
        hidden.transform.LookAt(Vector3.zero);
        hidden.fieldOfView = 90f;
        hidden.farClipPlane = 300f;

        RenderTexture target = RenderTexture.GetTemporary(256, 256, 24);
        hidden.targetTexture = target;
        hidden.Render();
        hidden.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        Destroy(hidden.gameObject);
    }
}
