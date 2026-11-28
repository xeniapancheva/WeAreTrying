
public static class Step6
{
    const string TexM = "Assets/Textures/Village/Models";
    const string MatM = "Assets/Materials/Village/Models";
    const string ModelChar = "Assets/Models/Village/Characters";
    const string ModelProps = "Assets/Models/Village/Props";

    static Material Mat(string name, string tex, float emission = 0f, bool alphaClip = false, bool twoSided = false, float affine = 0.25f, float cutoff = 0.45f, Color? tint = null)
    {
        VP.EnsureFolder(MatM);
        string path = $"{MatM}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("PS1/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("PS1/Lit");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexM}/{tex}.png"));
        m.SetColor("_BaseColor", tint ?? Color.white);
        m.SetFloat("_AffineStrength", affine);
        m.SetFloat("_SnapStrength", 0.35f);
        m.SetFloat("_VertexColorStrength", 0f);
        m.SetFloat("_LightClamp", 2f);
        var e = Color.white * emission; e.a = 1; m.SetColor("_EmissionColor", e);
        m.SetFloat("_AlphaClip", alphaClip ? 1 : 0); m.SetFloat("_Cutoff", cutoff);
        if (alphaClip) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", twoSided ? 0 : 2);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Remap(string fbx, Dictionary<string, Material> map, bool anim)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
        mi.isReadable = true; mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.importNormals = ModelImporterNormals.Import; mi.importCameras = false; mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (var kv in map) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        if (anim)
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = true; c.loopPose = false;
                c.name = c.takeName.Contains("Chase") ? "Chase" : (c.takeName.Contains("Idle") ? "Idle" : c.takeName);
            }
            mi.clipAnimations = clips;
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false;
        }
        mi.SaveAndReimport();
    }

    public static string Run()
    {
        var log = new StringBuilder();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // ---------- textures
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexM }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string n = System.IO.Path.GetFileNameWithoutExtension(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool alpha = n.Contains("Hair");
            bool clamp = n.Contains("Face") || n.Contains("Eye") || n.Contains("Tag");
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true;
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true;
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha; ti.mipMapsPreserveCoverage = alpha; ti.alphaTestReferenceValue = 0.45f;
            ti.maxTextureSize = 1024; ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
        }
        log.AppendLine("textures ok");

        // ---------- materials
        var dBody = Mat("M_Drowned_Body", "T_Drowned_Body", 0.05f, twoSided: true);
        var dFace = Mat("M_Drowned_Face", "T_Drowned_Face", 0.22f);
        var dEyes = Mat("M_Drowned_Eyes", "T_Drowned_Eye", 0.9f);
        var dHair = Mat("M_Drowned_Hair", "T_Drowned_Hair", 0.0f, alphaClip: true, twoSided: true, affine: 0.1f);
        var oBody = Mat("M_Doll_Body", "T_Doll_Body", 0.03f, twoSided: true);
        var oFace = Mat("M_Doll_Face", "T_Doll_Face", 0.08f);
        var oEyes = Mat("M_Doll_Eyes", "T_Doll_Eye", 0.35f);
        var oHair = Mat("M_Doll_Hair", "T_Doll_Hair", 0.0f, alphaClip: true, twoSided: true, affine: 0.1f);
        var key = Mat("M_KeyBrass", "T_Key", 0.25f);
        var tag = Mat("M_KeyTag", "T_KeyTag", 0.05f, twoSided: true);
        var phone = Mat("M_Telephone", "T_Telephone", 0.0f);
        var kpBody = Mat("M_KeypadPanel", "T_KeypadBody", 0.0f);
        var kpCap = Mat("M_KeypadCap", "T_KeyCap", 0.0f);
        AssetDatabase.SaveAssets();

        Remap($"{ModelChar}/Drowned.fbx", new Dictionary<string, Material> { { "Skin", dBody }, { "Dress", dBody }, { "HairCap", dBody }, { "Face", dFace }, { "Eyes", dEyes }, { "HairCards", dHair } }, true);
        Remap($"{ModelProps}/Doll.fbx", new Dictionary<string, Material> { { "Porcelain", oBody }, { "DollDress", oBody }, { "Lace", oBody }, { "DollHair", oBody }, { "Ribbon", oBody }, { "Stocking", oBody }, { "Shoe", oBody }, { "Face", oFace }, { "Eyes", oEyes }, { "HairCards", oHair } }, false);
        Remap($"{ModelProps}/Key.fbx", new Dictionary<string, Material> { { "Brass", key }, { "String", key }, { "Tag", tag } }, false);
        Remap($"{ModelProps}/Telephone.fbx", new Dictionary<string, Material> { { "Bakelite", phone }, { "Chrome", phone }, { "Label", phone } }, false);
        Remap($"{ModelProps}/KeypadBody.fbx", new Dictionary<string, Material> { { "Paint", kpBody }, { "Steel", kpBody }, { "Rubber", kpBody } }, false);
        Remap($"{ModelProps}/KeyCap.fbx", new Dictionary<string, Material> { { "KeyCap", kpCap } }, false);
        log.AppendLine("models imported");

        // ---------- animator controllers
        var clips = AssetDatabase.LoadAllAssetsAtPath($"{ModelChar}/Drowned.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        log.AppendLine("clips: " + string.Join(", ", clips.Select(c => c.name + "(" + c.length.ToString("0.00") + "s loop=" + c.isLooping + ")")));
        foreach (var cn in new[] { "Idle", "Chase" })
        {
            var clip = clips.FirstOrDefault(c => c.name == cn);
            if (clip == null) { log.AppendLine("MISSING CLIP " + cn); continue; }
            string cp = $"{ModelChar}/Drowned_{cn}.controller";
            if (AssetDatabase.LoadAssetAtPath<Object>(cp) != null) AssetDatabase.DeleteAsset(cp);
            UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(cp, clip);
        }

        // ---------- orientation probe
        foreach (var path in new[] { $"{ModelChar}/Drowned.fbx", $"{ModelProps}/Doll.fbx", $"{ModelProps}/Telephone.fbx", $"{ModelProps}/Key.fbx", $"{ModelProps}/KeypadBody.fbx", $"{ModelProps}/KeyCap.fbx" })
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                log.Append($"{System.IO.Path.GetFileName(path)} bounds c={b.center} s={b.size} rot={go.transform.rotation.eulerAngles}");
                foreach (var r in rs)
                {
                    var mf = r.GetComponent<MeshFilter>(); var smr = r as SkinnedMeshRenderer;
                    var mesh = mf ? mf.sharedMesh : smr ? smr.sharedMesh : null;
                    if (mesh == null) continue;
                    log.Append($" | {r.name} tris={mesh.triangles.Length / 3} subs={mesh.subMeshCount} mats=[{string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null"))}]");
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)];
                        if (mat != null && (mat.name.Contains("Eyes") || mat.name.Contains("Face") || mat.name.Contains("Tag")))
                        {
                            var sm = mesh.GetSubMesh(s);
                            log.Append($" [{mat.name} localCenter={sm.bounds.center} ]");
                            if (r.transform != null) log.Append($" worldCenter={r.transform.TransformPoint(sm.bounds.center)}");
                        }
                    }
                }
                var head = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "head");
                if (head) log.Append($" headBone={head.position}");
                log.AppendLine();
            }
            finally { Object.DestroyImmediate(go); }
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
