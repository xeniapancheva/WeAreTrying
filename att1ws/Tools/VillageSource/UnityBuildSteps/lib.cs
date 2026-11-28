// ---- Shared helpers for the Village builder (concatenated in front of each step file) ----
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VP
{
    public const string Tex = "Assets/Textures/Village";
    public const string Mat = "Assets/Materials/Village";
    public const string Mdl = "Assets/Models/Village";
    public const string Pfb = "Assets/Prefabs/Village";
    public const string Snd = "Assets/Sounds/Effects/Village";
    public const string ScenePath = "Assets/Scenes/Village.unity";

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static Texture2D T(string name)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{name}.png");
        if (t == null) throw new Exception("Texture not found: " + name);
        return t;
    }

    public static Material M(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{Mat}/{name}.mat");
        if (m == null) throw new Exception("Material not found: " + name);
        return m;
    }

    public static AudioClip A(string path)
    {
        var a = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (a == null) throw new Exception("Audio not found: " + path);
        return a;
    }

    public static Mesh SaveMesh(Mesh mesh, string name)
    {
        EnsureFolder(Mdl);
        string path = $"{Mdl}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static void SetField(object obj, string field, object value)
    {
        var f = FindField(obj.GetType(), field);
        if (f == null) throw new Exception($"Field {field} not found on {obj.GetType().Name}");
        f.SetValue(obj, value);
    }

    public static T GetField<T>(object obj, string field)
    {
        var f = FindField(obj.GetType(), field);
        if (f == null) throw new Exception($"Field {field} not found on {obj.GetType().Name}");
        return (T)f.GetValue(obj);
    }

    static FieldInfo FindField(Type t, string field)
    {
        while (t != null)
        {
            var f = t.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null) return f;
            t = t.BaseType;
        }
        return null;
    }

    public static UnityEvent Ev(Component c, string field)
    {
        var e = GetField<UnityEvent>(c, field);
        if (e == null) { e = new UnityEvent(); SetField(c, field, e); }
        return e;
    }

    public static float Hash(float x, float y) => Mathf.Abs(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f) % 1f;
}

/// <summary>Mesh builder with sub-meshes per material, subdivided faces (for vertex lighting),
/// world-aligned UVs and vertex-colour ambient occlusion.</summary>
public class MB
{
    public List<Vector3> V = new List<Vector3>();
    public List<Vector3> N = new List<Vector3>();
    public List<Vector2> UV = new List<Vector2>();
    public List<Color> C = new List<Color>();
    public List<Material> Mats = new List<Material>();
    public List<List<int>> Tris = new List<List<int>>();
    public Func<Vector3, Vector3, Color> ColorFn = DefaultAO;
    public float MaxSeg = 1.0f;
    public Vector3 Offset = Vector3.zero;     // added to all positions (object-space)
    public Quaternion Rot = Quaternion.identity; // applied before Offset

