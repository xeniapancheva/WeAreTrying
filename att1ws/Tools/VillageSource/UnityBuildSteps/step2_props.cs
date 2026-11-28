
public static class Step2
{
    static StringBuilder log = new StringBuilder();

    static GameObject SavePrefab(GameObject go, string name)
    {
        string path = $"{VP.Pfb}/{name}.prefab";
        var p = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        log.AppendLine("prefab " + name);
        return p;
    }

    static GameObject Model(string name, MB mb, string meshName, Transform parent = null, Vector3 pos = default)
    {
        var go = G.Go(name, parent, pos, 0, G.L("Physical"));
        var mesh = VP.SaveMesh(mb.ToMesh(meshName), meshName);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mb.Mats.ToArray();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    public static string Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        VP.EnsureFolder(VP.Pfb);

        // ---------------- pines
        float[][] pineDefs = { new[] { 7f, 4f, 1.7f }, new[] { 9f, 5f, 2.0f }, new[] { 5.5f, 3f, 1.4f } };
        string[] pineNames = { "Pine_A", "Pine_B", "Pine_C" };
        for (int k = 0; k < 3; k++)
        {
            float H = pineDefs[k][0]; int layers = (int)pineDefs[k][1]; float R = pineDefs[k][2];
            var mb = new MB { MaxSeg = 1.5f };
            mb.ColorFn = (p, n) => { float v = Mathf.Lerp(0.35f, 1.05f, Mathf.Clamp01(p.y / H)); return new Color(v, v, v); };
            mb.Cylinder(VP.M("M_Bark"), Vector3.zero, 0.22f, 0.1f, H * 0.6f, 6, 1.2f, 1.2f);
            for (int i = 0; i < layers; i++)
            {
                float t = (float)i / layers;
                float y0 = H * (0.22f + 0.68f * t);
                float r = R * (1f - 0.75f * t);
                float h = H * 0.3f;
                float a0 = i * 0.7f;
                var ao = mb.ColorFn;
                mb.ColorFn = (p, n) => { float v = Mathf.Lerp(0.3f, 1.0f, Mathf.Clamp01((p.y - y0) / h)) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(p.y / H)); return new Color(v, v, v); };
                mb.Cylinder(VP.M("M_Pine"), new Vector3(0, y0, 0), r, 0f, h, 7, 1.5f, 1.5f, angle0: a0, hSeg: 2);
                mb.Cylinder(VP.M("M_Pine"), new Vector3(0, y0, 0), r, 0f, h * 0.55f, 7, 1.5f, 1.5f, inward: true, angle0: a0, hSeg: 1);
                mb.ColorFn = ao;
            }
            var go = Model(pineNames[k], mb, "P_" + pineNames[k]);
            var cap = go.AddComponent<CapsuleCollider>(); cap.radius = 0.3f; cap.height = 4f; cap.center = new Vector3(0, 2f, 0);
            SavePrefab(go, pineNames[k]);
        }

        // ---------------- dead tree
        {
            var mb = new MB { MaxSeg = 1.2f };
            mb.Cylinder(VP.M("M_Bark"), Vector3.zero, 0.25f, 0.12f, 4.5f, 6, 1.2f, 1.2f);
            var rng = new System.Random(4);
            for (int i = 0; i < 6; i++)
            {
                float y = 2.2f + i * 0.4f; float ang = i * 137f;
                mb.Rot = Quaternion.Euler(0, ang, -55f + (float)rng.NextDouble() * 20f);
                mb.Offset = new Vector3(0, y, 0);
                mb.Cylinder(VP.M("M_Bark"), Vector3.zero, 0.08f, 0.02f, 1.6f + (float)rng.NextDouble(), 4, 1f, 1f);
            }
            mb.Rot = Quaternion.identity; mb.Offset = Vector3.zero;
            // twigs: crossed alpha quads
            for (int i = 0; i < 3; i++)
            {
                mb.Rot = Quaternion.Euler(0, i * 60f, 0);
                mb.Quad(VP.M("M_DeadBranches"), new Vector3(-1.8f, 2.6f, 0), new Vector3(1.8f, 2.6f, 0), new Vector3(1.8f, 6.2f, 0), new Vector3(-1.8f, 6.2f, 0), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 2, 2);
            }
            mb.Rot = Quaternion.identity;
            var go = Model("DeadTree", mb, "P_DeadTree");
            var cap = go.AddComponent<CapsuleCollider>(); cap.radius = 0.3f; cap.height = 4f; cap.center = new Vector3(0, 2f, 0);
            SavePrefab(go, "DeadTree");
        }

