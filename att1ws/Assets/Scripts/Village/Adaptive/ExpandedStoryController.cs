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
    /// - Act III Spawn: On picking up the Doll, Mira climbs out of the Well facing the Village Gate (South),
    ///   so the player exiting the shed/alley does not immediately trigger Chase.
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
            AudioClip paperSfx)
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
                PlayerBehaviorTracker.Instance?.SetStalkingPhase(true);
                StartCoroutine(BeginAct3StalkingPhase());
            }
        }

        private IEnumerator BeginAct3StalkingPhase()
        {
            yield return new WaitForSeconds(1.2f);

            if (killerObj == null || adaptiveKiller == null || DollPlacedOnWell)
                yield break;

            // Item 7: Mira climbs out of the central Well facing South toward the Village Gate (yRot = 180°),
            // so the player leaving the Shed/Alley does NOT immediately trigger Chase!
            NavMeshAgent agent = killerObj.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            adaptiveKiller.IsAct3StalkMode = true;
            adaptiveKiller.enabled = false;

            Quaternion facingGate = Quaternion.Euler(0f, 180f, 0f);
            Vector3 shaftStart = new Vector3(0f, -1.55f, 0f);
            Vector3 rimCrest = new Vector3(0f, 0.96f, -0.38f);
            Vector3 southLanding = new Vector3(0f, 0.05f, -2.55f);

            killerObj.transform.position = shaftStart;
            killerObj.transform.rotation = facingGate;
            killerObj.SetActive(true);

            // Creak the heavy hatch open from beneath as Mira climbs out
            if (wellHatch != null)
                wellHatch.SetOpen(true, 0.65f, true);
            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            yield return new WaitForSeconds(0.25f);

            // Phase 1: Rise up out of the well shaft facing the Village Gate
            float riseDuration = 1.25f;
            float t = 0f;
            while (t < riseDuration)
            {
                if (DollPlacedOnWell) break;
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / riseDuration);
                float eased = u * u * (3f - 2f * u);
                Vector3 pos = Vector3.Lerp(shaftStart, rimCrest, eased);
                pos.x += Mathf.Sin(u * Mathf.PI * 3f) * 0.08f;
                killerObj.transform.position = pos;
                killerObj.transform.rotation = facingGate;
                yield return null;
            }

            // Phase 2: Step over the south stone rim onto the square, still facing South toward the Gate
            float stepDuration = 0.85f;
            t = 0f;
            while (t < stepDuration)
            {
                if (DollPlacedOnWell) break;
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / stepDuration);
                float eased = u * u * (3f - 2f * u);
                Vector3 pos = Vector3.Lerp(rimCrest, southLanding, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.25f;
                killerObj.transform.position = pos;
                killerObj.transform.rotation = facingGate;
                yield return null;
            }

            killerObj.transform.position = southLanding;
            killerObj.transform.rotation = facingGate;

            // Hatch slams back shut behind her (still padlocked for the player!)
            if (wellHatch != null && wellHatch.IsLocked)
                wellHatch.SetOpen(false, 0.45f, true);

            if (agent != null)
            {
                agent.enabled = true;
                if (NavMesh.SamplePosition(southLanding, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
            }

            adaptiveKiller.enabled = true;
            if (!DollPlacedOnWell)
            {
                adaptiveKiller.IsAct3StalkMode = true;
                adaptiveKiller.ForceState(KillerFsmState.Stalk);
                // Walk South toward the Village Gate first so she faces away from the player coming from the shed
                adaptiveKiller.SetInitialPatrolTarget(new Vector3(0f, 0.05f, -12.5f));
                adaptiveKiller.ApplyHeadStartDelay(0.6f);

                QueueDialogue("You", "The well hatch just flew open... Something climbed out toward the gate! Stay quiet.", true, true, 3.4f);
            }
        }

        // ------------------------------------------------------------------ Act IV: Endless Chase Until Condition Met!
        private void OnDollPlacedAtWell()
        {
            DollPlacedOnWell = true;
            PlayerBehaviorTracker.Instance?.SetAct(4);
            PlayerBehaviorTracker.Instance?.SetFinalChase(true);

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
                QueueDialogue("You", "The gate slammed shut! Unlock the Iron Well Hatch to free Mira's soul—or ring the warning bell!", true, true, 3.4f);
            }
            else
            {
                MainManager.Instance.ClearTasks();
                MainManager.Instance.AddTask(TaskBreakCurseBell);
                QueueDialogue("You", "The village gate slammed shut! Ring the Warning Bell on the northwest square to break the curse!", true, true, 3.2f);
            }
        }

        private void BreakChaseCurse(bool freedMira)
        {
            if (ChaseCurseBroken) return;
            ChaseCurseBroken = true;
            WellFreed = freedMira;

            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            if (freedMira)
            {
                // True Ending: Unlock & open the 3D well hatch, release Mira's soul, and pacify the Killer!
                if (wellHatch != null)
                {
                    wellHatch.SetLocked(false, true);
                    wellHatch.SetOpen(true, 1.15f, true);
                    wellHatch.PlaySoulReleaseEffect();
                    if (wellHatch.HatchInteractable != null)
                        wellHatch.HatchInteractable.SetPromptText("Close Well Hatch");
                }

                if (killerObj != null)
                    killerObj.SetActive(false);

                if (PlayerBehaviorTracker.Instance != null && PlayerBehaviorTracker.Instance.Player != null)
                {
                    var pl = PlayerBehaviorTracker.Instance.Player;
                    pl.SetDigitalGlitch(0f);
                    pl.SetHorizontalShake(0f);
                    pl.SetScanLineJitter(0f);
                    pl.SetColorDrift(0f);
                }

                MainManager.Instance.StopMusic();
            }
            else
            {
                if (ScareEffectsController.Instance != null)
                    ScareEffectsController.Instance.TriggerSharpScare(0.55f, 0.45f, false, true);

                // Briefly stun Mira so the player can sprint through the newly unlocked gate
                if (adaptiveKiller != null)
                    adaptiveKiller.ApplyHeadStartDelay(2.6f);
            }

            // Always disable vanilla TriggerSequences CarEscape so our softlock-free escape handler owns BOTH Ending A & Ending B
            if (vanillaCarEscape != null)
                vanillaCarEscape.SetActive(false);

            // Unlock & swing open the Village Gate (BinaryMovement.ForceOpen always succeeds even if mid-animation!)
            if (gateLeaf != null)
            {
                gateLeaf.IsLocked = false;
                gateLeaf.ForceOpen();
            }

            // Also make interacting directly with the Car [E] immediately trigger the escape ending!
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

            if (freedMira)
                QueueDialogue("You", "The padlock fell away and the hatch swung open... Mira's soul is finally free. The gate is open—I can go home.", true, true, 4.0f);
            else
                QueueDialogue("You", "The bell shattered the lock on the gate! RUN TO THE CAR!", true, true, 2.8f);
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

        // ------------------------------------------------------------------ Act III: Crowbar + Physical Torn Page (Shed)
        private void SetupShedCrowbarAndNote()
        {
            if (housesRoot == null || itemsRoot == null) return;
            Transform shed = housesRoot.Find("Shed");
            if (shed == null) return;

            Vector3 crowbarPos = shed.TransformPoint(new Vector3(-0.95f, 0.96f, 1.15f));
            GameObject crowbar = CreateSimpleProp("Crowbar", crowbarPos, new Vector3(0.55f, 0.04f, 0.06f), new Color(0.32f, 0.16f, 0.14f), "Take Crowbar");
            crowbar.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemCrowbar);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                QueueDialogue("You", "A heavy iron crowbar. Useful for prying loose stones—or boarded doors.");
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
                    graveFigure.transform.position = new Vector3(-20.4f, 0.05f, 25.4f);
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

                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                if (whisperClip != null) MainManager.Instance.PlayEffect(whisperClip);
                PlayerBehaviorTracker.Instance?.RegisterLoreRead("MiraGrave");
                PlayerBehaviorTracker.Instance?.RegisterExploration("Graveyard");

                if (graveFigure != null)
                    graveFigure.SetActive(true);
                if (ScareEffectsController.Instance != null)
                    ScareEffectsController.Instance.TriggerSharpScare(0.75f, 0.55f, true, false);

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
                    "God forgive us—the fingernail scratches inside the stone rim mean <b>she was still alive</b> when the lid closed. Out of terror we padlocked an iron hatch over the well and hid the <b>Well Hatch Key</b> here, trapping her spirit in the dark. Only returning her doll and unlocking the well hatch can finally set her soul free.",
                    "CouncilLetter",
                    "...It was my car. I hit her in the fog and hid her in the well. I have to take the Well Hatch Key, return her doll, and open the well to free her."
                );
            });

            Vector3 keyPos = hAband.TransformPoint(new Vector3(0.45f, 0.89f, 0.85f));
            GameObject wellKeyPickup = CreateSimpleProp("WellHatchKey", keyPos, new Vector3(0.28f, 0.04f, 0.10f), new Color(0.76f, 0.64f, 0.34f), "Take Well Hatch Key");
            wellKeyPickup.SetActive(false);
            wellKeyPickup.GetComponent<Interactable>().SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemWellHatchKey);
                MainManager.Instance.RemoveTask(TaskCouncilHouse);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                if (wellHatch != null && wellHatch.HatchInteractable != null)
                    wellHatch.HatchInteractable.SetPromptText(DollPlacedOnWell ? "Unlock & Open Well Hatch" : "Well Hatch (Return Doll First)");
                QueueDialogue("You", "I found the heavy iron Well Hatch Key. Now return Mira's doll to the well and unlock the hatch to free her soul!");
                Destroy(wellKeyPickup);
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
                    if (openDoorClip != null) MainManager.Instance.PlayEffect(openDoorClip);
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
                wellKeyPickup.SetActive(true);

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

        // ------------------------------------------------------------------ Act IV: 3D Well Hatch & Warning Bell
        private void SetupWellSealAndWarningBell()
        {
            if (wellHatch != null && wellHatch.HatchInteractable != null)
            {
                var hatchInter = wellHatch.HatchInteractable;
                hatchInter.SetPromptText("Locked Well Hatch");
                hatchInter.SetOverrideAction(() =>
                {
                    if (wellHatch.IsAnimating) return;

                    // Once unlocked in True Ending, the player can freely open & close the hinged hatch like a trapdoor!
                    if (!wellHatch.IsLocked)
                    {
                        wellHatch.ToggleOpen(0.85f);
                        hatchInter.SetPromptText(wellHatch.IsOpen ? "Close Well Hatch" : "Open Well Hatch");
                        return;
                    }

                    bool hasWellKey = MainManager.Instance != null && MainManager.Instance.HasItem(ItemWellHatchKey);

                    // Act IV True Ending trigger: Doll placed + Well Hatch Key -> unlock & swing open to free Mira!
                    if (DollPlacedOnWell && !ChaseCurseBroken && hasWellKey)
                    {
                        BreakChaseCurse(true);
                        return;
                    }

                    if (!hasWellKey)
                    {
                        QueueDialogue("You", "A heavy iron-bound hatch padlocked shut over the well. Deep scratch marks line the stone underneath—I need the Well Hatch Key.");
                    }
                    else if (!DollPlacedOnWell)
                    {
                        QueueDialogue("You", "The Well Hatch Key fits this padlock, but Mira is still bound to her doll. I should place her doll on the rim first, then open the well.");
                    }
                    else
                    {
                        QueueDialogue("You", "The padlock is rusted tight—I need the Well Hatch Key from the Council house to open it.");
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
                            QueueDialogue("You", "The gate is already open—run to the car!");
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
                ? "The rusted padlock fell away and the iron hatch swung wide open. A pale light rose from the dark well as the village bell tolled one final time.\n\n" +
                  "You finally faced what you did on April 14—the skid marks, the well, and the girl locked in the dark—and gave Mira back her peace.\n\n" +
                  "In the rearview mirror, the fog broke apart over an empty Ashgrove. All the way until sunrise, the phone on the passenger seat never rang again."
                : "The engine roared to life on the first try. You drove until the sky turned grey and never once looked in the mirror.\n\n" +
                  "You escaped the village—just like you did on April 14—leaving the heavy iron hatch bolted shut over the well.\n\n" +
                  "And some nights your phone still rings, and a wet little voice asks why you never opened the lid.";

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
