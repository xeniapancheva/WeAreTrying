
public static class Step1
{
    public static string Run()
    {
        var log = new StringBuilder();
        VP.EnsureFolder(VP.Mat); VP.EnsureFolder(VP.Mdl); VP.EnsureFolder(VP.Pfb);

        // ---------- texture import settings
        string[] clampTex = { "T_DiaryPage", "T_Door", "T_WindowDark", "T_WindowLit", "T_WindowBoarded", "T_Notice", "T_PosterMissing", "T_SignPost", "T_SignVillage", "T_DollFace", "T_FigureFace", "T_Paper", "T_LampGlass" };
        string[] alphaTex = { "T_GrassTuft", "T_DeadBranches" };
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { VP.Tex }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool clamp = clampTex.Contains(name);
            bool alpha = alphaTex.Contains(name);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = alpha; ti.alphaTestReferenceValue = 0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha;
            ti.maxTextureSize = 256;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
        }
        log.AppendLine("textures configured");

        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VP.Snd }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ai = (AudioImporter)AssetImporter.GetAtPath(path);
            ai.forceToMono = true;
            var s = ai.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f;
            ai.defaultSampleSettings = s;
            ai.SaveAndReimport();
        }
        log.AppendLine("audio configured");

        // ---------- materials
        var lit = Shader.Find("PS1/Lit");
        Material Mk(string name, string tex, Color? color = null, float affine = 0.7f, float emission = 0f, bool alphaClip = false, bool twoSided = false, Color? emissionColor = null, bool decal = false, float snap = 1f, float groundLayer = 0f)
        {
            string path = $"{VP.Mat}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            m.SetTexture("_BaseMap", tex != null ? VP.T(tex) : Texture2D.whiteTexture);
            m.SetColor("_BaseColor", color ?? Color.white);
            m.SetFloat("_AffineStrength", affine);
            m.SetFloat("_SnapStrength", snap);
            // ground overlays are layered by a slope-scaled offset (0.5 px per layer) that outweighs the PS1 vertex-snap error
            m.SetFloat("_OffsetFactor", decal ? -1f : -0.5f * groundLayer); m.SetFloat("_OffsetUnits", decal ? -2f : -1f * groundLayer);
            m.SetFloat("_VertexColorStrength", 1f);
            m.SetFloat("_LightClamp", 2f);
            Color e = (emissionColor ?? Color.white) * emission; e.a = 1;
            m.SetColor("_EmissionColor", e);
            m.SetFloat("_AlphaClip", alphaClip ? 1 : 0);
            m.SetFloat("_Cutoff", 0.5f);
            if (alphaClip) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", twoSided ? 0 : 2);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        Mk("M_Grass", "T_Grass", affine: 0.5f);
        Mk("M_Mud", "T_Mud", affine: 0.5f, groundLayer: 1);
        Mk("M_DirtPath", "T_DirtPath", affine: 0.5f, groundLayer: 2);
        Mk("M_Gravel", "T_Gravel", affine: 0.5f, groundLayer: 1);
        Mk("M_Leaves", "T_Leaves", affine: 0.5f, groundLayer: 1);
        Mk("M_Cobble", "T_Cobble", affine: 0.5f);
        Mk("M_PlanksWall", "T_PlanksWall");
        Mk("M_PlanksVertical", "T_PlanksVertical");
        Mk("M_WoodDark", "T_WoodDark");
        Mk("M_Floor", "T_Floor", affine: 0.5f);
        Mk("M_Plaster", "T_Plaster");
        Mk("M_StoneWall", "T_StoneWall");
        Mk("M_WellStone", "T_WellStone");
        Mk("M_RoofShingles", "T_RoofShingles");
        Mk("M_RoofMetal", "T_RoofMetal");
        Mk("M_Door", "T_Door", affine: 0.4f);
        Mk("M_WindowDark", "T_WindowDark", affine: 0.3f);
        Mk("M_WindowLit", "T_WindowLit", affine: 0.3f, emission: 1.15f);
        Mk("M_WindowBoarded", "T_WindowBoarded", affine: 0.3f);
        Mk("M_Bark", "T_Bark");
        Mk("M_Pine", "T_Pine", color: new Color(0.85f, 0.95f, 0.9f));
        Mk("M_GrassTuft", "T_GrassTuft", affine: 0.2f, alphaClip: true, twoSided: true);
        Mk("M_DeadBranches", "T_DeadBranches", affine: 0.1f, alphaClip: true, twoSided: true);
        Mk("M_CarPaint", "T_CarPaint");
        Mk("M_MetalRust", "T_MetalRust");
        Mk("M_Paper", "T_Paper", affine: 0.2f, decal: true, snap: 0f);
        Mk("M_DiaryPaper", "T_DiaryPage", affine: 0.0f, snap: 0f, emission: 0.12f);
        Mk("M_Notice", "T_Notice", affine: 0.2f, decal: true, snap: 0f);
        Mk("M_PosterMissing", "T_PosterMissing", affine: 0.2f, decal: true, snap: 0f);
        Mk("M_SignPost", "T_SignPost", affine: 0.2f, decal: true, snap: 0f);
        Mk("M_SignVillage", "T_SignVillage", affine: 0.2f, decal: true, snap: 0f);
        Mk("M_DollFace", "T_DollFace", affine: 0.2f);
        Mk("M_DollDress", "T_DollDress");
        Mk("M_FigureFace", "T_FigureFace", affine: 0.2f, emission: 0.25f);
        Mk("M_FigureCloth", "T_FigureCloth");
        Mk("M_LampGlass", "T_LampGlass", emission: 1.6f);
        Mk("M_Black", null, color: new Color(0.06f, 0.06f, 0.07f));
        Mk("M_DarkMetal", "T_MetalRust", color: new Color(0.45f, 0.45f, 0.5f));
        Mk("M_Rope", "T_Bark", color: new Color(0.85f, 0.75f, 0.55f));
        Mk("M_Headlight", null, color: new Color(1f, 0.95f, 0.8f), emission: 1.4f);
        Mk("M_TailLight", null, color: new Color(0.35f, 0.04f, 0.03f), emission: 0.6f);
        Mk("M_KeypadBody", "T_MetalRust", color: new Color(0.35f, 0.36f, 0.38f));
        Mk("M_KeypadButton", null, color: new Color(0.62f, 0.62f, 0.58f));
        Mk("M_KeypadScreen", null, color: new Color(0.05f, 0.09f, 0.06f), emission: 0.6f, snap: 0f);
        Mk("M_Candle", null, color: new Color(0.9f, 0.86f, 0.72f), emission: 0.35f);
        Mk("M_Flame", null, color: new Color(1f, 0.7f, 0.3f), emission: 2f);
        log.AppendLine("materials ok");

        // Sky material
        string skyPath = $"{VP.Mat}/M_NightSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(Shader.Find("PS1/NightSky")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetColor("_ZenithColor", new Color(0.012f, 0.016f, 0.035f));
        sky.SetVector("_MoonDirection", new Vector4(-0.35f, 0.42f, 0.84f, 0));
        sky.SetColor("_MoonColor", new Color(1.1f, 1.08f, 0.95f));
        sky.SetFloat("_MoonSize", 0.011f);
        sky.SetFloat("_MoonHalo", 0.25f);
        sky.SetFloat("_StarDensity", 0.0035f);
        sky.SetFloat("_StarBrightness", 0.32f);
        EditorUtility.SetDirty(sky);

        // ---------- global PS1 presentation
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Rendering/GameView/GameRenderTexture.renderTexture");
        if (rt.width != 320 || rt.height != 180)
        {
            rt.Release(); rt.width = 320; rt.height = 180; EditorUtility.SetDirty(rt);
        }
        var gv = AssetDatabase.LoadAssetAtPath<Material>("Assets/Rendering/GameView/GameViewMaterial.mat");
        gv.shader = Shader.Find("PS1/GameView");
        gv.SetFloat("_ColorLevels", 32);
        gv.SetFloat("_DitherStrength", 1f);
        gv.SetFloat("_Brightness", 1.0f);
        gv.SetFloat("_Contrast", 1.05f);
        gv.SetFloat("_Saturation", 0.95f);
        gv.SetColor("_ShadowTint", new Color(0.02f, 0.05f, 0.1f, 1f));
        gv.SetFloat("_Scanlines", 0.12f);
        EditorUtility.SetDirty(gv);
        log.AppendLine("game view material -> PS1/GameView, RT 320x180");

        var urp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        urp.maxAdditionalLightsCount = 8;
        EditorUtility.SetDirty(urp);
        var rd = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        rd.renderingMode = UnityEngine.Rendering.Universal.RenderingMode.Forward;
        foreach (var f in rd.rendererFeatures)
            if (f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) { f.SetActive(false); EditorUtility.SetDirty(f); }
        EditorUtility.SetDirty(rd);
        log.AppendLine("URP: Forward, 8 lights/object, SSAO off");

        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
