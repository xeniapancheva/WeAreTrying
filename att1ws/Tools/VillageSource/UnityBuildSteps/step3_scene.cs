
public class Opening
{
    public int wall; public float offset, width, height, sill; public string kind; public string name;
    public Opening(int wall, float offset, string kind, float width = 1.0f, float height = 0.95f, float sill = 0.95f, string name = null)
    { this.wall = wall; this.offset = offset; this.kind = kind; this.width = width; this.height = height; this.sill = sill; this.name = name; }
}

public static class Step3
{
    static StringBuilder log = new StringBuilder();
    public static Transform SYS, PLAYER, ENV, MECH, LIGHT, LitWindows, DarkWindows;
    static UnityEngine.Audio.AudioMixerGroup effects;

    // ------------------------------------------------------------------ layout helpers
    public static readonly Vector3[] RoadPts = { new Vector3(1.8f, 0, -70), new Vector3(0.8f, 0, -55), new Vector3(-0.6f, 0, -42), new Vector3(0.3f, 0, -30), new Vector3(0, 0, -19) };

    public static float RoadX(float z)
    {
        if (z <= RoadPts[0].z) return RoadPts[0].x;
        for (int i = 0; i < RoadPts.Length - 1; i++)
            if (z <= RoadPts[i + 1].z) return Mathf.Lerp(RoadPts[i].x, RoadPts[i + 1].x, Mathf.InverseLerp(RoadPts[i].z, RoadPts[i + 1].z, z));
        return 0;
    }

