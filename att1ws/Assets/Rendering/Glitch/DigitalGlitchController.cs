using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using ShaderIDs = Glitch.ShaderPropertyIDs;

namespace Glitch
{
    [ExecuteInEditMode]
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("Glitch/Digital Glitch Controller")]
    public sealed class DigitalGlitchController : MonoBehaviour
    {
        public static DigitalGlitchController Instance { get; private set; }

        [Range(0, 1)]
        public float Intensity;

        [SerializeField, HideInInspector] Shader _shader = null;

        Material _material;
        DigitalGlitchNoiseTexture _noise;
        (RTHandle frame1, RTHandle frame2) _history;
        bool _historyInitialized;

        void OnEnable() => Instance = this;

        void OnDestroy() => ReleaseResources();

        void OnDisable() => ReleaseResources();

        void Update() => _noise?.Update();

        void ReleaseResources()
        {
            CoreUtils.Destroy(_material);
            _noise?.Dispose();
            _history.frame1?.Release();
            _history.frame2?.Release();
            _material = null;
            _noise = null;
            _history = (null, null);
            _historyInitialized = false;
        }

        public bool IsActive => Intensity > 0;
        public bool NeedsInitialHistory => !_historyInitialized;
        public (RTHandle frame1, RTHandle frame2) HistoryHandles => _history;

        public void MarkHistoryInitialized() => _historyInitialized = true;

        public void PrepareBuffers(GraphicsFormat format)
        {
            if (_history.frame1 != null) return;
            _history.frame1 = RTHandles.Alloc(Vector2.one, format, name: "_Glitch_History1");
            _history.frame2 = RTHandles.Alloc(Vector2.one, format, name: "_Glitch_History2");
            _historyInitialized = false;
        }

        public RTHandle ConsumeHistoryFrame(out int writtenIndex)
        {
            if (Time.frameCount % 13 == 0) { writtenIndex = 1; return _history.frame1; }
            if (Time.frameCount % 73 == 0) { writtenIndex = 2; return _history.frame2; }
            writtenIndex = 0;
            return null;
        }

        public Material UpdateMaterial(int width, int height, int writtenIndex = 0)
        {
            if (_material == null) _material = CoreUtils.CreateEngineMaterial(_shader);
            _noise ??= new DigitalGlitchNoiseTexture();

            var blocks = DigitalGlitchNoiseTexture.TextureWidth;
            var aspect = (float)width / height;
            var rows = Mathf.RoundToInt(Mathf.Sqrt(blocks / aspect));
            var cols = Mathf.RoundToInt(rows * aspect);

            bool useFrame1;
            if (writtenIndex == 1) useFrame1 = false;
            else if (writtenIndex == 2) useFrame1 = true;
            else useFrame1 = (math.hash(math.int2(Time.frameCount, 1)) & 1) != 0;

            var history = useFrame1 ? _history.frame1.rt : _history.frame2.rt;

            _material.SetInt(ShaderIDs.BlockCols, cols);
            _material.SetInt(ShaderIDs.BlockRows, rows);
            _material.SetFloat(ShaderIDs.Threshold, 1 - Intensity);
            _material.SetTexture(ShaderIDs.NoiseTex, _noise.Texture);
            _material.SetTexture(ShaderIDs.HistoryTex, history);
            return _material;
        }
    }
}