        // ---------------- picket fence segment (2.5m along +X, starts at x=0)
        {
            var mb = new MB { MaxSeg = 1f };
            var wd = VP.M("M_WoodDark"); var pv = VP.M("M_PlanksVertical");
            mb.Box(wd, new Vector3(0.06f, 0.7f, 0), new Vector3(0.13f, 1.4f, 0.13f), 1f);
            mb.Box(wd, new Vector3(1.25f, 0.42f, -0.06f), new Vector3(2.5f, 0.09f, 0.05f), 1f);
            mb.Box(wd, new Vector3(1.25f, 1.0f, -0.06f), new Vector3(2.5f, 0.09f, 0.05f), 1f);
            var rng = new System.Random(9);
            for (float x = 0.18f; x < 2.45f; x += 0.21f)
            {
                if (rng.NextDouble() < 0.07) continue; // missing picket
                float h = 1.15f + (float)rng.NextDouble() * 0.12f;
                float tilt = ((float)rng.NextDouble() - 0.5f) * 6f;
                mb.Box(pv, new Vector3(x, h * 0.5f, -0.1f), new Vector3(0.1f, h, 0.025f), 1f, Quaternion.Euler(0, 0, tilt));
            }
            var go = Model("FenceSegment", mb, "P_FenceSegment");
            G.Box(go, new Vector3(1.25f, 0.7f, -0.05f), new Vector3(2.5f, 1.4f, 0.2f));
            SavePrefab(go, "FenceSegment");
        }

        // ---------------- tall board fence (2.5m, 2.3m high)
        {
            var mb = new MB { MaxSeg = 1f };
            mb.Box(VP.M("M_PlanksVertical"), new Vector3(1.25f, 1.15f, 0), new Vector3(2.5f, 2.3f, 0.05f), 1.2f);
            mb.Box(VP.M("M_WoodDark"), new Vector3(0.06f, 1.2f, 0.07f), new Vector3(0.12f, 2.4f, 0.1f), 1f);
            mb.Box(VP.M("M_WoodDark"), new Vector3(1.25f, 0.5f, 0.06f), new Vector3(2.5f, 0.1f, 0.06f), 1f);
            mb.Box(VP.M("M_WoodDark"), new Vector3(1.25f, 1.8f, 0.06f), new Vector3(2.5f, 0.1f, 0.06f), 1f);
            var go = Model("FenceTall", mb, "P_FenceTall");
            G.Box(go, new Vector3(1.25f, 1.7f, 0.02f), new Vector3(2.5f, 3.4f, 0.15f));
            SavePrefab(go, "FenceTall");
        }

