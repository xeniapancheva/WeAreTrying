using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Orchestrates the 4-Act story of ASHGROVE using scene-serialized props, prefabs, UI, and audio assets.
    /// Zero runtime primitive generation or GameObject.Find calls — all references are wired in Village.unity.
    /// </summary>
    public class VillageStoryController : MonoBehaviour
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

        [Header("Scene Systems & Characters")]
        [SerializeField] private GameObject killerObject;
        [SerializeField] private AdaptiveKillerAI adaptiveKiller;
        [SerializeField] private RunMemoryDDA runMemory;
        [SerializeField] private GazeGlitchAdapter gazeAdapter;
        [SerializeField] private NoiseFogAdapter noiseFogAdapter;
        [SerializeField] private BinaryMovement villageGateLeaf;
        [SerializeField] private GameObject carObject;
        [SerializeField] private GameObject chaseEventsObject;
        [SerializeField] private GameObject vanillaCarEscapeObject;

        [Header("Scene Story Props & Interactables")]
        [SerializeField] private Interactable postmanNoteInteractable;
        [SerializeField] private Interactable thomasDoorInteractable;
        [SerializeField] private Interactable shedCrowbarInteractable;
        [SerializeField] private Interactable shedNoteInteractable;
        [SerializeField] private Interactable unmarkedGraveInteractable;
        [SerializeField] private GameObject graveFigureObject;
        [SerializeField] private Transform councilHouseRoot;
        [SerializeField] private Interactable councilBoardedDoorInteractable;
        [SerializeField] private Interactable councilLetterInteractable;
        [SerializeField] private Interactable wellHatchKeyInteractable;
        [SerializeField] private WellHatchController wellHatch;
        [SerializeField] private Interactable warningBellInteractable;

        [Header("UI & Visual Assets")]
        [SerializeField] private GameObject storyNoteScreen;
        [SerializeField] private TextMeshProUGUI storyNoteText;
        [SerializeField] private Material invisibleDiscardMaterial;
        [SerializeField] private Material ghostDissolveMaterial;
        [SerializeField] private Material soulMoteMaterial;

        [Header("Story Audio Clips")]
        [SerializeField] private AudioClip breathingClip;
        [SerializeField] private AudioClip bellClip;
        [SerializeField] private AudioClip itemPickupClip;
        [SerializeField] private AudioClip openDoorClip;
        [SerializeField] private AudioClip whisperClip;
        [SerializeField] private AudioClip carEscapeClip;
        [SerializeField] private AudioClip paperClip;
        [SerializeField] private AudioClip crowbarPryClip;

        public bool ThomasSpoken { get; private set; }
        public bool GravePried { get; private set; }
        public bool BoardsPried { get; private set; }
        public bool AbandonedOpened { get; private set; }
        public bool ChaseCurseBroken { get; private set; }
        public bool WellFreed { get; private set; }
        public bool DollPlacedOnWell { get; private set; }
        public bool PostOfficeNoteActivated => postOfficeNoteActivated;
        public bool Act3Started => act3Started;

        private bool postOfficeNoteActivated;
        private bool act3Started;
        private bool endingTriggered;
        private float carBoundaryCooldown;
        private Coroutine graveFigureHideRoutine;

        private void Start()
        {
            WireSceneInteractables();

            if (MainManager.Instance != null)
            {
                MainManager.Instance.OnTaskChanged += HandleTaskChanged;
                MainManager.Instance.OnInventoryChanged += HandleInventoryChanged;
            }

            if (VillageSaveSystem.PendingContinueLoad)
                StartCoroutine(RestoreCheckpointNextFrame());
        }

        private IEnumerator RestoreCheckpointNextFrame()
        {
            yield return null;
            VillageSaveSystem.TryRestoreSave(this);
        }

        public void RestoreStoryState(VillageSaveData data)
        {
            if (data == null) return;
            ThomasSpoken = data.thomasSpoken;
            GravePried = data.gravePried;
            BoardsPried = data.boardsPried;
            AbandonedOpened = data.abandonedOpened;
            postOfficeNoteActivated = data.postOfficeNoteActivated;
            act3Started = data.act3Started;

            if (MainManager.Instance != null)
            {
                if (MainManager.Instance.HasItem(ItemCrowbar) && shedCrowbarInteractable != null)
                    shedCrowbarInteractable.gameObject.SetActive(false);

                if (MainManager.Instance.HasItem(ItemWellHatchKey) && wellHatchKeyInteractable != null)
                    wellHatchKeyInteractable.gameObject.SetActive(false);
            }

            if (GravePried && unmarkedGraveInteractable != null)
                unmarkedGraveInteractable.SetPromptText("Unmarked Grave (Empty)");

            if (BoardsPried && councilHouseRoot != null)
            {
                Transform b1 = councilHouseRoot.Find("CouncilInterior/ExtraBarricade_1");
                Transform b2 = councilHouseRoot.Find("CouncilInterior/ExtraBarricade_2");
                if (b1 != null) b1.gameObject.SetActive(false);
                if (b2 != null) b2.gameObject.SetActive(false);
                HideShellMaterialSlot(councilHouseRoot, "M_PlanksWall");
            }

            if (AbandonedOpened)
            {
                OpenAbandonedDoorwaySafely(councilHouseRoot);
                if (councilBoardedDoorInteractable != null) councilBoardedDoorInteractable.gameObject.SetActive(false);
                if (councilLetterInteractable != null) councilLetterInteractable.gameObject.SetActive(true);
                if (wellHatchKeyInteractable != null && MainManager.Instance != null && !MainManager.Instance.HasItem(ItemWellHatchKey))
                    wellHatchKeyInteractable.gameObject.SetActive(true);
            }
            else if (BoardsPried && councilBoardedDoorInteractable != null)
            {
                councilBoardedDoorInteractable.SetPromptText("Locked Council Door (Need Council Key)");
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

        private void WireSceneInteractables()
        {
            // 1. Postman's Note (Post Office)
            if (postmanNoteInteractable != null)
            {
                postmanNoteInteractable.SetPromptText("Read Note");
                postmanNoteInteractable.SetOverrideAction(() =>
                {
                    ShowPhysicalNote(
                        "<align=center><b>POSTMASTER'S LOG — APRIL 16 (3 YEARS AGO)</b></align>\n\n" +
                        "Everyone else packed up and left after the Council boarded themselves in.\n\n" +
                        "Only Old Thomas is still hiding in the <b>north house</b>. He refuses to open if he hears running outside—he says <i>she</i> tracks footsteps.\n\n" +
                        "Before we fled, we found tire skid marks and shattered headlight glass by the village gate. Whoever hit the girl never even stopped.",
                        "PostmanNote",
                        "This log is yellowed—dated three years ago. Tire marks and broken glass by the gate... Old Thomas in the north house might still know what happened."
                    );
                    MainManager.Instance.AddTask(TaskNorthHouse);
                });
            }

            // 2. Old Thomas (North House Door)
            if (thomasDoorInteractable != null)
            {
                thomasDoorInteractable.SetPromptText("Knock on Door");
                thomasDoorInteractable.SetOverrideAction(OnInteractNorthHouse);
            }

            // 3. Rusted Crowbar (Shed)
            if (shedCrowbarInteractable != null)
            {
                shedCrowbarInteractable.SetPromptText("Take Rusted Crowbar");
                shedCrowbarInteractable.SetOverrideAction(() =>
                {
                    MainManager.Instance.AddItem(ItemCrowbar);
                    if (itemPickupClip != null) MainManager.Instance.PlayEffect(itemPickupClip);
                    QueueDialogue("You", "A heavy rusted iron crowbar. Useful for prying loose stones—or boarded doors.");
                    shedCrowbarInteractable.gameObject.SetActive(false);
                });
            }

            // 4. Torn Page (Shed)
            if (shedNoteInteractable != null)
            {
                shedNoteInteractable.SetPromptText("Read Torn Page");
                shedNoteInteractable.SetOverrideAction(() =>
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

            // 5. Mira's Unmarked 9th Grave (NW Graveyard)
            if (unmarkedGraveInteractable != null)
            {
                unmarkedGraveInteractable.SetPromptText("Inspect Unmarked Grave");
                unmarkedGraveInteractable.SetOverrideAction(OnInteractUnmarkedGrave);
            }

            // 6. Council House (Boarded Door, Protocol Letter, Rusted Well Key)
            if (councilLetterInteractable != null)
            {
                councilLetterInteractable.SetPromptText("Read Council Protocol");
                councilLetterInteractable.SetOverrideAction(() =>
                {
                    ShowPhysicalNote(
                        "<align=center><b>COUNCIL OF ASHGROVE — APRIL 15 (3 YEARS AGO)</b></align>\n\n" +
                        "Last night in the fog, a dark sedan struck young Mira at the village gate as she chased her doll. Skid marks and shattered headlight glass remain on the gravel.\n\n" +
                        "Whoever drove that car panicked, hid her in the old well, and fled.\n\n" +
                        "God forgive us—the fingernail scratches inside the stone rim mean <b>she was still alive</b> when the hatch closed. Out of terror, we padlocked the iron hatch over her remains and hid the <b>Well Hatch Key</b> here. It never kept her spirit down—it only anchored her to Ashgrove's fog. Only returning her doll and unlocking the hatch can break the anchor and set her free.",
                        "CouncilLetter",
                        "...It was my car. I hit her in the fog three years ago and hid her in the well. I have to take the Well Hatch Key, unlock the hatch, and finally free her."
                    );
                });
            }

            if (wellHatchKeyInteractable != null)
            {
                wellHatchKeyInteractable.SetPromptText("Take Rusted Well Key");
                wellHatchKeyInteractable.SetOverrideAction(() =>
                {
                    MainManager.Instance.AddItem(ItemWellHatchKey);
                    MainManager.Instance.RemoveTask(TaskCouncilHouse);
                    if (itemPickupClip != null) MainManager.Instance.PlayEffect(itemPickupClip);
                    QueueDialogue("You", "A heavy rusted iron key for the well hatch. Now bring Mira's doll to the well, unlock the hatch, and free her soul.");
                    wellHatchKeyInteractable.gameObject.SetActive(false);
                });
            }

            if (councilBoardedDoorInteractable != null)
            {
                councilBoardedDoorInteractable.SetPromptText("Boarded Council Door");
                councilBoardedDoorInteractable.SetOverrideAction(OnInteractBoardedCouncilDoor);
            }

            // 7. Well Hatch & Warning Bell
            if (wellHatch != null && wellHatch.HatchInteractable != null)
            {
                wellHatch.HatchInteractable.SetPromptText("Locked Iron Well Hatch");
                wellHatch.HatchInteractable.SetOverrideAction(OnInteractWellHatch);
            }

            if (warningBellInteractable != null)
            {
                warningBellInteractable.SetPromptText("Ring Warning Bell");
                warningBellInteractable.SetOverrideAction(OnInteractWarningBell);
            }
        }

        private void Update()
        {
            if (MainManager.Instance == null || MainManager.Instance.IsPaused) return;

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

            // Detect Act IV chase start (Doll placed on WellDollSpot -> ChaseEvents active)
            if (!DollPlacedOnWell && chaseEventsObject != null && chaseEventsObject.activeInHierarchy)
                OnDollPlacedAtWell();

            // Softlock-free Car Escape detection for Ending A (after ringing Warning Bell)
            if (ChaseCurseBroken && !WellFreed && !endingTriggered &&
                PlayerBehaviorTracker.Instance != null && PlayerBehaviorTracker.Instance.Player != null)
            {
                Vector3 p = PlayerBehaviorTracker.Instance.Player.transform.position;
                Vector3 carPos = carObject != null ? carObject.transform.position : new Vector3(2.7f, 0f, -48.5f);
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(carPos.x, 0f, carPos.z)) < 6.2f)
                    TriggerCarEscapeEnding();
            }
        }

        private void HandleTaskChanged(string task, bool added)
        {
            if (added && !string.IsNullOrEmpty(task))
            {
                if (task.Contains("0413") && !postOfficeNoteActivated)
                {
                    postOfficeNoteActivated = true;
                    PlayerBehaviorTracker.Instance?.SetAct(2);
                    MainManager.Instance.AddTask(TaskNorthHouse);
                }
            }

            if (!DollPlacedOnWell && !endingTriggered)
                VillageSaveSystem.SaveCheckpoint();
        }

        private void HandleInventoryChanged(string itemName, bool added)
        {
            if (added && itemName == "Doll" && !act3Started)
            {
                act3Started = true;
                PlayerBehaviorTracker.Instance?.SetAct(3);
            }

            if (!DollPlacedOnWell && !endingTriggered)
                VillageSaveSystem.SaveCheckpoint();
        }

        // ------------------------------------------------------------------ Story Interactions
        private void OnInteractNorthHouse()
        {
            // Never allow knocking on Thomas's door while dialogue is actively playing (prevents LMB line-skip double-trigger)
            if (MainManager.Instance != null && (MainManager.Instance.IsDialogueActive || MainManager.Instance.IsExecutingTriggers))
                return;

            var tracker = PlayerBehaviorTracker.Instance;
            tracker?.RegisterExploration("House_North/Thomas");

            if (breathingClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(breathingClip);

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
                QueueDialogue("Thomas (behind door)", "She's bound here! The Council padlocked an iron hatch over the well where she died—it didn't stop her spirit from roaming the fog, it just anchored her to this village. If you drop the doll without unlocking that hatch, the gate slams shut.");
                QueueDialogue("Thomas (behind door)", "If she corners you, ring the old iron warning bell on the northwest square—its chime stuns her for a few seconds and breaks her hold on the village gate.");
                QueueDialogue("You", "Why is this happening? Who is that girl?");
                QueueDialogue("Thomas (behind door)", "Mira. Three years ago, on April 14, a dark sedan tore through the fog and struck her by the gate. I saw it from my window—one shattered left headlight speeding back into the woods...");
                QueueDialogue("You", "...Wait. My left headlight has been cracked for years. I... I don't remember hitting anything.");
                QueueDialogue("Thomas (behind door)", "...No. That's why your car died right where it did. If you want to break the anchor and free her soul instead of running again, grab the crowbar and ledger page from the shed.");
                QueueDialogue("Thomas (behind door)", "The Council Key is buried under a loose stone on Mira's unmarked 9th grave in the northwest graveyard—and the Well Hatch Key is locked inside the boarded Council house.");
                VillageSaveSystem.SaveCheckpoint();
            }
            else
            {
                QueueDialogue("Thomas (behind door)", "Crowbar in the shed... Council Key under the 9th unmarked grave... Well Hatch Key inside the boarded Council house. And if she corners you at the gate, ring the warning bell on the northwest square to stun her and open it.");
            }
        }

        private void OnInteractUnmarkedGrave()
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

            PlayCrowbarSound();
            if (itemPickupClip != null) MainManager.Instance.PlayEffect(itemPickupClip);
            if (whisperClip != null) MainManager.Instance.PlayEffect(whisperClip);
            PlayerBehaviorTracker.Instance?.RegisterLoreRead("MiraGrave");
            PlayerBehaviorTracker.Instance?.RegisterExploration("Graveyard");

            if (graveFigureObject != null)
            {
                var pl = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
                if (pl != null)
                {
                    Vector3 toPlayer = pl.transform.position - graveFigureObject.transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f)
                        graveFigureObject.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                }
                graveFigureObject.SetActive(true);
                if (pl != null)
                    pl.LockCameraOnTarget(graveFigureObject.transform, new Vector3(0f, 1.50f, 0f), 0.12f, 1.05f, true, true);
                if (graveFigureHideRoutine != null) StopCoroutine(graveFigureHideRoutine);
                graveFigureHideRoutine = StartCoroutine(HideGraveFigureAfterScare(1.12f));
            }

            if (ScareEffectsController.Instance != null)
                ScareEffectsController.Instance.TriggerSharpScare(0.95f, 0.72f, true, false);

            if (unmarkedGraveInteractable != null)
                unmarkedGraveInteractable.SetPromptText("Unmarked Grave (Empty)");

            QueueDialogue("You", "Under the slab: the iron Council Key and Mira's silver locket ('14.04'). Now I can break into the boarded Council house!");
            VillageSaveSystem.SaveCheckpoint();
        }

        private IEnumerator HideGraveFigureAfterScare(float delay)
        {
            yield return new WaitForSeconds(delay);
            var pl = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (pl != null) pl.SetDigitalGlitch(0.45f);
            yield return new WaitForSeconds(0.14f);
            if (graveFigureObject != null)
                graveFigureObject.SetActive(false);
            if (pl != null) pl.SetDigitalGlitch(0f);
            graveFigureHideRoutine = null;
        }

        private void OnInteractBoardedCouncilDoor()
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
                PlayCrowbarSound();
                if (councilHouseRoot != null)
                {
                    Transform b1 = councilHouseRoot.Find("CouncilInterior/ExtraBarricade_1");
                    Transform b2 = councilHouseRoot.Find("CouncilInterior/ExtraBarricade_2");
                    if (b1 != null) b1.gameObject.SetActive(false);
                    if (b2 != null) b2.gameObject.SetActive(false);
                    HideShellMaterialSlot(councilHouseRoot, "M_PlanksWall");
                }
            }

            if (!hasKey)
            {
                if (councilBoardedDoorInteractable != null)
                    councilBoardedDoorInteractable.SetPromptText("Locked Council Door (Need Council Key)");
                QueueDialogue("You", "I pried the outer planks off, but the door itself is bolted with a heavy iron lock. The shed page said the Council Key is buried at the unmarked 9th grave.");
                return;
            }

            AbandonedOpened = true;
            if (openDoorClip != null) MainManager.Instance.PlayEffect(openDoorClip);
            if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
            PlayerBehaviorTracker.Instance?.RegisterExploration("House_Abandoned/Opened");

            OpenAbandonedDoorwaySafely(councilHouseRoot);
            if (councilBoardedDoorInteractable != null) councilBoardedDoorInteractable.gameObject.SetActive(false);
            if (councilLetterInteractable != null) councilLetterInteractable.gameObject.SetActive(true);
            if (wellHatchKeyInteractable != null) wellHatchKeyInteractable.gameObject.SetActive(true);

            QueueDialogue("You", "The Council Key turned—the doorway is open! Step inside and check the candlelit table.");
            VillageSaveSystem.SaveCheckpoint();
        }

        private void OnInteractWellHatch()
        {
            if (wellHatch == null) return;

            if (!wellHatch.IsLocked)
            {
                if (wellHatch.IsAnimating) return;
                wellHatch.ToggleOpen(0.95f);
                wellHatch.HatchInteractable?.SetPromptText(wellHatch.IsOpen ? "Close Well Hatch" : "Open Well Hatch");
                return;
            }

            bool hasWellKey = MainManager.Instance != null && MainManager.Instance.HasItem(ItemWellHatchKey);
            if (!DollPlacedOnWell)
            {
                if (hasWellKey)
                    QueueDialogue("You", "The Council's key fits this rusted padlock... I should return Mira's doll to the rim first so I can open the well and free her.");
                else
                    QueueDialogue("You", "A heavy iron-bound wooden hatch bolted shut with a rusted padlock. Faint scratch marks score the stone beneath the rim—the key must be hidden in the village.");
                return;
            }

            // Always allow freeing Mira with the key during Act IV — even if Warning Bell was already rung!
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
        }

        private void OnInteractWarningBell()
        {
            if (!DollPlacedOnWell)
            {
                if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                QueueDialogue("You", "An old iron warning bell. Its harsh chime echoes across the square—loud enough to stun her for a few seconds and break her hold on the gate.");
                return;
            }

            if (!ChaseCurseBroken)
            {
                BreakChaseCurseByBell();
            }
            else
            {
                if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                QueueDialogue("You", "The gate is already open—head to the car!");
            }
        }

        // ------------------------------------------------------------------ Act IV Chase & Two Endings
        private void OnDollPlacedAtWell()
        {
            DollPlacedOnWell = true;
            PlayerBehaviorTracker.Instance?.SetAct(4);
            PlayerBehaviorTracker.Instance?.SetFinalChase(true);

            // Warp Mira into the northern alley opening (~12m from the well) so she immediately enters the square
            if (killerObject != null)
            {
                Vector3 closeSpawn = new Vector3(0.6f, 0.05f, 12.2f);
                if (NavMesh.SamplePosition(closeSpawn, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
                    closeSpawn = hit.position;

                var agent = killerObject.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                    agent.Warp(closeSpawn);
                else
                    killerObject.transform.position = closeSpawn;

                killerObject.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            if (adaptiveKiller != null)
            {
                adaptiveKiller.enabled = true;
                adaptiveKiller.IsAct3StalkMode = false;
                adaptiveKiller.ForceState(KillerFsmState.Chase);
            }

            if (villageGateLeaf != null)
            {
                if (villageGateLeaf.IsOpened) villageGateLeaf.ForceClose();
                villageGateLeaf.IsLocked = true;
            }
            if (vanillaCarEscapeObject != null)
                vanillaCarEscapeObject.SetActive(false);

            runMemory?.MarkRitualCompleted();

            bool hasWellKey = MainManager.Instance.HasItem(ItemWellHatchKey);
            if (hasWellKey && wellHatch != null)
            {
                wellHatch.HatchInteractable?.SetPromptText("Unlock & Open Well Hatch");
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

        private void BreakChaseCurseByBell()
        {
            if (ChaseCurseBroken) return;
            ChaseCurseBroken = true;

            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            if (vanillaCarEscapeObject != null)
                vanillaCarEscapeObject.SetActive(false);

            if (ScareEffectsController.Instance != null)
                ScareEffectsController.Instance.TriggerSharpScare(0.55f, 0.45f, false, true);

            if (adaptiveKiller != null)
                adaptiveKiller.ApplyHeadStartDelay(2.6f);

            if (villageGateLeaf != null)
            {
                villageGateLeaf.IsLocked = false;
                villageGateLeaf.ForceOpen();
            }

            if (carObject != null)
            {
                var carInter = carObject.GetComponent<Interactable>();
                if (carInter != null)
                {
                    carInter.SetPromptText("Escape in Car");
                    carInter.SetOverrideAction(TriggerCarEscapeEnding);
                }
            }

            MainManager.Instance.ClearTasks();
            MainManager.Instance.AddTask(TaskRunToCar);
            QueueDialogue("You", "The bell stunned her and shattered the lock on the gate! RUN TO THE CAR!", true, true, 2.8f);
        }

        private void StartWellLiberationFromHatch()
        {
            if (endingTriggered) return;
            ChaseCurseBroken = true;
            WellFreed = true;
            endingTriggered = true;
            if (vanillaCarEscapeObject != null)
                vanillaCarEscapeObject.SetActive(false);
            StartCoroutine(PlayWellLiberationEndingRoutine());
        }

        private void TriggerCarEscapeEnding()
        {
            if (endingTriggered) return;
            endingTriggered = true;
            StartCoroutine(PlayCarEndingRoutine());
        }

        private IEnumerator PlayWellLiberationEndingRoutine()
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            PlayerBehaviorTracker.Instance?.SetFinalChase(false);

            if (noiseFogAdapter != null) noiseFogAdapter.enabled = false;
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

            // Stage 1: Frame Mira across the well, unlock padlock, lock camera onto Mira as she moves & dissolves
            if (killerObject != null)
            {
                var baseK = killerObject.GetComponent<KillerAI>();
                if (baseK != null) baseK.enabled = false;
                if (adaptiveKiller != null) adaptiveKiller.enabled = false;

                var kAudio = killerObject.GetComponent<AudioSource>();
                if (kAudio != null) kAudio.Stop();

                var agent = killerObject.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    if (agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    agent.enabled = false;
                }

                float distToWell = Vector3.Distance(
                    new Vector3(killerObject.transform.position.x, 0f, killerObject.transform.position.z),
                    Vector3.zero);

                if (!killerObject.activeSelf || distToWell > 8.0f || distToWell < 2.6f)
                {
                    killerObject.transform.position = new Vector3(0.45f, 0.05f, 4.95f);
                    killerObject.SetActive(true);
                }

                Vector3 toWell = -killerObject.transform.position;
                toWell.y = 0f;
                if (toWell.sqrMagnitude > 0.01f)
                    killerObject.transform.rotation = Quaternion.LookRotation(toWell.normalized, Vector3.up);
            }

            if (wellHatch != null)
                wellHatch.SetLocked(false, true);

            if (player != null && killerObject != null)
                player.LockCameraOnTarget(killerObject.transform, new Vector3(0f, 1.38f, 0f), 0.30f, -1f, true, false);

            var dissolveMats = new List<Material>();
            if (killerObject != null && ghostDissolveMaterial != null)
            {
                var rends = killerObject.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var origMats = rends[i].sharedMaterials;
                    var swapped = new Material[origMats.Length];
                    for (int m = 0; m < origMats.Length; m++)
                    {
                        Material dm = new Material(ghostDissolveMaterial);
                        if (origMats[m] != null)
                        {
                            if (origMats[m].HasProperty("_BaseMap") && origMats[m].GetTexture("_BaseMap") != null)
                                dm.SetTexture("_BaseMap", origMats[m].GetTexture("_BaseMap"));
                            if (origMats[m].HasProperty("_BaseColor"))
                                dm.SetColor("_BaseColor", origMats[m].GetColor("_BaseColor"));
                        }
                        dm.SetFloat("_Dissolve", 0f);
                        dm.SetFloat("_BaseY", killerObject.transform.position.y);
                        swapped[m] = dm;
                        dissolveMats.Add(dm);
                    }
                    rends[i].sharedMaterials = swapped;
                }
            }

            Light miraGlow = null;
            if (killerObject != null)
            {
                GameObject mg = new GameObject("MiraDissolveGlow");
                mg.transform.SetParent(killerObject.transform, false);
                mg.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                miraGlow = mg.AddComponent<Light>();
                miraGlow.type = LightType.Point;
                miraGlow.color = new Color(0.72f, 0.90f, 1.0f);
                miraGlow.intensity = 0f;
                miraGlow.range = 6.5f;
                miraGlow.shadows = LightShadows.None;
            }

            Vector3 miraStartPos = killerObject != null ? killerObject.transform.position : Vector3.zero;
            Vector3 miraMoveDir = killerObject != null ? killerObject.transform.forward : Vector3.back;
            float dissolveDuration = 3.0f;
            float elapsed = 0f;
            float nextMoteTime = 0.25f;

            while (elapsed < dissolveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dissolveDuration);

                if (killerObject != null)
                {
                    float driftDist = Mathf.SmoothStep(0f, 1.35f, t);
                    float sway = Mathf.Sin(elapsed * 2.4f) * 0.08f * (1f - t * 0.4f);
                    Vector3 right = Vector3.Cross(Vector3.up, miraMoveDir).normalized;
                    killerObject.transform.position = miraStartPos + miraMoveDir * driftDist + right * sway + Vector3.up * (t * 0.18f);

                    float dissolveVal = Mathf.Clamp01((t - 0.12f) / 0.88f);
                    for (int i = 0; i < dissolveMats.Count; i++)
                    {
                        dissolveMats[i].SetFloat("_Dissolve", dissolveVal);
                        dissolveMats[i].SetFloat("_BaseY", killerObject.transform.position.y);
                    }

                    if (miraGlow != null)
                        miraGlow.intensity = Mathf.Sin(t * Mathf.PI) * 2.8f;

                    if (elapsed >= nextMoteTime && t < 0.92f)
                    {
                        nextMoteTime = elapsed + 0.16f;
                        StartCoroutine(SpawnDissolveMote(killerObject.transform.position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.25f, 1.65f), Random.Range(-0.35f, 0.35f))));
                    }
                }
                yield return null;
            }

            if (killerObject != null) killerObject.SetActive(false);
            for (int i = 0; i < dissolveMats.Count; i++) Destroy(dissolveMats[i]);
            dissolveMats.Clear();

            yield return new WaitForSeconds(0.30f);

            // Stage 2: Pan & lock camera onto the circular Well as shutters open & Soul Wisp ascends into pre-dawn sky
            if (player != null)
                player.LockCameraOnPosition(new Vector3(0f, 0.95f, 0f), 0.70f, -1f, true, false);

            if (bellClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(bellClip);

            if (wellHatch != null)
                wellHatch.SetOpen(true, 1.30f, true);

            yield return new WaitForSeconds(0.95f);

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

            // Stage 3: Variant A acceptance & lingering guilt lines -> Dawn Over Ashgrove ending
            QueueDialogue("You", "She's gone... The fog is breaking, and the phone won't ring anymore.", true, true, 3.6f);
            QueueDialogue("You", "My car is still dead out on the road. Maybe I shouldn't run away this time.", true, true, 3.8f);

            yield return new WaitForSeconds(7.6f);

            if (player != null)
            {
                player.ReleaseCameraLock(false, false);
                player.CanLook(false);
            }

            RunMemoryState.ResetSession();
            VillageSaveSystem.ClearSave();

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
                displayEndingTitle = "Dawn Over Ashgrove",
                displayEndingDescription = description
            });
        }

        private IEnumerator PlayCarEndingRoutine()
        {
            var player = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.Player : null;
            if (killerObject != null) killerObject.SetActive(false);
            if (player != null)
            {
                player.CanMove(false);
                player.CanLook(false);
                player.SetDigitalGlitch(0f);
                player.SetHorizontalShake(0f);
                player.SetScanLineJitter(0f);
                player.SetColorDrift(0f);
            }

            MainManager.Instance.CancelActiveDialogue();
            MainManager.Instance.SetPrompt("", Color.white, false, false);
            MainManager.Instance.SetPrompt("", Color.white, true, false);
            MainManager.Instance.StopMusic();

            if (carEscapeClip != null)
                MainManager.Instance.PlayEffect(carEscapeClip);

            RunMemoryState.ResetSession();
            VillageSaveSystem.ClearSave();

            string description =
                "Against all reason, the dead engine roared to life on the first try—as if Ashgrove itself let you flee, just to drag you back again. You drove until the sky turned grey and never once looked in the mirror.\n\n" +
                "You escaped the village—just like you did on April 14 three years ago—leaving the iron well hatch locked shut over what still waits in the dark.\n\n" +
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
                displayEndingTitle = "You Left Ashgrove",
                displayEndingDescription = description
            });

            yield break;
        }

        // ------------------------------------------------------------------ Helpers
        private void ShowPhysicalNote(string formattedText, string loreId, string followUpLine = null)
        {
            PlayerBehaviorTracker.Instance?.RegisterLoreRead(loreId);

            if (storyNoteScreen != null && storyNoteText != null)
            {
                storyNoteText.text = formattedText;
                MainManager.Instance.AddTrigger(new Trigger
                {
                    triggerType = TriggerType.DisplayCanvas,
                    displayCanvasCanvas = storyNoteScreen,
                    displayCanvasEffect = paperClip,
                    displayCanvasFlash = false
                });
            }

            if (!string.IsNullOrEmpty(followUpLine))
                QueueDialogue("You", followUpLine);
        }

        private void PlayCrowbarSound()
        {
            if (MainManager.Instance == null) return;
            if (crowbarPryClip != null) MainManager.Instance.PlayEffect(crowbarPryClip);
            else if (openDoorClip != null) MainManager.Instance.PlayEffect(openDoorClip);
        }

        private void HideShellMaterialSlot(Transform house, string materialNamePart)
        {
            if (house == null || invisibleDiscardMaterial == null) return;
            Transform shell = house.Find("Shell");
            if (shell == null) return;
            var rend = shell.GetComponent<MeshRenderer>();
            if (rend == null) return;

            var mats = rend.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.Contains(materialNamePart))
                {
                    mats[i] = invisibleDiscardMaterial;
                    changed = true;
                }
            }
            if (changed) rend.sharedMaterials = mats;
        }

        private void OpenAbandonedDoorwaySafely(Transform house)
        {
            if (house == null) return;
            HideShellMaterialSlot(house, "M_PlanksWall");
            HideShellMaterialSlot(house, "M_Door");

            Transform shell = house.Find("Shell");
            if (shell != null)
            {
                var mc = shell.GetComponent<MeshCollider>();
                if (mc != null) mc.enabled = false;
            }

            Transform openCols = house.Find("OpenHouseWallColliders");
            if (openCols != null) openCols.gameObject.SetActive(true);
        }

        private IEnumerator SpawnDissolveMote(Vector3 pos)
        {
            GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mote.name = "MiraDissolveMote";
            var c = mote.GetComponent<Collider>();
            if (c != null) Destroy(c);

            mote.transform.position = pos;
            mote.transform.rotation = Random.rotation;
            var r = mote.GetComponent<MeshRenderer>();
            if (r != null && soulMoteMaterial != null) r.sharedMaterial = soulMoteMaterial;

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
