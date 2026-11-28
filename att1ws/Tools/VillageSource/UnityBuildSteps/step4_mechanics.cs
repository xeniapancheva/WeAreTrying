
public static class Step4
{
    static StringBuilder log = new StringBuilder();
    static Scene scene;

    static Transform F(string path)
    {
        var parts = path.Split('/');
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == parts[0])
            {
                if (parts.Length == 1) return r.transform;
                var t = r.transform.Find(string.Join("/", parts.Skip(1)));
                if (t == null) throw new Exception("Not found: " + path);
                return t;
            }
        throw new Exception("Root not found: " + path);
    }

    static AudioClip Fx(string n) => VP.A("Assets/Sounds/Effects/" + n);
    static AudioClip Vx(string n) => VP.A("Assets/Sounds/Effects/Village/" + n + ".wav");
    static AudioClip El(string n) => VP.A("Assets/Sounds/Effects/Village/ElevenLabs/" + n + ".wav");
    static AudioClip Voice(string n) => VP.A("Assets/Sounds/Effects/Village/Voice/" + n + ".wav");

    static UnityAction<bool> Setter(Object target, string prop = "enabled") =>
        (UnityAction<bool>)Delegate.CreateDelegate(typeof(UnityAction<bool>), target, "set_" + prop);

    static GameObject Apparition(string name, Transform parent, Vector3 pos, float yRot, Transform faceTarget, AudioClip whisper)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/Apparition.prefab");
        var root = G.Go(name, parent, pos, yRot, G.L("Default"));
        var model = (GameObject)PrefabUtility.InstantiatePrefab(p, root.transform);
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
        var headBone = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "head");
        G.Go("Head", root.transform, root.transform.InverseTransformPoint(headBone.position));
        G.PointLight("ColdLight", root.transform, new Vector3(0, 2.0f, 1.1f), new Color(0.55f, 0.66f, 1f), 1.1f, 3.4f);
        if (faceTarget != null) VP.SetField(root.AddComponent<FaceTarget>(), "target", faceTarget);
        if (whisper != null) { var a = G.Audio(root, whisper, true, 0.8f, 18f, true); }
        root.SetActive(false);
        return root;
    }

    public static string Run()
    {
        log.Clear();
        scene = EditorSceneManager.OpenScene(VP.ScenePath, OpenSceneMode.Single);
        var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Sounds/GameAudioMixer.mixer");
        G.Effects = mixer.FindMatchingGroups("Effects")[0];

        var MECH = F("--- MECHANICS ---");
        var mm = F("--- SYSTEMS ---/MainManager").GetComponent<MainManager>();
        var player = F("--- PLAYER & CAMERA ---/Player");
        var mainCam = F("--- PLAYER & CAMERA ---/MainCamera");
        var brain = mainCam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        var playerHold = mainCam.Find("PlayerHold").gameObject;
        var canvas = F("Canvas");
        var lit = F("--- LIGHTING ---/LitWindows").gameObject;
        var dark = F("--- LIGHTING ---/DarkWindowsAfterChase").gameObject;
        var houses = F("--- ENVIRONMENT ---/Houses");
        var hWarden = houses.Find("House_Warden"); var hPost = houses.Find("House_PostOffice");
        var hAband = houses.Find("House_Abandoned"); var hNorth = houses.Find("House_North"); var hShed = houses.Find("Shed");
        var grey = new Color(0.75f, 0.75f, 0.72f); var red = new Color(0.85f, 0.12f, 0.1f);

        const string T1 = "Find a telephone";
        const string T2 = "Find the post office key (warden's house)";
        const string T3 = "Use the telephone at the post office";
        const string T4 = "Open the shed behind the post office (code 0413)";
        const string T5 = "Bring the doll to the well";
        const string T6 = "RUN! Get back to the car!";
        const string KeyItem = "Post Office Key";

        VP.SetField(mm, "backGroundMusic", VP.A("Assets/Sounds/Music/Village_NightAmbience.wav"));
        var story = G.Go("Story", MECH, Vector3.zero).transform;
        var zones = G.Go("Zones", MECH, Vector3.zero).transform;
        var items = G.Go("Items", MECH, Vector3.zero).transform;
        var appar = G.Go("Apparitions", MECH, Vector3.zero).transform;

        // ---------------------------------------------------------------- sound sources
        var bell = G.Go("DistantBell", story, new Vector3(-6, 9, 48));
        var bellSrc = G.Audio(bell, null, false, 1f, 140f); bellSrc.spatialBlend = 0.6f;

        // ---------------------------------------------------------------- apparitions
        var roadFigure = Apparition("RoadFigure", appar, new Vector3(0.3f, 0.04f, -25.2f), 180, player, null);
        var alleyFigure = Apparition("AlleyFigure", appar, new Vector3(6.25f, 0.05f, 25.0f), 180, player, El("SFX_GhostWhispers"));
        var phoneFigure = Apparition("PhoneFigure", appar, hPost.TransformPoint(new Vector3(0, 0.12f, -2.05f)), hPost.eulerAngles.y, null, null);

        // ---------------------------------------------------------------- notice canvas (copy of PaperScreen)
        var paper = canvas.Find("PaperScreen").gameObject;
        var notice = Object.Instantiate(paper, canvas); notice.name = "NoticeScreen";
        notice.transform.SetSiblingIndex(paper.transform.GetSiblingIndex() + 1);
        notice.SetActive(false);
        foreach (var le in notice.GetComponentsInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true)) Object.DestroyImmediate(le);
        {
            var content = canvas.Find("PausedScreen/OptionsPanel/Viewport/Content");
            foreach (var n in new[] { "Language", "LanguageDropdown" }) content.Find(n).gameObject.SetActive(false);
            foreach (RectTransform row in content)
                if (row.gameObject.activeSelf) row.anchoredPosition = new Vector2(row.anchoredPosition.x, (row.anchoredPosition.y + 70f) * 0.8f);
            var crt = (RectTransform)content; crt.sizeDelta = new Vector2(crt.sizeDelta.x, 290f * 0.8f + 6f);
            var ppanel = (RectTransform)canvas.Find("PausedScreen/OptionsPanel"); ppanel.sizeDelta = new Vector2(ppanel.sizeDelta.x, 238f); ppanel.anchoredPosition = new Vector2(ppanel.anchoredPosition.x, 23f);
            ((RectTransform)canvas.Find("PausedScreen/Resume")).anchoredPosition = new Vector2(0, 108f);
            ((RectTransform)canvas.Find("PausedScreen/MainMenu")).anchoredPosition = new Vector2(0, 52f);
        }
        {
            var sub = canvas.Find("Subprompt").GetComponent<TMPro.TextMeshProUGUI>();
            var srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0.5f, 0f); srt.anchorMax = new Vector2(0.5f, 0f); srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0, 6f); srt.sizeDelta = new Vector2(790f, 24f);
            sub.enableAutoSizing = false; sub.fontSize = 14; sub.alignment = TMPro.TextAlignmentOptions.Bottom;
            sub.textWrappingMode = TMPro.TextWrappingModes.NoWrap; sub.overflowMode = TMPro.TextOverflowModes.Overflow;
        }
        {
            // ending description: always inside a safe area and auto-sized; MainManager reveals it via maxVisibleCharacters
            var ed = canvas.Find("EndingScreen/EndingDescription").GetComponent<TMPro.TextMeshProUGUI>();
            var ert = ed.rectTransform;
            ert.anchorMin = new Vector2(0.07f, 0.3f); ert.anchorMax = new Vector2(0.93f, 0.93f);
            ert.sizeDelta = Vector2.zero; ert.anchoredPosition = Vector2.zero;
            ed.enableAutoSizing = true; ed.fontSizeMin = 10; ed.fontSizeMax = 24;
            ed.textWrappingMode = TMPro.TextWrappingModes.Normal; ed.overflowMode = TMPro.TextOverflowModes.Truncate;
            ed.alignment = TMPro.TextAlignmentOptions.Center;
        }
        {
            var txt = notice.transform.Find("Text (TMP)").GetComponent<TMPro.TextMeshProUGUI>();
            var rt = txt.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(320f, -96f); rt.anchoredPosition = new Vector2(0, -4f);
            txt.fontSize = 17; txt.enableAutoSizing = true; txt.fontSizeMin = 10; txt.fontSizeMax = 17; txt.alignment = TMPro.TextAlignmentOptions.TopLeft; txt.textWrappingMode = TMPro.TextWrappingModes.Normal;
            txt.color = new Color(0.13f, 0.09f, 0.07f);
            txt.text = "<align=center><b>NOTICE TO RESIDENTS</b></align>\n\nThe telephone line is working again. The post office stays locked after dark - the warden keeps the key at his house, west of the well.\n\nUntil the girl is found:\n- Keep your doors shut after sundown.\n- Do not answer if she calls your name.\n- Stay away from the well.\n\n<align=right><i>- The Council of Ashgrove</i></align>";
            var hint = Object.Instantiate(txt.gameObject, notice.transform); hint.name = "CloseHint";
            var ht = hint.GetComponent<TMPro.TextMeshProUGUI>();
            ht.rectTransform.anchorMin = new Vector2(0.5f, 0f); ht.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            ht.rectTransform.sizeDelta = new Vector2(400, 30); ht.rectTransform.anchoredPosition = new Vector2(0, 18);
            ht.fontSize = 14; ht.alignment = TMPro.TextAlignmentOptions.Center; ht.color = new Color(0.8f, 0.8f, 0.78f); ht.text = "[RMB] Close";
        }

        // ---------------------------------------------------------------- start of the game
        VP.SetField(mm, "startTriggers", new List<Trigger>
        {
            TR.CanDo(PlayerCanDoType.Move, false),
            TR.Screen(Color.black, Color.black, 0.5f, false, false, true),
            TR.Screen(Color.black, Color.clear, 4f, false, false, false),
            TR.Wait(1.6f),
            TR.Say(TR.You, "Great. The engine is dead, and there's no signal out here."),
            TR.Say(TR.You, "I saw lights further up the road. Maybe someone in the village has a phone."),
            TR.TaskAdd(T1),
            TR.CanDo(PlayerCanDoType.Move, true),
            TR.Prompt("[WASD] Move    [Shift] Run    [C] Crouch    [E] Interact", grey, true, false),
        });

        // ---------------------------------------------------------------- car
        var car = F("--- ENVIRONMENT ---/Car").gameObject;
        { var it = G.Interact(car, "Car"); var ts = G.Seq(car, new List<Trigger> { TR.Say(TR.You, "It won't start. At least the headlights still work.") }); G.On(VP.Ev(it, "onInteraction"), ts.AddTriggers); }

        // ---------------------------------------------------------------- road events
        G.Zone("Road_ShowFigure", zones, new Vector3(Step3.RoadX(-41), 1.5f, -41f), new Vector3(13, 3, 1), new List<Trigger> { TR.Obj(roadFigure, true) });
        G.Zone("Road_HideFigure", zones, new Vector3(Step3.RoadX(-34), 1.5f, -34f), new Vector3(13, 3, 1), new List<Trigger>
        {
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0.35f), TR.Sfx(Fx("ShortGlitch.mp3")), TR.Obj(roadFigure, false), TR.Wait(0.2f),
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0f), TR.Wait(0.5f),
            TR.Say(TR.You, "...Was someone standing by the gate?"),
        });
        G.Zone("Road_Bell", zones, new Vector3(Step3.RoadX(-28.5f), 1.5f, -28.5f), new Vector3(13, 3, 1), new List<Trigger>
        {
            TR.SoundAt(bellSrc, El("SFX_BellToll")), TR.Wait(2.2f), TR.Say(TR.You, "A church bell? At this hour?"), TR.Prompt("", grey, true, false),
        });

        // ---------------------------------------------------------------- gate
        var gateLeaf = F("--- ENVIRONMENT ---/VillageGate/GateLeaf").gameObject;
        {
            G.Audio(gateLeaf, null, false, 1f, 30f);
            var bm = gateLeaf.AddComponent<BinaryMovement>();
            VP.SetField(bm, "deltaRotation", Quaternion.Euler(0, -100, 0)); VP.SetField(bm, "openLength", 1.6f); VP.SetField(bm, "closeLength", 1.0f);
            VP.SetField(bm, "closeDelay", 0.7f); VP.SetField(bm, "openEffect", El("SFX_GateCreak")); VP.SetField(bm, "closeEffect", Fx("CloseDoor.mp3"));
            var it = G.Interact(gateLeaf, "Gate"); G.On(VP.Ev(it, "onInteraction"), bm.Interact);
        }

        // ---------------------------------------------------------------- shutter that bangs when entering
        var shutter = G.Go("Shutter", hWarden, new Vector3(-3.56f, 0.93f, -0.52f), -90, G.L("Physical"));
        {
            var sm = new MB { MaxSeg = 0.5f };
            sm.Box(VP.M("M_PlanksVertical"), new Vector3(0.27f, 0.5f, 0), new Vector3(0.52f, 1.0f, 0.04f), 1f);
            sm.Box(VP.M("M_WoodDark"), new Vector3(0.27f, 0.25f, -0.03f), new Vector3(0.52f, 0.08f, 0.02f), 1f);
            sm.Box(VP.M("M_WoodDark"), new Vector3(0.27f, 0.75f, -0.03f), new Vector3(0.52f, 0.08f, 0.02f), 1f);
            var sh = G.MeshObj("Leaf", shutter.transform, sm, "Shutter_Leaf", false, "Physical");
            GameObjectUtility.SetStaticEditorFlags(sh, 0);
            G.Audio(shutter, null, false, 1f, 45f);
            var bm = shutter.AddComponent<BinaryMovement>();
            VP.SetField(bm, "deltaRotation", Quaternion.Euler(0, -105, 0)); VP.SetField(bm, "openLength", 0.18f); VP.SetField(bm, "closeLength", 0.6f);
            VP.SetField(bm, "openEffect", El("SFX_ShutterSlam")); VP.SetField(bm, "closeEffect", El("SFX_ShutterSlam"));
            G.Zone("Village_Entry", zones, new Vector3(0, 1.5f, -17.5f), new Vector3(6, 3, 1), new List<Trigger>
            {
                TR.Say(TR.You, "Hello? Is anybody here?"), TR.Wait(0.8f),
                TR.Custom(e => G.On(e, bm.Interact)), TR.Wait(1.4f),
                TR.Say(TR.You, "...Just the wind. I hope."),
            });
        }

        // ---------------------------------------------------------------- notice board
        var board = F("--- ENVIRONMENT ---/NoticeBoard").gameObject;
        {
            var it = G.Interact(board, "Read Notice");
            var read = G.Seq(board, new List<Trigger> { TR.Canvas(notice, Fx("Paper.mp3")) });
            var firstGo = G.Go("NoticeFirstRead", board.transform, Vector3.zero);
            var first = G.Seq(firstGo, new List<Trigger>
            {
                TR.TaskRemove(T1), TR.TaskAdd(T2),
                TR.Say(TR.You, "The post office has a telephone. I need that key."),
            }, false, true);
            var ev = VP.Ev(it, "onInteraction"); G.On(ev, read.AddTriggers); G.On(ev, first.AddTriggers);
        }

        // ---------------------------------------------------------------- doors
        BinaryMovement Door(Transform hinge, bool interactable, string prompt = "Door")
        {
            G.Audio(hinge.gameObject, null, false, 1f, 25f);
            var bm = hinge.gameObject.AddComponent<BinaryMovement>();
            VP.SetField(bm, "deltaRotation", Quaternion.Euler(0, -95, 0)); VP.SetField(bm, "openLength", 0.8f); VP.SetField(bm, "closeLength", 0.5f);
            VP.SetField(bm, "closeDelay", 0.3f); VP.SetField(bm, "openEffect", Fx("OpenDoor.mp3")); VP.SetField(bm, "closeEffect", Fx("CloseDoor.mp3"));
            if (interactable) { var it = G.Interact(hinge.gameObject, prompt); G.On(VP.Ev(it, "onInteraction"), bm.Interact); }
            return bm;
        }
        Door(hWarden.Find("Door"), true);
        var shedDoor = Door(hShed.Find("Door"), false);
        {
            var d = hNorth.Find("Door").gameObject;
            var it = G.Interact(d, "Door");
            var ts = G.Seq(d, new List<Trigger> { TR.Sfx(El("SFX_BreathingDoor")), TR.Wait(1.2f), TR.Say(TR.You, "Locked. Someone is breathing on the other side...") });
            G.On(VP.Ev(it, "onInteraction"), ts.AddTriggers);
        }
        {
            var d = hAband.Find("BoardedDoor").gameObject;
            var it = G.Interact(d, "Boarded Door");
            var ts = G.Seq(d, new List<Trigger> { TR.Say(TR.You, "Boarded up. From the inside.") });
            G.On(VP.Ev(it, "onInteraction"), ts.AddTriggers);
        }

        // ---------------------------------------------------------------- warden's house: lamp scare, key, diary
        var wardenLamp = hWarden.Find("WardenLamp/Light").GetComponent<LightFlicker>();
        G.Zone("Warden_Inside", zones, hWarden.TransformPoint(new Vector3(0, 1f, -1.6f)), new Vector3(2.2f, 2, 2.2f), new List<Trigger>
        {
            TR.Custom(e => G.OnFloat(e, wardenLamp.FlickerBurst, 1.4f)), TR.Sfx(El("SFX_LampFlicker")), TR.Wait(0.4f),
            TR.Say(TR.You, "Hello? Sorry... the door was open."),
        });
        var key = G.Go("PostOfficeKey", items, hWarden.TransformPoint(new Vector3(1.95f, 0.905f, 1.15f)), hWarden.eulerAngles.y + 25, G.L("Physical"));
        {
            var kmodel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VP.Pfb + "/KeyModel.prefab"), key.transform);
            kmodel.transform.localPosition = new Vector3(0, 0.002f, 0); kmodel.transform.localRotation = Quaternion.identity;
            G.Box(key, new Vector3(-0.04f, 0.01f, 0.01f), new Vector3(0.28f, 0.03f, 0.09f));
            var hit = G.Go("Hitbox", key.transform, Vector3.zero, 0, G.L("Trigger")); G.Box(hit, new Vector3(0, 0.05f, 0), new Vector3(0.35f, 0.2f, 0.3f), true);
            var ol = key.AddComponent<Outline>(); ol.OutlineWidth = 6f; ol.OutlineColor = new Color(1f, 0.92f, 0.7f);
            var it = G.Interact(key, "Take Key");
            var pu = key.AddComponent<PickUpItem>();
            VP.SetField(pu, "itemName", KeyItem); VP.SetField(pu, "pickUpEffect", Fx("Item.mp3"));
            var found = G.Seq(G.Go("KeyFound", story, Vector3.zero), new List<Trigger>
            {
                TR.Say(TR.You, "\"Post Office\". This is it."), TR.TaskRemove(T2), TR.TaskAdd(T3),
            });
            G.On(VP.Ev(pu, "additionalEffect"), found.AddTriggers);
            G.On(VP.Ev(it, "onInteraction"), pu.PickUp);
        }
        var diary = MECH.Find("Diary");
        {
            diary.position = hWarden.TransformPoint(new Vector3(1.35f, 0.903f, 1.35f));
            diary.rotation = Quaternion.Euler(90, hWarden.eulerAngles.y + 180f, 0);
            diary.GetComponent<MeshRenderer>().sharedMaterial = VP.M("M_DiaryPaper");
            foreach (var n in new[] { "Line1", "Line2" }) { var l = diary.Find(n); if (l) l.gameObject.SetActive(false); }
            var tmp = diary.Find("Text (TMP)").GetComponent<TMPro.TextMeshPro>();
            log.AppendLine($"diary tmp size={tmp.fontSize} auto={tmp.enableAutoSizing} rect={tmp.rectTransform.rect.size} text='{tmp.text}' color={tmp.color}");
            tmp.text = "<b>April 14</b>\nWe could not get Mira out of the well.\nShe calls every night on the post office phone.\nI locked her doll in the shed.\n<b>NEVER give it back to her.</b>\n<align=right>- W.</align>";
            tmp.rectTransform.sizeDelta = new Vector2(0.46f, 0.26f);
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 0.005f; tmp.fontSizeMax = 0.05f; tmp.alignment = TMPro.TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
            tmp.transform.localPosition = new Vector3(0, 0, -0.004f);
            tmp.gameObject.SetActive(false);
            tmp.color = new Color(0.12f, 0.08f, 0.07f);
            var it = diary.GetComponent<Interactable>(); VP.SetField(it, "prompt", "Read Diary");
            var foc = diary.GetComponent<FocusOnObject>();
            var on = G.Seq(G.Go("HintOn", diary, Vector3.zero), new List<Trigger>
            {
                TR.Prompt("[RMB] Back", grey, true, false),
                TR.Say("Diary", "April 14. We could not get Mira out of the well.", false),
                TR.Say("Diary", "She calls every night now. Always on the post office telephone.", false),
                TR.Say("Diary", "I locked her doll in the shed. NEVER give it back to her. - W.", false),
            });
            var off = G.Seq(G.Go("HintOff", diary, Vector3.zero), new List<Trigger> { TR.Prompt("", grey, true, false) });
            G.On(VP.Ev(foc, "focusOnEvent"), on.AddTriggers); G.On(VP.Ev(foc, "focusOffEvent"), off.AddTriggers);
        }

        // ---------------------------------------------------------------- post office: lock, phone call, reveal
        var postDoor = hPost.Find("Door");
        var postDoorBm = Door(postDoor, false);
        var phone = G.Go("Telephone", items, hPost.TransformPoint(new Vector3(0.2f, 1.18f, 2.05f)), hPost.eulerAngles.y + 180f, G.L("Physical"));
        var ringer = G.Go("Ringer", phone.transform, new Vector3(0, 0.1f, 0));
        var ringSrc = G.Audio(ringer, El("SFX_PhoneRing"), true, 0.9f, 28f);
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VP.Pfb + "/TelephoneModel.prefab"), phone.transform);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            G.Box(phone, new Vector3(0, 0.085f, 0), new Vector3(0.26f, 0.17f, 0.22f));
        }
        var postLamp = hPost.Find("PostLamp/Light").GetComponent<LightFlicker>();
        var alleyEvents = G.Go("AlleyEvents", MECH, Vector3.zero);
        var phoneUse = G.Go("PhoneUse", phone.transform, Vector3.zero, 0, G.L("Trigger"));
        var phoneDead = G.Go("PhoneDead", phone.transform, Vector3.zero, 0, G.L("Trigger"));
        {
            G.Box(phoneUse, new Vector3(0, 0.12f, 0), new Vector3(0.6f, 0.4f, 0.5f), true);
            var it = G.Interact(phoneUse, "Answer Phone");
            var call = G.Seq(phoneUse, new List<Trigger>
            {
                TR.SoundAt(ringSrc, El("SFX_LineStatic")),
                TR.Say(TR.You, "Hello? Hello! My car broke down on the road, I need help-"),
                TR.Glitch(GlitchEffectType.ScanLineJitter, 0.25f),
                TR.Custom(e => G.OnFloat(e, postLamp.FlickerBurst, 2.5f)),
                TR.Sfx(Voice("Mira_Phone_01_YouCameBack")), TR.Say(TR.Her, "You came back.", false),
                TR.Sfx(Voice("Mira_Phone_02_YouAlwaysComeBack")), TR.Say(TR.Her, "You always come back.", false),
                TR.Glitch(GlitchEffectType.ColorDrift, 0.35f),
                TR.Sfx(Voice("Mira_Phone_03_HeTookMyDoll")), TR.Say(TR.Her, "He took my doll away. He locked it in the shed.", false),
                TR.Sfx(Voice("Mira_Phone_04_Code0413")), TR.Say(TR.Her, "Zero... four... one... three.", false),
                TR.Sfx(Voice("Mira_Phone_05_BringItBack")), TR.Say(TR.Her, "Bring it back to me. To the well.", false),
                TR.Obj(ringer, false),
                TR.Glitch(GlitchEffectType.ScanLineJitter, 0f), TR.Glitch(GlitchEffectType.ColorDrift, 0f),
                TR.Wait(0.8f),
                TR.Say(TR.You, "...Hello? The line is dead."),
                TR.Obj(phoneFigure, true),
                TR.Sfx(El("SFX_DroneSting")),
                TR.Glitch(GlitchEffectType.DigitalGlitch, 0.15f),
                TR.Custom(e => G.OnFloat(e, postLamp.FlickerBurst, 1.2f)),
                TR.Jumpscare(phoneFigure.transform.Find("Head"), 0.35f, El("SFX_JumpscareHit")),
                TR.Screen(new Color(0.55f, 0f, 0f, 0.6f), Color.clear, 0.6f, true, false, true),
                TR.Wait(0.5f),
                TR.Obj(phoneFigure, false), TR.Glitch(GlitchEffectType.DigitalGlitch, 0f),
                TR.Wait(1.0f),
                TR.Say(TR.You, "What... what was that?!"),
                TR.TaskRemove(T3), TR.TaskAdd(T4),
                TR.Obj(phoneDead, true), TR.Obj(alleyEvents, true),
            }, false, true);
            G.On(VP.Ev(it, "onInteraction"), call.AddTriggers);
        }
        {
            G.Box(phoneDead, new Vector3(0, 0.12f, 0), new Vector3(0.6f, 0.4f, 0.5f), true);
            var it = G.Interact(phoneDead, "Telephone");
            var ts = G.Seq(phoneDead, new List<Trigger> { TR.Say(TR.You, "Nothing. Not even a dial tone.") });
            G.On(VP.Ev(it, "onInteraction"), ts.AddTriggers);
            phoneDead.SetActive(false);
        }
        {
            var it = G.Interact(postDoor.gameObject, "Door");
            var lk = postDoor.gameObject.AddComponent<ItemLock>();
            VP.SetField(lk, "requiredItem", KeyItem); VP.SetField(lk, "consumeItem", false);
            var unlocked = G.Seq(G.Go("PostOffice_Unlocked", story, Vector3.zero), new List<Trigger>
            {
                TR.Item(KeyItem, false),
                TR.Say(TR.You, "The key fits."),
                TR.SoundAt(ringSrc, El("SFX_PhoneRing")), TR.Wait(1.4f),
                TR.Say(TR.You, "...The phone is ringing?"),
            });
            var locked = G.Seq(G.Go("PostOffice_Locked", story, Vector3.zero), new List<Trigger> { TR.Say(TR.You, "Locked. There was a notice about the key on the square.") });
            G.On(VP.Ev(lk, "onUnlock"), postDoorBm.Interact); G.On(VP.Ev(lk, "onUnlock"), unlocked.AddTriggers);
            G.On(VP.Ev(lk, "onLocked"), locked.AddTriggers);
            G.On(VP.Ev(lk, "onUseUnlocked"), postDoorBm.Interact);
            G.On(VP.Ev(it, "onInteraction"), lk.TryUse);
        }

        // ---------------------------------------------------------------- alley: crouch hint, apparition, space loop
        G.Zone("Alley_CrouchHint", zones, new Vector3(6.25f, 1f, 16.1f), new Vector3(1.4f, 2f, 1f), new List<Trigger> { TR.Prompt("[C] Crouch", grey, true, true) });
        G.Zone("Alley_CrouchHintClear", zones, new Vector3(6.25f, 1f, 19.2f), new Vector3(1.4f, 2f, 0.6f), new List<Trigger> { TR.Prompt("", grey, true, false) });
        G.Zone("Alley_ShowFigure", alleyEvents.transform, new Vector3(6.25f, 1f, 12.6f), new Vector3(1.5f, 2f, 1f), new List<Trigger> { TR.Obj(alleyFigure, true) });
        G.Zone("Alley_HideFigure", alleyEvents.transform, new Vector3(6.25f, 1f, 15.2f), new Vector3(1.5f, 2f, 0.6f), new List<Trigger>
        {
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0.4f), TR.Sfx(Fx("ShortGlitch.mp3")), TR.Obj(alleyFigure, false), TR.Wait(0.25f), TR.Glitch(GlitchEffectType.DigitalGlitch, 0f),
        });
        G.Zone("Alley_Loop", alleyEvents.transform, new Vector3(6.25f, 1f, 21.6f), new Vector3(1.5f, 2f, 0.6f), new List<Trigger>
        {
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0.7f), TR.Glitch(GlitchEffectType.HorizontalShake, 0.3f), TR.Sfx(El("SFX_TvStatic")),
            TR.Wait(0.25f),
            TR.MoveTo(new Vector3(6.25f, 0.08f, 12.4f)),
            TR.Wait(0.35f),
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0f), TR.Glitch(GlitchEffectType.HorizontalShake, 0f),
            TR.Say(TR.You, "...What? I was just here."),
        });
        alleyEvents.SetActive(false);

        // ---------------------------------------------------------------- shed: keypad, candle, doll
        var keypad = MECH.Find("Keypad");
        {
            keypad.position = hShed.TransformPoint(new Vector3(0.62f, 1.3f, -1.765f));
            keypad.rotation = hShed.rotation * Quaternion.Euler(0, 90, 0);
            keypad.localScale = new Vector3(0.021f, 0.5f, 0.3f);
            var panelMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/Models/M_KeypadPanel.mat");
            var capMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/Models/M_KeypadCap.mat");
            panelMat.SetFloat("_SnapStrength", 0f); capMat.SetFloat("_SnapStrength", 0f);
            EditorUtility.SetDirty(panelMat); EditorUtility.SetDirty(capMat);
            keypad.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Village/Props/Generated/Keypad_Panel.asset");
            keypad.GetComponent<MeshRenderer>().sharedMaterials = new[] { panelMat, panelMat, panelMat };
            var disp = keypad.Find("Display"); disp.GetComponent<MeshRenderer>().sharedMaterial = VP.M("M_KeypadScreen");
            foreach (var t in disp.GetComponentsInChildren<TMPro.TextMeshPro>(true)) t.color = new Color(0.45f, 1f, 0.55f);
            var capMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Village/Props/Generated/Keypad_Cap.asset");
            foreach (var r in keypad.Find("Buttons").GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<TMPro.TextMeshPro>() == null) { r.GetComponent<MeshFilter>().sharedMesh = capMesh; r.sharedMaterial = capMat; }
            var digitLabel = keypad.Find("Buttons/1/Text (TMP)");
            foreach (var (keyName, label) in new[] { ("Submit", "OK"), ("Delete", "<") })
            {
                var k = keypad.Find("Buttons/" + keyName);
                var lab = Object.Instantiate(digitLabel.gameObject, k);
                lab.name = "Text (TMP)"; lab.transform.localPosition = digitLabel.localPosition; lab.transform.localRotation = digitLabel.localRotation; lab.transform.localScale = digitLabel.localScale;
                var t = lab.GetComponent<TMPro.TextMeshPro>(); var src0 = digitLabel.GetComponent<TMPro.TextMeshPro>(); t.text = label; t.enableAutoSizing = false; t.fontSize = src0.fontSize * (label.Length > 1 ? 0.5f : 0.9f); t.textWrappingMode = TMPro.TextWrappingModes.NoWrap; t.overflowMode = TMPro.TextOverflowModes.Overflow; t.alignment = TMPro.TextAlignmentOptions.Center;
            }
            var kp = keypad.GetComponent<FourDigitKeypad>();
            log.AppendLine("keypad component enabled initially: " + kp.enabled);
            kp.enabled = false;
            VP.SetField(kp, "correctCode", new[] { 0, 4, 1, 3 });
            var foc = keypad.GetComponent<FocusOnObject>();
            var on = G.Seq(G.Go("HintOn", keypad, Vector3.zero), new List<Trigger> { TR.Prompt("[0-9] Type    [Enter] Confirm    [Backspace] Erase    [RMB] Back", grey, true, false) });
            var off = G.Seq(G.Go("HintOff", keypad, Vector3.zero), new List<Trigger> { TR.Prompt("", grey, true, false) });
            G.On(VP.Ev(foc, "focusOnEvent"), on.AddTriggers); G.On(VP.Ev(foc, "focusOffEvent"), off.AddTriggers);
            var opened = G.Seq(G.Go("ShedOpened", story, Vector3.zero), new List<Trigger> { TR.Wait(1.2f), TR.Say(TR.You, "It opened.") });
            var ce = VP.Ev(kp, "correctEvent");
            G.On(ce, foc.FocusOff); G.On(ce, shedDoor.Interact);
            G.OnBool(ce, Setter(keypad.GetComponent<BoxCollider>()), false);
            G.On(ce, opened.AddTriggers);
            var it = keypad.GetComponent<Interactable>(); VP.SetField(it, "prompt", "Keypad");
        }
        var candle = hShed.Find("CandleLight").GetComponent<LightFlicker>();
        var doll = G.Go("Doll", items, hShed.TransformPoint(new Vector3(0.55f, 1.21f, 1.4f)), hShed.eulerAngles.y + 180f, G.L("Physical"));
        var spot = G.Go("WellDollSpot", items, new Vector3(0, 0.865f, -1.0f), 180, G.L("Trigger"));
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/DollModel.prefab"), doll.transform);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            G.Box(doll, new Vector3(0, 0.18f, 0), new Vector3(0.2f, 0.36f, 0.18f));
            var hit = G.Go("Hitbox", doll.transform, Vector3.zero, 0, G.L("Trigger")); G.Box(hit, new Vector3(0, 0.18f, 0), new Vector3(0.45f, 0.45f, 0.4f), true);
            var ol = doll.AddComponent<Outline>(); ol.OutlineWidth = 6f; ol.OutlineColor = new Color(1f, 0.85f, 0.85f);
            var it = G.Interact(doll, "Take Doll");
            var pu = doll.AddComponent<PickUpItem>();
            VP.SetField(pu, "itemName", "Doll"); VP.SetField(pu, "pickUpEffect", Fx("Item.mp3"));
            VP.SetField(pu, "playerHold", playerHold); VP.SetField(pu, "position", new Vector3(0.1f, -0.215f, 0.32f));
            VP.SetField(pu, "rotation", Quaternion.Euler(-5, 200, 0)); VP.SetField(pu, "scale", 0.7f);
            var picked = G.Seq(G.Go("DollPicked", story, Vector3.zero), new List<Trigger>
            {
                TR.Custom(e => G.OnFloat(e, candle.FlickerOut, 1.2f)),
                TR.Glitch(GlitchEffectType.ScanLineJitter, 0.2f), TR.Wait(0.35f), TR.Glitch(GlitchEffectType.ScanLineJitter, 0f),
                TR.Say(TR.You, "Her doll... It's soaking wet. And cold."),
                TR.TaskRemove(T4), TR.TaskAdd(T5),
            });
            G.On(VP.Ev(pu, "additionalEffect"), picked.AddTriggers);
            G.On(VP.Ev(it, "onInteraction"), pu.PickUp);

            // put-down spot on the well rim (ghost preview)
            var ghost = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/DollModel.prefab"), spot.transform);
            ghost.name = "Ghost"; ghost.transform.localPosition = Vector3.zero; ghost.transform.localRotation = Quaternion.identity;
            var ghostMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PutDownItemMaterial.mat");
            foreach (var gr in ghost.GetComponentsInChildren<Renderer>(true))
                gr.sharedMaterials = Enumerable.Repeat(ghostMat, gr.sharedMaterials.Length).ToArray();
            foreach (var t in ghost.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = G.L("Trigger");
            G.Box(spot, new Vector3(0, 0.18f, 0), new Vector3(0.5f, 0.45f, 0.45f), true);
            var sit = G.Interact(spot, "Place Doll");
            var pd = spot.AddComponent<PutDownItem>();
            VP.SetField(pd, "putDownEffect", Fx("Item.mp3")); VP.SetField(pd, "pickUpItem", doll);
            VP.SetField(pu, "putDownItem", pd);
            G.On(VP.Ev(sit, "onInteraction"), pd.Putdown);
            spot.SetActive(false);
        }

        // ---------------------------------------------------------------- the chase
        var chaseEvents = G.Go("ChaseEvents", MECH, Vector3.zero);
        var killer = G.Go("Killer", MECH, new Vector3(-4.5f, 0.02f, 28.5f), 180, G.L("Default"));
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VP.Pfb}/Apparition.prefab"), killer.transform);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one * 1.05f;
            model.GetComponentInChildren<Animator>().runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Village/Characters/Drowned_Chase.controller");
            var kHead = killer.transform.InverseTransformPoint(model.GetComponentsInChildren<Transform>(true).First(t => t.name == "head").position);
            G.PointLight("ColdLight", killer.transform, new Vector3(0, 2.0f, 1.0f), new Color(0.55f, 0.66f, 1f), 1.3f, 3.6f);
            var agent = killer.AddComponent<UnityEngine.AI.NavMeshAgent>();
            agent.speed = 4.6f; agent.acceleration = 14f; agent.angularSpeed = 540f; agent.radius = 0.35f; agent.height = 2.4f; agent.stoppingDistance = 0f; agent.autoBraking = false;
            var src = G.Audio(killer, El("SFX_GhostWhispers"), true, 1f, 26f);
            var jc = G.Go("JumpscareCamera", killer.transform, new Vector3(0, kHead.y - 0.2f, kHead.z + 0.75f), 180);
            jc.transform.localRotation = Quaternion.Euler(-4, 180, 0);
            var vc = jc.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var headBoneK = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "head");
            var faceTarget = new GameObject("FaceTarget").transform;
            faceTarget.SetParent(headBoneK, false);
            faceTarget.position = headBoneK.position + killer.transform.up * 0.14f + killer.transform.forward * 0.09f;
            vc.LookAt = faceTarget;
            var comp = jc.AddComponent<Unity.Cinemachine.CinemachineRotationComposer>();
            comp.Damping = Vector2.zero;
            var lens = vc.Lens; lens.FieldOfView = 46f; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 70f; vc.Lens = lens;
            jc.SetActive(false);
            var ai = killer.AddComponent<KillerAI>();
            VP.SetField(ai, "player", player); VP.SetField(ai, "brain", brain); VP.SetField(ai, "jumpscareCamera", jc);
            VP.SetField(ai, "reachRange", 1.6f); VP.SetField(ai, "jumpscareTime", 0.12f);
            VP.SetField(ai, "movingEffect", El("SFX_GhostWhispers")); VP.SetField(ai, "jumpScareEffect", El("SFX_JumpscareHit"));
            var killerAnimator = model.GetComponentInChildren<Animator>();
            var setSpeed = (UnityAction<float>)Delegate.CreateDelegate(typeof(UnityAction<float>), killerAnimator, "set_speed");
            var caught = G.Seq(killer, new List<Trigger>
            {
                TR.Wait(0.14f),
                TR.Custom(e => G.OnFloat(e, setSpeed, 0f)),
                TR.SoundAt(src, El("SFX_TvStatic")),
                TR.Glitch(GlitchEffectType.DigitalGlitch, 0.07f), TR.Glitch(GlitchEffectType.ScanLineJitter, 0.07f),
                TR.Glitch(GlitchEffectType.ColorDrift, 0.12f), TR.Glitch(GlitchEffectType.HorizontalShake, 0.015f),
                TR.Wait(1.2f),
                TR.Screen(Color.clear, Color.black, 0.12f, false, false, true),
                TR.Glitch(GlitchEffectType.DigitalGlitch, 0f), TR.Glitch(GlitchEffectType.HorizontalShake, 0f), TR.Glitch(GlitchEffectType.ScanLineJitter, 0f), TR.Glitch(GlitchEffectType.ColorDrift, 0f),
                TR.Sfx(Voice("Mira_Ghost_01_YouCameBack")), TR.Say(TR.Her, "You came back.", false, true, 2.6f),
                TR.Load("Village", 0.3f, true),
            });
            G.On(VP.Ev(ai, "killEvent"), caught.AddTriggers);
            killer.SetActive(false);
        }
        var villageLamps = F("--- ENVIRONMENT ---/StreetLamps");
        var dollCol = doll.GetComponent<BoxCollider>(); var dollHit = doll.transform.Find("Hitbox").GetComponent<BoxCollider>();
        var northLamp = hNorth.Find("NorthLamp/Light").GetComponent<LightFlicker>();
        var chase = G.Seq(G.Go("ChaseStart", story, Vector3.zero), new List<Trigger>
        {
            TR.Custom(e => { G.OnBool(e, Setter(dollCol), false); G.OnBool(e, Setter(dollHit), false); }),
            TR.Say(TR.You, "There. It's back where it belongs."),
            TR.Wait(1.0f),
            TR.Sfx(El("SFX_DroneSting")),
            TR.Glitch(GlitchEffectType.HorizontalShake, 0.25f), TR.Glitch(GlitchEffectType.DigitalGlitch, 0.25f),
            TR.Sfx(Voice("Mira_Ghost_06_ThankYou")), TR.Say(TR.Her, "Thank you.", false, true, 2.2f),
            TR.Sfx(Voice("Mira_Ghost_07_StayWithMe")), TR.Say(TR.Her, "Now you can stay with me. Forever.", false, true, 3.2f),
            TR.Obj(lit, false), TR.Obj(dark, true),
            TR.Custom(e =>
            {
                foreach (Transform l in villageLamps)
                {
                    if (l.position.z < 0) continue;
                    var f = l.GetComponentInChildren<LightFlicker>(true); if (f != null) G.OnFloat(e, f.FlickerOut, 1.2f);
                }
                G.OnFloat(e, wardenLamp.FlickerOut, 0.8f); G.OnFloat(e, northLamp.FlickerOut, 0.6f);
            }),
            TR.Obj(killer, true),
            TR.Music(VP.A("Assets/Sounds/Music/Village_Chase.wav")),
            TR.Glitch(GlitchEffectType.HorizontalShake, 0.04f), TR.Glitch(GlitchEffectType.DigitalGlitch, 0f),
            TR.TaskClear(), TR.TaskAdd(T6),
            TR.Prompt("RUN!", red, false, true),
            TR.Obj(chaseEvents, true),
        });
        G.On(VP.Ev(spot.GetComponent<PutDownItem>(), "additionalEffect"), chase.AddTriggers);

        var escape = G.Zone("CarEscape", chaseEvents.transform, new Vector3(2.4f, 1.5f, -47.5f), new Vector3(9f, 3f, 9f), new List<Trigger>
        {
            TR.Obj(killer, false),
            TR.CanDo(PlayerCanDoType.Move, false), TR.CanDo(PlayerCanDoType.Look, false),
            TR.Prompt("", grey, true, false), TR.Prompt("", grey, false, false),
            TR.Glitch(GlitchEffectType.DigitalGlitch, 0f), TR.Glitch(GlitchEffectType.HorizontalShake, 0f), TR.Glitch(GlitchEffectType.ScanLineJitter, 0f),
            TR.Screen(Color.clear, Color.black, 1.2f, false, false, true),
            TR.Custom(e => G.On(e, mm.StopMusic)),
            TR.Sfx(El("SFX_CarEscape")),
            TR.Wait(4.5f),
            TR.Ending("You Left Ashgrove", "The engine started on the first try. You drove until the sky turned grey and never once looked in the mirror.\n\nYou never told anyone about Ashgrove, or about the doll on the rim of the well.\n\nBut some nights your phone rings, and a wet little voice asks when you are coming back."),
        });
        chaseEvents.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("mechanics wired, scene saved");
        return log.ToString();
    }
}