        // ---------------- lamp post
        {
            var mb = new MB { MaxSeg = 1f };
            var wd = VP.M("M_WoodDark");
            mb.Box(wd, new Vector3(0, 1.6f, 0), new Vector3(0.16f, 3.2f, 0.16f), 1f);
            mb.Box(wd, new Vector3(0.0f, 3.05f, 0.42f), new Vector3(0.08f, 0.08f, 0.95f), 1f);
            mb.Box(wd, new Vector3(0.0f, 2.8f, 0.12f), new Vector3(0.06f, 0.06f, 0.5f), 1f, Quaternion.Euler(-35, 0, 0));
            // lantern
            mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 2.62f, 0.82f), new Vector3(0.28f, 0.05f, 0.28f), 1f, bottom: true);
            mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 3.0f, 0.82f), new Vector3(0.3f, 0.06f, 0.3f), 1f, bottom: true);
            mb.Box(VP.M("M_DarkMetal"), new Vector3(0, 2.94f, 0.82f), new Vector3(0.02f, 0.12f, 0.02f), 1f);
            var go = Model("LampPost", mb, "P_LampPost");
            G.Box(go, new Vector3(0, 1.6f, 0), new Vector3(0.2f, 3.2f, 0.2f));
            var glassMb = new MB { ColorFn = MB.Flat };
            glassMb.Box(VP.M("M_LampGlass"), new Vector3(0, 2.8f, 0.82f), new Vector3(0.22f, 0.32f, 0.22f), 1f, bottom: true, fitSide: new Rect(0, 0, 1, 1), fitFront: new Rect(0, 0, 1, 1));
            var glass = Model("Glass", glassMb, "P_LampGlass", go.transform);
            glass.layer = G.L("Default");
            var l = G.PointLight("Light", go.transform, new Vector3(0, 2.7f, 0.82f), new Color(1f, 0.68f, 0.38f), 2.6f, 9f);
            var fl = l.gameObject.AddComponent<LightFlicker>();
            VP.SetField(fl, "flickerAmount", 0.12f);
            VP.SetField(fl, "glowObject", glass);
            SavePrefab(go, "LampPost");
        }

        // ---------------- crate
        {
            var mb = new MB();
            mb.Box(VP.M("M_PlanksWall"), new Vector3(0, 0.4f, 0), new Vector3(0.8f, 0.8f, 0.8f), 0.8f);
            foreach (float s in new[] { -1f, 1f })
                mb.Box(VP.M("M_WoodDark"), new Vector3(0, 0.4f, s * 0.41f), new Vector3(0.82f, 0.1f, 0.03f), 1f);
            var go = Model("Crate", mb, "P_Crate");
            G.Box(go, new Vector3(0, 0.4f, 0), new Vector3(0.8f, 0.8f, 0.8f));
            SavePrefab(go, "Crate");
        }

        // ---------------- barrel
        {
            var mb = new MB { MaxSeg = 0.5f };
            mb.Cylinder(VP.M("M_PlanksVertical"), Vector3.zero, 0.3f, 0.3f, 0.95f, 9, 0.9f, 0.9f, capTop: true, capMat: VP.M("M_WoodDark"));
            foreach (float y in new[] { 0.15f, 0.8f })
                mb.Cylinder(VP.M("M_DarkMetal"), new Vector3(0, y, 0), 0.315f, 0.315f, 0.06f, 9, 1f, 1f, hSeg: 1);
            var go = Model("Barrel", mb, "P_Barrel");
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.32f; c.height = 0.95f; c.center = new Vector3(0, 0.475f, 0);
            SavePrefab(go, "Barrel");
        }

        // ---------------- grave (stone cross)
        {
            var mb = new MB();
            var st = VP.M("M_StoneWall");
            mb.Box(st, new Vector3(0, 0.1f, 0), new Vector3(0.6f, 0.2f, 0.35f), 0.8f);
            mb.Box(st, new Vector3(0, 0.75f, 0), new Vector3(0.16f, 1.1f, 0.14f), 0.8f);
            mb.Box(st, new Vector3(0, 1.0f, 0), new Vector3(0.6f, 0.15f, 0.14f), 0.8f);
            var go = Model("GraveCross", mb, "P_GraveCross");
            G.Box(go, new Vector3(0, 0.6f, 0), new Vector3(0.6f, 1.2f, 0.35f));
            SavePrefab(go, "GraveCross");

            var mb2 = new MB();
            mb2.Box(st, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.15f), 0.8f);
            mb2.Box(VP.M("M_Mud"), new Vector3(0, 0.06f, -0.8f), new Vector3(0.7f, 0.12f, 1.5f), 1.5f);
            var go2 = Model("GraveStone", mb2, "P_GraveStone");
            G.Box(go2, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.15f));
            SavePrefab(go2, "GraveStone");
        }

        // ---------------- broken cart
        {
            var mb = new MB { MaxSeg = 0.8f };
            var pl = VP.M("M_PlanksWall"); var wd = VP.M("M_WoodDark");
            mb.Box(pl, new Vector3(0, 0.75f, 0), new Vector3(1.3f, 0.08f, 2.2f), 1f, Quaternion.Euler(0, 0, 8));
            mb.Box(pl, new Vector3(0.66f, 0.97f, 0), new Vector3(0.06f, 0.4f, 2.2f), 1f, Quaternion.Euler(0, 0, 8));
            mb.Box(pl, new Vector3(-0.62f, 0.85f, 0), new Vector3(0.06f, 0.4f, 2.2f), 1f, Quaternion.Euler(0, 0, 8));
            mb.Box(wd, new Vector3(0.1f, 0.35f, 1.6f), new Vector3(0.08f, 0.08f, 1.6f), 1f, Quaternion.Euler(-12, 0, 0));
            mb.Box(wd, new Vector3(-0.3f, 0.32f, 1.6f), new Vector3(0.08f, 0.08f, 1.6f), 1f, Quaternion.Euler(-12, 0, 0));
            mb.Rot = Quaternion.Euler(0, 0, 90); mb.Offset = new Vector3(0.75f, 0.45f, -0.4f);
            mb.Cylinder(wd, new Vector3(0, -0.05f, 0), 0.45f, 0.45f, 0.1f, 10, 1f, 1f, capTop: true, hSeg: 1);
            mb.Rot = Quaternion.Euler(10, 30, 0); mb.Offset = new Vector3(-1.1f, 0.06f, 0.3f);
            mb.Cylinder(wd, new Vector3(0, -0.05f, 0), 0.45f, 0.45f, 0.1f, 10, 1f, 1f, capTop: true, hSeg: 1);
            mb.Rot = Quaternion.identity; mb.Offset = Vector3.zero;
            var go = Model("BrokenCart", mb, "P_BrokenCart");
            G.Box(go, new Vector3(0, 0.6f, 0.2f), new Vector3(1.5f, 1.2f, 2.6f));
            SavePrefab(go, "BrokenCart");
        }

        // ---------------- bench
        {
            var mb = new MB();
            var wd = VP.M("M_WoodDark");
            mb.Box(VP.M("M_PlanksWall"), new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.07f, 0.4f), 1f);
            foreach (float x in new[] { -0.65f, 0.65f }) mb.Box(wd, new Vector3(x, 0.22f, 0), new Vector3(0.08f, 0.45f, 0.35f), 1f);
            var go = Model("Bench", mb, "P_Bench");
            G.Box(go, new Vector3(0, 0.25f, 0), new Vector3(1.6f, 0.5f, 0.4f));
            SavePrefab(go, "Bench");
        }

        // ---------------- apparition (tall thin figure), feet at origin, facing +Z
        {
            var mb = new MB { MaxSeg = 0.6f };
            mb.ColorFn = (p, n) => { float v = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(p.y / 2.4f)); return new Color(v, v, v); };
            var cl = VP.M("M_FigureCloth");
            // legs
            mb.Box(cl, new Vector3(-0.1f, 0.5f, 0), new Vector3(0.09f, 1.0f, 0.09f), 0.5f);
            mb.Box(cl, new Vector3(0.1f, 0.5f, 0), new Vector3(0.09f, 1.0f, 0.09f), 0.5f);
            // shroud
            mb.Cylinder(cl, new Vector3(0, 0.55f, 0), 0.38f, 0.2f, 1.55f, 7, 0.8f, 0.8f, hSeg: 3);
            mb.Cylinder(cl, new Vector3(0, 0.55f, 0), 0.38f, 0.2f, 0.9f, 7, 0.8f, 0.8f, inward: true, hSeg: 1);
            // shoulders
            mb.Box(cl, new Vector3(0, 2.05f, 0), new Vector3(0.56f, 0.14f, 0.2f), 0.5f);
            // long arms hanging down
            mb.Box(cl, new Vector3(-0.31f, 1.45f, 0.02f), new Vector3(0.08f, 1.25f, 0.08f), 0.5f, Quaternion.Euler(0, 0, -4));
            mb.Box(cl, new Vector3(0.31f, 1.45f, 0.02f), new Vector3(0.08f, 1.25f, 0.08f), 0.5f, Quaternion.Euler(0, 0, 4));
            // fingers
            for (int i = 0; i < 3; i++)
            {
                mb.Box(cl, new Vector3(-0.37f + i * 0.025f, 0.72f, 0.03f), new Vector3(0.015f, 0.2f, 0.015f), 0.5f);
                mb.Box(cl, new Vector3(0.32f + i * 0.025f, 0.72f, 0.03f), new Vector3(0.015f, 0.2f, 0.015f), 0.5f);
            }
            // neck + head (face on +Z)
            mb.Box(cl, new Vector3(0, 2.17f, 0), new Vector3(0.08f, 0.14f, 0.08f), 0.5f);
            mb.Box(cl, new Vector3(0, 2.4f, -0.01f), new Vector3(0.27f, 0.36f, 0.27f), 0.5f);
            mb.ColorFn = MB.Flat;
            mb.Quad(VP.M("M_FigureFace"), new Vector3(0.12f, 2.24f, 0.137f), new Vector3(-0.12f, 2.24f, 0.137f), new Vector3(-0.12f, 2.56f, 0.137f), new Vector3(0.12f, 2.56f, 0.137f), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
            var go = Model("Apparition", mb, "P_Apparition");
            go.layer = G.L("Default");
            SavePrefab(go, "Apparition");
        }

        // ---------------- doll model (origin at bottom, ~0.32m), face on +Z
        {
            var mb = new MB { MaxSeg = 0.2f, ColorFn = MB.Flat };
            var dress = VP.M("M_DollDress"); var face = VP.M("M_DollFace"); var cl = VP.M("M_Candle");
            mb.Cylinder(dress, new Vector3(0, 0.05f, 0), 0.085f, 0.04f, 0.16f, 7, 0.2f, 0.2f, capTop: true, hSeg: 1);
            mb.Box(cl, new Vector3(-0.03f, 0.03f, 0), new Vector3(0.025f, 0.06f, 0.025f), 0.2f);
            mb.Box(cl, new Vector3(0.03f, 0.03f, 0), new Vector3(0.025f, 0.06f, 0.025f), 0.2f);
            mb.Box(dress, new Vector3(-0.065f, 0.15f, 0), new Vector3(0.022f, 0.09f, 0.022f), 0.2f, Quaternion.Euler(0, 0, -20));
            mb.Box(dress, new Vector3(0.065f, 0.15f, 0), new Vector3(0.022f, 0.09f, 0.022f), 0.2f, Quaternion.Euler(0, 0, 20));
            mb.Box(face, new Vector3(0, 0.265f, 0), new Vector3(0.1f, 0.1f, 0.09f), 0.1f, topMat: VP.M("M_WoodDark"), fitSide: new Rect(0.0f, 0.85f, 0.1f, 0.1f), fitFront: new Rect(0.0f, 0.85f, 0.1f, 0.1f));
            mb.Quad(face, new Vector3(0.05f, 0.215f, 0.046f), new Vector3(-0.05f, 0.215f, 0.046f), new Vector3(-0.05f, 0.315f, 0.046f), new Vector3(0.05f, 0.315f, 0.046f), 1f, Vector3.right, Vector3.up, new Rect(0, 0, 1, 1), 1, 1);
            var go = Model("DollModel", mb, "P_Doll");
            SavePrefab(go, "DollModel");
        }

        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
