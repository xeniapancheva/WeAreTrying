using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Pushes global PS1 rendering parameters to shaders (vertex snapping grid used by PS1/Lit)
/// and ensures a lightweight dummy camera targets Display 1 so Unity never shows
/// "Display 1 - No cameras rendering" when MainCamera renders to GameRenderTexture.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PS1Settings : MonoBehaviour
{
    private static readonly int SnapResolutionId = Shader.PropertyToID("_PS1_SnapResolution");
    private const string DisplayCameraName = "DisplayCamera";

    [Tooltip("Game render texture. If set, the snapping grid uses its resolution.")]
    [SerializeField] private RenderTexture gameRenderTexture;

    [Tooltip("Snapping grid used when no render texture is assigned.")]
    [SerializeField] private Vector2 snapResolution = new Vector2(320f, 180f);

    [Tooltip("Snapping grid relative to the render texture: 1 = every pixel (authentic, strongest wobble), " +
             "2 = half-pixel grid (subtler, less shimmering), <1 = coarser and wobblier.")]
    [SerializeField, Range(0.25f, 4f)] private float snapPrecision = 2f;

    [Tooltip("Creates a zero-cost cullingMask=0 camera on Display 1 when all scene cameras render to RenderTextures.")]
    [SerializeField] private bool ensureDisplayCamera = true;

    private Camera displayCamera;

    private void OnEnable()
    {
        Apply();
        EnsureDisplayCamera();
    }

    private void OnValidate() => Apply();

    private void Update()
    {
        // Cheap, and keeps the value correct after domain reloads / resolution changes.
        Apply();
        if (ensureDisplayCamera && displayCamera == null)
            EnsureDisplayCamera();
    }

    public void Apply()
    {
        Vector2 res = snapResolution;
        if (gameRenderTexture != null)
            res = new Vector2(gameRenderTexture.width, gameRenderTexture.height);

        res *= snapPrecision;
        Shader.SetGlobalVector(SnapResolutionId, new Vector4(res.x, res.y, 0f, 0f));
    }

    private void EnsureDisplayCamera()
    {
        if (!ensureDisplayCamera || gameRenderTexture == null) return;

        // Check if any enabled camera in the scene already renders directly to Display 1.
        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera c = cameras[i];
            if (c != null && c.enabled && c.targetTexture == null && c.targetDisplay == 0)
            {
                displayCamera = c;
                return;
            }
        }

        Transform existing = transform.Find(DisplayCameraName);
        GameObject camGo = existing != null ? existing.gameObject : new GameObject(DisplayCameraName);
        if (existing == null)
            camGo.transform.SetParent(transform, false);

        camGo.tag = "Untagged";

        Camera cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        cam.enabled = true;
        cam.targetTexture = null;
        cam.targetDisplay = 0;
        cam.cullingMask = 0;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.depth = -100f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;

        var urpData = camGo.GetComponent<UniversalAdditionalCameraData>();
        if (urpData == null) urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpData.renderType = CameraRenderType.Base;
        urpData.renderPostProcessing = false;
        urpData.renderShadows = false;
        urpData.requiresColorOption = CameraOverrideOption.Off;
        urpData.requiresDepthOption = CameraOverrideOption.Off;
        urpData.antialiasing = AntialiasingMode.None;

        displayCamera = cam;
    }
}
