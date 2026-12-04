using System.Collections.Generic;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Dresses Ashgrove to feel recently emptied and unsettling while keeping visibility comfortable:
    /// - Switches exploration soundtrack from creaky Village_NightAmbience to clean cold WindAmbience (no fake house creaks).
    /// - Transforms the central Well into a genuinely sinister landmark (dark wet stone, collapsed crooked frame,
    ///   snapped rope, rusted iron chains, fingernail scratch marks on the rim, dark puddle, pulsing cold abyss glow).
    /// - Furnishes Post Office, Warden's House, Abandoned Council House, and Shed with story-appropriate PS1 props.
    /// - Adds April 14 hit-and-run clues (skid marks, shattered headlight glass) and the car-road southern boundary wall.
    /// </summary>
    public class VillageAtmosphereDresser : MonoBehaviour
    {
        public GameObject WarningBellObject { get; private set; }
        public LightFlicker WarningBellLamp { get; private set; }
        public WellHatchController WellHatch { get; private set; }

        private AudioSource musicAudio;
        private AudioClip cleanWindClip;
        private AudioClip hatchCreakClip;
        private AudioClip hatchUnlockClip;
        private bool applied;

        public void ApplyDressing(
            Transform envRoot,
            Transform lightingRoot,
            Transform housesRoot,
            MainManager mainManager,
            AudioClip windClip,
            AudioClip creakClip = null,
            AudioClip unlockClip = null)
        {
            if (applied) return;
            applied = true;
            cleanWindClip = windClip;
            hatchCreakClip = creakClip;
            hatchUnlockClip = unlockClip;

            TuneAtmosphereVisibility(envRoot, lightingRoot);
            ConfigureCleanAmbience(mainManager);
            DisableGrassCollisions(envRoot);
            RedesignScaryWell(envRoot);
            BuildCarRoadBoundary(envRoot);
            BuildDesertedStorytellingProps(envRoot, housesRoot);
            FurnishVillageInteriors(housesRoot);
        }

        private void Update()
        {
            if (musicAudio == null || !musicAudio.isPlaying || musicAudio.clip == null) return;

            bool isChaseMusic = musicAudio.clip.name.Contains("Chase");
            float targetVol = isChaseMusic ? 1.0f : 0.65f;
            float targetPitch = isChaseMusic ? 1.0f : 0.96f;

            musicAudio.volume = Mathf.MoveTowards(musicAudio.volume, targetVol, Time.deltaTime * 0.8f);
            musicAudio.pitch = Mathf.MoveTowards(musicAudio.pitch, targetPitch, Time.deltaTime * 0.5f);
        }

        private void ConfigureCleanAmbience(MainManager mainManager)
        {
            if (mainManager == null) return;
            var sources = mainManager.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null && sources[i].loop && sources[i].clip != null && sources[i].clip.name.Contains("Ambience"))
                {
                    musicAudio = sources[i];
                    // Replace creaky Village_NightAmbience with clean WindAmbience so there are no misleading looped creaks
                    if (cleanWindClip != null)
                    {
                        musicAudio.clip = cleanWindClip;
                        musicAudio.Play();
                    }
                    musicAudio.volume = 0.65f;
                    musicAudio.pitch = 0.96f;
                    break;
                }
            }
        }

        private void TuneAtmosphereVisibility(Transform envRoot, Transform lightingRoot)
        {
            // Moody deserted night that remains clearly readable on all monitors
            RenderSettings.ambientSkyColor = new Color(0.145f, 0.16f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.095f, 0.105f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.032f, 0.035f, 0.042f);
            RenderSettings.fogColor = new Color(0.055f, 0.062f, 0.080f);

            if (lightingRoot != null)
            {
                Transform moon = lightingRoot.Find("Moon");
                if (moon != null)
                {
                    var ml = moon.GetComponent<Light>();
                    if (ml != null) ml.intensity = 0.62f;
                }

                Transform litWin = lightingRoot.Find("LitWindows");
                if (litWin != null)
                {
                    foreach (var l in litWin.GetComponentsInChildren<Light>(true))
                        l.intensity *= 0.88f;
                }
            }

            if (envRoot != null)
            {
                Transform lamps = envRoot.Find("StreetLamps");
                if (lamps != null)
                {
                    var lights = lamps.GetComponentsInChildren<Light>(true);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        lights[i].intensity *= 0.88f;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Item 3: Remove Grass & Foliage Collisions
        private void DisableGrassCollisions(Transform envRoot)
        {
            if (envRoot == null) return;

            Transform grassTufts = envRoot.Find("GrassTufts");
            if (grassTufts != null)
            {
                var cols = grassTufts.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                    cols[i].enabled = false;
            }

            // Also disable MeshColliders on raised Leaves_* patches and any stray Grass_* meshes (never Ground_* terrain!)
            var allCols = envRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allCols.Length; i++)
            {
                string n = allCols[i].gameObject.name;
                if (n.StartsWith("Grass_") || n.StartsWith("Leaves_"))
                    allCols[i].enabled = false;
            }
        }

        // ------------------------------------------------------------------ Item 1: Car Road South Boundary Wall
        private void BuildCarRoadBoundary(Transform envRoot)
        {
            GameObject blocker = new GameObject("CarRoadSouthBlocker");
            if (envRoot != null) blocker.transform.SetParent(envRoot, true);
            blocker.transform.position = new Vector3(1.5f, 2.5f, -54.5f);
            blocker.layer = LayerMask.NameToLayer("Physical");
            var col = blocker.AddComponent<BoxCollider>();
            col.size = new Vector3(18f, 6f, 1.0f);
        }

        // ------------------------------------------------------------------ Item 6: Deep Well Shader + 3D Hinged Iron-Bound Hatch Lid
        private void RedesignScaryWell(Transform envRoot)
        {
            if (envRoot == null) return;
            Transform well = envRoot.Find("Well");
            if (well == null) return;

            // Keep the classic old well intact, noticeably larger and imposing on the square
            well.localScale = new Vector3(1.36f, 1.12f, 1.36f);

            // Realign WellDollSpot to sit cleanly on the south stone rim in front of the hatch (never overlapped by hatch hitbox!)
            GameObject mech = GameObject.Find("--- MECHANICS ---");
            if (mech != null)
            {
                Transform dollSpot = mech.transform.Find("Items/WellDollSpot");
                if (dollSpot != null)
                    dollSpot.position = new Vector3(0f, 0.98f, -1.46f);
            }

            // Hide shallow bottom cap (slot 1), hanging rope (slot 4) and bucket (slot 5) safely via alpha-discard
            // (NO mesh modification — preserves static batching!) so the 3D hatch and deep shaft have zero clipping.
            Transform wellMeshT = well.Find("WellMesh");
            if (wellMeshT != null)
            {
                var rend = wellMeshT.GetComponent<MeshRenderer>();
                if (rend != null)
                {
                    Material invisibleMat = CreateInvisibleDiscardMat();
                    var mats = rend.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        bool isBlackCap = mats[i] != null && mats[i].name.Contains("M_Black");
                        bool isRopeOrBucket = (i == 4 || i == 5);
                        if (isBlackCap || isRopeOrBucket)
                            mats[i] = invisibleMat;
                    }
                    rend.sharedMaterials = mats;
                }
            }

            // Locate vanilla top Lid collider so WellHatchController can enable/disable it as the hatch closes/opens
            Transform lidT = well.Find("Lid");
            Collider lidCol = lidT != null ? lidT.GetComponent<Collider>() : null;

            Material mWellStone = FindMaterial("M_WellStone", new Color(0.28f, 0.30f, 0.32f));
            Material mWoodDark = FindMaterial("M_WoodDark", new Color(0.20f, 0.14f, 0.11f));
            Material mPlanks = FindMaterial("M_PlanksWall", new Color(0.30f, 0.23f, 0.18f));
            Material mMetal = FindMaterial("M_MetalRust", new Color(0.24f, 0.22f, 0.21f));
            Material mIronDark = MakeFlatPs1Mat(new Color(0.14f, 0.14f, 0.16f));

            // 1. TRUE 3D PARALLAX WELL DEPTH DISC (sits at localY = 0.72, ABOVE Square cobblestone floor at y=0.07!)
            GameObject depthDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            depthDisc.name = "WellDepthDisc";
            depthDisc.transform.SetParent(well, false);
            depthDisc.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            depthDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            depthDisc.transform.localScale = new Vector3(1.80f, 1.80f, 1f);
            var discCol = depthDisc.GetComponent<Collider>();
            if (discCol != null) Destroy(discCol);

            Shader depthShader = Shader.Find("PS1/WellDepth");
            Material depthMat = null;
            if (depthShader != null)
            {
                depthMat = new Material(depthShader);
                Texture stoneTex = mWellStone != null && mWellStone.HasProperty("_BaseMap") ? mWellStone.GetTexture("_BaseMap") : null;
                if (stoneTex != null) depthMat.SetTexture("_BaseMap", stoneTex);

                Vector3 openingCenterWS = well.TransformPoint(new Vector3(0f, 0.72f, 0f));
                depthMat.SetVector("_WellCenterWS", new Vector4(openingCenterWS.x, openingCenterWS.y, openingCenterWS.z, 0f));
                depthMat.SetFloat("_WellRadiusWS", 0.87f * well.localScale.x);
                depthMat.SetFloat("_WellDepthWS", 15.0f);
                depthMat.SetColor("_WallTint", new Color(0.55f, 0.60f, 0.66f, 1f));
                depthMat.SetFloat("_RimLight", 0.90f);
                depthMat.SetFloat("_DepthFalloff", 0.30f);
                depthMat.SetColor("_WaterGlowColor", new Color(0.16f, 0.38f, 0.62f, 1f));
                depthMat.SetFloat("_WaterGlowStrength", 0.60f);
            }
            else
            {
                depthMat = MakeFlatPs1Mat(new Color(0.01f, 0.015f, 0.02f));
            }
            var discRend = depthDisc.GetComponent<MeshRenderer>();
            if (discRend != null) discRend.sharedMaterial = depthMat;

            // Subtle cold eerie glow right inside the well mouth (brightens when hatch swings open)
            GameObject deepLightGo = new GameObject("DeepWellGlow");
            deepLightGo.transform.SetParent(well, false);
            deepLightGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            Light dl = deepLightGo.AddComponent<Light>();
            dl.type = LightType.Point;
            dl.color = new Color(0.24f, 0.48f, 0.78f);
            dl.intensity = 0.25f;
            dl.range = 4.2f;
            dl.shadows = LightShadows.None;

            // 2. CIRCULAR DOUBLE-LEAF WOODEN WELL HATCH (two semicircular wooden shutters hinged on West & East!)
            // Fits the round stone rim cleanly (radius 0.94 covers the 0.86 inner pit and clears the x=+-1.05 roof posts).
            const float hatchRadius = 0.94f;
            const float hatchThick = 0.07f;
            const float hingeX = 0.92f;
            const float seamGap = 0.012f;

            // Root container for both shutters + padlock rotated 90 degrees horizontally around Y
            GameObject hatchInteractRoot = new GameObject("WellHatchInteract");
            hatchInteractRoot.transform.SetParent(well, false);
            hatchInteractRoot.transform.localPosition = new Vector3(0f, 0.855f, 0f);
            hatchInteractRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject leftHingeGo = new GameObject("WellHatchHinge_L");
            leftHingeGo.transform.SetParent(hatchInteractRoot.transform, false);
            leftHingeGo.transform.localPosition = new Vector3(-hingeX, 0f, 0f);
            leftHingeGo.transform.localRotation = Quaternion.identity;

            GameObject rightHingeGo = new GameObject("WellHatchHinge_R");
            rightHingeGo.transform.SetParent(hatchInteractRoot.transform, false);
            rightHingeGo.transform.localPosition = new Vector3(hingeX, 0f, 0f);
            rightHingeGo.transform.localRotation = Quaternion.identity;

            // Semicircular wooden shutter meshes
            CreateHalfDiscObject("WellHatchLeaf_L", leftHingeGo.transform, hatchRadius, hatchThick, false, hingeX, seamGap, mPlanks);
            CreateHalfDiscObject("WellHatchLeaf_R", rightHingeGo.transform, hatchRadius, hatchThick, true, -hingeX, seamGap, mPlanks);

            // Wooden cross-battens, forged iron strap hinges, and pull handles on BOTH semicircular leaves
            float[] zStraps = { -0.36f, 0.36f };
            for (int i = 0; i < zStraps.Length; i++)
            {
                float zs = zStraps[i];
                // Left leaf (extends +X from pivot x=0 to center seam x=hingeX-seamGap)
                MakeBox($"LeftWoodBatten_{i}", leftHingeGo.transform, new Vector3(0.46f, hatchThick + 0.014f, zs), new Vector3(0.76f, 0.024f, 0.14f), Quaternion.identity, mWoodDark, false);
                MakeBox($"LeftIronStrap_{i}", leftHingeGo.transform, new Vector3(0.32f, hatchThick + 0.026f, zs), new Vector3(0.54f, 0.016f, 0.075f), Quaternion.identity, mMetal, false);
                MakeBox($"LeftHingeKnuckle_{i}", leftHingeGo.transform, new Vector3(0.02f, hatchThick * 0.65f, zs), new Vector3(0.11f, 0.085f, 0.12f), Quaternion.identity, mIronDark, false);

                // Right leaf (extends -X from pivot x=0 to center seam x=-(hingeX-seamGap))
                MakeBox($"RightWoodBatten_{i}", rightHingeGo.transform, new Vector3(-0.46f, hatchThick + 0.014f, zs), new Vector3(0.76f, 0.024f, 0.14f), Quaternion.identity, mWoodDark, false);
                MakeBox($"RightIronStrap_{i}", rightHingeGo.transform, new Vector3(-0.32f, hatchThick + 0.026f, zs), new Vector3(0.54f, 0.016f, 0.075f), Quaternion.identity, mMetal, false);
                MakeBox($"RightHingeKnuckle_{i}", rightHingeGo.transform, new Vector3(-0.02f, hatchThick * 0.65f, zs), new Vector3(0.11f, 0.085f, 0.12f), Quaternion.identity, mIronDark, false);
            }

            // Center seam wood trim & iron lift handles on both shutters
            MakeBox("LeftSeamTrim", leftHingeGo.transform, new Vector3(hingeX - seamGap - 0.045f, hatchThick + 0.01f, 0f), new Vector3(0.07f, 0.02f, 1.72f), Quaternion.identity, mWoodDark, false);
            MakeBox("RightSeamTrim", rightHingeGo.transform, new Vector3(-(hingeX - seamGap - 0.045f), hatchThick + 0.01f, 0f), new Vector3(0.07f, 0.02f, 1.72f), Quaternion.identity, mWoodDark, false);
            MakeBox("LeftHandle", leftHingeGo.transform, new Vector3(hingeX - 0.16f, hatchThick + 0.055f, -0.22f), new Vector3(0.05f, 0.06f, 0.22f), Quaternion.identity, mMetal, false);
            MakeBox("RightHandle", rightHingeGo.transform, new Vector3(-(hingeX - 0.16f), hatchThick + 0.055f, -0.22f), new Vector3(0.05f, 0.06f, 0.22f), Quaternion.identity, mMetal, false);

            // Heavy Iron Padlock & Hasp bridging the center seam between the two wooden shutters (hidden once unlocked!)
            GameObject padlockGroup = new GameObject("WellPadlockGroup");
            padlockGroup.transform.SetParent(hatchInteractRoot.transform, false);
            padlockGroup.transform.localPosition = new Vector3(0f, hatchThick, -0.42f);
            MakeBox("PadlockHaspBar", padlockGroup.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.42f, 0.035f, 0.10f), Quaternion.identity, mMetal, false);
            MakeBox("PadlockShackle", padlockGroup.transform, new Vector3(0f, 0.08f, -0.05f), new Vector3(0.12f, 0.12f, 0.045f), Quaternion.identity, mMetal, false);
            MakeBox("PadlockBody", padlockGroup.transform, new Vector3(0f, 0.05f, -0.14f), new Vector3(0.18f, 0.14f, 0.20f), Quaternion.identity, mIronDark, false);

            // Trigger hitbox + Outline + Interactable over the circular double-leaf hatch
            // Sized cleanly over the round shutters so it is easily reachable from any side without overlapping WellDollSpot at z=-1.46!
            GameObject hatchHit = new GameObject("Hitbox");
            hatchHit.transform.SetParent(hatchInteractRoot.transform, false);
            hatchHit.layer = LayerMask.NameToLayer("Trigger");
            var hCol = hatchHit.AddComponent<BoxCollider>();
            hCol.isTrigger = true;
            hCol.center = new Vector3(0f, 0.25f, 0.05f);
            hCol.size = new Vector3(1.92f, 0.85f, 1.85f);

            var ol = hatchInteractRoot.AddComponent<Outline>();
            ol.OutlineWidth = 5f;
            ol.OutlineColor = new Color(0.85f, 0.92f, 1f);

            var hatchInter = hatchInteractRoot.AddComponent<Interactable>();
            hatchInter.SetPromptText("Locked Iron Well Hatch");

            WellHatch = well.gameObject.AddComponent<WellHatchController>();
            WellHatch.Initialize(leftHingeGo.transform, rightHingeGo.transform, padlockGroup, lidCol, depthMat, dl, hatchInter, hatchCreakClip, hatchUnlockClip);
        }

        /// <summary>
        /// Procedurally builds a true semicircular wooden hatch leaf mesh (16 arc segments) with crisp PS1 UVs & normals.
        /// </summary>
        private static GameObject CreateHalfDiscObject(
            string name,
            Transform parent,
            float radius,
            float thickness,
            bool isRightSide,
            float pivotOffsetX,
            float seamGap,
            Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("Default");

            Mesh mesh = BuildHalfDiscMesh(radius, thickness, isRightSide, pivotOffsetX, seamGap, 16);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh BuildHalfDiscMesh(float radius, float thickness, bool isRightSide, float pivotOffsetX, float seamGap, int segments)
        {
            Mesh m = new Mesh { name = isRightSide ? "WellHalfDisc_R" : "WellHalfDisc_L" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float startAngle = isRightSide ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f;
            float endAngle = isRightSide ? Mathf.PI * 0.5f : Mathf.PI * 1.5f;
            float seamX = (isRightSide ? seamGap : -seamGap) + pivotOffsetX;

            Vector3[] arcBot = new Vector3[segments + 1];
            Vector3[] arcTop = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, i / (float)segments);
                float wx = Mathf.Cos(a) * radius;
                if (isRightSide) wx = Mathf.Max(seamGap, wx);
                else wx = Mathf.Min(-seamGap, wx);
                float wz = Mathf.Sin(a) * radius;
                arcBot[i] = new Vector3(wx + pivotOffsetX, 0f, wz);
                arcTop[i] = new Vector3(wx + pivotOffsetX, thickness, wz);
            }

            Vector3 centerTop = new Vector3(seamX, thickness, 0f);
            Vector3 centerBot = new Vector3(seamX, 0f, 0f);

            // Top cap (+Y normal)
            int topCenterIdx = verts.Count;
            verts.Add(centerTop);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                verts.Add(arcTop[i]);
                uvs.Add(new Vector2((arcTop[i].x - pivotOffsetX) / (radius * 2f) + 0.5f, arcTop[i].z / (radius * 2f) + 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                tris.Add(topCenterIdx);
                tris.Add(topCenterIdx + 1 + i + 1);
                tris.Add(topCenterIdx + 1 + i);
            }

            // Bottom cap (-Y normal)
            int botCenterIdx = verts.Count;
            verts.Add(centerBot);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                verts.Add(arcBot[i]);
                uvs.Add(new Vector2((arcBot[i].x - pivotOffsetX) / (radius * 2f) + 0.5f, arcBot[i].z / (radius * 2f) + 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                tris.Add(botCenterIdx);
                tris.Add(botCenterIdx + 1 + i);
                tris.Add(botCenterIdx + 1 + i + 1);
            }

            // Outer curved rim
            for (int i = 0; i < segments; i++)
            {
                int b = verts.Count;
                verts.Add(arcBot[i]);
                verts.Add(arcTop[i]);
                verts.Add(arcTop[i + 1]);
                verts.Add(arcBot[i + 1]);
                float u0 = i / (float)segments;
                float u1 = (i + 1) / (float)segments;
                uvs.Add(new Vector2(u0, 0f));
                uvs.Add(new Vector2(u0, 0.2f));
                uvs.Add(new Vector2(u1, 0.2f));
                uvs.Add(new Vector2(u1, 0f));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            // Straight inner seam face (connecting arc[segments] back to arc[0])
            int s = verts.Count;
            verts.Add(arcBot[segments]);
            verts.Add(arcTop[segments]);
            verts.Add(arcTop[0]);
            verts.Add(arcBot[0]);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 0.2f));
            uvs.Add(new Vector2(1f, 0.2f));
            uvs.Add(new Vector2(1f, 0f));
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);

            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static Material CreateInvisibleDiscardMat()
        {
            Shader ps1 = Shader.Find("PS1/Lit");
            Material m = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 1f);
            m.EnableKeyword("_ALPHATEST_ON");
            return m;
        }

        // ------------------------------------------------------------------ Item 5: Rich Story Furniture in Interiors
        private void FurnishVillageInteriors(Transform housesRoot)
        {
            if (housesRoot == null) return;

            Material mWoodDark = FindMaterial("M_WoodDark", new Color(0.24f, 0.18f, 0.14f));
            Material mPlanks = FindMaterial("M_PlanksWall", new Color(0.38f, 0.31f, 0.24f));
            Material mPaper = FindMaterial("M_Paper", new Color(0.76f, 0.70f, 0.58f));
            Material mMissing = FindMaterial("M_PosterMissing", new Color(0.72f, 0.64f, 0.56f));
            Material mNotice = FindMaterial("M_Notice", new Color(0.74f, 0.68f, 0.58f));
            Material mMetal = FindMaterial("M_MetalRust", new Color(0.28f, 0.25f, 0.23f));
            Material mCloth = FindMaterial("M_DollDress", new Color(0.38f, 0.20f, 0.20f));
            Material mCandle = FindMaterial("M_Candle", new Color(0.88f, 0.82f, 0.68f));
            Material mFlame = FindMaterial("M_Flame", new Color(1f, 0.76f, 0.30f));

            // 1. HOUSE_POSTOFFICE — packed with undelivered mail, parcels, knocked-over chair, filing cabinet, wall posters
            Transform hPost = housesRoot.Find("House_PostOffice");
            if (hPost != null)
            {
                GameObject pf = new GameObject("PostOfficeExtraFurniture");
                pf.transform.SetParent(hPost, false);

                // Stacked undelivered parcels on counter & floor
                MakeBox("Parcel_1", pf.transform, new Vector3(1.55f, 1.33f, 2.15f), new Vector3(0.42f, 0.28f, 0.34f), Quaternion.Euler(0f, 14f, 0f), mPlanks, false);
                MakeBox("Parcel_2", pf.transform, new Vector3(1.58f, 1.56f, 2.12f), new Vector3(0.32f, 0.20f, 0.28f), Quaternion.Euler(0f, -18f, 0f), mPaper, false);
                MakeBox("Parcel_Floor_1", pf.transform, new Vector3(-2.15f, 0.36f, 1.85f), new Vector3(0.62f, 0.48f, 0.52f), Quaternion.Euler(0f, 8f, 0f), mPlanks, true);
                MakeBox("Parcel_Floor_2", pf.transform, new Vector3(-2.10f, 0.76f, 1.82f), new Vector3(0.48f, 0.36f, 0.42f), Quaternion.Euler(0f, -22f, 0f), mWoodDark, true);
                MakeBox("MailCrate_R", pf.transform, new Vector3(2.25f, 0.38f, -1.65f), new Vector3(0.65f, 0.52f, 0.55f), Quaternion.Euler(0f, -12f, 0f), mPlanks, true);

                // Rusty metal filing cabinet in back-right corner
                MakeBox("FilingCabinet", pf.transform, new Vector3(2.85f, 0.88f, 2.15f), new Vector3(0.55f, 1.52f, 0.62f), Quaternion.identity, mMetal, true);

                // Knocked-over wooden chair behind the counter (left in a hurry!)
                MakeBox("ToppledChairSeat", pf.transform, new Vector3(0.65f, 0.30f, 1.15f), new Vector3(0.44f, 0.08f, 0.44f), Quaternion.Euler(78f, 34f, 12f), mWoodDark, false);
                MakeBox("ToppledChairBack", pf.transform, new Vector3(0.82f, 0.42f, 1.05f), new Vector3(0.44f, 0.52f, 0.06f), Quaternion.Euler(14f, 34f, 78f), mWoodDark, false);

                // Wall notices & MISSING MIRA poster behind the counter + scattered envelopes on floor
                MakeBox("WallPoster_Missing", pf.transform, new Vector3(-1.35f, 1.85f, 2.77f), new Vector3(0.52f, 0.68f, 0.02f), Quaternion.Euler(0f, 0f, 3f), mMissing, false);
                MakeBox("WallPoster_Notice", pf.transform, new Vector3(1.25f, 1.82f, 2.77f), new Vector3(0.58f, 0.72f, 0.02f), Quaternion.Euler(0f, 0f, -4f), mNotice, false);
                MakeBox("SpilledMail_1", pf.transform, new Vector3(-0.35f, 0.13f, 0.55f), new Vector3(0.28f, 0.012f, 0.20f), Quaternion.Euler(0f, 42f, 0f), mPaper, false);
                MakeBox("SpilledMail_2", pf.transform, new Vector3(0.42f, 0.13f, 0.15f), new Vector3(0.26f, 0.012f, 0.18f), Quaternion.Euler(0f, -19f, 0f), mPaper, false);
                MakeBox("SpilledMail_3", pf.transform, new Vector3(-1.25f, 0.13f, -0.35f), new Vector3(0.30f, 0.012f, 0.22f), Quaternion.Euler(0f, 71f, 0f), mPaper, false);
            }

            // 2. HOUSE_WARDEN — interior wooden ceiling (hides stone chimney poking down from roof!) + cabin furniture
            Transform hWarden = housesRoot.Find("House_Warden");
            if (hWarden != null)
            {
                GameObject wf = new GameObject("WardenExtraFurniture");
                wf.transform.SetParent(hWarden, false);

                // Item 5: Flat wooden plank ceiling & rafters at y=2.74 above WardenLamp (y=2.25) so the stone chimney
                // poking down through the gable roof (y=2.80..4.00) is completely concealed from inside.
                MakeBox("WardenCeiling", wf.transform, new Vector3(0f, 2.74f, 0f), new Vector3(6.82f, 0.08f, 5.82f), Quaternion.identity, mWoodDark, false);
                MakeBox("WardenRafter_N", wf.transform, new Vector3(0f, 2.66f, 1.15f), new Vector3(6.75f, 0.14f, 0.18f), Quaternion.identity, mPlanks, false);
                MakeBox("WardenRafter_S", wf.transform, new Vector3(0f, 2.66f, -1.15f), new Vector3(6.75f, 0.14f, 0.18f), Quaternion.identity, mPlanks, false);

                MakeBox("Nightstand", wf.transform, new Vector3(-1.45f, 0.40f, 2.25f), new Vector3(0.48f, 0.56f, 0.45f), Quaternion.identity, mWoodDark, true);
                CreateCandleWithLight("NightstandCandle", wf.transform, new Vector3(-1.45f, 0.68f, 2.25f), mCandle, mFlame, new Color(1f, 0.68f, 0.35f), 0.9f, 3.6f);
                MakeBox("Footlocker", wf.transform, new Vector3(-2.30f, 0.32f, 0.15f), new Vector3(0.95f, 0.40f, 0.48f), Quaternion.identity, mPlanks, true);
                MakeBox("Firewood_1", wf.transform, new Vector3(-0.10f, 0.22f, 2.45f), new Vector3(0.55f, 0.22f, 0.36f), Quaternion.Euler(0f, 6f, 0f), mWoodDark, false);
                MakeBox("FloorRug", wf.transform, new Vector3(0.0f, 0.13f, 0.15f), new Vector3(2.2f, 0.015f, 1.5f), Quaternion.identity, mCloth, false);
                MakeBox("CoatRackPole", wf.transform, new Vector3(-2.85f, 0.98f, -2.35f), new Vector3(0.10f, 1.72f, 0.10f), Quaternion.identity, mWoodDark, true);
                MakeBox("WardenWallNote", wf.transform, new Vector3(1.60f, 1.75f, 2.77f), new Vector3(0.52f, 0.65f, 0.02f), Quaternion.Euler(0f, 0f, -5f), mMissing, false);
                MakeBox("DeskLedger", wf.transform, new Vector3(1.12f, 0.91f, 1.08f), new Vector3(0.28f, 0.03f, 0.36f), Quaternion.Euler(0f, -16f, 0f), mPaper, false);
            }

            // 3. HOUSE_ABANDONED (Council House) — interior ceiling + furnished meeting room + barricades pushed from inside!
            Transform hAband = housesRoot.Find("House_Abandoned");
            if (hAband != null)
            {
                GameObject af = new GameObject("CouncilInteriorFurniture");
                af.transform.SetParent(hAband, false);

                // Conceal roof chimney overhang inside Council House as well
                MakeBox("CouncilCeiling", af.transform, new Vector3(0f, 2.66f, 0f), new Vector3(7.82f, 0.08f, 5.82f), Quaternion.identity, mWoodDark, false);

                // Council chairs around the central table (one toppled!)
                MakeBox("CouncilChair_N", af.transform, new Vector3(0f, 0.45f, 1.55f), new Vector3(0.46f, 0.65f, 0.46f), Quaternion.identity, mWoodDark, true);
                MakeBox("CouncilChair_W", af.transform, new Vector3(-1.05f, 0.45f, 0.80f), new Vector3(0.46f, 0.65f, 0.46f), Quaternion.Euler(0f, 82f, 0f), mWoodDark, true);
                MakeBox("CouncilChair_E", af.transform, new Vector3(1.05f, 0.45f, 0.80f), new Vector3(0.46f, 0.65f, 0.46f), Quaternion.Euler(0f, -76f, 0f), mWoodDark, true);
                MakeBox("CouncilChair_Fallen", af.transform, new Vector3(-0.35f, 0.24f, -0.35f), new Vector3(0.46f, 0.65f, 0.46f), Quaternion.Euler(84f, 28f, 0f), mWoodDark, false);

                // Bookshelf & wall board inside Council room
                MakeBox("CouncilShelf_W", af.transform, new Vector3(-3.35f, 1.05f, 0.65f), new Vector3(0.45f, 1.85f, 1.65f), Quaternion.identity, mPlanks, true);
                MakeBox("CouncilLocker_E", af.transform, new Vector3(3.25f, 0.85f, 1.35f), new Vector3(0.55f, 1.45f, 0.85f), Quaternion.identity, mMetal, true);
                MakeBox("CouncilBoard", af.transform, new Vector3(0f, 1.75f, 2.76f), new Vector3(1.85f, 0.95f, 0.05f), Quaternion.identity, mWoodDark, false);
                MakeBox("CouncilBoardPoster", af.transform, new Vector3(-0.42f, 1.78f, 2.72f), new Vector3(0.48f, 0.62f, 0.02f), Quaternion.Euler(0f, 0f, 4f), mMissing, false);
                MakeBox("CouncilBoardNotice", af.transform, new Vector3(0.38f, 1.76f, 2.72f), new Vector3(0.52f, 0.64f, 0.02f), Quaternion.Euler(0f, 0f, -3f), mNotice, false);

                // Scattered papers on Council floor + second warm lantern light so room is moody & clearly visible
                MakeBox("CouncilFloorPaper_1", af.transform, new Vector3(0.65f, 0.13f, -0.55f), new Vector3(0.30f, 0.012f, 0.38f), Quaternion.Euler(0f, 31f, 0f), mPaper, false);
                MakeBox("CouncilFloorPaper_2", af.transform, new Vector3(-1.35f, 0.13f, -0.85f), new Vector3(0.28f, 0.012f, 0.36f), Quaternion.Euler(0f, -44f, 0f), mPaper, false);
                CreateCandleWithLight("CouncilCornerCandle", af.transform, new Vector3(2.45f, 0.14f, 1.95f), mCandle, mFlame, new Color(1f, 0.66f, 0.36f), 1.3f, 5.5f);
            }

            // 4. SHED — workbench, extra drum, stacked planks
            Transform shed = housesRoot.Find("Shed");
            if (shed != null)
            {
                GameObject sf = new GameObject("ShedExtraProps");
                sf.transform.SetParent(shed, false);

                MakeBox("ShedPlankStack", sf.transform, new Vector3(-1.45f, 0.22f, -0.85f), new Vector3(0.55f, 0.22f, 1.25f), Quaternion.Euler(0f, 6f, 0f), mPlanks, false);
                MakeBox("ShedBucket", sf.transform, new Vector3(1.25f, 0.26f, 0.45f), new Vector3(0.32f, 0.36f, 0.32f), Quaternion.identity, mMetal, false);
            }
        }

        private void BuildDesertedStorytellingProps(Transform envRoot, Transform housesRoot)
        {
            GameObject decorRoot = new GameObject("DesertedVillageDecor");
            if (envRoot != null) decorRoot.transform.SetParent(envRoot, true);

            Material mWoodDark = FindMaterial("M_WoodDark", new Color(0.24f, 0.18f, 0.14f));
            Material mPlanks = FindMaterial("M_PlanksWall", new Color(0.38f, 0.31f, 0.24f));
            Material mPaper = FindMaterial("M_Paper", new Color(0.76f, 0.70f, 0.58f));
            Material mMissing = FindMaterial("M_PosterMissing", new Color(0.72f, 0.64f, 0.56f));
            Material mMetal = FindMaterial("M_MetalRust", new Color(0.28f, 0.25f, 0.23f));
            Material mStone = FindMaterial("M_StoneWall", new Color(0.36f, 0.36f, 0.35f));
            Material mShingles = FindMaterial("M_RoofShingles", new Color(0.26f, 0.22f, 0.20f));
            Material mCandle = FindMaterial("M_Candle", new Color(0.88f, 0.82f, 0.68f));
            Material mFlame = FindMaterial("M_Flame", new Color(1f, 0.76f, 0.30f));
            Material mDarkSkid = MakeFlatPs1Mat(new Color(0.08f, 0.08f, 0.09f));
            Material mGlassShard = MakeFlatPs1Mat(new Color(0.62f, 0.76f, 0.84f));
            Material mRedCloth = MakeFlatPs1Mat(new Color(0.45f, 0.14f, 0.14f));

            // 1. APRIL 14 HIT-AND-RUN EVIDENCE near the road & village gate
            MakeBox("SkidMark_L", decorRoot.transform, new Vector3(-0.65f, 0.06f, -26.5f), new Vector3(0.28f, 0.015f, 5.2f), Quaternion.Euler(0f, -7f, 0f), mDarkSkid, false);
            MakeBox("SkidMark_R", decorRoot.transform, new Vector3(0.95f, 0.06f, -26.2f), new Vector3(0.28f, 0.015f, 5.2f), Quaternion.Euler(0f, -7f, 0f), mDarkSkid, false);
            MakeBox("GlassShard_1", decorRoot.transform, new Vector3(-0.9f, 0.065f, -23.4f), new Vector3(0.14f, 0.015f, 0.11f), Quaternion.Euler(0f, 34f, 0f), mGlassShard, false);
            MakeBox("GlassShard_2", decorRoot.transform, new Vector3(-1.3f, 0.065f, -23.1f), new Vector3(0.09f, 0.015f, 0.15f), Quaternion.Euler(0f, -22f, 0f), mGlassShard, false);
            MakeBox("GlassShard_3", decorRoot.transform, new Vector3(-0.5f, 0.065f, -22.9f), new Vector3(0.11f, 0.015f, 0.08f), Quaternion.Euler(0f, 61f, 0f), mGlassShard, false);
            MakeBox("BrokenGatePlank", decorRoot.transform, new Vector3(-2.6f, 0.12f, -21.6f), new Vector3(1.1f, 0.07f, 0.16f), Quaternion.Euler(8f, 38f, 12f), mPlanks, false);

            // 2. SCATTERED PAPERS & MISSING FLYERS
            Vector3[] paperSpots =
            {
                new Vector3(2.9f, 0.085f, -6.7f),
                new Vector3(4.2f, 0.085f, -7.2f),
                new Vector3(3.3f, 0.085f, -8.3f),
                new Vector3(8.8f, 0.085f, 0.2f),
                new Vector3(9.4f, 0.085f, 1.9f),
                new Vector3(-7.6f, 0.085f, -0.5f),
                new Vector3(-2.4f, 0.085f, 4.2f),
                new Vector3(1.8f, 0.085f, 12.6f)
            };
            for (int i = 0; i < paperSpots.Length; i++)
            {
                Material mat = (i % 3 == 0) ? mMissing : mPaper;
                MakeBox($"ScatteredPaper_{i}", decorRoot.transform, paperSpots[i], new Vector3(0.32f, 0.012f, 0.42f), Quaternion.Euler(0f, i * 47f + 15f, 0f), mat, false);
            }

            // 3. TOPPLED DEBRIS & MILD DECAY (keep cloth scrap near the sealed well; hatch itself is now closed on the rim)
            MakeBox("WellClothScrap", decorRoot.transform, new Vector3(-1.35f, 0.085f, 0.55f), new Vector3(0.28f, 0.015f, 0.24f), Quaternion.Euler(0f, 52f, 0f), mRedCloth, false);

            MakeBox("AbandonedDebris_1", decorRoot.transform, new Vector3(-13.8f, 0.16f, 14.2f), new Vector3(1.4f, 0.08f, 0.26f), Quaternion.Euler(14f, 22f, -12f), mPlanks, false);
            MakeBox("AbandonedDebris_2", decorRoot.transform, new Vector3(-7.4f, 0.10f, 14.6f), new Vector3(0.75f, 0.06f, 0.55f), Quaternion.Euler(5f, -35f, 0f), mShingles, false);
            MakeBox("AbandonedDebris_3", decorRoot.transform, new Vector3(-15.5f, 0.12f, 17.5f), new Vector3(0.9f, 0.08f, 0.65f), Quaternion.Euler(-6f, 18f, 8f), mShingles, false);
            MakeBox("ToppledCrate_Square", decorRoot.transform, new Vector3(-9.2f, 0.34f, -5.8f), new Vector3(0.72f, 0.68f, 0.72f), Quaternion.Euler(18f, 41f, 24f), mPlanks, true);
            MakeBox("ToppledCrate_Alley", decorRoot.transform, new Vector3(4.5f, 0.32f, 10.4f), new Vector3(0.68f, 0.64f, 0.68f), Quaternion.Euler(-12f, 27f, 16f), mWoodDark, true);
            MakeBox("FallenPlanks_Post", decorRoot.transform, new Vector3(10.8f, 0.11f, -3.4f), new Vector3(1.5f, 0.06f, 0.22f), Quaternion.Euler(3f, -48f, 0f), mPlanks, false);
            MakeBox("FallenShingles_Shed", decorRoot.transform, new Vector3(14.0f, 0.09f, 19.6f), new Vector3(0.85f, 0.04f, 0.65f), Quaternion.Euler(0f, 14f, 0f), mMetal, false);

            if (housesRoot != null)
            {
                Transform hAband = housesRoot.Find("House_Abandoned");
                if (hAband != null)
                {
                    MakeBox("ExtraBarricade_1", hAband, new Vector3(0.6f, 0.85f, -3.14f), new Vector3(1.5f, 0.18f, 0.06f), Quaternion.Euler(0f, 0f, -16f), mWoodDark, false);
                    MakeBox("ExtraBarricade_2", hAband, new Vector3(0.6f, 1.45f, -3.14f), new Vector3(1.5f, 0.18f, 0.06f), Quaternion.Euler(0f, 0f, 11f), mPlanks, false);

                    MakeBox("CouncilTableTop", hAband, new Vector3(0f, 0.82f, 0.8f), new Vector3(1.4f, 0.08f, 0.85f), Quaternion.identity, mWoodDark, true);
                    MakeBox("CouncilTableBase", hAband, new Vector3(0f, 0.42f, 0.8f), new Vector3(1.1f, 0.76f, 0.65f), Quaternion.identity, mWoodDark, true);
                    CreateCandleWithLight("CouncilCandle", hAband, new Vector3(-0.45f, 0.86f, 0.85f), mCandle, mFlame, new Color(1f, 0.68f, 0.36f), 1.65f, 5.8f);
                }
            }

            // 4. MIRA'S 9TH UNMARKED GRAVE LANDMARK
            GameObject graveMarker = new GameObject("MiraGraveLandmark");
            graveMarker.transform.SetParent(decorRoot.transform, true);
            graveMarker.transform.position = new Vector3(-16.1f, 0f, 29.1f);
            MakeBox("LoosePryStone", graveMarker.transform, new Vector3(0.0f, 0.10f, -0.35f), new Vector3(0.55f, 0.20f, 0.42f), Quaternion.Euler(4f, 16f, -5f), mStone, false);
            MakeBox("GraveCloth", graveMarker.transform, new Vector3(-0.35f, 0.06f, -0.15f), new Vector3(0.24f, 0.015f, 0.28f), Quaternion.Euler(0f, -28f, 0f), mRedCloth, false);
            CreateCandleWithLight("GraveVigilCandle", graveMarker.transform, new Vector3(0.38f, 0.05f, -0.35f), mCandle, mFlame, new Color(1f, 0.64f, 0.34f), 1.45f, 5.2f);

            // 5. VILLAGE WARNING BELL POST
            BuildWarningBellPost(decorRoot.transform, mWoodDark, mMetal, mCandle, mFlame);
        }

        private void BuildWarningBellPost(Transform parent, Material wood, Material metal, Material candle, Material flame)
        {
            GameObject post = new GameObject("VillageBellPost");
            post.transform.SetParent(parent, true);
            post.transform.position = new Vector3(-6.2f, 0f, 8.6f);
            post.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            MakeBox("PostVertical", post.transform, new Vector3(0f, 1.55f, 0f), new Vector3(0.22f, 3.1f, 0.22f), Quaternion.identity, wood, true);
            MakeBox("PostArm", post.transform, new Vector3(0.45f, 2.95f, 0f), new Vector3(1.1f, 0.16f, 0.18f), Quaternion.identity, wood, false);
            MakeBox("PostBrace", post.transform, new Vector3(0.32f, 2.65f, 0f), new Vector3(0.65f, 0.10f, 0.12f), Quaternion.Euler(0f, 0f, 40f), wood, false);

            GameObject bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "WarningBell";
            bell.transform.SetParent(post.transform, false);
            bell.transform.localPosition = new Vector3(0.75f, 2.48f, 0f);
            bell.transform.localScale = new Vector3(0.38f, 0.26f, 0.38f);
            bell.layer = LayerMask.NameToLayer("Physical");
            var rend = bell.GetComponent<MeshRenderer>();
            if (rend != null) rend.sharedMaterial = metal;

            MakeBox("BellRope", post.transform, new Vector3(0.75f, 1.50f, 0f), new Vector3(0.05f, 1.65f, 0.05f), Quaternion.identity, candle, false);

            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(bell.transform, false);
            hit.layer = LayerMask.NameToLayer("Trigger");
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0f, -3.2f, 0f);
            bc.size = new Vector3(4.2f, 8.5f, 4.2f);

            var ol = bell.AddComponent<Outline>();
            ol.OutlineWidth = 6f;
            ol.OutlineColor = new Color(1f, 0.85f, 0.45f);

            var inter = bell.AddComponent<Interactable>();
            inter.SetPromptText("Ring Warning Bell");

            WarningBellLamp = CreateCandleWithLight("BellPostLight", post.transform, new Vector3(0.18f, 2.35f, 0.18f), candle, flame, new Color(1f, 0.72f, 0.38f), 1.5f, 6.2f);
            WarningBellObject = bell;
        }

        public static Mesh StripTrianglesByBounds(Mesh source, System.Func<Vector3, bool> shouldRemoveVertexCentroid)
        {
            Mesh copy = Instantiate(source);
            Vector3[] verts = copy.vertices;
            for (int sub = 0; sub < copy.subMeshCount; sub++)
            {
                int[] tris = copy.GetTriangles(sub);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 c = (verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]) / 3f;
                    if (!shouldRemoveVertexCentroid(c))
                    {
                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }
                }
                copy.SetTriangles(kept, sub);
            }
            copy.RecalculateBounds();
            return copy;
        }

        private static LightFlicker CreateCandleWithLight(string name, Transform parent, Vector3 localPos, Material waxMat, Material flameMat, Color col, float intensity, float range)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            MakeBox("Wax", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.06f, 0.16f, 0.06f), Quaternion.identity, waxMat, false);
            MakeBox("Flame", root.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.03f, 0.06f, 0.03f), Quaternion.identity, flameMat, false);

            GameObject lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;

            return lightGo.AddComponent<LightFlicker>();
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool solidCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.layer = LayerMask.NameToLayer(solidCollider ? "Physical" : "Default");

            var rend = go.GetComponent<MeshRenderer>();
            if (rend != null && mat != null)
                rend.sharedMaterial = mat;

            if (!solidCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            return go;
        }

        private static Material FindMaterial(string matName, Color fallbackColor)
        {
            var mats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == matName)
                    return mats[i];
            }
            return MakeFlatPs1Mat(fallbackColor);
        }

        private static Material MakeFlatPs1Mat(Color color)
        {
            Shader ps1 = Shader.Find("PS1/Lit");
            Material m = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
            m.color = color;
            return m;
        }
    }
}