    public static Color DefaultAO(Vector3 p, Vector3 n)
    {
        float ao = Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, p.y / 1.4f));
        if (n.y < -0.5f) ao *= 0.7f;
        float noise = 0.94f + 0.12f * VP.Hash(Mathf.Round(p.x * 2f), Mathf.Round(p.z * 2f + p.y * 3f));
        float v = Mathf.Clamp01(ao * noise);
        return new Color(v, v, v, 1);
    }

    public static Color Flat(Vector3 p, Vector3 n) => Color.white;

    int Sub(Material m)
    {
        int i = Mats.IndexOf(m);
        if (i < 0) { Mats.Add(m); Tris.Add(new List<int>()); i = Mats.Count - 1; }
        return i;
    }

    Vector3 Xf(Vector3 p) => Rot * p + Offset;

    /// <summary>Bilinear quad p00(bl) p10(br) p11(tr) p01(tl), front side = clockwise when seen.
    /// UVs: world projection on (uAxis, vAxis)/tile unless fit is given (0..1 rect).</summary>
    public void Quad(Material m, Vector3 p00, Vector3 p10, Vector3 p11, Vector3 p01, float tile,
        Vector3 uAxis, Vector3 vAxis, Rect? fit = null, int segU = -1, int segV = -1, Vector2 uvOffset = default)
    {
        float lu = Mathf.Max((p10 - p00).magnitude, (p11 - p01).magnitude);
        float lv = Mathf.Max((p01 - p00).magnitude, (p11 - p10).magnitude);
        int su = segU > 0 ? segU : Mathf.Max(1, Mathf.CeilToInt(lu / MaxSeg - 0.001f));
        int sv = segV > 0 ? segV : Mathf.Max(1, Mathf.CeilToInt(lv / MaxSeg - 0.001f));
        Vector3 n = Vector3.Cross(p01 - p00, p10 - p00);
        if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(p11 - p10, p00 - p10);
        n.Normalize();
        int s = Sub(m);
        int b = V.Count;
        for (int j = 0; j <= sv; j++)
        {
            float tv = (float)j / sv;
            for (int i = 0; i <= su; i++)
            {
                float tu = (float)i / su;
                Vector3 p = Vector3.Lerp(Vector3.Lerp(p00, p10, tu), Vector3.Lerp(p01, p11, tu), tv);
                Vector2 uv = fit.HasValue
                    ? new Vector2(fit.Value.x + fit.Value.width * tu, fit.Value.y + fit.Value.height * tv)
                    : new Vector2(Vector3.Dot(p, uAxis) / tile, Vector3.Dot(p, vAxis) / tile) + uvOffset;
                Vector3 wp = Xf(p);
                Vector3 wn = (Rot * n).normalized;
                V.Add(wp); N.Add(wn); UV.Add(uv); C.Add(ColorFn(wp, wn));
            }
        }
        var t = Tris[s];
        for (int j = 0; j < sv; j++)
            for (int i = 0; i < su; i++)
            {
                int v00 = b + j * (su + 1) + i, v10 = v00 + 1, v01 = v00 + su + 1, v11 = v01 + 1;
                t.Add(v00); t.Add(v01); t.Add(v11);
                t.Add(v00); t.Add(v11); t.Add(v10);
            }
    }

    /// <summary>Axis-aligned (optionally rotated) box with world-aligned UVs on every face.</summary>
    public void Box(Material m, Vector3 center, Vector3 size, float tile, Quaternion? rotation = null,
        bool bottom = false, bool top = true, Material topMat = null, Rect? fitSide = null, Rect? fitFront = null)
    {
        Quaternion q = rotation ?? Quaternion.identity;
        Vector3 h = size * 0.5f;
        Vector3 P(float x, float y, float z) => center + q * new Vector3(x, y, z);
        Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward;
        // +Z (front) and -Z (back)
        Quad(m, P(h.x, -h.y, h.z), P(-h.x, -h.y, h.z), P(-h.x, h.y, h.z), P(h.x, h.y, h.z), tile, -X, Y, fitFront);
        Quad(m, P(-h.x, -h.y, -h.z), P(h.x, -h.y, -h.z), P(h.x, h.y, -h.z), P(-h.x, h.y, -h.z), tile, X, Y, fitFront);
        // +X / -X
        Quad(m, P(h.x, -h.y, -h.z), P(h.x, -h.y, h.z), P(h.x, h.y, h.z), P(h.x, h.y, -h.z), tile, Z, Y, fitSide);
        Quad(m, P(-h.x, -h.y, h.z), P(-h.x, -h.y, -h.z), P(-h.x, h.y, -h.z), P(-h.x, h.y, h.z), tile, -Z, Y, fitSide);
        if (top) Quad(topMat ?? m, P(-h.x, h.y, -h.z), P(h.x, h.y, -h.z), P(h.x, h.y, h.z), P(-h.x, h.y, h.z), tile, X, Z);
        if (bottom) Quad(topMat ?? m, P(h.x, -h.y, -h.z), P(-h.x, -h.y, -h.z), P(-h.x, -h.y, h.z), P(h.x, -h.y, h.z), tile, -X, Z);
    }

    /// <summary>Open cylinder / cone around Y. inward = normals facing the axis.</summary>
    public void Cylinder(Material m, Vector3 baseC, float r0, float r1, float height, int sides, float tileU, float tileV,
        bool capTop = false, bool inward = false, float angle0 = 0f, int hSeg = -1, Material capMat = null)
    {
        int s = Sub(m);
        int hs = hSeg > 0 ? hSeg : Mathf.Max(1, Mathf.CeilToInt(height / MaxSeg));
        float circ = Mathf.PI * 2f * Mathf.Max(r0, r1);
        int b = V.Count;
        float slope = (r0 - r1) / Mathf.Max(0.0001f, height);
        for (int j = 0; j <= hs; j++)
        {
            float tv = (float)j / hs;
            float r = Mathf.Lerp(r0, r1, tv);
            for (int i = 0; i <= sides; i++)
            {
                float a = angle0 + Mathf.PI * 2f * i / sides;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 p = baseC + dir * r + Vector3.up * height * tv;
                Vector3 n = (dir + Vector3.up * slope).normalized;
                if (inward) n = -n;
                Vector3 wp = Xf(p); Vector3 wn = (Rot * n).normalized;
                V.Add(wp); N.Add(wn);
                UV.Add(new Vector2((float)i / sides * circ / tileU, height * tv / tileV));
                C.Add(ColorFn(wp, wn));
            }
        }
        var t = Tris[s];
        for (int j = 0; j < hs; j++)
            for (int i = 0; i < sides; i++)
            {
                int v00 = b + j * (sides + 1) + i, v10 = v00 + 1, v01 = v00 + sides + 1, v11 = v01 + 1;
                if (!inward) { t.Add(v00); t.Add(v01); t.Add(v11); t.Add(v00); t.Add(v11); t.Add(v10); }
                else { t.Add(v00); t.Add(v11); t.Add(v01); t.Add(v00); t.Add(v10); t.Add(v11); }
            }
        if (capTop && r1 > 0.001f)
        {
            int cs = Sub(capMat ?? m);
            int c0 = V.Count;
            Vector3 cp = Xf(baseC + Vector3.up * height); Vector3 cn = (Rot * Vector3.up).normalized;
            V.Add(cp); N.Add(cn); UV.Add(new Vector2(0.5f, 0.5f)); C.Add(ColorFn(cp, cn));
            for (int i = 0; i <= sides; i++)
            {
                float a = angle0 + Mathf.PI * 2f * i / sides;
                Vector3 p = baseC + new Vector3(Mathf.Cos(a) * r1, height, Mathf.Sin(a) * r1);
                Vector3 wp = Xf(p);
                V.Add(wp); N.Add(cn); UV.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f)); C.Add(ColorFn(wp, cn));
            }
            var ct = Tris[cs];
            for (int i = 0; i < sides; i++) { ct.Add(c0); ct.Add(c0 + 2 + i); ct.Add(c0 + 1 + i); }
        }
    }

    /// <summary>Flat annulus (ring) facing up.</summary>
    public void Ring(Material m, Vector3 c, float rIn, float rOut, int sides, float tile)
    {
        int s = Sub(m); int b = V.Count;
        for (int i = 0; i <= sides; i++)
        {
            float a = Mathf.PI * 2f * i / sides;
            Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            foreach (float r in new[] { rIn, rOut })
            {
                Vector3 p = c + d * r; Vector3 wp = Xf(p); Vector3 wn = (Rot * Vector3.up).normalized;
                V.Add(wp); N.Add(wn); UV.Add(new Vector2(p.x / tile, p.z / tile)); C.Add(ColorFn(wp, wn));
            }
        }
        var t = Tris[s];
        for (int i = 0; i < sides; i++)
        {
            int a0 = b + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
            t.Add(a0); t.Add(b1); t.Add(a1); t.Add(a0); t.Add(b0); t.Add(b1);
        }
    }

    /// <summary>Height-field grid (XZ) with given height function.</summary>
    public void Terrain(Material m, float x0, float z0, float x1, float z1, float cell, Func<float, float, float> height, float tile)
    {
        int s = Sub(m); int b = V.Count;
        int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / cell)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / cell));
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / nx), z = Mathf.Lerp(z0, z1, (float)j / nz);
                float y = height(x, z);
                float e = 0.25f;
                Vector3 n = new Vector3(height(x - e, z) - height(x + e, z), 2f * e, height(x, z - e) - height(x, z + e)).normalized;
                Vector3 p = new Vector3(x, y, z); Vector3 wp = Xf(p); Vector3 wn = (Rot * n).normalized;
                V.Add(wp); N.Add(wn); UV.Add(new Vector2(x / tile, z / tile));
                Color col = ColorFn(wp, wn);
                C.Add(col);
            }
        var t = Tris[s];
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int v00 = b + j * (nx + 1) + i, v10 = v00 + 1, v01 = v00 + nx + 1, v11 = v01 + 1;
                // alternate diagonal for less regular look
                if (((i + j) & 1) == 0) { t.Add(v00); t.Add(v01); t.Add(v11); t.Add(v00); t.Add(v11); t.Add(v10); }
                else { t.Add(v00); t.Add(v01); t.Add(v10); t.Add(v10); t.Add(v01); t.Add(v11); }
            }
    }

    /// <summary>Ribbon (road / path) along a polyline on the XZ plane.</summary>
    public void Ribbon(Material m, List<Vector3> pts, float width, float y, float tile, int across = 2, float step = 1f)
    {
        // resample
        var res = new List<Vector3>();
        for (int k = 0; k < pts.Count - 1; k++)
        {
            float len = Vector3.Distance(pts[k], pts[k + 1]);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int i = 0; i < n; i++) res.Add(Vector3.Lerp(pts[k], pts[k + 1], (float)i / n));
        }
        res.Add(pts[pts.Count - 1]);
        int s = Sub(m); int b = V.Count;
        float dist = 0;
        for (int k = 0; k < res.Count; k++)
        {
            Vector3 fwd = (k < res.Count - 1 ? res[k + 1] - res[k] : res[k] - res[k - 1]); fwd.y = 0; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
            if (k > 0) dist += Vector3.Distance(res[k], res[k - 1]);
            float wob = 1f + 0.12f * Mathf.Sin(dist * 0.9f) + 0.08f * Mathf.Sin(dist * 2.3f + 1f);
            for (int i = 0; i <= across; i++)
            {
                float t = (float)i / across - 0.5f;
                Vector3 p = res[k] + right * (t * width * wob); p.y = y;
                Vector3 wp = Xf(p); Vector3 wn = (Rot * Vector3.up).normalized;
                V.Add(wp); N.Add(wn); UV.Add(new Vector2(t * width / tile, dist / tile)); C.Add(ColorFn(wp, wn));
            }
        }
        var tr = Tris[s];
        for (int k = 0; k < res.Count - 1; k++)
            for (int i = 0; i < across; i++)
            {
                int v00 = b + k * (across + 1) + i, v10 = v00 + 1, v01 = v00 + across + 1, v11 = v01 + 1;
                tr.Add(v00); tr.Add(v01); tr.Add(v11); tr.Add(v00); tr.Add(v11); tr.Add(v10);
            }
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        mesh.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetColors(C);
        mesh.subMeshCount = Tris.Count;
        for (int i = 0; i < Tris.Count; i++) mesh.SetTriangles(Tris[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    public bool Empty => V.Count == 0;
}

public static class G
{
    public static GameObject Go(string name, Transform parent, Vector3 pos, float yRot = 0f, int layer = -1)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, yRot, 0);
        if (layer >= 0) go.layer = layer;
        return go;
    }

    public static int L(string n) => LayerMask.NameToLayer(n);

    /// <summary>Saves the builder's mesh and creates a renderer object with it.</summary>
    public static GameObject MeshObj(string name, Transform parent, MB mb, string meshAsset, bool collider, string layer = "Physical", string tag = null, Vector3 pos = default, float yRot = 0f)
    {
        var go = Go(name, parent, pos, yRot, L(layer));
        if (tag != null) go.tag = tag;
        var mesh = VP.SaveMesh(mb.ToMesh(meshAsset), meshAsset);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mb.Mats.ToArray();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    public static BoxCollider Box(GameObject go, Vector3 center, Vector3 size, bool trigger = false)
    {
        var bc = go.AddComponent<BoxCollider>();
        bc.center = center; bc.size = size; bc.isTrigger = trigger;
        return bc;
    }

    public static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        var go = Go(name, parent, pos);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        return l;
    }

    public static AudioSource Audio(GameObject go, AudioClip clip, bool loop, float volume, float maxDist, bool playOnAwake = false, float spatial = 1f)
    {
        var a = go.AddComponent<AudioSource>();
        a.clip = clip; a.loop = loop; a.volume = volume; a.playOnAwake = playOnAwake;
        a.spatialBlend = spatial; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1.5f; a.maxDistance = maxDist;
        a.outputAudioMixerGroup = Effects;
        return a;
    }

    public static UnityEngine.Audio.AudioMixerGroup Effects;

    public static Interactable Interact(GameObject go, string prompt)
    {
        var it = go.AddComponent<Interactable>();
        VP.SetField(it, "prompt", prompt);
        VP.Ev(it, "onInteraction");
        return it;
    }

    public static TriggerSequences Seq(GameObject go, List<Trigger> triggers, bool physical = false, bool selfDestruct = false, bool playerOnly = true)
    {
        var ts = go.AddComponent<TriggerSequences>();
        VP.SetField(ts, "isPhysical", physical);
        VP.SetField(ts, "selfDestructs", selfDestruct);
        VP.SetField(ts, "playerOnly", playerOnly);
        VP.SetField(ts, "triggers", triggers);
        return ts;
    }

    /// <summary>Physical trigger volume (layer Ignore so it never blocks interaction raycasts).</summary>
    public static TriggerSequences Zone(string name, Transform parent, Vector3 pos, Vector3 size, List<Trigger> triggers, bool selfDestruct = true)
    {
        var go = Go(name, parent, pos, 0, L("Ignore"));
        Box(go, Vector3.zero, size, true);
        return Seq(go, triggers, true, selfDestruct, true);
    }

    public static void On(UnityEvent e, UnityAction a) => UnityEventTools.AddPersistentListener(e, a);
    public static void OnBool(UnityEvent e, UnityAction<bool> a, bool v) => UnityEventTools.AddBoolPersistentListener(e, a, v);
    public static void OnFloat(UnityEvent e, UnityAction<float> a, float v) => UnityEventTools.AddFloatPersistentListener(e, a, v);
}

