using UnityEngine;

/// <summary>
/// Pushes global PS1 rendering parameters to shaders (vertex snapping grid used by PS1/Lit).
/// Place one in a scene; by default the grid matches the low-res game render texture.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PS1Settings : MonoBehaviour
{
    private static readonly int SnapResolutionId = Shader.PropertyToID("_PS1_SnapResolution");

    [Tooltip("Game render texture. If set, the snapping grid uses its resolution.")]
    [SerializeField] private RenderTexture gameRenderTexture;

    [Tooltip("Snapping grid used when no render texture is assigned.")]
    [SerializeField] private Vector2 snapResolution = new Vector2(320f, 180f);

    [Tooltip("Snapping grid relative to the render texture: 1 = every pixel (authentic, strongest wobble), " +
             "2 = half-pixel grid (subtler, less shimmering), <1 = coarser and wobblier.")]
    [SerializeField, Range(0.25f, 4f)] private float snapPrecision = 2f;

    private void OnEnable() => Apply();

    private void OnValidate() => Apply();

    private void Update()
    {
        // Cheap, and keeps the value correct after domain reloads / resolution changes.
        Apply();
    }

    public void Apply()
    {
        Vector2 res = snapResolution;
        if (gameRenderTexture != null)
            res = new Vector2(gameRenderTexture.width, gameRenderTexture.height);

        res *= snapPrecision;
        Shader.SetGlobalVector(SnapResolutionId, new Vector4(res.x, res.y, 0f, 0f));
    }
}
