using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Orchestrates the finalized Variant B 4-Act story of ASHGROVE across every building on the map:
    /// - Backstory: 3 years ago on April 14, the protagonist accidentally struck Mira in the fog at the gate,
    ///   panicked, hid her in the well, and fled—repressing the memory. The frightened Council bolted an iron
    ///   hatch over the well and locked the Well Hatch Key inside their boarded house.
    /// - 5 physical readable notes (NoticeBoard, Diary, PostmanNote, ShedNote, CouncilLetter) using LMB to close.
    /// - Watertight chain: PostOffice (PostmanNote) -> NorthHouse (Thomas quiet-check) -> Shed (Doll + Crowbar + ShedNote)
    ///   -> NW Graveyard (pry 9th unmarked grave with Crowbar -> Council Key + Mira's Locket + scare)
    ///   -> Abandoned Council House (Crowbar boards + Council Key lock -> CouncilLetter + Well Hatch Key).
    /// - Act IV Finale: Placing the doll locks the Village Gate! Either ring the Warning Bell (Path A -> Loop Ending)
    ///   or unlock & open the Well Hatch with the Well Hatch Key to free Mira's soul (Path B -> True Dawn Ending).
    /// </summary>
    public class ExpandedStoryController : MonoBehaviour
    {
        public const string ItemCrowbar = "Crowbar";
        public const string ItemCouncilKey = "Council Key";
        public const string ItemLocket = "Mira's Locket";
        public const string ItemWellHatchKey = "Well Hatch Key";

        public const string TaskNorthHouse = "Talk to Old Thomas (north house)";
        public const string TaskGraveyard = "9th grave (NW) -> Council Key";
        public const string TaskCouncilHouse = "Council house (Crowbar + Key)";
        public const string TaskBreakCurseBell = "Ring Warning Bell (NW square)!";
        public const string TaskUnlockWell = "Unlock Well Hatch [E] (or ring bell)!";
        public const string TaskRunToCar = "Gate open! Return to the car!";

        public bool ThomasSpoken { get; private set; }
        public bool GravePried { get; private set; }
        public bool BoardsPried { get; private set; }
        public bool AbandonedOpened { get; private set; }
        public bool ChaseCurseBroken { get; private set; }
        public bool WellFreed { get; private set; }
        public bool DollPlacedOnWell { get; private set; }

        private Transform housesRoot;
        private Transform itemsRoot;
        private Transform apparitionsRoot;
        private GameObject killerObj;
        private AdaptiveKillerAI adaptiveKiller;
        private RunMemoryDDA runMemory;
        private GazeGlitchAdapter gazeAdapter;
        private BinaryMovement gateLeaf;
        private GameObject warningBellObj;
        private WellHatchController wellHatch;

        private AudioClip breathingClip;
        private AudioClip bellClip;
        private AudioClip itemClip;
        private AudioClip openDoorClip;
        private AudioClip whisperClip;
        private AudioClip carEscapeClip;
        private AudioClip paperClip;
        private AudioClip crowbarPryClip;

        private GameObject noteCanvasClone;
        private TextMeshProUGUI noteCanvasText;
        private GameObject graveFigure;
        private GameObject chaseEventsObj;
        private GameObject vanillaCarEscape;
        private GameObject carObj;
        private bool postOfficeNoteActivated;
        private bool act3StalkingStarted;
        private bool endingTriggered;
        private float carBoundaryCooldown;

        public void Configure(
            Transform houses,
            Transform items,
            Transform apparitions,
            Transform mechRoot,
            GameObject car,
            GameObject killer,
            AdaptiveKillerAI adaptive,
            RunMemoryDDA memory,
            GazeGlitchAdapter gaze,
            BinaryMovement gate,
            GameObject bellObj,
            WellHatchController hatchCtrl,
            AudioClip breathing,
            AudioClip bell,
            AudioClip itemSfx,
            AudioClip doorSfx,
            AudioClip whisper,
            AudioClip carSfx,
            AudioClip paperSfx,
            AudioClip crowbarSfx = null)
        {
            housesRoot = houses;
            itemsRoot = items;
            apparitionsRoot = apparitions;
            carObj = car;
            killerObj = killer;
            adaptiveKiller = adaptive;
            runMemory = memory;
            gazeAdapter = gaze;
            gateLeaf = gate;
            warningBellObj = bellObj;
            wellHatch = hatchCtrl;

            breathingClip = breathing;
            bellClip = bell;
            itemClip = itemSfx;
            openDoorClip = doorSfx;
            whisperClip = whisper;
            carEscapeClip = carSfx;
            paperClip = paperSfx;
            crowbarPryClip = crowbarSfx != null ? crowbarSfx : CreateProceduralCrowbarClip();

            // Find inactive ChaseEvents & CarEscape cleanly via Transform.Find (never fails on inactive GameObjects!)
            if (mechRoot != null)
            {
                Transform ce = mechRoot.Find("ChaseEvents");
                if (ce != null)
                {
                    chaseEventsObj = ce.gameObject;
                    Transform esc = ce.Find("CarEscape");
                    if (esc != null) vanillaCarEscape = esc.gameObject;
                }
            }

            SetupReusableNoteScreen();
            SetupPostOfficeNote();
            SetupNorthHouseThomas();
            SetupShedCrowbarAndNote();
            SetupGraveyardUnmarkedGrave();
            SetupAbandonedCouncilHouse();
            SetupWellSealAndWarningBell();

            if (MainManager.Instance != null)
            {
                MainManager.Instance.OnTaskChanged += HandleTaskChanged;
                MainManager.Instance.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        private void OnDisable()
        {
            if (MainManager.Instance != null)
            {
                MainManager.Instance.OnTaskChanged -= HandleTaskChanged;
                MainManager.Instance.OnInventoryChanged -= HandleInventoryChanged;
            }
        }

        private void Update()
        {
            if (MainManager.Instance == null || MainManager.Instance.IsPaused) return;

            // Item 1: Soft warning + turn-back boundary right behind the car on the pitch-black forest road
            if (carBoundaryCooldown > 0f)
                carBoundaryCooldown -= Time.deltaTime;

            if (PlayerBehaviorTracker.Instance != null && PlayerBehaviorTracker.Instance.Player != null)
            {
                var pl = PlayerBehaviorTracker.Instance.Player;
                Vector3 p = pl.transform.position;
                if (p.z < -52.6f && !DollPlacedOnWell)
                {
                    if (carBoundaryCooldown <= 0f && !MainManager.Instance.IsExecutingTriggers)
                    {
                        carBoundaryCooldown = 5.0f;
                        QueueDialogue("You", "It's pitch black down the forest road... There's no point going that way.", true, true, 2.8f);
                    }
                    if (p.z < -53.8f)
                        pl.SetPosition(new Vector3(p.x, p.y, -53.2f));
                }
            }

            // Detect Act IV chase start (Doll placed on WellDollSpot -> ChaseEvents active, works even after debug hotkeys!)
            if (!DollPlacedOnWell && chaseEventsObj != null && chaseEventsObj.activeInHierarchy)
            {
                OnDollPlacedAtWell();
            }

            // Item 3 fix: reliably trigger Ending A or B as soon as the player reaches the Car after breaking the gate curse
            // (never blocked by IsExecutingTriggers or inactive TriggerSequences!)
            if (ChaseCurseBroken && !endingTriggered && PlayerBehaviorTracker.Instance != null && PlayerBehaviorTracker.Instance.Player != null)
            {
                Vector3 p = PlayerBehaviorTracker.Instance.Player.transform.position;
                Vector3 carPos = carObj != null ? carObj.transform.position : new Vector3(2.7f, 0f, -48.5f);
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(carPos.x, 0f, carPos.z)) < 6.2f)
                {
                    TriggerCarEscapeEnding();
                }
            }
        }

        private void TriggerCarEscapeEnding()
        {
            if (endingTriggered) return;
            endingTriggered = true;
            StartCoroutine(PlayCarEndingRoutine(WellFreed));
        }

        private void HandleTaskChanged(string task, bool added)
        {
            if (!added || string.IsNullOrEmpty(task)) return;

            if (task.Contains("0413") && !postOfficeNoteActivated)
            {
                postOfficeNoteActivated = true;
                PlayerBehaviorTracker.Instance?.SetAct(2);
                MainManager.Instance.AddTask(TaskNorthHouse);
            }
        }

        private void HandleInventoryChanged(string itemName, bool added)
        {
            if (added && itemName == "Doll" && !act3StalkingStarted)
            {
                act3StalkingStarted = true;
                PlayerBehaviorTracker.Instance?.SetAct(3);
            }
        }

        // ------------------------------------------------------------------ Act IV: Endless Chase Until Condition Met!
        private void OnDollPlacedAtWell()
        {
            DollPlacedOnWell = true;
            PlayerBehaviorTracker.Instance?.SetAct(4);
            PlayerBehaviorTracker.Instance?.SetFinalChase(true);

            // Spawn Mira much closer — in the northern alley mouth (~12m from the well) so her silhouette immediately
            // emerges from the fog onto the square in both branches!
            if (killerObj != null)
            {
                Vector3 closeSpawn = new Vector3(0.6f, 0.05f, 12.2f);
                if (NavMesh.SamplePosition(closeSpawn, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
                    closeSpawn = hit.position;

                var agent = killerObj.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                    agent.Warp(closeSpawn);
                else
                    killerObj.transform.position = closeSpawn;

                killerObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            if (adaptiveKiller != null)
            {
                adaptiveKiller.enabled = true;
                adaptiveKiller.IsAct3StalkMode = false;
                adaptiveKiller.ForceState(KillerFsmState.Chase);
            }

            // Lock the Village Gate & block CarEscape until the player completes the break-out condition!
            if (gateLeaf != null)
            {
                if (gateLeaf.IsOpened) gateLeaf.ForceClose();
                gateLeaf.IsLocked = true;
            }
            if (vanillaCarEscape != null)
                vanillaCarEscape.SetActive(false);

            runMemory?.MarkRitualCompleted();

            bool hasWellKey = MainManager.Instance.HasItem(ItemWellHatchKey);
            if (hasWellKey && wellHatch != null)
            {
                if (wellHatch.HatchInteractable != null)
                    wellHatch.HatchInteractable.SetPromptText("Unlock & Open Well Hatch");
                MainManager.Instance.ClearTasks();
                MainManager.Instance.AddTask(TaskUnlockWell);
                QueueDialogue("You", "She's coming out of the fog! Unlock the Well Hatch to free her—or ring the warning bell!", true, true, 3.0f);
            }
            else
            {
                MainManager.Instance.ClearTasks();
                MainManager.Instance.AddTask(TaskBreakCurseBell);
                QueueDialogue("You", "The gate slammed shut and she's right behind you! Ring the Warning Bell on the northwest square!", true, true, 3.0f);
            }
        }

        private void BreakChaseCurse(bool freedMira)
        {
            if (ChaseCurseBroken) return;
            ChaseCurseBroken = true;
            WellFreed = freedMira;

            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            // Always disable vanilla TriggerSequences CarEscape
            if (vanillaCarEscape != null)
                vanillaCarEscape.SetActive(false);

            // Variant A True Ending: Game concludes dramatically right at the Well upon freeing Mira's soul!
            if (freedMira)
            {
                if (!endingTriggered)
                {
                    endingTriggered = true;
                    StartCoroutine(PlayWellLiberationEndingRoutine());
                }
                return;
            }

            // Path A (Warning Bell escape without Well Hatch Key): stun Mira briefly, unlock gate, flee to Car
            if (ScareEffectsController.Instance != null)
                ScareEffectsController.Instance.TriggerSharpScare(0.55f, 0.45f, false, true);

            if (adaptiveKiller != null)
                adaptiveKiller.ApplyHeadStartDelay(2.6f);

            if (gateLeaf != null)
            {
                gateLeaf.IsLocked = false;
                gateLeaf.ForceOpen();
            }

            if (carObj != null)
            {
                var carInter = carObj.GetComponent<Interactable>();
                if (carInter != null)
                {
                    carInter.SetPromptText("Escape in Car");
                    carInter.SetOverrideAction(TriggerCarEscapeEnding);
                }
            }

            MainManager.Instance.ClearTasks();
            MainManager.Instance.AddTask(TaskRunToCar);
            QueueDialogue("You", "The bell shattered the lock on the gate! RUN TO THE CAR!", true, true, 2.8f);
        }

        /// <summary>
        /// Variant A True Ending (Sequential 2-stage choreography):
        /// Stage 1: Lock camera onto Mira as she slowly drifts forward and smoothly dissolves pixel-by-pixel (PS1 Bayer spectral dissolve + rising motes).
        /// Stage 2: Once Mira has completely vanished, pan & lock camera onto the circular Well as both wooden shutters swing wide open
        ///          and track the rising luminous Soul Wisp ascending into the pre-dawn sky as the fog clears.
        /// Stage 3: Quiet acceptance & lingering guilt lines (car still dead) -> Dawn Over Ashgrove ending screen.
        /// </summary>
        private IEnumerator PlayWellLiberationEndingRoutine()
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            PlayerBehaviorTracker.Instance?.SetFinalChase(false);

            // Stop dynamic fog adapter & gaze glitches so the pre-dawn lifting fog is clean and uninterrupted
            var noiseFog = GetComponent<NoiseFogAdapter>();
            if (noiseFog != null) noiseFog.enabled = false;
            if (gazeAdapter != null) gazeAdapter.enabled = false;

            MainManager.Instance.CancelActiveDialogue();
            MainManager.Instance.ClearTasks();
            MainManager.Instance.SetPrompt("", Color.white, false, false);
            MainManager.Instance.SetPrompt("", Color.white, true, false);
            MainManager.Instance.StopMusic();

            if (player != null)
            {
                player.CanMove(false);
                player.SetDigitalGlitch(0f);
                player.SetHorizontalShake(0f);
                player.SetScanLineJitter(0f);
                player.SetColorDrift(0f);
                player.SetVerticalJump(0f);
                player.SetHorizontalRipple(0f);
            }

            // Prepare Mira cleanly across the well for Stage 1
            if (killerObj != null)
            {
                var baseK = killerObj.GetComponent<KillerAI>();
                if (baseK != null) baseK.enabled = false;
                if (adaptiveKiller != null) adaptiveKiller.enabled = false;

                var kAudio = killerObj.GetComponent<AudioSource>();
                if (kAudio != null) kAudio.Stop();

                var agent = killerObj.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    if (agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    agent.enabled = false;
                }

                Vector3 wellCenter = Vector3.zero;
                float distToWell = Vector3.Distance(
                    new Vector3(killerObj.transform.position.x, 0f, killerObj.transform.position.z),
                    wellCenter);

                // Frame Mira clearly on the north side of the well if she hadn't reached the square yet
                if (!killerObj.activeSelf || distToWell > 8.0f || distToWell < 2.6f)
                {
                    killerObj.transform.position = new Vector3(0.45f, 0.05f, 4.95f);
                    killerObj.SetActive(true);
                }

                Vector3 toWell = wellCenter - killerObj.transform.position;
                toWell.y = 0f;
                if (toWell.sqrMagnitude > 0.01f)
                    killerObj.transform.rotation = Quaternion.LookRotation(toWell.normalized, Vector3.up);
            }

            // Snap padlock off right away; keep wooden shutters closed until Stage 2 so the two moments stay cleanly sequential!
            if (wellHatch != null)
                wellHatch.SetLocked(false, true);

            // ---------------- STAGE 1: LOCK ON MIRA AS SHE MOVES & SMOOTHLY DISSOLVES ----------------
            if (player != null && killerObj != null)
                player.LockCameraOnTarget(killerObj.transform, new Vector3(0f, 1.38f, 0f), 0.30f, -1f, true, false);

            var dissolveMats = new System.Collections.Generic.List<Material>();
            Shader dissolveShader = Shader.Find("PS1/GhostDissolve");
            if (killerObj != null && dissolveShader != null)
            {
                var rends = killerObj.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var origMats = rends[i].sharedMaterials;
                    var swapped = new Material[origMats.Length];
                    for (int m = 0; m < origMats.Length; m++)
                    {
                        Material dm = new Material(dissolveShader);
                        if (origMats[m] != null)
                        {
                            if (origMats[m].HasProperty("_BaseMap") && origMats[m].GetTexture("_BaseMap") != null)
                                dm.SetTexture("_BaseMap", origMats[m].GetTexture("_BaseMap"));
                            if (origMats[m].HasProperty("_BaseColor"))
                                dm.SetColor("_BaseColor", origMats[m].GetColor("_BaseColor"));
                        }
                        dm.SetColor("_GlowColor", new Color(0.74f, 0.91f, 1.0f, 1f));
                        dm.SetFloat("_Dissolve", 0f);
                        dm.SetFloat("_BaseY", killerObj.transform.position.y);
                        dm.SetFloat("_Height", 1.95f);
                        swapped[m] = dm;
                        dissolveMats.Add(dm);
                    }
                    rends[i].sharedMaterials = swapped;
                }
            }

            // Gentle pale glow light attached to Mira during her spectral fade
            Light miraGlow = null;
            if (killerObj != null)
            {
                GameObject mg = new GameObject("MiraDissolveGlow");
                mg.transform.SetParent(killerObj.transform, false);
                mg.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                miraGlow = mg.AddComponent<Light>();
                miraGlow.type = LightType.Point;
                miraGlow.color = new Color(0.72f, 0.90f, 1.0f);
                miraGlow.intensity = 0f;
                miraGlow.range = 6.5f;
                miraGlow.shadows = LightShadows.None;
            }

            Vector3 miraStartPos = killerObj != null ? killerObj.transform.position : Vector3.zero;
            Vector3 miraMoveDir = killerObj != null ? killerObj.transform.forward : Vector3.back;
            float dissolveDuration = 3.0f;
            float elapsed = 0f;
            float nextMoteTime = 0.25f;

            while (elapsed < dissolveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dissolveDuration);

                if (killerObj != null)
                {
                    // Mira keeps slowly drifting forward (~1.35m) with soft ethereal sway as she dissipates
                    float driftDist = Mathf.SmoothStep(0f, 1.35f, t);
                    float sway = Mathf.Sin(elapsed * 2.4f) * 0.08f * (1f - t * 0.4f);
                    Vector3 right = Vector3.Cross(Vector3.up, miraMoveDir).normalized;
                    killerObj.transform.position = miraStartPos + miraMoveDir * driftDist + right * sway + Vector3.up * (t * 0.18f);

                    float dissolveVal = Mathf.Clamp01((t - 0.12f) / 0.88f);
                    for (int i = 0; i < dissolveMats.Count; i++)
                    {
                        dissolveMats[i].SetFloat("_Dissolve", dissolveVal);
                        dissolveMats[i].SetFloat("_BaseY", killerObj.transform.position.y);
                    }

                    if (miraGlow != null)
                        miraGlow.intensity = Mathf.Sin(t * Mathf.PI) * 2.8f;

                    if (elapsed >= nextMoteTime && t < 0.92f)
                    {
                        nextMoteTime = elapsed + 0.16f;
                        StartCoroutine(SpawnDissolveMote(killerObj.transform.position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.25f, 1.65f), Random.Range(-0.35f, 0.35f))));
                    }
                }
                yield return null;
            }

            if (killerObj != null) killerObj.SetActive(false);
            for (int i = 0; i < dissolveMats.Count; i++) Destroy(dissolveMats[i]);
            dissolveMats.Clear();

            yield return new WaitForSeconds(0.30f);

            // ---------------- STAGE 2: LOCK ON THE WELL AS SHUTTERS OPEN & SOUL ASCENDS ----------------
            if (player != null)
                player.LockCameraOnPosition(new Vector3(0f, 0.95f, 0f), 0.70f, -1f, true, false);

            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            if (wellHatch != null)
                wellHatch.SetOpen(true, 1.30f, true);

            yield return new WaitForSeconds(0.95f);

            // Erupt the luminous Soul Wisp from the deep well and immediately track it rising into the dawn sky!
            Transform soulWisp = wellHatch != null ? wellHatch.PlaySoulReleaseEffect() : null;
            if (player != null && soulWisp != null)
                player.LockCameraOnTarget(soulWisp, Vector3.zero, 0.35f, -1f, true, false);

            float startFogEnd = RenderSettings.fogEndDistance;
            Color startFogCol = RenderSettings.fogColor;
            Color startSkyCol = RenderSettings.ambientSkyColor;
            Color dawnFogCol = new Color(0.13f, 0.16f, 0.23f);
            Color dawnSkyCol = new Color(0.24f, 0.29f, 0.40f);

            float dawnDuration = 3.6f;
            float dawnElapsed = 0f;
            while (dawnElapsed < dawnDuration)
            {
                dawnElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(dawnElapsed / dawnDuration);
                RenderSettings.fogEndDistance = Mathf.Lerp(startFogEnd, 58f, u);
                RenderSettings.fogColor = Color.Lerp(startFogCol, dawnFogCol, u);
                RenderSettings.ambientSkyColor = Color.Lerp(startSkyCol, dawnSkyCol, u);
                yield return null;
            }

            // ---------------- STAGE 3: QUIET ACCEPTANCE & GUILT DIALOGUE + VARIANT A ENDING ----------------
            QueueDialogue("You", "She's gone... The fog is breaking, and the phone won't ring anymore.", true, true, 3.6f);
            QueueDialogue("You", "My car is still dead out on the road. Maybe I shouldn't run away this time.", true, true, 3.8f);

            yield return new WaitForSeconds(7.6f);

            if (player != null)
            {
                player.ReleaseCameraLock(false, false);
                player.CanLook(false);
            }

            RunMemoryState.ResetSession();

            string title = "Dawn Over Ashgrove";
            string description =
                "The rusted padlock fell away and both wooden shutters swung open. In the thinning fog, Mira's silhouette grew still—and dissolved into the pale light rising from the well.\n\n" +
                "Out beyond the village gate, your car still sits dead on the gravel with its cracked left headlight. You freed Mira from the dark where you hid her on April 14, yet the weight of what you did remains.\n\n" +
                "At dawn, you leave the keys behind and set off down the road toward the highway on foot—ready at last to turn yourself in and tell the truth.";

            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.ChangeScreen,
                changeScreenStartColor = Color.clear,
                changeScreenEndColor = Color.black,
                changeScreenLength = 2.0f,
                changeScreenSub = false,
                changeScreenFlash = false,
                changeScreenWaitForCompletion = true
            });
            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.Wait,
                waitLength = 1.6f
            });
            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.DisplayEnding,
                displayEndingTitle = title,
                displayEndingDescription = description
            });
        }

        private IEnumerator SpawnDissolveMote(Vector3 pos)
        {
            GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mote.name = "MiraDissolveMote";
            var c = mote.GetComponent<Collider>();
            if (c != null) Destroy(c);

            mote.transform.position = pos;
            mote.transform.rotation = Random.rotation;
            Shader ps1 = Shader.Find("PS1/Lit");
            Material mat = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.76f, 0.92f, 1f, 1f));
            mat.SetColor("_EmissionColor", new Color(0.76f, 0.92f, 1f, 1f) * 2.0f);
            var r = mote.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = mat;

            Vector3 drift = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.55f, 1.25f), Random.Range(-0.25f, 0.25f));
            float life = 1.1f;
            float e = 0f;
            while (e < life)
            {
                e += Time.deltaTime;
                float u = e / life;
                mote.transform.position += drift * Time.deltaTime;
                float s = Mathf.Lerp(0.08f, 0.005f, u);
                mote.transform.localScale = new Vector3(s, s, s);
                yield return null;
            }
            Destroy(mote);
            Destroy(mat);
        }

        // ------------------------------------------------------------------ Reusable Physical Note Screen
        private void SetupReusableNoteScreen()
        {
            GameObject canvas = GameObject.Find("Canvas");
            if (canvas == null) return;
            Transform noticeT = canvas.transform.Find("NoticeScreen");
            if (noticeT == null) return;

            noteCanvasClone = Instantiate(noticeT.gameObject, canvas.transform);
            noteCanvasClone.name = "StoryNoteScreen";
            noteCanvasClone.transform.SetSiblingIndex(noticeT.GetSiblingIndex() + 1);
            noteCanvasClone.SetActive(false);

            Transform txtT = noteCanvasClone.transform.Find("Text (TMP)");
            if (txtT != null)
                noteCanvasText = txtT.GetComponent<TextMeshProUGUI>();

            Transform hintT = noteCanvasClone.transform.Find("CloseHint");
            if (hintT != null)
            {
                var h = hintT.GetComponent<TextMeshProUGUI>();
                if (h != null) h.text = "[LMB] Close";
            }
        }

        private void ShowPhysicalNote(string formattedText, string loreId, string followUpLine = null)
        {
            PlayerBehaviorTracker.Instance?.RegisterLoreRead(loreId);

            if (noteCanvasClone != null && noteCanvasText != null)
            {
                noteCanvasText.text = formattedText;
                MainManager.Instance.AddTrigger(new Trigger
                {
                    triggerType = TriggerType.DisplayCanvas,
                    displayCanvasCanvas = noteCanvasClone,
                    displayCanvasEffect = paperClip,
                    displayCanvasFlash = false
                });
            }

            if (!string.IsNullOrEmpty(followUpLine))
                QueueDialogue("You", followUpLine);
        }

        // ------------------------------------------------------------------ Act II: Physical Postman's Note (Post Office)
        private void SetupPostOfficeNote()
        {
            if (housesRoot == null || itemsRoot == null) return;
            Transform hPost = housesRoot.Find("House_PostOffice");
            if (hPost == null) return;

            Vector3 notePos = hPost.TransformPoint(new Vector3(-0.85f, 1.195f, 2.02f));
            GameObject note = CreatePaperNoteProp("PostmanNote", notePos, Quaternion.Euler(0f, hPost.eulerAngles.y + 12f, 0f), "Read Note");
            note.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                ShowPhysicalNote(
                    "<align=center><b>POSTMASTER'S LOG — APRIL 16</b></align>\n\n" +
                    "Everyone else packed up and left after the Council boarded themselves in.\n\n" +
                    "Only Old Thomas is still hiding in the <b>north house</b>. He refuses to open if he hears running outside—he says <i>she</i> tracks footsteps.\n\n" +
                    "Before we left, we saw tire skid marks and broken headlight glass by the village gate. Whoever hit her never even stopped.",
                    "PostmanNote",
                    "Tire marks and broken glass by the gate... Old Thomas in the north house might know what really happened."
                );
                MainManager.Instance.AddTask(TaskNorthHouse);
            });
        }

        // ------------------------------------------------------------------ Act II: North House (Old Thomas)
        private void SetupNorthHouseThomas()
        {
            if (housesRoot == null) return;
            Transform door = housesRoot.Find("House_North/Door");
            if (door == null) return;

            var inter = door.GetComponent<Interactable>();
            if (inter == null) return;

            inter.SetPromptText("Knock on Door");
            inter.SetOverrideAction(OnInteractNorthHouse);
        }

        private void OnInteractNorthHouse()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            tracker?.RegisterExploration("House_North/Thomas");

            if (breathingClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(breathingClip);

            // Mechanic 1 link: Thomas refuses to speak if the player arrived noisy/sprinting
            if (tracker != null && tracker.NoiseLevel >= 0.45f)
            {
                QueueDialogue("Thomas (behind door)", "Shhh! Stop running! She hears footsteps in the fog... Wait outside and keep quiet!");
                return;
            }

            if (!ThomasSpoken)
            {
                ThomasSpoken = true;
                tracker?.RegisterLoreRead("ThomasClue");
                MainManager.Instance.RemoveTask(TaskNorthHouse);
                MainManager.Instance.AddTask(TaskGraveyard);

                QueueDialogue("You", "Hello? Is someone in there? The postman's note said you might still be here.");
                QueueDialogue("Thomas (behind door)", "...Go away. Nobody comes to Ashgrove after sundown anymore.");
                QueueDialogue("You", "Wait—please! My car died out on the road by the gate. I went to the post office to call for help, and a girl answered the phone.");
                QueueDialogue("Thomas (behind door)", "...You answered that phone? God help you. Did she tell you to open the shed?");
                QueueDialogue("You", "Yes. She gave me a code—0413. She said if I bring her doll to the well, she'll let me leave.");
                QueueDialogue("Thomas (behind door)", "She's trapped! The Council bolted a heavy iron hatch over that well to lock her in the dark. If you just drop the doll and run, the gate slams shut.");
                QueueDialogue("You", "Why is this happening? Who is Mira?");
                QueueDialogue("Thomas (behind door)", "Three years ago, on April 14, a dark sedan tore through the fog and struck her by the gate. I saw it from my window—one shattered left headlight speeding back into the woods...");
                QueueDialogue("You", "...Wait. My left headlight has been cracked for years. I... I don't remember hitting anything.");
                QueueDialogue("Thomas (behind door)", "...No. That's why your car stopped right where it did. If you want to free her soul instead of running again, grab the crowbar and ledger page from the shed.");
                QueueDialogue("Thomas (behind door)", "The Council Key is buried under a loose stone on Mira's unmarked 9th grave in the northwest graveyard—and the Well Hatch Key is locked inside the boarded Council house.");
            }
            else
            {
                QueueDialogue("Thomas (behind door)", "Crowbar in the shed... Council Key under the 9th unmarked grave... Well Hatch Key inside the boarded Council house. Unlock the well and free her.");
            }
        }

        // ------------------------------------------------------------------ Act III: Rusted 3D Crowbar + Physical Torn Page (Shed)
        private void SetupShedCrowbarAndNote()
        {
            if (housesRoot == null || itemsRoot == null) return;
            Transform shed = housesRoot.Find("Shed");
            if (shed == null) return;

            Vector3 crowbarPos = shed.TransformPoint(new Vector3(-0.95f, 0.96f, 1.15f));
            GameObject crowbar = CreateRustedCrowbarProp("Crowbar", crowbarPos, Quaternion.Euler(0f, shed.eulerAngles.y + 22f, 0f), "Take Rusted Crowbar");
            crowbar.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemCrowbar);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                QueueDialogue("You", "A heavy rusted iron crowbar. Useful for prying loose stones—or boarded doors.");
                Destroy(crowbar);
            });

            Vector3 pagePos = shed.TransformPoint(new Vector3(-1.42f, 0.935f, 1.05f));
            GameObject tornPage = CreatePaperNoteProp("ShedNote", pagePos, Quaternion.Euler(0f, shed.eulerAngles.y - 25f, 0f), "Read Torn Page");
            tornPage.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                ShowPhysicalNote(
                    "<align=center><b>TORN PAGE FROM WARDEN'S LEDGER</b></align>\n\n" +
                    "The Council padlocked the heavy iron hatch over the well, then locked the <b>Well Hatch Key</b> and the accident report inside their house and nailed the doorway shut from inside.\n\n" +
                    "Planks can be pried with the shed crowbar, but the iron door lock still needs the <b>Council Key</b>.\n\n" +
                    "I buried the Council Key under the loose stone beside <b>Mira's unmarked 9th grave</b> in the northwest graveyard—where we erased her name.",
                    "ShedNote",
                    "So the Council Key is hidden under the loose stone at the unmarked 9th grave in the northwest graveyard."
                );
                if (!GravePried)
                    MainManager.Instance.AddTask(TaskGraveyard);
            });
        }

        // ------------------------------------------------------------------ Act III: NW Graveyard -> Council Key + Locket
        private void SetupGraveyardUnmarkedGrave()
        {
            if (itemsRoot == null) return;

            Vector3 gravePos = new Vector3(-16.1f, 0.22f, 28.75f);
            GameObject graveSpot = CreateSimpleProp("MiraUnmarkedGrave", gravePos, new Vector3(0.45f, 0.16f, 0.38f), new Color(0.48f, 0.46f, 0.42f), "Inspect Unmarked Grave");

            if (apparitionsRoot != null)
            {
                Transform roadFig = apparitionsRoot.Find("RoadFigure");
                if (roadFig != null)
                {
                    graveFigure = Instantiate(roadFig.gameObject, apparitionsRoot);
                    graveFigure.name = "GraveFigure";
                    graveFigure.transform.position = new Vector3(-18.4f, 0.05f, 26.6f);
                    Vector3 toGrave = gravePos - graveFigure.transform.position;
                    toGrave.y = 0f;
                    if (toGrave.sqrMagnitude > 0.01f)
                        graveFigure.transform.rotation = Quaternion.LookRotation(toGrave.normalized, Vector3.up);
                    graveFigure.SetActive(false);
                    var gazeTarget = graveFigure.GetComponent<ApparitionGazeTarget>() ?? graveFigure.AddComponent<ApparitionGazeTarget>();
                    gazeTarget.isStaticApparition = true;
                    gazeAdapter?.RegisterTarget(gazeTarget);
                }
            }

            graveSpot.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                if (GravePried)
                {
                    QueueDialogue("You", "Nothing else under the stone. Just scratched digits: '14.04'.");
                    return;
                }

                if (!MainManager.Instance.HasItem(ItemCrowbar))
                {
                    QueueDialogue("You", "An unmarked stone with '14.04' scratched into it. A heavy slab is wedged underneath—I need the crowbar from the shed to pry it up.");
                    return;
                }

                GravePried = true;
                MainManager.Instance.AddItem(ItemCouncilKey);
                MainManager.Instance.AddItem(ItemLocket);
                MainManager.Instance.RemoveTask(TaskGraveyard);
                MainManager.Instance.AddTask(TaskCouncilHouse);

                PlayCrowbarPrySound();
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                if (whisperClip != null) MainManager.Instance.PlayEffect(whisperClip);
                PlayerBehaviorTracker.Instance?.RegisterLoreRead("MiraGrave");
                PlayerBehaviorTracker.Instance?.RegisterExploration("Graveyard");

                // Item 2: Lock camera firmly onto Mira at the Graveyard jumpscare!
                if (graveFigure != null)
                {
                    var pl = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
                    if (pl != null)
                    {
                        Vector3 toPlayer = pl.transform.position - graveFigure.transform.position;
                        toPlayer.y = 0f;
                        if (toPlayer.sqrMagnitude > 0.01f)
                            graveFigure.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                    }
                    graveFigure.SetActive(true);
                    if (pl != null)
                        pl.LockCameraOnTarget(graveFigure.transform, new Vector3(0f, 1.50f, 0f), 0.14f, 1.35f, true, true);
                }
                if (ScareEffectsController.Instance != null)
                    ScareEffectsController.Instance.TriggerSharpScare(0.95f, 0.72f, true, false);

                graveSpot.GetComponent<Interactable>().SetPromptText("Unmarked Grave (Empty)");
                QueueDialogue("You", "Under the slab: the iron Council Key and Mira's silver locket ('14.04'). Now I can break into the boarded Council house!");
            });
        }

        // ------------------------------------------------------------------ Act III: Boarded Council House (Crowbar + Council Key)
        private void SetupAbandonedCouncilHouse()
        {
            if (housesRoot == null || itemsRoot == null) return;
            Transform hAband = housesRoot.Find("House_Abandoned");
            if (hAband == null) return;
            Transform boardedDoor = hAband.Find("BoardedDoor");
            if (boardedDoor == null) return;

            var inter = boardedDoor.GetComponent<Interactable>();
            if (inter == null) return;

            // Physical Council Protocol note & Well Hatch Key inside House_Abandoned (accessible once opened!)
            Vector3 letterPos = hAband.TransformPoint(new Vector3(0.20f, 0.87f, 0.78f));
            GameObject councilLetter = CreatePaperNoteProp("CouncilLetter", letterPos, Quaternion.Euler(0f, hAband.eulerAngles.y + 8f, 0f), "Read Council Protocol");
            councilLetter.SetActive(false);
            councilLetter.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                ShowPhysicalNote(
                    "<align=center><b>COUNCIL OF ASHGROVE — APRIL 15</b></align>\n\n" +
                    "Last night in the fog, a dark sedan struck young Mira at the village gate as she chased her doll. Skid marks and shattered headlight glass remain on the gravel.\n\n" +
                    "Whoever drove that car panicked, hid her in the old well, and fled.\n\n" +
                    "God forgive us—the fingernail scratches inside the stone rim mean <b>she was still alive</b> when the hatch closed. Out of terror, we padlocked the heavy iron hatch over the well and hid the <b>Well Hatch Key</b> here—trapping her spirit in the dark. Only returning her doll and unlocking the well hatch can finally set her soul free.",
                    "CouncilLetter",
                    "...It was my car. I hit her in the fog and hid her in the well. I have to take the Well Hatch Key, open the well, and finally free her."
                );
            });

            Vector3 keyPos = hAband.TransformPoint(new Vector3(0.45f, 0.875f, 0.85f));
            GameObject keyPickup = CreateRustedKeyProp("WellHatchKey", keyPos, Quaternion.Euler(0f, hAband.eulerAngles.y - 32f, 0f), "Take Rusted Well Key");
            keyPickup.SetActive(false);
            keyPickup.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemWellHatchKey);
                MainManager.Instance.RemoveTask(TaskCouncilHouse);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                QueueDialogue("You", "A heavy rusted iron key for the well hatch. Now bring Mira's doll to the well, unlock the hatch, and free her soul.");
                Destroy(keyPickup);
            });

            inter.SetPromptText("Boarded Council Door");
            inter.SetOverrideAction(() =>
            {
                if (AbandonedOpened)
                {
                    QueueDialogue("You", "The Council house doorway is open. Check the table inside.");
                    return;
                }

                bool hasCrowbar = MainManager.Instance.HasItem(ItemCrowbar);
                bool hasKey = MainManager.Instance.HasItem(ItemCouncilKey);

                if (!hasCrowbar)
                {
                    PlayerBehaviorTracker.Instance?.RegisterExploration("House_Abandoned/Locked");
                    QueueDialogue("You", "Boarded up from the inside. I need a crowbar from the shed to tear these planks off.");
                    return;
                }

                if (!BoardsPried)
                {
                    BoardsPried = true;
                    PlayCrowbarPrySound();
                    Transform b1 = hAband.Find("ExtraBarricade_1");
                    Transform b2 = hAband.Find("ExtraBarricade_2");
                    if (b1 != null) b1.gameObject.SetActive(false);
                    if (b2 != null) b2.gameObject.SetActive(false);
                    HideShellMaterialSlot(hAband, "M_PlanksWall");
                }

                if (!hasKey)
                {
                    inter.SetPromptText("Locked Council Door (Need Council Key)");
                    QueueDialogue("You", "I pried the outer planks off, but the door itself is bolted with a heavy iron lock. The shed page said the Council Key is buried at the unmarked 9th grave.");
                    return;
                }

                // Both Crowbar + Council Key present -> safely open House_Abandoned WITHOUT touching Static-Batched MeshCollider!
                AbandonedOpened = true;
                if (openDoorClip != null) MainManager.Instance.PlayEffect(openDoorClip);
                if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                PlayerBehaviorTracker.Instance?.RegisterExploration("House_Abandoned/Opened");

                OpenAbandonedDoorwaySafely(hAband);
                boardedDoor.gameObject.SetActive(false);
                councilLetter.SetActive(true);
                keyPickup.SetActive(true);

                QueueDialogue("You", "The Council Key turned—the doorway is open! Step inside and check the candlelit table.");
            });
        }

        /// <summary>
        /// Safely hides a baked material slot (e.g. M_PlanksWall or M_Door) on House_Abandoned/Shell
        /// without modifying static-batched mesh buffers (prevents Unity 6 PhysX / Static Batching crashes!).
        /// </summary>
        private static void HideShellMaterialSlot(Transform hAband, string materialNamePart)
        {
            if (hAband == null) return;
            Transform shell = hAband.Find("Shell");
            if (shell == null) return;
            var rend = shell.GetComponent<MeshRenderer>();
            if (rend == null) return;

            Material discard = VillageAtmosphereDresser.CreateInvisibleDiscardMat();
            var mats = rend.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.Contains(materialNamePart))
                {
                    mats[i] = discard;
                    changed = true;
                }
            }
            if (changed)
                rend.sharedMaterials = mats;
        }

        /// <summary>
        /// Crash-free replacement for runtime mesh carving: hides the M_Door & M_PlanksWall submeshes via alpha-discard
        /// and swaps Shell's MeshCollider for 5 clean BoxColliders leaving a wide open doorway at local x=0.6, z=-2.9!
        /// </summary>
        private static void OpenAbandonedDoorwaySafely(Transform hAband)
        {
            if (hAband == null) return;
            HideShellMaterialSlot(hAband, "M_PlanksWall");
            HideShellMaterialSlot(hAband, "M_Door");

            Transform shell = hAband.Find("Shell");
            if (shell != null)
            {
                var mc = shell.GetComponent<MeshCollider>();
                if (mc != null) mc.enabled = false;
            }

            if (hAband.Find("OpenHouseWallColliders") != null) return;
            GameObject walls = new GameObject("OpenHouseWallColliders");
            walls.transform.SetParent(hAband, false);
            int physLayer = LayerMask.NameToLayer("Physical");

            void AddWallCol(string name, Vector3 center, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(walls.transform, false);
                go.layer = physLayer;
                var bc = go.AddComponent<BoxCollider>();
                bc.center = center;
                bc.size = size;
            }

            // House_Abandoned footprint: w=8 (-4..+4), d=6 (-3..+3), h=2.7, doorway at x=0.6 (width 1.1 -> +0.05..+1.15)
            AddWallCol("Wall_North", new Vector3(0f, 1.4f, 2.90f), new Vector3(8.0f, 2.8f, 0.25f));
            AddWallCol("Wall_West", new Vector3(-3.90f, 1.4f, 0f), new Vector3(0.25f, 2.8f, 6.0f));
            AddWallCol("Wall_East", new Vector3(3.90f, 1.4f, 0f), new Vector3(0.25f, 2.8f, 6.0f));
            AddWallCol("Wall_South_Left", new Vector3(-2.0f, 1.4f, -2.90f), new Vector3(4.0f, 2.8f, 0.25f));
            AddWallCol("Wall_South_Right", new Vector3(2.60f, 1.4f, -2.90f), new Vector3(2.8f, 2.8f, 0.25f));
        }

        // ------------------------------------------------------------------ Act IV: 3D Hinged Well Hatch & Warning Bell
        private void SetupWellSealAndWarningBell()
        {
            if (wellHatch != null && wellHatch.HatchInteractable != null)
            {
                wellHatch.HatchInteractable.SetPromptText("Locked Iron Well Hatch");
                wellHatch.HatchInteractable.SetOverrideAction(() =>
                {
                    // Once unlocked, allow opening and closing the 3D hinged hatch freely!
                    if (!wellHatch.IsLocked)
                    {
                        if (wellHatch.IsAnimating) return;
                        wellHatch.ToggleOpen(0.95f);
                        wellHatch.HatchInteractable.SetPromptText(wellHatch.IsOpen ? "Close Well Hatch" : "Open Well Hatch");
                        return;
                    }

                    bool hasWellKey = MainManager.Instance != null && MainManager.Instance.HasItem(ItemWellHatchKey);

                    // Before placing the doll on the rim: explain the locked hatch
                    if (!DollPlacedOnWell)
                    {
                        if (hasWellKey)
                            QueueDialogue("You", "The Council's key fits this rusted padlock... I should return Mira's doll to the rim first so I can open the well and free her.");
                        else
                            QueueDialogue("You", "A heavy iron-bound hatch bolted shut with a rusted padlock. Faint scratch marks score the stone beneath the rim—the key must be hidden in the village.");
                        return;
                    }

                    // During Act IV finale: unlock & swing open the well hatch if player has the Well Hatch Key!
                    // Works EVEN IF the player already rang the Warning Bell (ChaseCurseBroken == true) — zero softlock!
                    if (!endingTriggered)
                    {
                        if (hasWellKey)
                        {
                            StartWellLiberationFromHatch();
                        }
                        else if (!ChaseCurseBroken)
                        {
                            QueueDialogue("You", "It's padlocked shut! I don't have the Well Hatch Key—ring the Warning Bell on the northwest square to open the gate!", true, true, 3.0f);
                        }
                        else
                        {
                            QueueDialogue("You", "It's still padlocked shut—and the gate is already open! Run to the car!", true, true, 2.8f);
                        }
                    }
                });
            }

            if (warningBellObj != null)
            {
                var bellInter = warningBellObj.GetComponent<Interactable>();
                if (bellInter != null)
                {
                    bellInter.SetOverrideAction(() =>
                    {
                        if (!DollPlacedOnWell)
                        {
                            if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                            QueueDialogue("You", "An old iron warning bell. Its chime echoed across the whole valley.");
                            return;
                        }

                        if (!ChaseCurseBroken)
                        {
                            BreakChaseCurse(false);
                        }
                        else
                        {
                            if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                            QueueDialogue("You", "The gate is already open—head to the car!");
                        }
                    });
                }
            }
        }

        private IEnumerator PlayCarEndingRoutine(bool isTrueEnding)
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (killerObj != null) killerObj.SetActive(false);
            if (player != null)
            {
                player.CanMove(false);
                player.CanLook(false);
                player.SetDigitalGlitch(0f);
                player.SetHorizontalShake(0f);
                player.SetScanLineJitter(0f);
                player.SetColorDrift(0f);
            }

            // Immediately cancel any leftover chase subtitle so the ending trigger sequence starts right away!
            MainManager.Instance.CancelActiveDialogue();
            MainManager.Instance.SetPrompt("", Color.white, false, false);
            MainManager.Instance.SetPrompt("", Color.white, true, false);
            MainManager.Instance.StopMusic();

            if (isTrueEnding && bellClip != null)
                MainManager.Instance.PlayEffect(bellClip);
            if (carEscapeClip != null)
                MainManager.Instance.PlayEffect(carEscapeClip);

            RunMemoryState.ResetSession();

            string title = isTrueEnding ? "Dawn Over Ashgrove" : "You Left Ashgrove";
            string description = isTrueEnding
                ? "The rusted padlock broke away and the iron hatch swung wide. Behind you, the village bell tolled one final time as a pale light rose from the well and dissolved into the dawn.\n\n" +
                  "You finally faced what you did on April 14—returning Mira's doll and unlocking the dark where she had been trapped for three years.\n\n" +
                  "In the rearview mirror, Ashgrove stood quiet at last. All the way until sunrise, the phone on the passenger seat never rang again."
                : "The engine roared to life on the first try. You drove until the sky turned grey and never once looked in the mirror.\n\n" +
                  "You escaped the village—just like you did on April 14—leaving the iron well hatch locked shut over what still waits in the dark.\n\n" +
                  "And some nights your phone still rings, and a wet little voice asks when you are coming back.";

            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.ChangeScreen,
                changeScreenStartColor = Color.clear,
                changeScreenEndColor = Color.black,
                changeScreenLength = 1.4f,
                changeScreenSub = false,
                changeScreenFlash = false,
                changeScreenWaitForCompletion = true
            });
            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.Wait,
                waitLength = 3.2f
            });
            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.DisplayEnding,
                displayEndingTitle = title,
                displayEndingDescription = description
            });

            yield break;
        }

        private GameObject CreatePaperNoteProp(string name, Vector3 pos, Quaternion rot, string prompt)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(itemsRoot, true);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = new Vector3(0.32f, 0.014f, 0.42f);
            go.layer = LayerMask.NameToLayer("Physical");

            var rend = go.GetComponent<MeshRenderer>();
            if (rend != null)
            {
                Material paperMat = null;
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m != null && m.name == "M_Paper") { paperMat = m; break; }
                }
                if (paperMat == null)
                {
                    Shader ps1 = Shader.Find("PS1/Lit");
                    paperMat = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
                    paperMat.color = new Color(0.84f, 0.78f, 0.64f);
                }
                rend.sharedMaterial = paperMat;
            }

            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(go.transform, false);
            hit.layer = LayerMask.NameToLayer("Trigger");
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.8f, 14f, 1.8f);

            var ol = go.AddComponent<Outline>();
            ol.OutlineWidth = 6f;
            ol.OutlineColor = new Color(1f, 0.94f, 0.74f);

            var inter = go.AddComponent<Interactable>();
            inter.SetPromptText(prompt);
            return go;
        }

        private GameObject CreateSimpleProp(string name, Vector3 pos, Vector3 scale, Color color, string prompt)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(itemsRoot, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.layer = LayerMask.NameToLayer("Physical");

            var rend = go.GetComponent<MeshRenderer>();
            if (rend != null)
            {
                Shader ps1 = Shader.Find("PS1/Lit");
                Material mat = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = color;
                rend.sharedMaterial = mat;
            }

            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(go.transform, false);
            hit.layer = LayerMask.NameToLayer("Trigger");
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.8f, 3.0f, 1.8f);

            var ol = go.AddComponent<Outline>();
            ol.OutlineWidth = 5f;
            ol.OutlineColor = new Color(1f, 0.92f, 0.72f);

            var inter = go.AddComponent<Interactable>();
            inter.SetPromptText(prompt);
            return go;
        }

        private void StartWellLiberationFromHatch()
        {
            if (endingTriggered) return;
            ChaseCurseBroken = true;
            WellFreed = true;
            endingTriggered = true;
            if (vanillaCarEscape != null)
                vanillaCarEscape.SetActive(false);
            StartCoroutine(PlayWellLiberationEndingRoutine());
        }

        private void PlayCrowbarPrySound()
        {
            if (MainManager.Instance == null) return;
            if (crowbarPryClip != null)
                MainManager.Instance.PlayEffect(crowbarPryClip);
            else if (openDoorClip != null)
                MainManager.Instance.PlayEffect(openDoorClip);
        }

        private static AudioClip CreateProceduralCrowbarClip()
        {
            int sr = 22050;
            int n = Mathf.RoundToInt(sr * 1.45f);
            float[] data = new float[n];
            var rng = new System.Random(414);

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float v = 0f;

                if (t < 0.22f)
                {
                    float env = Mathf.Exp(-t * 24f);
                    float clang = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.35f +
                                  Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.28f +
                                  Mathf.Sin(2f * Mathf.PI * 2410f * t) * 0.18f +
                                  ((float)rng.NextDouble() * 2f - 1f) * 0.35f;
                    v += clang * env * 0.95f;
                }
                if (t >= 0.12f && t < 0.88f)
                {
                    float u = (t - 0.12f) / 0.76f;
                    float env = Mathf.Sin(u * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(t * 42f));
                    float freq = 280f + 460f * u + 38f * Mathf.Sin(t * 58f);
                    float screech = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.30f +
                                    Mathf.Sin(2f * Mathf.PI * (freq * 2.13f) * t) * 0.20f +
                                    ((float)rng.NextDouble() * 2f - 1f) * 0.18f;
                    v += screech * env * 0.75f;
                }
                if (t >= 0.78f && t < 1.10f)
                {
                    float dt = t - 0.78f;
                    float env = Mathf.Exp(-dt * 19f);
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * 0.85f +
                                  Mathf.Sin(2f * Mathf.PI * 145f * dt) * 0.55f +
                                  Mathf.Sin(2f * Mathf.PI * 860f * dt) * 0.25f;
                    v += crack * env * 1.15f;
                }
                if (t >= 1.02f && t < 1.42f)
                {
                    float dt = t - 1.02f;
                    float env = Mathf.Exp(-dt * 13f);
                    float clatter = ((float)rng.NextDouble() * 2f - 1f) * 0.45f +
                                    Mathf.Sin(2f * Mathf.PI * 220f * dt) * 0.40f;
                    v += clatter * env * 0.65f;
                }
                data[i] = Mathf.Clamp(v, -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_CrowbarPry_Runtime", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static Material CreateRustMaterial(Color tint)
        {
            Material baseRust = null;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m != null && m.name == "M_MetalRust") { baseRust = m; break; }
            }
            if (baseRust != null)
            {
                Material inst = new Material(baseRust);
                if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", tint);
                else inst.color = tint;
                return inst;
            }
            Shader ps1 = Shader.Find("PS1/Lit");
            Material fallback = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
            fallback.color = tint;
            return fallback;
        }

        private static void AddSubPart(string name, Transform parent, PrimitiveType prim, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(prim);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = localRot;
            part.transform.localScale = localScale;
            part.layer = LayerMask.NameToLayer("Default");
            var c = part.GetComponent<Collider>();
            if (c != null) Destroy(c);
            var r = part.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        /// <summary>
        /// Builds a recognizable 3D rusted iron crowbar (main hexagonal bar, curved gooseneck J-hook, twin split nail-puller prongs,
        /// and tapered flat pry-chisel tip) with oxidized reddish-brown rust patina and interactive highlight outline.
        /// </summary>
        private GameObject CreateRustedCrowbarProp(string name, Vector3 pos, Quaternion rot, string prompt)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(itemsRoot, true);
            root.transform.position = pos;
            root.transform.rotation = rot;
            root.layer = LayerMask.NameToLayer("Physical");

            Material rustBody = CreateRustMaterial(new Color(0.56f, 0.25f, 0.16f, 1f));
            Material rustEdge = CreateRustMaterial(new Color(0.42f, 0.34f, 0.30f, 1f));

            // Main iron shaft
            AddSubPart("CrowbarShaft", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.015f, 0f), new Vector3(0.48f, 0.024f, 0.028f), Quaternion.identity, rustBody);

            // Curved gooseneck J-hook on the +X end
            AddSubPart("HookBend_1", root.transform, PrimitiveType.Cube, new Vector3(0.265f, 0.015f, 0.022f), new Vector3(0.08f, 0.024f, 0.028f), Quaternion.Euler(0f, -35f, 0f), rustBody);
            AddSubPart("HookBend_2", root.transform, PrimitiveType.Cube, new Vector3(0.295f, 0.015f, 0.072f), new Vector3(0.08f, 0.024f, 0.028f), Quaternion.Euler(0f, -88f, 0f), rustBody);
            AddSubPart("HookBend_3", root.transform, PrimitiveType.Cube, new Vector3(0.268f, 0.015f, 0.122f), new Vector3(0.085f, 0.022f, 0.032f), Quaternion.Euler(0f, -142f, 0f), rustEdge);

            // Split twin nail-puller claw prongs at the hooked tip
            AddSubPart("ClawProng_L", root.transform, PrimitiveType.Cube, new Vector3(0.215f, 0.015f, 0.138f), new Vector3(0.065f, 0.012f, 0.014f), Quaternion.Euler(0f, -162f, 0f), rustEdge);
            AddSubPart("ClawProng_R", root.transform, PrimitiveType.Cube, new Vector3(0.222f, 0.015f, 0.114f), new Vector3(0.065f, 0.012f, 0.014f), Quaternion.Euler(0f, -150f, 0f), rustEdge);

            // Angled flat chisel pry-tip on the -X end
            AddSubPart("PryTipBend", root.transform, PrimitiveType.Cube, new Vector3(-0.275f, 0.018f, -0.016f), new Vector3(0.095f, 0.016f, 0.038f), Quaternion.Euler(0f, -24f, 8f), rustEdge);

            // Interaction hitbox
            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(root.transform, false);
            hit.layer = LayerMask.NameToLayer("Trigger");
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0.02f, 0.05f, 0.04f);
            bc.size = new Vector3(0.75f, 0.35f, 0.40f);

            var ol = root.AddComponent<Outline>();
            ol.OutlineWidth = 5.5f;
            ol.OutlineColor = new Color(1f, 0.88f, 0.62f);

            var inter = root.AddComponent<Interactable>();
            inter.SetPromptText(prompt);
            return root;
        }

        /// <summary>
        /// Builds a detailed 3D antique rusted iron key for the Well Hatch (cloning Key.fbx mesh if loaded,
        /// or constructing an ornate skeleton key with ring bow, collar, cylinder shaft, and double teeth).
        /// </summary>
        private GameObject CreateRustedKeyProp(string name, Vector3 pos, Quaternion rot, string prompt)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(itemsRoot, true);
            root.transform.position = pos;
            root.transform.rotation = rot;
            root.layer = LayerMask.NameToLayer("Physical");

            Material rustIron = CreateRustMaterial(new Color(0.54f, 0.33f, 0.22f, 1f));
            Material rustDark = CreateRustMaterial(new Color(0.36f, 0.22f, 0.16f, 1f));

            // Try reusing the project's real Key.fbx mesh if loaded; otherwise build a crisp 3D antique skeleton key
            Mesh keyMesh = null;
            foreach (var mesh in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                if (mesh != null && mesh.name == "Key" && mesh.isReadable) { keyMesh = mesh; break; }
            }

            if (keyMesh != null)
            {
                GameObject model = new GameObject("KeyMeshModel");
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = new Vector3(2.2f, 2.2f, 2.2f);
                model.AddComponent<MeshFilter>().sharedMesh = keyMesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = rustIron;
            }
            else
            {
                // Ornate antique skeleton key bow (hollow ring built from 4 bars), collar, cylindrical shaft, and notched teeth
                AddSubPart("Bow_Top", root.transform, PrimitiveType.Cube, new Vector3(-0.115f, 0.016f, 0.036f), new Vector3(0.080f, 0.016f, 0.016f), Quaternion.identity, rustIron);
                AddSubPart("Bow_Bot", root.transform, PrimitiveType.Cube, new Vector3(-0.115f, 0.016f, -0.036f), new Vector3(0.080f, 0.016f, 0.016f), Quaternion.identity, rustIron);
                AddSubPart("Bow_Back", root.transform, PrimitiveType.Cube, new Vector3(-0.150f, 0.016f, 0f), new Vector3(0.018f, 0.016f, 0.082f), Quaternion.identity, rustIron);
                AddSubPart("Bow_Front", root.transform, PrimitiveType.Cube, new Vector3(-0.078f, 0.016f, 0f), new Vector3(0.018f, 0.016f, 0.082f), Quaternion.identity, rustIron);
                AddSubPart("KeyCollar", root.transform, PrimitiveType.Cylinder, new Vector3(-0.052f, 0.016f, 0f), new Vector3(0.030f, 0.014f, 0.030f), Quaternion.Euler(0f, 0f, 90f), rustDark);
                AddSubPart("KeyShaft", root.transform, PrimitiveType.Cylinder, new Vector3(0.048f, 0.016f, 0f), new Vector3(0.018f, 0.105f, 0.018f), Quaternion.Euler(0f, 0f, 90f), rustIron);
                AddSubPart("KeyBit_1", root.transform, PrimitiveType.Cube, new Vector3(0.112f, 0.016f, -0.028f), new Vector3(0.022f, 0.014f, 0.048f), Quaternion.identity, rustDark);
                AddSubPart("KeyBit_2", root.transform, PrimitiveType.Cube, new Vector3(0.140f, 0.016f, -0.024f), new Vector3(0.018f, 0.014f, 0.040f), Quaternion.identity, rustIron);
            }

            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(root.transform, false);
            hit.layer = LayerMask.NameToLayer("Trigger");
            var bc = hit.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0f, 0.04f, 0f);
            bc.size = new Vector3(0.45f, 0.28f, 0.35f);

            var ol = root.AddComponent<Outline>();
            ol.OutlineWidth = 6f;
            ol.OutlineColor = new Color(1f, 0.88f, 0.56f);

            var inter = root.AddComponent<Interactable>();
            inter.SetPromptText(prompt);
            return root;
        }

        private static void QueueDialogue(string speaker, string content, bool sub = true, bool flash = false, float flashLen = 0f)
        {
            if (MainManager.Instance == null) return;
            MainManager.Instance.AddTrigger(new Trigger
            {
                triggerType = TriggerType.DisplayDialogue,
                displayDialogueSpeaker = speaker,
                displayDialogueContent = content,
                displayDialogueSub = sub,
                displayDialogueFlash = flash,
                displayDialogueSkippable = !flash,
                displayDialogueFlashLength = flashLen
            });
        }
    }
}