/// <summary>Factory for Trigger entries used by MainManager's queue.</summary>
public static class TR
{
    public const string You = "You";
    public const string Her = "<color=#FF0000>???</color>";

    static Trigger New(TriggerType t) => new Trigger { triggerType = t, customFunction = new UnityEvent() };

    public static Trigger Say(string speaker, string text, bool sub = true, bool flash = false, float flashLen = 2f, bool skippable = true)
    {
        var t = New(TriggerType.DisplayDialogue);
        t.displayDialogueSpeaker = speaker; t.displayDialogueContent = text; t.displayDialogueSub = sub;
        t.displayDialogueFlash = flash; t.displayDialogueFlashLength = flashLen; t.displayDialogueSkippable = skippable;
        return t;
    }

    public static Trigger Screen(Color from, Color to, float len, bool sub = false, bool flash = false, bool wait = true)
    {
        var t = New(TriggerType.ChangeScreen);
        t.changeScreenStartColor = from; t.changeScreenEndColor = to; t.changeScreenLength = len;
        t.changeScreenSub = sub; t.changeScreenFlash = flash; t.changeScreenWaitForCompletion = wait;
        return t;
    }

    public static Trigger Wait(float s, bool flash = false) { var t = New(TriggerType.Wait); t.waitLength = s; t.waitFlash = flash; return t; }