    public static float Height(float x, float z)
    {
        float dx = Mathf.Max(0, Mathf.Max(-26 - x, x - 26)), dz = Mathf.Max(0, Mathf.Max(-24 - z, z - 34));
        float dv = Mathf.Sqrt(dx * dx + dz * dz);
        float dr = z > -20 ? 1e9f : Mathf.Max(0, Mathf.Abs(x - RoadX(z)) - 7f);
        float mask = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(dv, dr) / 10f));
        float n = Mathf.PerlinNoise(x * 0.06f + 10f, z * 0.06f + 3f) * 3.2f + Mathf.PerlinNoise(x * 0.21f, z * 0.21f) * 0.6f;
        float far = Mathf.Clamp01((new Vector2(x, z * 0.8f).magnitude - 44f) / 12f);
        return mask * n + far * 4f;
    }

    static readonly List<Rect> blocked = new List<Rect>();
    static readonly List<Vector4> blockedDisc = new List<Vector4>(); // x,z,r
    static readonly List<Vector3[]> pathSegs = new List<Vector3[]>();

    static bool IsFree(float x, float z, float pad)
    {
        foreach (var r in blocked) if (x > r.xMin - pad && x < r.xMax + pad && z > r.yMin - pad && z < r.yMax + pad) return false;
        foreach (var d in blockedDisc) if (new Vector2(x - d.x, z - d.y).magnitude < d.z + pad) return false;
        if (z < -19 && Mathf.Abs(x - RoadX(z)) < 3.2f + pad) return false;
        foreach (var s in pathSegs)
        {
            Vector3 p = new Vector3(x, 0, z), a = s[0], b = s[1];
            Vector3 ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            if (Vector3.Distance(p, a + ab * t) < 1.4f + pad) return false;
        }
        return true;
    }

    static GameObject Prefab(string name, Transform parent, Vector3 pos, float yRot, float scale = 1f)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/{name}.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
        go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, yRot, 0); go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static MB NewMB(float seg = 1f) => new MB { MaxSeg = seg };

    // ------------------------------------------------------------------ entry
    public static string Run()
    {
        log.Clear(); blocked.Clear(); blockedDisc.Clear(); pathSegs.Clear();
        var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Sounds/GameAudioMixer.mixer");
        effects = mixer.FindMatchingGroups("Effects")[0];
        G.Effects = effects;

        // fresh copy of the template scene
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(VP.ScenePath) != null) AssetDatabase.DeleteAsset(VP.ScenePath);
        if (AssetDatabase.IsValidFolder("Assets/Scenes/Village")) AssetDatabase.DeleteAsset("Assets/Scenes/Village");
        AssetDatabase.CopyAsset("Assets/Scenes/SampleScene.unity", VP.ScenePath);
        var scene = EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single);

        GameObject settings = null, canvas = null, player = null, env = null;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == "Settings") settings = r;
            else if (r.name == "Canvas") canvas = r;
            else if (r.name == "Player") player = r;
            else if (r.name == "Environment") env = r;
            else Object.DestroyImmediate(r);
        }
        var keypad = env.transform.Find("Keypad"); var note = env.transform.Find("Note");

        // hierarchy
        SYS = G.Go("--- SYSTEMS ---", null, Vector3.zero).transform;
        PLAYER = G.Go("--- PLAYER & CAMERA ---", null, Vector3.zero).transform;
        LIGHT = G.Go("--- LIGHTING ---", null, Vector3.zero).transform;
        ENV = G.Go("--- ENVIRONMENT ---", null, Vector3.zero).transform;
        MECH = G.Go("--- MECHANICS ---", null, Vector3.zero).transform;
        var mainCam = settings.transform.Find("MainCamera");
        var moon = settings.transform.Find("Directional Light");
        foreach (var n in new[] { "MainManager", "EventSystem", "GlobalVolume" }) settings.transform.Find(n).SetParent(SYS, true);
        mainCam.SetParent(PLAYER, true); player.transform.SetParent(PLAYER, true);
        moon.SetParent(LIGHT, true); moon.name = "Moon";
        keypad.SetParent(MECH, true); note.SetParent(MECH, true); note.name = "Diary";
        Object.DestroyImmediate(settings); Object.DestroyImmediate(env);
        canvas.transform.SetAsLastSibling();

        var ps1 = G.Go("PS1Settings", SYS, Vector3.zero).AddComponent<PS1Settings>();
        VP.SetField(ps1, "gameRenderTexture", AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Rendering/GameView/GameRenderTexture.renderTexture"));
        VP.SetField(ps1, "snapPrecision", 2f);

        // player camera: remove the stray full-screen Camera on the Cinemachine camera
        var pcam = player.transform.Find("PlayerCamera");
        var uacd = pcam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); if (uacd) Object.DestroyImmediate(uacd);
        var stray = pcam.GetComponent<Camera>(); if (stray) Object.DestroyImmediate(stray);
        var vcam = pcam.GetComponent<Unity.Cinemachine.CinemachineCamera>();
        var lens = vcam.Lens; lens.FarClipPlane = 70f; lens.NearClipPlane = 0.08f; vcam.Lens = lens;
        player.transform.position = new Vector3(0.4f, 0.06f, -47.5f); player.transform.rotation = Quaternion.identity;
        var pt = pcam.GetComponent<Unity.Cinemachine.CinemachinePanTilt>();
        var pan = pt.PanAxis; pan.Value = 2f; pt.PanAxis = pan; var tilt = pt.TiltAxis; tilt.Value = 4f; pt.TiltAxis = tilt;
        mainCam.GetComponent<Camera>().farClipPlane = 70f;
        log.AppendLine("PlayerHold active=" + mainCam.Find("PlayerHold").gameObject.activeSelf);

        // ------------------------------------------------------------- lighting & atmosphere
        var ml = moon.GetComponent<Light>();
        ml.color = new Color(0.52f, 0.6f, 0.86f); ml.intensity = 0.62f; ml.shadows = LightShadows.None;
        moon.rotation = Quaternion.LookRotation(-new Vector3(-0.35f, 0.42f, 0.84f).normalized);
        RenderSettings.skybox = VP.M("M_NightSky");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.21f);
        RenderSettings.ambientEquatorColor = new Color(0.095f, 0.1f, 0.12f);
        RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.035f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.058f, 0.064f, 0.08f);
        RenderSettings.fogStartDistance = 5f; RenderSettings.fogEndDistance = 34f;
        RenderSettings.sun = ml;
        LitWindows = G.Go("LitWindows", LIGHT, Vector3.zero).transform;
        DarkWindows = G.Go("DarkWindowsAfterChase", LIGHT, Vector3.zero).transform;

        // ------------------------------------------------------------- environment
        BuildGroundAndPaths();
        BuildHouses();
        BuildWell();
        BuildNoticeBoard();
        BuildCar();
        BuildFences();
        BuildProps();
        BuildTrees();
        BuildGrass();
        BuildBoundaries();

        DarkWindows.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        log.AppendLine("scene saved");
        return log.ToString();
    }

    // ------------------------------------------------------------------ ground
    static void BuildGroundAndPaths()
    {
        var groundRoot = G.Go("Ground", ENV, Vector3.zero).transform;
        float size = 16f;
        int count = 0;
        for (float x0 = -56; x0 < 56; x0 += size)
            for (float z0 = -80; z0 < 56; z0 += size)
            {
                var mb = NewMB();
                mb.ColorFn = (p, n) =>
                {
                    float v = 0.78f + 0.32f * Mathf.PerlinNoise(p.x * 0.23f + 5, p.z * 0.23f + 9) - 0.08f * Mathf.PerlinNoise(p.x * 0.9f, p.z * 0.9f);
                    return new Color(v, v * 1.02f, v * 0.98f);
                };
                mb.Terrain(VP.M("M_Grass"), x0, z0, x0 + size, z0 + size, 1f, Height, 3f);
                G.MeshObj($"Ground_{(int)x0}_{(int)z0}", groundRoot, mb, $"Ground_{(int)x0}_{(int)z0}", true, "Physical", "Grass");
                count++;
            }
        log.AppendLine("ground chunks " + count);

        // gravel road (chunked)
        var roads = G.Go("Roads", ENV, Vector3.zero).transform;
        var pts = new List<Vector3>();
        for (float z = RoadPts[0].z; z <= RoadPts[RoadPts.Length - 1].z + 0.01f; z += 1f) pts.Add(new Vector3(RoadX(z), 0, z));
        int seg = 0;
        for (int i = 0; i < pts.Count - 1; i += 12)
        {
            var part = pts.GetRange(i, Mathf.Min(13, pts.Count - i));
            if (part.Count < 2) break;
            var mb = NewMB(); mb.ColorFn = (p, n) => { float v = 0.85f + 0.2f * Mathf.PerlinNoise(p.x * 0.5f, p.z * 0.5f); return new Color(v, v, v); };
            mb.Ribbon(VP.M("M_Gravel"), part, 4.2f, 0.04f, 2f, 3, 1f);
            G.MeshObj($"Road_{seg}", roads, mb, $"Road_{seg}", true, "Physical", "Gravel");
            seg++;
        }

        // dirt paths in the village
        var paths = new List<Vector3[]>
        {
            new[] { new Vector3(0.1f, 0, -19.25f), new Vector3(0.4f, 0, -14), new Vector3(0, 0, -6.5f) },
            new[] { new Vector3(-6.5f, 0, 0.6f), new Vector3(-9.2f, 0, 1f) },
            new[] { new Vector3(6.5f, 0, 0.6f), new Vector3(9.6f, 0, 1f) },
            new[] { new Vector3(0.6f, 0, 6.6f), new Vector3(0.9f, 0, 10f), new Vector3(0.5f, 0, 14.8f) },
            new[] { new Vector3(4.6f, 0, 5.2f), new Vector3(6.2f, 0, 9f), new Vector3(6.25f, 0, 24.6f) },
            new[] { new Vector3(-4.8f, 0, 5f), new Vector3(-8f, 0, 10f), new Vector3(-11f, 0, 14.8f) },
        };
        int pi = 0;
        foreach (var path in paths)
        {
            var mb = NewMB(); mb.ColorFn = (p, n) => { float v = 0.8f + 0.25f * Mathf.PerlinNoise(p.x * 0.4f, p.z * 0.4f); return new Color(v, v, v); };
            mb.Ribbon(VP.M("M_DirtPath"), path.ToList(), pi == 4 ? 1.4f : 2.3f, 0.05f, 2f, 2, 1f);
            // stop at the cobbled square's rim instead of running under it (coplanar overlap flickers with vertex snapping)
            for (int vi = 0; vi < mb.V.Count; vi++)
            {
                var v = mb.V[vi]; var r = new Vector2(v.x, v.z);
                if (r.magnitude < 7.62f) { r = r.normalized * 7.62f; mb.V[vi] = new Vector3(r.x, v.y, r.y); }
            }
            G.MeshObj($"Path_{pi}", roads, mb, $"Path_{pi}", true, "Physical", "DirtyGround");
            for (int k = 0; k < path.Length - 1; k++) pathSegs.Add(new[] { path[k], path[k + 1] });
            pi++;
        }

        // cobbled square
        {
            var mb = NewMB();
            mb.ColorFn = (p, n) => { float v = 0.7f + 0.35f * Mathf.PerlinNoise(p.x * 0.35f + 3, p.z * 0.35f); return new Color(v, v, v); };
            float y = 0.07f;
            for (int ring = 0; ring < 7; ring++)
                mb.Ring(VP.M("M_Cobble"), new Vector3(0, y, 0), ring * 1.1f + 0.001f, (ring + 1) * 1.1f, 28, 2.4f);
            G.MeshObj("Square", roads, mb, "Square", true, "Physical", "Rock");
            blockedDisc.Add(new Vector4(0, 0, 7.8f, 0));
        }

        // muddy back yard
        {
            var mb = NewMB(); mb.ColorFn = (p, n) => { float v = 0.7f + 0.3f * Mathf.PerlinNoise(p.x * 0.3f, p.z * 0.3f); return new Color(v, v, v); };
            mb.Terrain(VP.M("M_Mud"), 7.1f, 11.1f, 23.9f, 31.9f, 1f, (x, z) => 0.05f, 2.5f);
            G.MeshObj("Yard_Mud", roads, mb, "Yard_Mud", true, "Physical", "Mud");
            blocked.Add(Rect.MinMaxRect(7, 11, 24, 32));
        }

        // duckboards across the mud: alley gap -> shed door (real 3D slats, nothing coplanar with the mud)
        {
            var mb = NewMB(); mb.ColorFn = (p, n) => { float v = 0.72f + 0.3f * Mathf.PerlinNoise(p.x * 1.7f, p.z * 1.7f); return new Color(v, v * 0.97f, v * 0.93f); };
            var route = new[] { new Vector3(7.5f, 0, 24.35f), new Vector3(10.1f, 0, 23.85f), new Vector3(13.65f, 0, 22.05f) };
            var rnd = new System.Random(4242); float Rn() => (float)rnd.NextDouble() * 2f - 1f;
            for (int k = 0; k < route.Length - 1; k++)
            {
                Vector3 a = route[k], b = route[k + 1]; float len = Vector3.Distance(a, b); int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.25f));
                for (int i = 0; i < n; i++)
                {
                    Vector3 c = Vector3.Lerp(a, b, (i + 0.5f) / n); float secLen = len / n - 0.08f;
                    var rot = Quaternion.LookRotation(b - a) * Quaternion.Euler(Rn() * 1.5f, Rn() * 5f, Rn() * 2f);
                    Vector3 P(float x, float y, float z) => c + rot * new Vector3(x, y, z);
                    foreach (float rx in new[] { -0.26f, 0.26f })
                        mb.Box(VP.M("M_WoodDark"), P(rx, 0.075f + 0.01f * Rn(), 0), new Vector3(0.07f, 0.05f, secLen), 1f, rot);
                    int slats = Mathf.Max(4, Mathf.RoundToInt(secLen / 0.19f));
                    for (int s2 = 0; s2 < slats; s2++)
                    {
                        if (rnd.NextDouble() < 0.06) continue; // a missing slat here and there
                        float z = -secLen / 2 + (s2 + 0.5f) * secLen / slats;
                        var srot = rot * Quaternion.Euler(0, Rn() * 3f, Rn() * 1.5f);
                        mb.Box(VP.M("M_PlanksWall"), P(Rn() * 0.03f, 0.117f, z), new Vector3(0.74f + 0.05f * Rn(), 0.032f, 0.13f), 1f, srot);
                    }
                }
            }
            G.MeshObj("Yard_Duckboards", roads, mb, "Yard_Duckboards", false, "Default");
        }

        // fallen leaves under dead trees
        foreach (var c in new[] { new Vector3(-7, 0, -12), new Vector3(9, 0, -13), new Vector3(-19.5f, 0, 9), new Vector3(-4, 0, 27), new Vector3(17.5f, 0, -10) })
        {
            var mb = NewMB();
            mb.Ring(VP.M("M_Leaves"), new Vector3(c.x, 0.045f, c.z), 0.01f, 3f, 14, 2f);
            G.MeshObj($"Leaves_{(int)c.x}_{(int)c.z}", roads, mb, $"Leaves_{(int)c.x}_{(int)c.z}", true, "Physical", "Leaves");
        }
    }

    // ------------------------------------------------------------------ houses
    public class HouseResult { public GameObject root; public Dictionary<string, Transform> parts = new Dictionary<string, Transform>(); }

    static void WallSegs(MB mb, Material m, Vector3 start, Vector3 dir, Vector3 inward, float length, float t, float y0, float y1, List<Vector4> holes, float tile)
    {
        var bps = new SortedSet<float> { 0, length };
        foreach (var h in holes) { bps.Add(Mathf.Clamp(h.x, 0, length)); bps.Add(Mathf.Clamp(h.y, 0, length)); }
        var list = bps.ToList();
        var rot = Quaternion.LookRotation(inward, Vector3.up);
        for (int k = 0; k < list.Count - 1; k++)
        {
            float a = list[k], b = list[k + 1];
            if (b - a < 0.001f) continue;
            float mid = (a + b) * 0.5f;
            var spans = new List<Vector2> { new Vector2(y0, y1) };
            foreach (var h in holes)
                if (mid > h.x && mid < h.y)
                {
                    var ns = new List<Vector2>();
                    foreach (var s in spans)
                    {
                        if (h.w <= s.x || h.z >= s.y) { ns.Add(s); continue; }
                        if (h.z > s.x) ns.Add(new Vector2(s.x, h.z));
                        if (h.w < s.y) ns.Add(new Vector2(h.w, s.y));
                    }
                    spans = ns;
                }
            foreach (var s in spans)
            {
                if (s.y - s.x < 0.001f) continue;
                Vector3 c = start + dir * mid + inward * (t * 0.5f) + Vector3.up * ((s.x + s.y) * 0.5f);
                mb.Box(m, c, new Vector3(b - a, s.y - s.x, t), tile, rot, bottom: s.x > 0.01f, top: true);
            }
        }
    }

    public static HouseResult House(string name, Vector3 center, float yRot, float w, float d, float h, float roofH,
        Material wallM, Material roofM, List<Opening> ops, bool chimney = false, bool foundation = true, bool porch = false, Material trimM = null, float wallTile = 2f)
    {
        var res = new HouseResult();
        var root = G.Go(name, ENV.Find("Houses") ?? G.Go("Houses", ENV, Vector3.zero).transform, center, yRot);
        res.root = root;
        trimM = trimM ?? VP.M("M_WoodDark");
        float t = 0.2f;
        var mb = NewMB();
        var walls = new[]
        {
            (start: new Vector3(-w / 2, 0, -d / 2), dir: Vector3.right, inward: Vector3.forward, len: w),
            (start: new Vector3(w / 2, 0, -d / 2 + t), dir: Vector3.forward, inward: Vector3.left, len: d - 2 * t),
            (start: new Vector3(w / 2, 0, d / 2), dir: Vector3.left, inward: Vector3.back, len: w),
            (start: new Vector3(-w / 2, 0, d / 2 - t), dir: Vector3.back, inward: Vector3.right, len: d - 2 * t),
        };
        var holes = new List<Vector4>[4]; var doorHoles = new List<Vector4>[4];
        for (int i = 0; i < 4; i++) { holes[i] = new List<Vector4>(); doorHoles[i] = new List<Vector4>(); }
        foreach (var o in ops)
        {
            var wl = walls[o.wall];
            float uc = wl.len / 2 + o.offset;
            bool isDoor = o.kind.StartsWith("door");
            float v0 = isDoor ? 0f : o.sill, v1 = isDoor ? o.height : o.sill + o.height;
            holes[o.wall].Add(new Vector4(uc - o.width / 2, uc + o.width / 2, v0, v1));
            if (isDoor) doorHoles[o.wall].Add(new Vector4(uc - o.width / 2, uc + o.width / 2, 0, 1));
        }
        for (int i = 0; i < 4; i++)
        {
            var wl = walls[i];
            WallSegs(mb, wallM, wl.start, wl.dir, wl.inward, wl.len, t, 0, h, holes[i], wallTile);
            if (foundation)
            {
                var fh = new List<Vector4>(doorHoles[i].Select(v => new Vector4(v.x - 0.05f, v.y + 0.05f, 0, 1)));
                float ext = (i == 1 || i == 3) ? t : 0f;
                WallSegs(mb, VP.M("M_StoneWall"), wl.start - wl.inward * 0.09f - wl.dir * (0.09f + ext), wl.dir, wl.inward, wl.len + 0.18f + ext * 2, t + 0.18f, 0f, 0.38f, fh.Select(v => new Vector4(v.x + 0.09f + ext, v.y + 0.09f + ext, v.z, v.w)).ToList(), 1.5f);
            }
        }

        // openings: frames, panes, doors
        foreach (var o in ops)
        {
            var wl = walls[o.wall];
            float uc = wl.len / 2 + o.offset;
            Vector3 c = wl.start + wl.dir * uc + wl.inward * (t * 0.5f);
            var rot = Quaternion.LookRotation(wl.inward, Vector3.up);
            if (o.kind.StartsWith("door"))
            {
                // frame
                mb.Box(trimM, c + wl.dir * (o.width / 2 + 0.05f) + Vector3.up * (o.height / 2), new Vector3(0.1f, o.height, t + 0.06f), 1f, rot);
                mb.Box(trimM, c - wl.dir * (o.width / 2 + 0.05f) + Vector3.up * (o.height / 2), new Vector3(0.1f, o.height, t + 0.06f), 1f, rot);
                mb.Box(trimM, c + Vector3.up * (o.height + 0.06f), new Vector3(o.width + 0.2f, 0.12f, t + 0.06f), 1f, rot, bottom: true);
                if (o.kind == "doorBoarded")
                {
                    mb.Box(VP.M("M_Door"), c + Vector3.up * (o.height / 2), new Vector3(o.width, o.height, 0.04f), 1f, rot, fitFront: new Rect(0, 0, 1, 1));
                    for (int b = 0; b < 3; b++)
                        mb.Box(VP.M("M_PlanksWall"), c - wl.inward * 0.06f + Vector3.up * (0.5f + b * 0.6f), new Vector3(o.width + 0.3f, 0.18f, 0.04f), 1f, rot * Quaternion.Euler(0, 0, b % 2 == 0 ? 12 : -9));
                    var bd = G.Go(o.name ?? "BoardedDoor", root.transform, c + Vector3.up * (o.height / 2) - wl.inward * 0.05f, 0, G.L("Physical"));
                    bd.transform.localRotation = rot;
                    G.Box(bd, Vector3.zero, new Vector3(o.width, o.height, 0.2f));
                    res.parts[bd.name] = bd.transform;
                }
                else
                {
                    var hinge = G.Go(o.name ?? "Door", root.transform, wl.start + wl.dir * (uc - o.width / 2 + 0.02f) + wl.inward * (t * 0.5f) + Vector3.up * 0.02f, 0, G.L("Physical"));
                    hinge.transform.localRotation = rot;
                    var dm = new MB { ColorFn = MB.Flat };
                    float dw = o.width - 0.04f, dh = o.height - 0.04f;
                    dm.Box(VP.M("M_Door"), new Vector3(dw / 2, dh / 2, 0), new Vector3(dw, dh, 0.05f), 1f, fitFront: new Rect(0, 0, 1, 1), fitSide: new Rect(0, 0, 0.05f, 1));
                    var leaf = G.MeshObj("Leaf", hinge.transform, dm, $"{name}_{hinge.name}_Leaf", false, "Physical");
                    GameObjectUtility.SetStaticEditorFlags(leaf, 0);
                    G.Box(hinge, new Vector3(dw / 2, dh / 2, 0), new Vector3(dw, dh, 0.08f));
                    res.parts[hinge.name] = hinge.transform;
                    if (porch)
                    {
                        var pm = NewMB();
                        pm.Box(VP.M("M_Floor"), c - wl.inward * (t * 0.5f + 0.85f) + Vector3.up * 0.07f, new Vector3(2.6f, 0.14f, 1.6f), 1.6f, rot);
                        foreach (float s in new[] { -1.15f, 1.15f })
                            pm.Box(trimM, c - wl.inward * (t * 0.5f + 1.55f) + wl.dir * s + Vector3.up * 1.3f, new Vector3(0.12f, 2.5f, 0.12f), 1f, rot);
                        pm.Box(roofM, c - wl.inward * (t * 0.5f + 0.85f) + Vector3.up * 2.62f, new Vector3(2.9f, 0.08f, 1.9f), 1.6f, rot * Quaternion.Euler(-12, 0, 0), bottom: true);
                        var po = G.MeshObj("Porch", root.transform, pm, $"{name}_Porch", true, "Physical", "Wood");
                        res.parts["Porch"] = po.transform;
                    }
                }
            }
            else
            {
                // window frame trim + sill
                mb.Box(trimM, c + Vector3.up * (o.sill - 0.04f) - wl.inward * 0.06f, new Vector3(o.width + 0.25f, 0.08f, t + 0.16f), 1f, rot, bottom: true);
                mb.Box(trimM, c + Vector3.up * (o.sill + o.height + 0.04f), new Vector3(o.width + 0.15f, 0.08f, t + 0.06f), 1f, rot, bottom: true);
                float hw = o.width / 2, hh = o.height / 2;
                Vector3 pc = c + Vector3.up * (o.sill + hh);
                string matName = o.kind == "lit" ? "M_WindowLit" : (o.kind == "boarded" ? "M_WindowBoarded" : "M_WindowDark");
                Action<MB, string> pane = (pmb, mname) =>
                {
                    var m = VP.M(mname);
                    Vector3 outC = pc - wl.inward * 0.01f, inC = pc + wl.inward * 0.01f;
                    pmb.Quad(m, outC - wl.dir * hw - Vector3.up * hh, outC + wl.dir * hw - Vector3.up * hh, outC + wl.dir * hw + Vector3.up * hh, outC - wl.dir * hw + Vector3.up * hh, 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
                    pmb.Quad(m, inC + wl.dir * hw - Vector3.up * hh, inC - wl.dir * hw - Vector3.up * hh, inC - wl.dir * hw + Vector3.up * hh, inC + wl.dir * hw + Vector3.up * hh, 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
                };
                if (o.kind == "lit")
                {
                    var lm = new MB { ColorFn = MB.Flat }; pane(lm, "M_WindowLit");
                    var lit = G.MeshObj($"{name}_WindowLit_{o.wall}_{o.offset:0.0}", root.transform, lm, $"{name}_WinLit_{o.wall}_{(int)(o.offset * 10)}", false, "Physical");
                    var dmb = new MB { ColorFn = MB.Flat }; pane(dmb, "M_WindowDark");
                    var dark = G.MeshObj($"{name}_WindowDark_{o.wall}_{o.offset:0.0}", root.transform, dmb, $"{name}_WinDark_{o.wall}_{(int)(o.offset * 10)}", false, "Physical");
                    var glow = G.PointLight($"{name}_WindowGlow_{o.wall}_{o.offset:0.0}", root.transform, pc - wl.inward * 0.7f - Vector3.up * 0.3f, new Color(1f, 0.66f, 0.36f), 0.9f, 4.2f);
                    lit.transform.SetParent(LitWindows, true); glow.transform.SetParent(LitWindows, true); dark.transform.SetParent(DarkWindows, true);
                }
                else pane(mb, matName);
            }
        }

        // floor
        var fm = NewMB();
        fm.ColorFn = (p, n) => { float v = 0.6f + 0.25f * Mathf.PerlinNoise(p.x * 0.7f, p.z * 0.7f); return new Color(v, v, v); };
        fm.Box(VP.M("M_Floor"), new Vector3(0, 0.06f, 0), new Vector3(w - 2 * t + 0.02f, 0.12f, d - 2 * t + 0.02f), 1.6f);
        var floorGo = G.MeshObj("Floor", root.transform, fm, $"{name}_Floor", true, "Physical", "Wood");
        res.parts["Floor"] = floorGo.transform;

        // roof (ridge along local X)
        float W = w / 2 + 0.35f, oh = 0.5f, hd = d / 2;
        float Y(float z) => h + 0.05f + roofH * (1f - Mathf.Abs(z) / hd);
        float zE = hd + oh, yE = Y(zE), yR = Y(0);
        Vector3 slopeS = new Vector3(0, yR - yE, zE).normalized, slopeN = new Vector3(0, yR - yE, -zE).normalized;
        mb.Quad(roofM, new Vector3(-W, yE, -zE), new Vector3(W, yE, -zE), new Vector3(W, yR, 0), new Vector3(-W, yR, 0), 2f, Vector3.right, slopeS);
        mb.Quad(roofM, new Vector3(W, yE, zE), new Vector3(-W, yE, zE), new Vector3(-W, yR, 0), new Vector3(W, yR, 0), 2f, Vector3.left, slopeN);
        float u = 0.1f;
        mb.Quad(trimM, new Vector3(W, yE - u, -zE), new Vector3(-W, yE - u, -zE), new Vector3(-W, yR - u, 0), new Vector3(W, yR - u, 0), 2f, Vector3.left, slopeS);
        mb.Quad(trimM, new Vector3(-W, yE - u, zE), new Vector3(W, yE - u, zE), new Vector3(W, yR - u, 0), new Vector3(-W, yR - u, 0), 2f, Vector3.right, slopeN);
        // fascia & ridge
        mb.Box(trimM, new Vector3(0, yE - 0.05f, -zE), new Vector3(2 * W, 0.16f, 0.06f), 1f, bottom: true);
        mb.Box(trimM, new Vector3(0, yE - 0.05f, zE), new Vector3(2 * W, 0.16f, 0.06f), 1f, bottom: true);
        mb.Box(trimM, new Vector3(0, yR + 0.03f, 0), new Vector3(2 * W + 0.05f, 0.1f, 0.28f), 1f);
        // gable edges (barge boards)
        foreach (float sx in new[] { -W, W })
        {
            Vector3 a = new Vector3(sx, yE, -zE), b = new Vector3(sx, yR, 0), c2 = new Vector3(sx, yE, zE);
            mb.Box(trimM, (a + b) / 2 + Vector3.down * 0.02f, new Vector3(0.06f, 0.18f, Vector3.Distance(a, b)), 1f, Quaternion.Euler(-Mathf.Atan2(yR - yE, zE) * Mathf.Rad2Deg, 0, 0), bottom: true);
            mb.Box(trimM, (c2 + b) / 2 + Vector3.down * 0.02f, new Vector3(0.06f, 0.18f, Vector3.Distance(c2, b)), 1f, Quaternion.Euler(Mathf.Atan2(yR - yE, zE) * Mathf.Rad2Deg, 0, 0), bottom: true);
        }
        // gables (outer + inner)
        float gy = h, ga = h + roofH;
        mb.Quad(wallM, new Vector3(w / 2, gy, -hd), new Vector3(w / 2, gy, hd), new Vector3(w / 2, ga, 0), new Vector3(w / 2, ga, 0), wallTile, Vector3.forward, Vector3.up, null, 4, 2);
        mb.Quad(wallM, new Vector3(w / 2 - t, gy, hd), new Vector3(w / 2 - t, gy, -hd), new Vector3(w / 2 - t, ga, 0), new Vector3(w / 2 - t, ga, 0), wallTile, Vector3.back, Vector3.up, null, 4, 2);
        mb.Quad(wallM, new Vector3(-w / 2, gy, hd), new Vector3(-w / 2, gy, -hd), new Vector3(-w / 2, ga, 0), new Vector3(-w / 2, ga, 0), wallTile, Vector3.back, Vector3.up, null, 4, 2);
        mb.Quad(wallM, new Vector3(-w / 2 + t, gy, -hd), new Vector3(-w / 2 + t, gy, hd), new Vector3(-w / 2 + t, ga, 0), new Vector3(-w / 2 + t, ga, 0), wallTile, Vector3.forward, Vector3.up, null, 4, 2);
        if (chimney)
            mb.Box(VP.M("M_StoneWall"), new Vector3(w * 0.25f, h + roofH * 0.55f + 0.4f, d * 0.18f), new Vector3(0.65f, roofH * 1.1f + 0.8f, 0.65f), 1.5f);

        var meshGo = G.MeshObj("Shell", root.transform, mb, $"{name}_Shell", true, "Physical");
        res.parts["Shell"] = meshGo.transform;

        // world-space footprint for scatter exclusion
        var corners = new[] { new Vector3(-w / 2 - 1.5f, 0, -d / 2 - 2.2f), new Vector3(w / 2 + 1.5f, 0, d / 2 + 1.5f) };
        var wc = corners.Select(p => root.transform.TransformPoint(p)).ToArray();
        blocked.Add(Rect.MinMaxRect(Mathf.Min(wc[0].x, wc[1].x), Mathf.Min(wc[0].z, wc[1].z), Mathf.Max(wc[0].x, wc[1].x), Mathf.Max(wc[0].z, wc[1].z)));
        log.AppendLine($"house {name} verts={mb.V.Count}");
        return res;
    }

    // furniture into a builder (local house coords)
    static void Table(MB mb, Vector3 p, Vector3 size, float yRot = 0)
    {
        var q = Quaternion.Euler(0, yRot, 0);
        mb.Box(VP.M("M_WoodDark"), p + Vector3.up * (size.y - 0.03f), new Vector3(size.x, 0.06f, size.z), 1f, q, bottom: true);
        foreach (var s in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            mb.Box(VP.M("M_WoodDark"), p + q * new Vector3(s.x * (size.x / 2 - 0.06f), (size.y - 0.06f) / 2, s.y * (size.z / 2 - 0.06f)), new Vector3(0.06f, size.y - 0.06f, 0.06f), 1f, q);
    }

    static void Chair(MB mb, Vector3 p, float yRot)
    {
        var q = Quaternion.Euler(0, yRot, 0);
        Table(mb, p, new Vector3(0.42f, 0.45f, 0.42f), yRot);
        mb.Box(VP.M("M_WoodDark"), p + q * new Vector3(0, 0.75f, 0.19f), new Vector3(0.42f, 0.55f, 0.05f), 1f, q);
    }

    static void Shelf(MB mb, Vector3 p, float width, float height, float depth, float yRot, int boards)
    {
        var q = Quaternion.Euler(0, yRot, 0);
        var m = VP.M("M_PlanksWall");
        foreach (float s in new[] { -1f, 1f }) mb.Box(m, p + q * new Vector3(s * width / 2, height / 2, 0), new Vector3(0.05f, height, depth), 1f, q);
        for (int i = 0; i < boards; i++) mb.Box(m, p + q * new Vector3(0, 0.1f + i * (height - 0.15f) / (boards - 1), 0), new Vector3(width, 0.04f, depth), 1f, q, bottom: true);
        mb.Box(m, p + q * new Vector3(0, height / 2, depth / 2 - 0.02f), new Vector3(width, height, 0.03f), 1.2f, q);
    }

    static GameObject Furniture(HouseResult h, MB mb, string name)
    {
        var go = G.MeshObj("Furniture", h.root.transform, mb, $"{name}_Furniture", true, "Physical", "Wood");
        h.parts["Furniture"] = go.transform;
        return go;
    }

    static void HangingLamp(Transform parent, Vector3 localPos, Color col, float intensity, float range, string name, float flicker = 0.1f)
    {
        var lamp = G.Go(name, parent, localPos);
        var mb = new MB { ColorFn = MB.Flat };
        mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 0.45f, 0), new Vector3(0.02f, 0.7f, 0.02f), 1f);
        mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 0.12f, 0), new Vector3(0.24f, 0.04f, 0.24f), 1f, bottom: true);
        var shade = G.MeshObj("Fixture", lamp.transform, mb, $"{name}_Fixture", false, "Default");
        var gmb = new MB { ColorFn = MB.Flat };
        gmb.Box(VP.M("M_LampGlass"), new Vector3(0, 0, 0), new Vector3(0.14f, 0.2f, 0.14f), 1f, bottom: true, fitSide: new Rect(0, 0, 1, 1), fitFront: new Rect(0, 0, 1, 1));
        var glass = G.MeshObj("Glass", lamp.transform, gmb, $"{name}_Glass", false, "Default");
        var l = G.PointLight("Light", lamp.transform, new Vector3(0, -0.1f, 0), col, intensity, range);
        var fl = l.gameObject.AddComponent<LightFlicker>();
        VP.SetField(fl, "flickerAmount", flicker); VP.SetField(fl, "glowObject", glass);
        GameObjectUtility.SetStaticEditorFlags(shade, 0); GameObjectUtility.SetStaticEditorFlags(glass, 0);
    }

    static void BuildHouses()
    {
        G.Go("Houses", ENV, Vector3.zero);
        var plaster = VP.M("M_Plaster"); var planks = VP.M("M_PlanksWall"); var pv = VP.M("M_PlanksVertical");
        var shingles = VP.M("M_RoofShingles"); var metal = VP.M("M_RoofMetal");

        // H1 warden's house (door faces east)
        var h1 = House("House_Warden", new Vector3(-13, 0, 1), -90, 7, 6, 2.8f, 1.8f, plaster, shingles, new List<Opening>
        {
            new Opening(0, 0, "door", 1.0f, 2.35f, name: "Door"),
            new Opening(0, -2.2f, "lit"), new Opening(0, 2.2f, "lit"),
            new Opening(1, 0.6f, "lit"), new Opening(3, 0.0f, "dark", name: "ShutterWindow"), new Opening(2, 1.2f, "dark"),
        }, chimney: true, porch: true);
        {
            var mb = NewMB(0.6f);
            Table(mb, new Vector3(1.6f, 0.12f, 1.3f), new Vector3(1.3f, 0.78f, 0.8f));
            Chair(mb, new Vector3(1.6f, 0.12f, 0.6f), 180);
            Chair(mb, new Vector3(0.7f, 0.12f, 1.5f), 90);
            // bed
            mb.Box(VP.M("M_WoodDark"), new Vector3(-2.3f, 0.32f, 1.6f), new Vector3(1.0f, 0.4f, 2.0f), 1f);
            mb.Box(VP.M("M_Paper"), new Vector3(-2.3f, 0.57f, 2.35f), new Vector3(0.8f, 0.12f, 0.4f), 0.5f);
            mb.Box(VP.M("M_DollDress"), new Vector3(-2.3f, 0.55f, 1.4f), new Vector3(1.02f, 0.08f, 1.5f), 0.6f);
            Shelf(mb, new Vector3(2.9f, 0.12f, -1.4f), 1.2f, 1.8f, 0.35f, -90, 4);
            mb.Box(VP.M("M_StoneWall"), new Vector3(-0.9f, 0.6f, 2.45f), new Vector3(1.2f, 1.0f, 0.6f), 1f); // stove
            Furniture(h1, mb, "House_Warden");
            HangingLamp(h1.root.transform, new Vector3(0.9f, 2.25f, 0.9f), new Color(1f, 0.7f, 0.42f), 2.2f, 6.5f, "WardenLamp", 0.15f);
        }

        // H2 post office (door faces west)
        var h2 = House("House_PostOffice", new Vector3(13, 0, 1), 90, 7, 6, 3.0f, 1.6f, planks, shingles, new List<Opening>
        {
            new Opening(0, 0, "door", 1.0f, 2.35f, name: "Door"),
            new Opening(0, -2.3f, "dark"), new Opening(0, 2.3f, "dark"), new Opening(3, 0.8f, "dark"), new Opening(1, -0.8f, "dark"),
        }, porch: true, wallTile: 2f);
        {
            var mb = NewMB(0.6f);
            // counter along back wall
            mb.Box(planks, new Vector3(0, 0.12f + 0.5f, 2.15f), new Vector3(4.2f, 1.0f, 0.6f), 1.2f);
            mb.Box(VP.M("M_WoodDark"), new Vector3(0, 1.15f, 2.12f), new Vector3(4.35f, 0.06f, 0.72f), 1f, bottom: true);
            // pigeonhole shelves
            Shelf(mb, new Vector3(-2.9f, 0.12f, 0.6f), 1.6f, 2.2f, 0.4f, 90, 6);
            Shelf(mb, new Vector3(2.9f, 0.12f, 0.6f), 1.6f, 2.2f, 0.4f, -90, 5);
            Table(mb, new Vector3(-1.2f, 0.12f, -1.2f), new Vector3(1.0f, 0.75f, 0.6f));
            Furniture(h2, mb, "House_PostOffice");
            HangingLamp(h2.root.transform, new Vector3(0.3f, 2.4f, 1.0f), new Color(1f, 0.82f, 0.55f), 2.3f, 6.5f, "PostLamp", 0.25f);
            // sign above the door (outside, local south wall)
            var sm = new MB { ColorFn = MB.Flat };
            Vector3 sc = new Vector3(0, 2.55f, -3.13f);
            sm.Quad(VP.M("M_SignPost"), sc + new Vector3(-0.9f, -0.22f, 0), sc + new Vector3(0.9f, -0.22f, 0), sc + new Vector3(0.9f, 0.22f, 0), sc + new Vector3(-0.9f, 0.22f, 0), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 2, 1);
            G.MeshObj("Sign", h2.root.transform, sm, "PostOffice_Sign", false, "Default");
        }

        // H3 abandoned house (door faces south, boarded)
        var h3 = House("House_Abandoned", new Vector3(-11, 0, 18), 0, 8, 6, 2.7f, 2.0f, pv, shingles, new List<Opening>
        {
            new Opening(0, 0.6f, "doorBoarded", 1.0f, 2.1f, name: "BoardedDoor"),
            new Opening(0, -2.4f, "boarded"), new Opening(0, 2.6f, "boarded"), new Opening(1, 0, "boarded"), new Opening(3, -0.5f, "boarded"),
        }, chimney: true);

        // H4 (door faces south, someone home)
        var h4 = House("House_North", new Vector3(2, 0, 18), 0, 7, 6, 2.8f, 1.8f, plaster, shingles, new List<Opening>
        {
            new Opening(0, -1.5f, "door", 1.0f, 2.35f, name: "Door"),
            new Opening(0, 1.6f, "lit"), new Opening(3, 0.5f, "dark"), new Opening(2, -1.5f, "lit"),
        });
        {
            var mb = NewMB(0.6f);
            Table(mb, new Vector3(1.5f, 0.12f, 0.8f), new Vector3(1.2f, 0.78f, 0.8f));
            Shelf(mb, new Vector3(-2.9f, 0.12f, 1.2f), 1.2f, 1.8f, 0.35f, 90, 4);
            Furniture(h4, mb, "House_North");
            HangingLamp(h4.root.transform, new Vector3(1.2f, 2.25f, 0.5f), new Color(1f, 0.68f, 0.4f), 1.8f, 5.5f, "NorthLamp", 0.12f);
        }

        // Shed in the yard (door faces west), corrugated roof
        var sh = House("Shed", new Vector3(16, 0, 22), 90, 4, 3.5f, 2.75f, 0.7f, pv, metal, new List<Opening>
        {
            new Opening(0, -0.6f, "door", 1.0f, 2.35f, name: "Door"),
        }, foundation: false);
        {
            var mb = NewMB(0.5f);
            Shelf(mb, new Vector3(0.6f, 0.12f, 1.45f), 1.8f, 1.6f, 0.4f, 0, 4);
            mb.Box(VP.M("M_PlanksWall"), new Vector3(-1.3f, 0.52f, 1.2f), new Vector3(0.8f, 0.8f, 0.8f), 0.8f);
            mb.Box(VP.M("M_MetalRust"), new Vector3(1.55f, 0.6f, -0.6f), new Vector3(0.5f, 1.0f, 0.5f), 1f);
            Furniture(sh, mb, "Shed");
            // candle on the crate
            var cm = new MB { ColorFn = MB.Flat };
            cm.Cylinder(VP.M("M_Candle"), new Vector3(-1.3f, 0.92f, 1.2f), 0.035f, 0.035f, 0.16f, 6, 0.2f, 0.2f, capTop: true, hSeg: 1);
            var candle = G.MeshObj("Candle", sh.root.transform, cm, "Shed_Candle", false, "Default");
            var fmb = new MB { ColorFn = MB.Flat };
            fmb.Box(VP.M("M_Flame"), new Vector3(-1.3f, 1.12f, 1.2f), new Vector3(0.03f, 0.06f, 0.03f), 1f, bottom: true);
            var flame = G.MeshObj("Flame", sh.root.transform, fmb, "Shed_Flame", false, "Default");
            HangingLamp(sh.root.transform, new Vector3(0.15f, 2.3f, -2.15f), new Color(1f, 0.7f, 0.45f), 1.8f, 6f, "ShedDoorLamp", 0.2f);
            var l = G.PointLight("CandleLight", sh.root.transform, new Vector3(-1.3f, 1.3f, 1.0f), new Color(1f, 0.62f, 0.32f), 1.6f, 4.5f);
            var fl = l.gameObject.AddComponent<LightFlicker>();
            VP.SetField(fl, "flickerAmount", 0.3f); VP.SetField(fl, "flickerSpeed", 9f); VP.SetField(fl, "glowObject", flame);
        }
    }

    // ------------------------------------------------------------------ well
    static void BuildWell()
    {
        var root = G.Go("Well", ENV, Vector3.zero, 0, G.L("Physical"));
        root.tag = "Rock";
        var mb = NewMB(0.5f);
        var st = VP.M("M_WellStone");
        mb.Cylinder(st, Vector3.zero, 1.15f, 1.12f, 0.85f, 14, 1.2f, 1.2f, hSeg: 2);
        mb.Cylinder(st, new Vector3(0, -1.5f, 0), 0.85f, 0.85f, 2.35f, 14, 1.2f, 1.2f, inward: true, hSeg: 3);
        mb.Ring(st, new Vector3(0, 0.85f, 0), 0.85f, 1.12f, 14, 1.2f);
        mb.Ring(VP.M("M_Black"), new Vector3(0, -1.2f, 0), 0.001f, 0.86f, 14, 1f);
        var wd = VP.M("M_WoodDark");
        foreach (float x in new[] { -0.95f, 0.95f }) mb.Box(wd, new Vector3(x, 1.25f, 0), new Vector3(0.14f, 2.5f, 0.14f), 1f);
        mb.Box(wd, new Vector3(0, 2.25f, 0), new Vector3(2.2f, 0.12f, 0.12f), 1f, bottom: true);
        mb.Cylinder(wd, new Vector3(0, 1.9f, 0), 0.09f, 0.09f, 0.01f, 6, 1f, 1f);
        // small gable roof
        var sh = VP.M("M_RoofShingles");
        mb.Box(sh, new Vector3(0, 2.6f, -0.42f), new Vector3(2.6f, 0.06f, 1.05f), 1.5f, Quaternion.Euler(-32, 0, 0), bottom: true);
        mb.Box(sh, new Vector3(0, 2.6f, 0.42f), new Vector3(2.6f, 0.06f, 1.05f), 1.5f, Quaternion.Euler(32, 0, 0), bottom: true);
        // rope + bucket
        mb.Box(VP.M("M_Rope"), new Vector3(0.2f, 1.6f, 0), new Vector3(0.025f, 1.3f, 0.025f), 1f);
        mb.Cylinder(VP.M("M_PlanksVertical"), new Vector3(0.2f, 0.82f, 0), 0.14f, 0.17f, 0.25f, 7, 0.6f, 0.6f, capTop: false, hSeg: 1);
        var well = G.MeshObj("WellMesh", root.transform, mb, "Well", true, "Physical", "Rock");
        // lid collider so nobody falls in
        var lid = G.Go("Lid", root.transform, new Vector3(0, 0.76f, 0), 0, G.L("Physical"));
        G.Box(lid, Vector3.zero, new Vector3(1.75f, 0.1f, 1.75f));
        blockedDisc.Add(new Vector4(0, 0, 2f, 0));
    }

    // ------------------------------------------------------------------ notice board
    static void BuildNoticeBoard()
    {
        var root = G.Go("NoticeBoard", ENV, new Vector3(3.6f, 0, -7.6f), 30, G.L("Physical"));
        var mb = NewMB(0.6f);
        var wd = VP.M("M_WoodDark");
        foreach (float x in new[] { -1.0f, 1.0f }) mb.Box(wd, new Vector3(x, 1.15f, 0), new Vector3(0.12f, 2.3f, 0.12f), 1f);
        mb.Box(VP.M("M_PlanksWall"), new Vector3(0, 1.55f, 0.02f), new Vector3(1.9f, 1.15f, 0.06f), 1.2f);
        mb.Box(VP.M("M_RoofShingles"), new Vector3(0, 2.32f, -0.08f), new Vector3(2.3f, 0.05f, 0.6f), 1.2f, Quaternion.Euler(-18, 0, 0), bottom: true);
        mb.ColorFn = MB.Flat;
        void Paper(string mat, Vector3 c, float w, float h, float rz)
        {
            var q = Quaternion.Euler(0, 0, rz);
            Vector3 r = q * Vector3.right * (w / 2), u = q * Vector3.up * (h / 2);
            c.z = -0.015f;
            mb.Quad(VP.M(mat), c - r - u, c + r - u, c + r + u, c - r + u, 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
        }
        // front faces -Z: a viewer looking at it (towards +Z) has +X on the right
        Paper("M_Notice", new Vector3(0.35f, 1.55f, 0), 0.62f, 0.8f, 2f);
        Paper("M_PosterMissing", new Vector3(-0.45f, 1.6f, 0), 0.52f, 0.68f, -4f);
        Paper("M_Paper", new Vector3(-0.55f, 1.15f, 0), 0.3f, 0.2f, 8f);
        G.MeshObj("Mesh", root.transform, mb, "NoticeBoard", true, "Physical");
        G.Box(root, new Vector3(0, 1.5f, -0.05f), new Vector3(2.1f, 1.4f, 0.3f));
        blockedDisc.Add(new Vector4(3.6f, -7.6f, 1.5f, 0));
    }

    // ------------------------------------------------------------------ car
    static void BuildCar()
    {
        var root = G.Go("Car", ENV, new Vector3(2.7f, 0, -48.5f), -4, G.L("Physical"));
        var mb = NewMB(0.6f);
        var paint = VP.M("M_CarPaint"); var black = VP.M("M_Black");
        mb.Box(paint, new Vector3(0, 0.72f, 0), new Vector3(1.8f, 0.62f, 4.4f), 1f, bottom: true);
        mb.Box(paint, new Vector3(0, 1.3f, -0.35f), new Vector3(1.6f, 0.55f, 2.2f), 1f);
        // windows
        mb.ColorFn = MB.Flat;
        var glass = VP.M("M_WindowDark");
        mb.Quad(glass, new Vector3(0.75f, 1.07f, 0.765f), new Vector3(-0.75f, 1.07f, 0.765f), new Vector3(-0.72f, 1.55f, 0.765f), new Vector3(0.72f, 1.55f, 0.765f), 1f, Vector3.right, Vector3.up, new Rect(0.07f, 0.07f, 0.86f, 0.4f), 1, 1);
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * 0.805f;
            var a = new Vector3(x, 1.08f, -1.35f); var b = new Vector3(x, 1.08f, 0.65f); var c = new Vector3(x, 1.52f, 0.65f); var d = new Vector3(x, 1.52f, -1.35f);
            if (s > 0) mb.Quad(glass, a, b, c, d, 1f, Vector3.forward, Vector3.up, new Rect(0.07f, 0.07f, 0.86f, 0.4f), 2, 1);
            else mb.Quad(glass, b, a, d, c, 1f, Vector3.back, Vector3.up, new Rect(0.07f, 0.07f, 0.86f, 0.4f), 2, 1);
        }
        mb.ColorFn = MB.DefaultAO;
        // wheels
        foreach (var p in new[] { new Vector3(-0.92f, 0.34f, 1.35f), new Vector3(0.92f, 0.34f, 1.35f), new Vector3(-0.92f, 0.34f, -1.45f), new Vector3(0.92f, 0.34f, -1.45f) })
        {
            mb.Rot = Quaternion.Euler(0, 0, 90); mb.Offset = p;
            mb.Cylinder(black, new Vector3(0, -0.11f, 0), 0.34f, 0.34f, 0.22f, 10, 1f, 1f, capTop: true, hSeg: 1);
            mb.Rot = Quaternion.Euler(0, 0, -90);
            mb.Cylinder(black, new Vector3(0, -0.11f, 0), 0.34f, 0.34f, 0.001f, 10, 1f, 1f, capTop: true, hSeg: 1);
            mb.Rot = Quaternion.identity; mb.Offset = Vector3.zero;
        }
        mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 0.5f, 2.23f), new Vector3(1.85f, 0.14f, 0.08f), 1f);
        mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 0.5f, -2.23f), new Vector3(1.85f, 0.14f, 0.08f), 1f);
        mb.ColorFn = MB.Flat;
        foreach (float x in new[] { -0.62f, 0.62f })
        {
            mb.Box(VP.M("M_Headlight"), new Vector3(x, 0.82f, 2.2f), new Vector3(0.3f, 0.18f, 0.04f), 1f);
            mb.Box(VP.M("M_TailLight"), new Vector3(x, 0.85f, -2.21f), new Vector3(0.3f, 0.12f, 0.03f), 1f);
        }
        G.MeshObj("Body", root.transform, mb, "Car", false, "Physical");
        G.Box(root, new Vector3(0, 0.9f, 0), new Vector3(1.85f, 1.8f, 4.45f));
        foreach (float x in new[] { -0.62f, 0.62f })
        {
            var go = G.Go(x < 0 ? "HeadlightL" : "HeadlightR", root.transform, new Vector3(x, 0.85f, 2.3f));
            go.transform.localRotation = Quaternion.Euler(7, 0, 0);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot; l.color = new Color(1f, 0.92f, 0.76f); l.intensity = 5f; l.range = 24f; l.spotAngle = 58f; l.innerSpotAngle = 30f;
            l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
        }
        blockedDisc.Add(new Vector4(2.7f, -48.5f, 3f, 0));
    }

    // ------------------------------------------------------------------ fences
    static void FenceLine(Transform parent, string prefab, Vector3 a, Vector3 b, float segLen, System.Random rng, float jitter = 2f)
    {
        Vector3 d = b - a; float len = d.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / segLen));
        float yRot = -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++)
        {
            var p = a + d * ((float)i / n);
            var go = Prefab(prefab, parent, p, yRot + ((float)rng.NextDouble() - 0.5f) * jitter);
            go.transform.localScale = new Vector3(len / n / 2.5f, 1, 1);
        }
    }

    static void BuildFences()
    {
        var root = G.Go("Fences", ENV, Vector3.zero).transform;
        var rng = new System.Random(21);
        // village perimeter (picket)
        FenceLine(root, "FenceSegment", new Vector3(-24, 0, -22), new Vector3(-1.75f, 0, -22), 2.5f, rng);
        FenceLine(root, "FenceSegment", new Vector3(1.75f, 0, -22), new Vector3(24, 0, -22), 2.5f, rng);
        FenceLine(root, "FenceSegment", new Vector3(24, 0, -22), new Vector3(24, 0, 32), 2.5f, rng);
        FenceLine(root, "FenceSegment", new Vector3(24, 0, 32), new Vector3(-24, 0, 32), 2.5f, rng);
        FenceLine(root, "FenceSegment", new Vector3(-24, 0, 32), new Vector3(-24, 0, -22), 2.5f, rng);
        // back yard (tall boards) + alley
        FenceLine(root, "FenceTall", new Vector3(7, 0, 11), new Vector3(24, 0, 11), 2.5f, rng, 0.5f);
        FenceLine(root, "FenceTall", new Vector3(7, 0, 11), new Vector3(7, 0, 23.4f), 2.5f, rng, 0.5f);
        FenceLine(root, "FenceTall", new Vector3(7, 0, 25.6f), new Vector3(7, 0, 32), 2.5f, rng, 0.5f);
        FenceLine(root, "FenceTall", new Vector3(5.45f, 0, 21.0f), new Vector3(5.45f, 0, 25.8f), 2.5f, rng, 0.5f);
        FenceLine(root, "FenceTall", new Vector3(5.45f, 0, 25.75f), new Vector3(7.0f, 0, 25.75f), 2.5f, rng, 0.5f);

        // gate posts, sign and the gate itself
        var gate = G.Go("VillageGate", ENV, new Vector3(0, 0, -22)).transform;
        var mb = NewMB(0.8f);
        var wd = VP.M("M_WoodDark");
        foreach (float x in new[] { -1.75f, 1.75f }) mb.Box(wd, new Vector3(x, 1.45f, 0), new Vector3(0.2f, 2.9f, 0.2f), 1f);
        mb.Box(wd, new Vector3(0, 2.75f, 0), new Vector3(3.9f, 0.14f, 0.14f), 1f, bottom: true);
        mb.ColorFn = MB.Flat;
        mb.Quad(VP.M("M_SignVillage"), new Vector3(-0.95f, 2.25f, -0.06f), new Vector3(0.95f, 2.25f, -0.06f), new Vector3(0.95f, 2.65f, -0.06f), new Vector3(-0.95f, 2.65f, -0.06f), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 2, 1);
        mb.Quad(VP.M("M_SignVillage"), new Vector3(0.95f, 2.25f, -0.03f), new Vector3(-0.95f, 2.25f, -0.03f), new Vector3(-0.95f, 2.65f, -0.03f), new Vector3(0.95f, 2.65f, -0.03f), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 2, 1);
        mb.ColorFn = MB.DefaultAO;
        mb.Box(VP.M("M_Rope"), new Vector3(-0.8f, 2.68f, -0.05f), new Vector3(0.02f, 0.1f, 0.02f), 1f);
        mb.Box(VP.M("M_Rope"), new Vector3(0.8f, 2.68f, -0.05f), new Vector3(0.02f, 0.1f, 0.02f), 1f);
        var posts = G.MeshObj("Posts", gate, mb, "GatePosts", false, "Physical");
        G.Box(posts, new Vector3(-1.75f, 1.45f, 0), new Vector3(0.22f, 2.9f, 0.22f));
        G.Box(posts, new Vector3(1.75f, 1.45f, 0), new Vector3(0.22f, 2.9f, 0.22f));
        // gate leaf (hinge at x=-1.6)
        var leafRoot = G.Go("GateLeaf", gate, new Vector3(-1.62f, 0, 0), 0, G.L("Default"));
        var lm = NewMB(0.8f);
        var pv = VP.M("M_PlanksVertical");
        for (float x = 0.1f; x < 3.2f; x += 0.22f) lm.Box(pv, new Vector3(x, 0.72f, -0.06f), new Vector3(0.12f, 1.22f, 0.03f), 1f);
        lm.Box(wd, new Vector3(1.62f, 0.35f, 0), new Vector3(3.2f, 0.1f, 0.06f), 1f, bottom: true);
        lm.Box(wd, new Vector3(1.62f, 1.1f, 0), new Vector3(3.2f, 0.1f, 0.06f), 1f, bottom: true);
        lm.Box(wd, new Vector3(1.62f, 0.72f, 0.02f), new Vector3(3.3f, 0.09f, 0.05f), 1f, Quaternion.Euler(0, 0, 13));
        var leaf = G.MeshObj("Leaf", leafRoot.transform, lm, "GateLeaf", false, "Default");
        GameObjectUtility.SetStaticEditorFlags(leaf, 0);
        G.Box(leafRoot, new Vector3(1.62f, 0.75f, -0.02f), new Vector3(3.2f, 1.5f, 0.12f));
        var obs = leafRoot.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box; obs.center = new Vector3(1.62f, 0.75f, 0); obs.size = new Vector3(3.2f, 1.5f, 0.2f); obs.carving = true;
        Prefab("LampPost", gate, new Vector3(2.4f, 0, 0.6f), -90);
    }

    // ------------------------------------------------------------------ props & lamps
    static void BuildProps()
    {
        var root = G.Go("Props", ENV, Vector3.zero).transform;
        var lamps = G.Go("StreetLamps", ENV, Vector3.zero).transform;
        Prefab("LampPost", lamps, new Vector3(-3.3f, 0, -9.0f), 90);
        Prefab("LampPost", lamps, new Vector3(5.8f, 0, 6.8f), 225);
        Prefab("LampPost", lamps, new Vector3(-7.4f, 0, 5.4f), 180);
        Prefab("LampPost", lamps, new Vector3(-1.2f, 0, -30f), 90);
        Prefab("LampPost", lamps, new Vector3(8.4f, 0, 9.4f), 300);
        Prefab("LampPost", lamps, new Vector3(9.2f, 0, 20.4f), 60);
        foreach (Transform l in lamps) blockedDisc.Add(new Vector4(l.position.x, l.position.z, 0.6f, 0));

        void P(string n, float x, float z, float r, float s = 1f) { Prefab(n, root, new Vector3(x, 0, z), r, s); blockedDisc.Add(new Vector4(x, z, 1f, 0)); }
        P("Crate", 9.4f, 6.2f, 12); P("Crate", 9.5f, 7.1f, -8, 0.8f); P("Barrel", 10.6f, 6.4f, 0); P("Barrel", 17.2f, 5.9f, 40);
        P("Crate", 19.8f, 26.5f, 25); P("Barrel", 20.6f, 25.4f, 0); P("Crate", 9.0f, 28.5f, -30, 1.1f);
        P("Barrel", -16.8f, -3.3f, 0); P("Crate", -8.6f, 14.0f, 18);
        P("BrokenCart", -5.6f, 12.5f, 35);
        P("Bench", -4.4f, -4.6f, 40); P("Bench", 4.8f, 3.8f, 230);
        // graveyard (north-west corner)
        var rng = new System.Random(3);
        for (int i = 0; i < 9; i++)
        {
            float x = -21.5f + (i % 3) * 2.6f + (float)rng.NextDouble() * 0.6f, z = 24.5f + (i / 3) * 2.4f;
            P(i % 3 == 1 ? "GraveCross" : "GraveStone", x, z, 180 + ((float)rng.NextDouble() - 0.5f) * 18f);
        }
        // dead trees inside the village
        foreach (var t in new[] { new Vector3(-7, 0, -12), new Vector3(9, 0, -13), new Vector3(-19.5f, 0, 9), new Vector3(-4, 0, 27), new Vector3(17.5f, 0, -10) })
        { Prefab("DeadTree", root, t, (t.x * 37) % 360, 1f + Mathf.Abs(t.z % 3) * 0.1f); blockedDisc.Add(new Vector4(t.x, t.z, 1f, 0)); }

        // barricade in the alley (crawl under)
        var bm = NewMB(0.6f);
        bm.Box(VP.M("M_WoodDark"), new Vector3(6.25f, 1.32f, 17.6f), new Vector3(1.9f, 0.22f, 0.22f), 1f, Quaternion.Euler(0, 0, 4), bottom: true);
        for (int i = 0; i < 5; i++)
            bm.Box(VP.M("M_PlanksWall"), new Vector3(6.25f, 1.6f + i * 0.32f, 17.66f), new Vector3(1.8f, 0.24f, 0.04f), 1f, Quaternion.Euler(0, 0, (i % 2 == 0 ? 5 : -7)), bottom: true);
        bm.Box(VP.M("M_PlanksWall"), new Vector3(6.6f, 0.15f, 18.1f), new Vector3(0.6f, 0.3f, 0.5f), 0.8f);
        var bar = G.MeshObj("AlleyBarricade", root, bm, "AlleyBarricade", false, "Physical");
        HangingLamp(root, new Vector3(6.75f, 2.15f, 18.6f), new Color(1f, 0.66f, 0.4f), 1.4f, 4.5f, "AlleyLantern", 0.3f);
        G.Box(bar, new Vector3(6.25f, 2.35f, 17.62f), new Vector3(1.6f, 2.1f, 0.3f));
        G.Box(bar, new Vector3(6.6f, 0.15f, 18.1f), new Vector3(0.6f, 0.3f, 0.5f));
    }

    // ------------------------------------------------------------------ trees
    static void BuildTrees()
    {
        var root = G.Go("Forest", ENV, Vector3.zero).transform;
        var rng = new System.Random(77);
        var placed = new List<Vector2>();
        string[] kinds = { "Pine_A", "Pine_B", "Pine_C" };
        int n = 0;
        for (int i = 0; i < 6000 && n < 230; i++)
        {
            float x = (float)(rng.NextDouble() * 108 - 54), z = (float)(rng.NextDouble() * 132 - 78);
            bool inVillage = x > -25.5f && x < 25.5f && z > -23.5f && z < 33.5f;
            if (inVillage) continue;
            if (z < -19 && Mathf.Abs(x - RoadX(z)) < 4.5f) continue;
            if (new Vector2(x - 2.7f, z + 48.5f).magnitude < 5f) continue;
            if (new Vector2(x, z).magnitude > 68) continue;
            var p = new Vector2(x, z);
            if (placed.Any(q => (q - p).magnitude < 3.3f)) continue;
            placed.Add(p);
            var go = Prefab(kinds[rng.Next(3)], root, new Vector3(x, Height(x, z) - 0.05f, z), (float)rng.NextDouble() * 360, 0.85f + (float)rng.NextDouble() * 0.45f);
            n++;
        }
        log.AppendLine("trees " + n);
    }

    // ------------------------------------------------------------------ grass tufts
    static void BuildGrass()
    {
        var root = G.Go("GrassTufts", ENV, Vector3.zero).transform;
        var rng = new System.Random(5);
        var mat = VP.M("M_GrassTuft");
        float size = 16f; int total = 0;
        for (float x0 = -40; x0 < 40; x0 += size)
            for (float z0 = -64; z0 < 40; z0 += size)
            {
                var mb = new MB { MaxSeg = 10f };
                mb.ColorFn = (p, nn) => { float v = Mathf.Lerp(0.45f, 1.05f, Mathf.Clamp01((p.y - Height(p.x, p.z)) / 0.5f)); return new Color(v, v, v); };
                int count = 0;
                for (int i = 0; i < 160; i++)
                {
                    float x = x0 + (float)rng.NextDouble() * size, z = z0 + (float)rng.NextDouble() * size;
                    if (!IsFree(x, z, 0.3f)) continue;
                    bool inVillage = x > -24 && x < 24 && z > -22 && z < 32;
                    if (!inVillage && !(z < -19 && Mathf.Abs(x - RoadX(z)) < 8f)) continue;
                    float y = Height(x, z);
                    float s = 0.7f + (float)rng.NextDouble() * 0.6f, a = (float)rng.NextDouble() * 180f;
                    for (int k = 0; k < 2; k++)
                    {
                        var q = Quaternion.Euler(0, a + k * 90f, 0);
                        Vector3 r = q * Vector3.right * 0.35f * s, c = new Vector3(x, y, z);
                        mb.Quad(mat, c - r, c + r, c + r + Vector3.up * 0.5f * s, c - r + Vector3.up * 0.5f * s, 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
                    }
                    count++;
                }
                if (count == 0) continue;
                var go = G.MeshObj($"Grass_{(int)x0}_{(int)z0}", root, mb, $"Grass_{(int)x0}_{(int)z0}", false, "Default");
                total += count;
            }
        log.AppendLine("grass tufts " + total);
    }

    // ------------------------------------------------------------------ invisible boundaries
    static void BuildBoundaries()
    {
        var root = G.Go("InvisibleBoundaries", ENV, Vector3.zero, 0, G.L("Default")).transform;
        void Wall(string n, Vector3 a, Vector3 b)
        {
            Vector3 c = (a + b) / 2; Vector3 d = b - a;
            var go = G.Go(n, root, c + Vector3.up * 2.5f, -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg, G.L("Default"));
            G.Box(go, Vector3.zero, new Vector3(d.magnitude + 0.4f, 5f, 0.4f));
        }
        Wall("South_W", new Vector3(-24, 0, -22.2f), new Vector3(-1.8f, 0, -22.2f));
        Wall("South_E", new Vector3(1.8f, 0, -22.2f), new Vector3(24, 0, -22.2f));
        Wall("East", new Vector3(24.2f, 0, -22), new Vector3(24.2f, 0, 32));
        Wall("North", new Vector3(24, 0, 32.2f), new Vector3(-24, 0, 32.2f));
        Wall("West", new Vector3(-24.2f, 0, 32), new Vector3(-24.2f, 0, -22));
        // road corridor
        var left = new List<Vector3>(); var right = new List<Vector3>();
        for (float z = -72; z <= -22; z += 5) { left.Add(new Vector3(RoadX(z) - 6.5f, 0, z)); right.Add(new Vector3(RoadX(z) + 6.5f, 0, z)); }
        for (int i = 0; i < left.Count - 1; i++) { Wall("RoadL_" + i, left[i], left[i + 1]); Wall("RoadR_" + i, right[i], right[i + 1]); }
        Wall("RoadEnd", new Vector3(RoadX(-72) - 7, 0, -72), new Vector3(RoadX(-72) + 7, 0, -72));
        Wall("Corner_W", new Vector3(left[left.Count - 1].x, 0, -22), new Vector3(-1.8f, 0, -22.2f));
        Wall("Corner_E", new Vector3(right[right.Count - 1].x, 0, -22), new Vector3(1.8f, 0, -22.2f));
    }
}
