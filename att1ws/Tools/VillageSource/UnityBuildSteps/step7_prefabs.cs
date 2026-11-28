
public static class Step7
{
    const string ModelChar = "Assets/Models/Village/Characters";
    const string ModelProps = "Assets/Models/Village/Props";

    static GameObject Wrap(string prefabName, string fbx, float scale, float yRot, Vector3 offset, int layer)
    {
        var root = new GameObject(prefabName);
        root.layer = layer;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), root.transform);
        model.name = "Model";
        model.transform.localPosition = model.transform.localPosition + offset; // keep the FBX root's own pivot offset
        model.transform.localRotation = Quaternion.Euler(0, yRot, 0) * model.transform.localRotation;
        model.transform.localScale = model.transform.localScale * scale;
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = true; }
        }
        return root;
    }

    static void Save(GameObject go, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(go, $"{VP.Pfb}/{name}.prefab");
        Object.DestroyImmediate(go);
    }

    // Re-maps an imported mesh (front = -Z, up = +Y, width = +X in the model's world space) into the local space of a
    // non-uniformly scaled unit-cube object whose front is +X, up +Y, width +Z, normalising the given real-world size to 1.
    static Mesh Compensated(GameObject fbxInstance, Vector3 realSize, string assetName)
    {
        var mf = fbxInstance.GetComponentInChildren<MeshFilter>();
        var src = mf.sharedMesh; var m2w = mf.transform.localToWorldMatrix;
        var verts = src.vertices; var norms = src.normals;
        var nv = new Vector3[verts.Length]; var nn = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 w = m2w.MultiplyPoint3x4(verts[i]);
            Vector3 l = new Vector3(-w.z / realSize.z, w.y / realSize.y, w.x / realSize.x);
            nv[i] = l;
            Vector3 n = m2w.MultiplyVector(norms[i]);
            Vector3 ln = new Vector3(-n.z * realSize.z, n.y * realSize.y, n.x * realSize.x); // inverse-transpose of the scale
            nn[i] = ln.normalized;
        }
        var mesh = new Mesh { name = assetName };
        mesh.vertices = nv; mesh.normals = nn; mesh.uv = src.uv;
        mesh.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
        mesh.RecalculateBounds();
        VP.EnsureFolder(ModelProps + "/Generated");
        string path = $"{ModelProps}/Generated/{assetName}.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static string Run()
    {
        var log = new StringBuilder();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        int def = LayerMask.NameToLayer("Default"), phys = LayerMask.NameToLayer("Physical");

        // the drowned: idle by default (the pursuer swaps in the Chase controller)
        var app = Wrap("Apparition", $"{ModelChar}/Drowned.fbx", 1.08f, 180f, Vector3.zero, def);
        var anim = app.GetComponentInChildren<Animator>();
        if (anim == null) anim = app.transform.Find("Model").gameObject.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{ModelChar}/Drowned_Idle.controller");
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; anim.applyRootMotion = false;
        var head = app.GetComponentsInChildren<Transform>().First(t => t.name == "head");
        log.AppendLine("apparition head bone at " + head.position + " avatar=" + (anim.avatar ? anim.avatar.name : "none"));
        Save(app, "Apparition");

        Save(Wrap("DollModel", $"{ModelProps}/Doll.fbx", 1f, 180f, Vector3.zero, phys), "DollModel");
        Save(Wrap("KeyModel", $"{ModelProps}/Key.fbx", 1.5f, 0f, Vector3.zero, phys), "KeyModel");
        Save(Wrap("TelephoneModel", $"{ModelProps}/Telephone.fbx", 1.05f, 180f, Vector3.zero, phys), "TelephoneModel");

        var kp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelProps}/KeypadBody.fbx"));
        var panel = Compensated(kp, new Vector3(0.3f, 0.5f, 0.03f), "Keypad_Panel");
        Object.DestroyImmediate(kp);
        var kc = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelProps}/KeyCap.fbx"));
        var cap = Compensated(kc, new Vector3(0.056f, 0.056f, 0.014f), "Keypad_Cap");
        Object.DestroyImmediate(kc);
        log.AppendLine($"keypad panel bounds {panel.bounds} cap bounds {cap.bounds}");
        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