    public static Trigger Prompt(string text, Color c, bool sub = true, bool flash = true)
    { var t = New(TriggerType.DisplayPrompt); t.displayPromptPrompt = text; t.displayPromptColor = c; t.displayPromptSub = sub; t.displayPromptFlash = flash; return t; }

    public static Trigger TaskAdd(string s) { var t = New(TriggerType.ManageTasks); t.manageTasksType = ManageTasksType.AddTask; t.manageTasksTask = s; return t; }
    public static Trigger TaskRemove(string s) { var t = New(TriggerType.ManageTasks); t.manageTasksType = ManageTasksType.RemoveTask; t.manageTasksTask = s; return t; }
    public static Trigger TaskClear() { var t = New(TriggerType.ManageTasks); t.manageTasksType = ManageTasksType.ClearTasks; return t; }

    public static Trigger Item(string s, bool add) { var t = New(TriggerType.ManageInventory); t.manageInventoryItem = s; t.manageInventoryAddItem = add; return t; }

    public static Trigger CanDo(PlayerCanDoType type, bool v) { var t = New(TriggerType.PlayerCanDo); t.playerCanDoType = type; t.playerCanDoCanDo = v; return t; }

    public static Trigger MoveTo(Vector3 p) { var t = New(TriggerType.MovePlayer); t.movePlayerType = MovePlayerType.Location; t.movePlayerVector = p; return t; }
    public static Trigger MoveBy(Vector3 d) { var t = New(TriggerType.MovePlayer); t.movePlayerType = MovePlayerType.Direction; t.movePlayerVector = d; return t; }

