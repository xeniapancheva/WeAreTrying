
public static class Step5
{
    public static string Run()
    {
        var log = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single);
        Transform mech = scene.GetRootGameObjects().First(r => r.name == "--- MECHANICS ---").transform;

        // ---------- NavMesh for the pursuer (physics colliders on the Physical layer only)
        var navGo = mech.Find("NavMesh") != null ? mech.Find("NavMesh").gameObject : G.Go("NavMesh", mech, Vector3.zero);
        var surface = navGo.GetComponent<Unity.AI.Navigation.NavMeshSurface>(); if (surface == null) surface = navGo.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
        surface.collectObjects = Unity.AI.Navigation.CollectObjects.All;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = 1 << LayerMask.NameToLayer("Physical");
        surface.agentTypeID = 0;
        surface.RemoveData();
        surface.BuildNavMesh();
        VP.EnsureFolder("Assets/Scenes/Village");
        string navPath = "Assets/Scenes/Village/NavMesh-Village.asset";
        if (AssetDatabase.LoadAssetAtPath<Object>(navPath) != null) AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
        EditorUtility.SetDirty(surface);
        var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
        log.AppendLine("navmesh verts=" + tri.vertices.Length);
        // sanity: path from killer spawn to the car
        var path = new UnityEngine.AI.NavMeshPath();
        UnityEngine.AI.NavMesh.SamplePosition(new Vector3(-4.5f, 0, 28.5f), out var a, 2f, -1);
        UnityEngine.AI.NavMesh.SamplePosition(new Vector3(0.5f, 0, -45f), out var b, 2f, -1);
        UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, -1, path);
        log.AppendLine("path killer->car: " + path.status + " corners=" + path.corners.Length);
        UnityEngine.AI.NavMesh.SamplePosition(new Vector3(0, 0, -3f), out var c, 2f, -1);
        UnityEngine.AI.NavMesh.CalculatePath(a.position, c.position, -1, path);
        log.AppendLine("path killer->well: " + path.status);

        // ---------- lighting: realtime only, but generate environment (ambient probe) data
        string lsPath = "Assets/Scenes/Village/VillageLightingSettings.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
        if (ls == null) { ls = new LightingSettings { name = "VillageLightingSettings" }; AssetDatabase.CreateAsset(ls, lsPath); }
        ls.bakedGI = false; ls.realtimeGI = false;
        Lightmapping.lightingSettings = ls;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        bool baked = Lightmapping.Bake();
        log.AppendLine("lighting bake: " + baked);
        EditorSceneManager.SaveScene(scene);

        // ---------- build settings: MainMenu, Village, then the original demo scenes
        var list = EditorBuildSettings.scenes.Where(s => s.path != VP.ScenePath).ToList();
        int menu = list.FindIndex(s => s.path.EndsWith("MainMenu.unity"));
        list.Insert(menu + 1, new EditorBuildSettingsScene(VP.ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
        log.AppendLine("build scenes: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))));
        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
