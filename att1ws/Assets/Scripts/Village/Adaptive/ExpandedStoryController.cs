using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Orchestrates the expanded 4-Act story of ASHGROVE across all existing buildings on the map:
    /// - Act II: Post Office note -> North House (Old Thomas quiet-check linked to Mechanic 1)
    /// - Act III: Shed Crowbar + Diary fragment -> Stalking Phase (Mechanic 4 active early!)
    /// - Act III (Optional True Path): Northwest Graveyard (Mira's Locket + Grave apparition) -> Boarded House_Abandoned (Council Letter + Well Seal)
    /// - Act IV: Well ritual + 2 Endings (Ending A: The Loop vs Ending B: Dawn Over Ashgrove)
    /// </summary>
    public class ExpandedStoryController : MonoBehaviour
    {
        public const string ItemCrowbar = "Crowbar";
        public const string ItemLocket = "Mira's Locket";
        public const string ItemWellSeal = "Well Seal";

        public const string TaskNorthHouse = "Check the north house (someone is hiding inside)";
        public const string TaskTrueBranch = "Investigate the NW graveyard & boarded house (true ending)";
        public const string TaskSealWell = "Use the Well Seal or RUN to the car!";

        public bool ThomasSpoken { get; private set; }
        public bool AbandonedOpened { get; private set; }
        public bool WellSealed { get; private set; }
        public bool DollPlacedOnWell { get; private set; }

        private Transform housesRoot;
        private Transform itemsRoot;
        private Transform apparitionsRoot;
        private GameObject killerObj;
        private AdaptiveKillerAI adaptiveKiller;
        private RunMemoryDDA runMemory;
        private GazeGlitchAdapter gazeAdapter;

        private AudioClip breathingClip;
        private AudioClip bellClip;
        private AudioClip itemClip;
        private AudioClip openDoorClip;
        private AudioClip whisperClip;
        private AudioClip carEscapeClip;

        private GameObject graveFigure;
        private GameObject wellSealSpot;
        private bool postOfficeHintAdded;
        private bool act3StalkingStarted;
        private bool trueEndingTriggered;

        public void Configure(
            Transform houses,
            Transform items,
            Transform apparitions,
            GameObject killer,
            AdaptiveKillerAI adaptive,
            RunMemoryDDA memory,
            GazeGlitchAdapter gaze,
            AudioClip breathing,
            AudioClip bell,
            AudioClip itemSfx,
            AudioClip doorSfx,
            AudioClip whisper,
            AudioClip carSfx)
        {
            housesRoot = houses;
            itemsRoot = items;
            apparitionsRoot = apparitions;
            killerObj = killer;
            adaptiveKiller = adaptive;
            runMemory = memory;
            gazeAdapter = gaze;

            breathingClip = breathing;
            bellClip = bell;
            itemClip = itemSfx;
            openDoorClip = doorSfx;
            whisperClip = whisper;
            carEscapeClip = carSfx;

            SetupNorthHouseThomas();
            SetupShedCrowbar();
            SetupGraveyardLocket();
            SetupAbandonedHouse();
            SetupWellSealInteraction();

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

            // Detect Act IV final chase activation (WellDollSpot disabled + ChaseEvents active)
            if (!DollPlacedOnWell && act3StalkingStarted && !MainManager.Instance.HasItem("Doll"))
            {
                var chaseEvents = GameObject.Find("--- MECHANICS ---/ChaseEvents");
                if (chaseEvents != null && chaseEvents.activeInHierarchy)
                {
                    OnDollPlacedAtWell();
                }
            }

            // Intercept CarEscape for Ending B if the player sealed the well!
            if (WellSealed && !trueEndingTriggered && PlayerBehaviorTracker.Instance != null && PlayerBehaviorTracker.Instance.Player != null)
            {
                Vector3 p = PlayerBehaviorTracker.Instance.Player.transform.position;
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(2.4f, 0f, -47.5f)) < 5.2f)
                {
                    trueEndingTriggered = true;
                    StartCoroutine(PlayTrueEndingRoutine());
                }
            }
        }

        private void HandleTaskChanged(string task, bool added)
        {
            if (!added || string.IsNullOrEmpty(task)) return;

            if (task.Contains("0413") && !postOfficeHintAdded)
            {
                postOfficeHintAdded = true;
                PlayerBehaviorTracker.Instance?.SetAct(2);
                MainManager.Instance.AddTask(TaskNorthHouse);
                QueueDialogue("You", "Wait—there's a torn note by the phone: 'Old Thomas is still hiding in the north house. He knows what happened on April 14.'");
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
            yield return new WaitForSeconds(2.5f);

            if (killerObj != null && adaptiveKiller != null && !DollPlacedOnWell)
            {
                adaptiveKiller.IsAct3StalkMode = true;
                killerObj.transform.position = new Vector3(-13.5f, 0.05f, 23.5f);
                killerObj.SetActive(true);
                adaptiveKiller.ForceState(KillerFsmState.Stalk);

                if (bellClip != null && MainManager.Instance != null)
                    MainManager.Instance.PlayEffect(bellClip);

                QueueDialogue("You", "Something just moved out in the fog... Stay low and quiet, or run for the well.", true, true, 3.2f);
            }
        }

        private void OnDollPlacedAtWell()
        {
            DollPlacedOnWell = true;
            PlayerBehaviorTracker.Instance?.SetAct(4);
            PlayerBehaviorTracker.Instance?.SetFinalChase(true);

            if (adaptiveKiller != null)
            {
                adaptiveKiller.IsAct3StalkMode = false;
                adaptiveKiller.ForceState(KillerFsmState.Chase);
            }

            runMemory?.MarkRitualCompleted();

            if (MainManager.Instance.HasItem(ItemWellSeal) && wellSealSpot != null)
            {
                wellSealSpot.SetActive(true);
                MainManager.Instance.AddTask(TaskSealWell);
            }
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

            // Direct link to Mechanic 1: Thomas refuses to talk if player arrived sprinting/noisy!
            if (tracker != null && tracker.NoiseLevel >= 0.45f)
            {
                QueueDialogue("Thomas (behind door)", "Shhh! Stop running! She hears loud footsteps in the fog... Wait outside and keep quiet!");
                return;
            }

            if (!ThomasSpoken)
            {
                ThomasSpoken = true;
                tracker?.RegisterLoreRead("ThomasClue");
                MainManager.Instance.RemoveTask(TaskNorthHouse);
                MainManager.Instance.AddTask(TaskTrueBranch);

                QueueDialogue("Thomas (behind door)", "...Wait. I recognize your voice. You're the one who drove away on April 14.");
                QueueDialogue("Thomas (behind door)", "Listen to me: if you just give Mira her doll at the well, the lights will die and she'll drag you back into the loop.");
                QueueDialogue("Thomas (behind door)", "There's a crowbar in the shed. Take it to the unmarked grave in the northwest graveyard, then pry open the boarded Council house.");
                QueueDialogue("Thomas (behind door)", "Only the Well Seal inside can end this. Now stay low—once you touch that doll, she will hunt you.");
            }
            else
            {
                QueueDialogue("Thomas (behind door)", "The unmarked grave in the northwest corner, and the boarded house... Please, don't run when she's near.");
            }
        }

        // ------------------------------------------------------------------ Act III: Crowbar in Shed
        private void SetupShedCrowbar()
        {
            if (housesRoot == null || itemsRoot == null) return;
            Transform shed = housesRoot.Find("Shed");
            if (shed == null) return;

            Vector3 worldPos = shed.TransformPoint(new Vector3(-0.95f, 0.96f, 1.15f));
            GameObject crowbar = CreateSimpleProp("Crowbar", worldPos, new Vector3(0.55f, 0.04f, 0.06f), new Color(0.32f, 0.16f, 0.14f), "Take Crowbar");
            var inter = crowbar.GetComponent<Interactable>();
            inter.SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemCrowbar);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                PlayerBehaviorTracker.Instance?.RegisterLoreRead("ShedTornPage");
                QueueDialogue("You", "A rusty crowbar—and a torn diary page under it: 'Someone else was at the well on April 14. He drove away and left us.'");
                Destroy(crowbar);
            });
        }

        // ------------------------------------------------------------------ Act III: Northwest Graveyard
        private void SetupGraveyardLocket()
        {
            if (itemsRoot == null) return;

            // Unmarked 9th grave in NW corner (~ -16.3, 0, 29.3)
            Vector3 gravePos = new Vector3(-16.1f, 0.18f, 29.1f);
            GameObject locket = CreateSimpleProp("MiraLocket", gravePos, new Vector3(0.22f, 0.08f, 0.22f), new Color(0.75f, 0.72f, 0.58f), "Inspect Unmarked Grave");

            // Create a reusable graveyard apparition for Mechanic 2 (Gaze)
            if (apparitionsRoot != null)
            {
                Transform roadFig = apparitionsRoot.Find("RoadFigure");
                if (roadFig != null)
                {
                    graveFigure = Instantiate(roadFig.gameObject, apparitionsRoot);
                    graveFigure.name = "GraveFigure";
                    graveFigure.transform.position = new Vector3(-21.2f, 0.05f, 25.0f);
                    graveFigure.SetActive(false);
                    var gazeTarget = graveFigure.GetComponent<ApparitionGazeTarget>() ?? graveFigure.AddComponent<ApparitionGazeTarget>();
                    gazeTarget.isStaticApparition = true;
                    gazeAdapter?.RegisterTarget(gazeTarget);
                }
            }

            var inter = locket.GetComponent<Interactable>();
            inter.SetOverrideAction(() =>
            {
                MainManager.Instance.AddItem(ItemLocket);
                if (itemClip != null) MainManager.Instance.PlayEffect(itemClip);
                if (whisperClip != null) MainManager.Instance.PlayEffect(whisperClip);
                PlayerBehaviorTracker.Instance?.RegisterLoreRead("MiraGrave");
                PlayerBehaviorTracker.Instance?.RegisterExploration("Graveyard");

                if (graveFigure != null)
                    graveFigure.SetActive(true);

                QueueDialogue("You", "Fresh scratches on an unmarked stone: 'MIRA — APRIL 14'. Her silver locket was buried right beside it.");
                QueueDialogue("You", "Don't look directly at her... I need to pry open the boarded house.");
                Destroy(locket);
            });
        }

        // ------------------------------------------------------------------ Act III: Boarded Abandoned House
        private void SetupAbandonedHouse()
        {
            if (housesRoot == null) return;
            Transform boardedDoor = housesRoot.Find("House_Abandoned/BoardedDoor");
            if (boardedDoor == null) return;

            var inter = boardedDoor.GetComponent<Interactable>();
            if (inter == null) return;

            inter.SetPromptText("Boarded Door");
            inter.SetOverrideAction(() =>
            {
                if (AbandonedOpened)
                {
                    QueueDialogue("You", "There's nothing else inside the Council house. I have the Well Seal.");
                    return;
                }

                if (!MainManager.Instance.HasItem(ItemCrowbar))
                {
                    PlayerBehaviorTracker.Instance?.RegisterExploration("House_Abandoned/Locked");
                    QueueDialogue("You", "Boarded up. From the inside. I'd need a crowbar from the shed to pry these planks loose.");
                    return;
                }

                AbandonedOpened = true;
                MainManager.Instance.AddItem(ItemWellSeal);
                MainManager.Instance.RemoveTask(TaskTrueBranch);
                if (openDoorClip != null) MainManager.Instance.PlayEffect(openDoorClip);
                if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                PlayerBehaviorTracker.Instance?.RegisterLoreRead("CouncilLetter");
                PlayerBehaviorTracker.Instance?.RegisterExploration("House_Abandoned/Opened");

                // Visually shift the boarded door collider/object slightly to feel pried open
                boardedDoor.localPosition += new Vector3(0f, -0.3f, 0.25f);
                inter.SetPromptText("Pried Doorway");

                QueueDialogue("You", "The planks give way... Inside, nailed to the table, is the Council's last letter.");
                QueueDialogue("Council Letter", "'April 15. The outsider who fled in the dark left Mira in the well. We sealed ourselves in—only the iron Well Seal can bind her when the doll returns.'", false);
                QueueDialogue("You", "It was me... I left her that night. I took the iron Well Seal. Now I can end this at the well.");
            });
        }

        // ------------------------------------------------------------------ Act IV: Well Seal & Ending B
        private void SetupWellSealInteraction()
        {
            if (itemsRoot == null) return;
            wellSealSpot = CreateSimpleProp("WellSealSpot", new Vector3(0f, 1.05f, 0f), new Vector3(0.55f, 0.22f, 0.55f), new Color(0.55f, 0.55f, 0.62f), "Seal the Well");
            wellSealSpot.SetActive(false);

            var inter = wellSealSpot.GetComponent<Interactable>();
            inter.SetOverrideAction(() =>
            {
                if (WellSealed) return;
                WellSealed = true;
                wellSealSpot.SetActive(false);
                MainManager.Instance.RemoveTask(TaskSealWell);

                if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
                if (adaptiveKiller != null)
                    adaptiveKiller.ApplyHeadStartDelay(2.2f); // Stuns the Drowned briefly as the seal locks

                // Disable vanilla CarEscape trigger so our True Ending routine runs instead
                var vanillaEscape = GameObject.Find("--- MECHANICS ---/ChaseEvents/CarEscape");
                if (vanillaEscape != null)
                    vanillaEscape.SetActive(false);

                QueueDialogue("You", "The iron seal locked over the rim! The bell is tolling—NOW RUN TO THE CAR!", true, true, 2.5f);
            });
        }

        private IEnumerator PlayTrueEndingRoutine()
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

            MainManager.Instance.StopMusic();
            if (bellClip != null) MainManager.Instance.PlayEffect(bellClip);
            if (carEscapeClip != null) MainManager.Instance.PlayEffect(carEscapeClip);

            RunMemoryState.ResetSession();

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
                displayEndingTitle = "Dawn Over Ashgrove",
                displayEndingDescription =
                    "The iron seal held. Behind you, the village bell tolled once and fell silent as the night fog broke apart.\n\n" +
                    "You finally remembered April 14—and for the first time, you did not run away without facing what you left behind.\n\n" +
                    "In the rearview mirror, Ashgrove was empty. All the way until sunrise, the phone on the passenger seat never rang again."
            });

            yield break;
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

            // Enlarged trigger hitbox for comfortable interaction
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