    public static Trigger Jumpscare(Transform at, float len, AudioClip fx) { var t = New(TriggerType.JumpscareAt); t.jumpscareAtObject = at; t.jumpscareAtLength = len; t.jumpscareAtEffect = fx; return t; }

    public static Trigger Canvas(GameObject canvas, AudioClip fx, bool flash = false, float len = 0f)
    { var t = New(TriggerType.DisplayCanvas); t.displayCanvasCanvas = canvas; t.displayCanvasEffect = fx; t.displayCanvasFlash = flash; t.displayCanvasFlashLength = len; return t; }

    public static Trigger SoundAt(AudioSource src, AudioClip clip) { var t = New(TriggerType.PlaySound); t.playSoundLocal = true; t.playSoundSource = src; t.playSoundSound = clip; return t; }
    public static Trigger Sfx(AudioClip clip) { var t = New(TriggerType.PlaySound); t.playSoundLocal = false; t.playSoundIsEffect = true; t.playSoundSound = clip; return t; }
    public static Trigger Music(AudioClip clip) { var t = New(TriggerType.PlaySound); t.playSoundLocal = false; t.playSoundIsEffect = false; t.playSoundSound = clip; return t; }

    public static Trigger Obj(GameObject go, bool active) { var t = New(TriggerType.SetObject); t.setObjectObject = go; t.setObjectSetActive = active; return t; }

    public static Trigger Load(string scene, float len, bool save) { var t = New(TriggerType.LoadScene); t.loadSceneScene = scene; t.loadSceneLength = len; t.loadSceneSave = save; return t; }

    public static Trigger Ending(string title, string desc) { var t = New(TriggerType.DisplayEnding); t.displayEndingTitle = title; t.displayEndingDescription = desc; return t; }

    public static Trigger Glitch(GlitchEffectType type, float v) { var t = New(TriggerType.GlitchEffect); t.glitchEffectType = type; t.glitchEffectIntensity = v; return t; }

    public static Trigger Custom(Action<UnityEvent> setup) { var t = New(TriggerType.Custom); setup(t.customFunction); return t; }
}
