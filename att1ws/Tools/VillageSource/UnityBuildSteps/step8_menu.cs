
public static class Step8
{
    // Renders the main-menu key art from the Village scene (the Drowned waiting behind the gate). Scene is not saved.
    public static string RenderKeyArt()
    {
        var scene = EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single);
        var temp = new List<GameObject>();
        var app = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/Apparition.prefab"));
        app.transform.position = new Vector3(2.45f, 0.05f, -24.6f); app.transform.rotation = Quaternion.Euler(0, 198, 0);
        temp.Add(app);
        var l = G.PointLight("KeyArtCold", null, new Vector3(2.1f, 2.1f, -25.7f), new Color(0.55f, 0.66f, 1f), 1.6f, 3.8f);
        temp.Add(l.gameObject);
        Shader.SetGlobalVector("_PS1_SnapResolution", new Vector4(640, 360, 0, 0));
        var camGo = new GameObject("__KeyArtCam"); temp.Add(camGo);
        var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        cam.fieldOfView = 46; cam.nearClipPlane = 0.08f; cam.farClipPlane = 70f;
        camGo.transform.position = new Vector3(0.3f, 1.5f, -31.0f); camGo.transform.rotation = Quaternion.Euler(-3f, 0f, 0);
        var rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point };
        cam.targetTexture = rt; cam.aspect = 320f / 180f;
        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
        RenderTexture.active = rt;
        var tex = new Texture2D(320, 180, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tex.Apply();
        RenderTexture.active = null;
        string path = @"C:\Users\Zimen\AppData\Local\Temp\claude\b8f3cf62bc42ad02\8b13178e-2cf4-42f4-89ed-c02b62cd1497\scratchpad\keyart_raw.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        foreach (var g in temp) Object.DestroyImmediate(g);
        rt.Release();
        EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single); // discard the temporary objects
        return "saved " + path;
    }

    static void RemoveLanguageRow(Transform content)
    {
        foreach (var n in new[] { "Language", "LanguageDropdown" }) { var t = content.Find(n); if (t) t.gameObject.SetActive(false); }
        foreach (RectTransform row in content)
            if (row.gameObject.activeSelf) row.anchoredPosition = new Vector2(row.anchoredPosition.x, (row.anchoredPosition.y + 70f) * 0.86f);
        var crt = (RectTransform)content; crt.sizeDelta = new Vector2(crt.sizeDelta.x, 290f * 0.86f + 6f);
        var panel = (RectTransform)content.parent.parent; panel.sizeDelta = new Vector2(panel.sizeDelta.x, 270f);
    }

    public static string SetupMenu()
    {
        var log = new StringBuilder();
        string bgPath = $"{VP.Tex}/T_MenuBackground.png";
        AssetDatabase.ImportAsset(bgPath, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(bgPath);
        ti.textureType = TextureImporterType.Default; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None; ti.maxTextureSize = 2048;
        ti.SaveAndReimport();
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var canvas = scene.GetRootGameObjects().First(r => r.name == "Canvas").transform;
        var font = canvas.Find("StartScreen/Start/Start").GetComponent<TMPro.TextMeshProUGUI>().font;

        // full-screen key art behind everything
        var old = canvas.Find("KeyArt"); if (old) Object.DestroyImmediate(old.gameObject);
        var art = new GameObject("KeyArt", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.RawImage), typeof(UnityEngine.UI.AspectRatioFitter));
        art.transform.SetParent(canvas, false); art.transform.SetAsFirstSibling();
        var ri = art.GetComponent<UnityEngine.UI.RawImage>(); ri.texture = bg; ri.raycastTarget = false; ri.color = new Color(0.92f, 0.92f, 0.92f);
        var arf = art.GetComponent<UnityEngine.UI.AspectRatioFitter>(); arf.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent; arf.aspectRatio = 16f / 9f;
        var art_rt = (RectTransform)art.transform; art_rt.anchorMin = Vector2.zero; art_rt.anchorMax = Vector2.one; art_rt.sizeDelta = Vector2.zero;

        // title + tagline on the start screen
        var start = canvas.Find("StartScreen");
        foreach (var n in new[] { "Title", "Tagline" }) { var t = start.Find(n); if (t) Object.DestroyImmediate(t.gameObject); }
        TMPro.TextMeshProUGUI Label(string name, string text, float y, float size, Color c, float spacing, TMPro.FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(start, false); go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = new Vector2(0, y); rt.sizeDelta = new Vector2(760, size * 1.4f);
            var t = go.GetComponent<TMPro.TextMeshProUGUI>(); t.font = font; t.text = text; t.fontSize = size; t.color = c; t.characterSpacing = spacing;
            t.alignment = TMPro.TextAlignmentOptions.Center; t.fontStyle = style; t.raycastTarget = false; t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            return t;
        }
        Label("Tagline", "Some places remember you.", 76f, 19f, new Color(0.72f, 0.16f, 0.13f), 4f, TMPro.FontStyles.Italic);
        var title = Label("Title", "ASHGROVE", 134f, 82f, new Color(0.88f, 0.85f, 0.8f), 18f, TMPro.FontStyles.Normal);
        title.outlineWidth = 0.12f; title.outlineColor = new Color32(10, 6, 6, 255);

        RemoveLanguageRow(canvas.Find("OptionScreen/OptionsPanel/Viewport/Content"));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("main menu updated");
        EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single);
        return log.ToString();
    }
}
