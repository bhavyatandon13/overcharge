using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Overcharge
{
    /// <summary>
    /// All on-screen UI: welcome + how to play, the race HUD (position, lap, timer, speed, score, lives, item slot,
    /// Supercharge bar, challenge), touch buttons, pause, "rotate your phone" and the results / game over screen.
    /// Built in code with uGUI (Canvas Scaler = Scale With Screen Size, safe-area aware).
    /// </summary>
    public class Hud : MonoBehaviour
    {
        static Hud instance;
        public static bool UserPaused;
        public static System.Action<int> PreviewCar;   // set by GameBootstrap: shows a car on the track behind the Garage

        // Garage
        GameObject garagePanel; int garageIndex;
        Text garageCoins, garageName, garageBlurb, garageStatus, garageActionLabel;
        readonly RectTransform[] garageBars = new RectTransform[4];
        CanvasGroup safeGroup;

        // Animation state
        int lastPosition = 99, lastLap; bool finalLapShown, positionFlashGood, rouletteRevealPending;
        float positionFlashUntil, rouletteUntil;

        RaceManager race; KartRacer player; KartItems items; Camera cam; Challenge challenge;
        RectTransform safe;
        Text positionText, lapText, timeText, speedText, centerText, toastText, bestLapText, scoreText, livesText, challengeText, itemText, chargeText, coinsText, gapText;
        KartCoins coins; float nextPressureToast;
        RectTransform chargeFill; Image chargeFillImg;
        GameObject welcome, howTo, pausePanel, resultPanel, rotateOverlay, itemPanel;
        FeedbackPanel feedbackPanel;
        GameObject[] touchButtons;
        Text resultTitle, resultLabels, resultPoints, resultFooter, coachText;
        Button resultButton;
        Text bestText;
        float toastUntil; bool finishedShown, challengeAnnounced;
        readonly List<(KartRacer racer, Text tag)> tags = new List<(KartRacer, Text)>();
        Font font;

        public static Hud Create(RaceManager race, KartRacer player, KartItems items, Camera cam, Challenge challenge)
        {
            var go = new GameObject("HUD");
            var hud = instance = go.AddComponent<Hud>();
            hud.race = race; hud.player = player; hud.items = items; hud.cam = cam; hud.challenge = challenge;
            UserPaused = false;
            hud.Build();
            race.OnCountdownTick += hud.OnCountdown;
            race.OnPlayerFinished += hud.OnFinished;
            race.OnOvertake += (a, b) => { hud.Toast("Overtook " + b.racerName + "!  +50"); Sfx.Play("pickup", 0.5f); };
            items.OnMessage += hud.Toast;
            items.OnPickup += _ => hud.rouletteUntil = Time.unscaledTime + 0.75f;
            player.kart.OnDriftBoost += t => { hud.Toast(t == 2 ? "SUPER DRIFT BOOST!  +25" : "Drift boost!  +25"); items.AddCharge(t == 2 ? 0.28f : 0.16f); Sfx.Play("boost", 0.6f); };
            player.kart.OnImpact += v => { ChaseCamera.Shake(Mathf.Clamp(v / 40f, 0.1f, 0.45f)); Sfx.Play("hit", 0.7f); };

            // Coins: pop the counter on pickup, warn when you drop some.
            hud.coins = player.GetComponent<KartCoins>();
            if (hud.coins != null)
                hud.coins.OnChanged += d =>
                {
                    UiPop.Play(hud.coinsText, d > 0 ? 1.25f : 1.4f);
                    if (d < 0) hud.Toast("Dropped " + (-d) + " coin" + (d < -1 ? "s" : "") + "!");
                    else if (hud.coins.count == KartCoins.Max && d > 0) hud.Toast("MAX COINS!  Top speed +10%");
                };
            if (hud.coins != null) hud.coins.OnSuperBoost += () => { hud.Toast("SUPER BOOST!  10 coins"); Sfx.Play("overdrive", 0.8f); ChaseCamera.Shake(0.35f); };
            var slip = player.GetComponent<Slipstream>();
            if (slip != null) slip.OnSlingshot += () => { hud.Toast("SLIPSTREAM!  Slingshot!"); Sfx.Play("slip", 0.7f); ChaseCamera.Shake(0.15f); };
            race.OnFinalLapPush += () => hud.Toast("Final lap: the rivals are pushing!");
            return hud;
        }

        public static void TogglePause()
        {
            if (instance == null || instance.race.state == RaceState.Menu || instance.finishedShown) return;
            UserPaused = !UserPaused;
            instance.pausePanel.SetActive(UserPaused);
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // EventSystem with the Input System UI module (handles multi-touch for the on-screen buttons).
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                var mod = es.AddComponent<InputSystemUIInputModule>();
                mod.AssignDefaultActions();
            }

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            safe = NewRect("SafeArea", canvasGo.transform);
            Stretch(safe);
            safeGroup = safe.gameObject.AddComponent<CanvasGroup>(); // hidden while a menu is open

            var TL = new Vector2(0, 1); var TC = new Vector2(0.5f, 1); var TR = new Vector2(1, 1); var C = new Vector2(0.5f, 0.5f);
            // Frosted rounded panels behind the HUD clusters (drawn first so text sits on top).
            Glass(safe, "PanelTL", TL, new Vector2(22, -12), new Vector2(400, 262));
            Glass(safe, "PanelTC", TC, new Vector2(0, -12), new Vector2(470, 128));
            Glass(safe, "PanelTR", TR, new Vector2(-22, -12), new Vector2(430, 262));
            positionText =NewText("Position", safe, 110, TextAnchor.UpperLeft, TL, new Vector2(40, -20), new Vector2(520, 140));
            lapText = NewText("Lap", safe, 52, TextAnchor.UpperLeft, TL, new Vector2(44, -150), new Vector2(520, 70));
            timeText = NewText("Time", safe, 56, TextAnchor.UpperCenter, TC, new Vector2(0, -20), new Vector2(600, 80));
            bestLapText = NewText("BestLap", safe, 36, TextAnchor.UpperCenter, TC, new Vector2(0, -92), new Vector2(600, 50));
            challengeText = NewText("Challenge", safe, 34, TextAnchor.UpperCenter, TC, new Vector2(0, -135), new Vector2(1100, 50));
            speedText = NewText("Speed", safe, 64, TextAnchor.UpperRight, TR, new Vector2(-40, -20), new Vector2(420, 90));
            scoreText = NewText("Score", safe, 44, TextAnchor.UpperRight, TR, new Vector2(-40, -105), new Vector2(520, 60));
            livesText = NewText("Lives", safe, 44, TextAnchor.UpperRight, TR, new Vector2(-40, -158), new Vector2(520, 60));
            coinsText = NewText("Coins", safe, 44, TextAnchor.UpperRight, TR, new Vector2(-40, -210), new Vector2(520, 60));
            coinsText.color = UiKit.Gold;
            gapText = NewText("Gap", safe, 32, TextAnchor.UpperLeft, TL, new Vector2(46, -212), new Vector2(560, 50));
            centerText = NewText("Center", safe, 220, TextAnchor.MiddleCenter, C, new Vector2(0, 90), new Vector2(900, 360));
            toastText = NewText("Toast", safe, 54, TextAnchor.MiddleCenter, C, new Vector2(0, -170), new Vector2(1200, 90));
            speedText.color = new Color(0.4f, 1f, 1f);
            scoreText.color = new Color(1f, 0.9f, 0.4f);
            livesText.color = new Color(1f, 0.45f, 0.5f);
            centerText.color = new Color(1f, 0.9f, 0.3f);
            toastText.color = new Color(1f, 0.5f, 0.9f);
            bestLapText.color = new Color(0.75f, 0.85f, 1f);
            challengeText.color = new Color(0.6f, 1f, 0.8f);

            // Item slot (left, middle).
            itemPanel = NewPanel("ItemSlot", safe, UiKit.Glass);
            UiKit.Style(itemPanel.GetComponent<Image>(), UiKit.Glass);
            var ir = (RectTransform)itemPanel.transform;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.pivot = new Vector2(0, 0.5f);
            ir.anchoredPosition = new Vector2(40, 60); ir.sizeDelta = new Vector2(260, 130);
            var itemTitle = NewText("ItemTitle", itemPanel.transform, 28, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(260, 40));
            itemTitle.text = "ITEM"; itemTitle.color = new Color(0.8f, 0.8f, 0.9f);
            itemText = NewText("ItemName", itemPanel.transform, 50, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(260, 80));

            // Supercharge bar (bottom centre).
            var barBg = NewPanel("ChargeBar", safe, new Color(0, 0, 0, 0.6f));
            UiKit.Style(barBg.GetComponent<Image>(), new Color(0, 0, 0, 0.6f));
            var br = (RectTransform)barBg.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0); br.pivot = new Vector2(0.5f, 0);
            br.anchoredPosition = new Vector2(0, 36); br.sizeDelta = new Vector2(600, 46);
            var fill = NewRect("Fill", barBg.transform);
            chargeFill = fill; chargeFill.anchorMin = Vector2.zero; chargeFill.anchorMax = new Vector2(0, 1);
            chargeFill.offsetMin = new Vector2(5, 5); chargeFill.offsetMax = new Vector2(-5, -5);
            chargeFillImg = fill.gameObject.AddComponent<Image>(); UiKit.Style(chargeFillImg, new Color(0.3f, 0.8f, 1f));
            chargeText = NewText("ChargeLabel", barBg.transform, 28, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(600, 46));
            chargeText.text = "SUPERCHARGE";

            // Touch buttons (phones and tablets, or after a real touch).
            TouchState.Visible = Application.isMobilePlatform;
            var left = AddHold("BtnLeft", safe, "<", Vector2.zero, new Vector2(60, 60), 230, v => TouchState.Left = v);
            var right = AddHold("BtnRight", safe, ">", Vector2.zero, new Vector2(320, 60), 230, v => TouchState.Right = v);
            var brake = AddHold("BtnBrake", safe, "BRAKE", new Vector2(1, 0), new Vector2(-40, 60), 190, v => TouchState.Brake = v);
            var drift = AddHold("BtnDrift", safe, "DRIFT", new Vector2(1, 0), new Vector2(-250, 60), 190, v => TouchState.Drift = v);
            var item = AddHold("BtnItem", safe, "ITEM", new Vector2(1, 0), new Vector2(-40, 270), 170, v => { if (v) TouchState.ItemTapped = true; });
            var over = AddHold("BtnOver", safe, "OVER-\nDRIVE", new Vector2(1, 0), new Vector2(-230, 270), 170, v => { if (v) TouchState.OverdriveTapped = true; });
            // TILT on/off: steer by rotating the phone like a steering wheel (the arrow buttons always work too).
            var tilt = AddButton("BtnTilt", safe, TiltSteering.Enabled ? "TILT ON" : "TILT OFF", new Vector2(1, 1), new Vector2(-150, -290), new Vector2(200, 90), null, 34);
            tilt.onClick.AddListener(() => { TiltSteering.Enabled = !TiltSteering.Enabled; tilt.GetComponentInChildren<Text>().text = TiltSteering.Enabled ? "TILT ON" : "TILT OFF"; Sfx.Play("click"); });
            touchButtons = new[] { left, right, brake, drift, item, over, tilt.gameObject };
            if (Application.isMobilePlatform) TiltSteering.Start(); // so the first tap (PLAY) can grant motion access on iPhone

            // Pause button.
            AddButton("Pause", safe, "II", TR, new Vector2(-30, -290), new Vector2(110, 90), () => TogglePause(), 54);

            // Rival name tags.
            foreach (var r in race.racers)
            {
                if (r.isPlayer) continue;
                var t = NewText("Tag_" + r.racerName, canvasGo.transform, 34, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(260, 50));
                t.text = r.racerName; t.color = r.color;
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tags.Add((r, t));
            }

            // Welcome screen.
            welcome = NewPanel("Welcome", canvasGo.transform, new Color(0.02f, 0.02f, 0.08f, 0.82f));
            var title = NewText("Title", welcome.transform, 150, TextAnchor.MiddleCenter, C, new Vector2(0, 300), new Vector2(1500, 200));
            title.text = "OVERDRIVE"; title.color = new Color(0.3f, 1f, 1f);
            var glowOutline = title.gameObject.AddComponent<Outline>(); glowOutline.effectColor = new Color(1f, 0.2f, 0.8f, 0.55f); glowOutline.effectDistance = new Vector2(6, -6);
            title.gameObject.AddComponent<UiPulse>();
            var sub = NewText("Sub", welcome.transform, 52, TextAnchor.MiddleCenter, C, new Vector2(0, 190), new Vector2(1500, 80));
            sub.text = "AI KART RACER   -   beat the AI crew on Neon City"; sub.color = new Color(1f, 0.5f, 0.9f);
            bestText = NewText("Best", welcome.transform, 46, TextAnchor.MiddleCenter, C, new Vector2(0, 90), new Vector2(1500, 70));
            bestText.color = new Color(1f, 0.9f, 0.4f);
            AddButton("Play", welcome.transform, "PLAY", C, new Vector2(-300, -20), new Vector2(520, 130), StartRace, 76);
            AddButton("How", welcome.transform, "HOW TO PLAY", C, new Vector2(300, -20), new Vector2(520, 130), () => { howTo.SetActive(!howTo.activeSelf); Sfx.Play("click"); }, 50);

            AddButton("Garage", welcome.transform, "GARAGE", C, new Vector2(0, -170), new Vector2(520, 110), OpenGarage, 56);
            var fb = AddButton("Feedback", welcome.transform, "GIVE FEEDBACK", C, new Vector2(0, -300), new Vector2(520, 100), () => { Sfx.Play("click"); WebLinks.OpenFeedback(0); }, 44);
            fb.GetComponent<Image>().color = new Color(1f, 0.3f, 0.85f, 0.95f);
            BuildGarage(canvasGo.transform);

            howTo = NewPanel("HowTo", welcome.transform, new Color(0, 0, 0, 0.88f));
            UiKit.Style(howTo.GetComponent<Image>(), new Color(0.02f, 0.03f, 0.09f, 0.94f));
            var hr = (RectTransform)howTo.transform;
            hr.anchorMin = hr.anchorMax = C; hr.pivot = C; hr.anchoredPosition = new Vector2(0, -80); hr.sizeDelta = new Vector2(1500, 760);
            var how = NewText("HowText", howTo.transform, 36, TextAnchor.MiddleLeft, C, Vector2.zero, new Vector2(1420, 720));
            how.text =
                "<color=#4DFFFF><b>RACE</b></color>  3 laps against 5 AI rivals. Finish in the <b>top 3</b> to win. Outside it costs a life (you have 3).\n\n" +
                "<color=#4DFFFF><b>DRIFT</b></color>  Hold drift in a corner. Blue sparks, then orange: release for a mini-turbo.\n" +
                "<color=#4DFFFF><b>ITEM BOXES</b></color>  Drive through the glowing cubes: Boost, Oil (spins the kart behind), EMP (stalls the kart ahead), Shield.\n" +
                "<color=#4DFFFF><b>SUPERCHARGE</b></color>  Drifting, overtaking, boost pads and hits fill the bar. Full bar = Overdrive: 4 s of top speed, nothing can hit you.\n" +
                "<color=#4DFFFF><b>COINS</b></color>  Each coin you carry adds top speed (max 20). Every 10 coins fires a SUPER BOOST. Getting hit or crashing drops coins.\n" +
                "<color=#4DFFFF><b>SLIPSTREAM</b></color>  Tuck in right behind a kart to build a tow, then slingshot past. Rivals can do it to you too.\n" +
                "<color=#4DFFFF><b>SCORE</b></color>  Podium 1000/700/500, overtakes 50, power-up hits 100, drift boosts 25, challenge 300, time bonus.\n\n" +
                "<color=#FFD54D><b>KEYBOARD</b></color>  W/S gas and brake   A/D steer   SPACE drift   E item   Q Overdrive   R respawn   ESC pause\n" +
                "<color=#FFD54D><b>PHONE</b></color>  Gas is automatic. Tilt the phone like a steering wheel (TILT button turns it off) or hold < >. DRIFT, BRAKE, ITEM, OVERDRIVE buttons. Landscape only.";
            howTo.SetActive(false);

            // Pause.
            pausePanel = NewPanel("Pause", canvasGo.transform, new Color(0, 0, 0, 0.7f));
            var pt = NewText("PauseTitle", pausePanel.transform, 120, TextAnchor.MiddleCenter, C, new Vector2(0, 160), new Vector2(1200, 160)); pt.text = "PAUSED";
            AddButton("Resume", pausePanel.transform, "RESUME", C, new Vector2(-240, -40), new Vector2(420, 120), () => TogglePause(), 56);
            AddButton("Restart", pausePanel.transform, "RESTART", C, new Vector2(240, -40), new Vector2(420, 120), () => { GameSession.SkipWelcome = true; ReloadScene(); }, 56);
            pausePanel.SetActive(false);

            // Results.
            resultPanel = NewPanel("Results", canvasGo.transform, new Color(0.02f, 0.02f, 0.08f, 0.9f));
            resultTitle = NewText("ResultTitle", resultPanel.transform, 110, TextAnchor.MiddleCenter, C, new Vector2(0, 380), new Vector2(1600, 150));
            // Points breakdown on the left, AI Coach on the right.
            resultLabels = NewText("ResultLabels", resultPanel.transform, 42, TextAnchor.UpperLeft, C, new Vector2(-560, 40), new Vector2(560, 520));
            resultPoints = NewText("ResultPoints", resultPanel.transform, 42, TextAnchor.UpperRight, C, new Vector2(-130, 40), new Vector2(240, 520));
            var coachBg = Glass(resultPanel.transform, "CoachPanel", C, new Vector2(400, 40), new Vector2(860, 520));
            coachBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var coachTitle = NewText("CoachTitle", coachBg.transform, 40, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -18), new Vector2(800, 56));
            coachTitle.text = "AI COACH"; coachTitle.color = UiKit.Cyan;
            coachText = NewText("CoachText", coachBg.transform, 31, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -78), new Vector2(804, 430));
            coachText.horizontalOverflow = HorizontalWrapMode.Wrap;
            resultPoints.color = new Color(1f, 0.9f, 0.4f);
            resultFooter = NewText("ResultFooter", resultPanel.transform, 42, TextAnchor.MiddleCenter, C, new Vector2(0, -250), new Vector2(1600, 120));
            resultButton = AddButton("ResultBtn", resultPanel.transform, "RACE AGAIN", C, new Vector2(-330, -380), new Vector2(600, 120), () => { }, 56);
            var rfb = AddButton("ResultFeedback", resultPanel.transform, "GIVE FEEDBACK", C, new Vector2(330, -380), new Vector2(600, 120), () => { Sfx.Play("click"); WebLinks.OpenFeedback(player != null ? player.position : 0); }, 50);
            rfb.GetComponent<Image>().color = new Color(1f, 0.3f, 0.85f, 0.95f);
            resultPanel.SetActive(false);
            feedbackPanel = FeedbackPanel.Build(canvasGo.transform, AddButton, NewText); // pops up after each race

            // Portrait warning for phones.
            rotateOverlay = NewPanel("Rotate", canvasGo.transform, Color.black);
            var rt = NewText("RotateText", rotateOverlay.transform, 80, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(1200, 300));
            rt.text = "Rotate your phone\nto landscape";
            rotateOverlay.SetActive(false);

            if (GameSession.SkipWelcome) { welcome.SetActive(false); race.BeginCountdown(); }
            else { bestText.text = GameSession.BestScore > 0 ? "Best score  " + GameSession.BestScore + "     Coins  " + GameSession.Coins : "Win races, chain overtakes, fill the Supercharge bar!"; }
        }

        // ----------------------------------------------------------------- garage
        void BuildGarage(Transform canvas)
        {
            var TL = new Vector2(0, 1); var TC = new Vector2(0.5f, 1); var TR = new Vector2(1, 1);
            garagePanel = NewPanel("Garage", canvas, new Color(0.02f, 0.02f, 0.08f, 0.0f)); // transparent full-screen holder
            var side = NewPanel("GarageSide", garagePanel.transform, new Color(0.02f, 0.02f, 0.08f, 0.82f));
            UiKit.Style(side.GetComponent<Image>(), new Color(0.02f, 0.03f, 0.09f, 0.82f));
            var sr = (RectTransform)side.transform;
            sr.anchorMin = new Vector2(0, 0.5f); sr.anchorMax = new Vector2(0, 0.5f); sr.pivot = new Vector2(0, 0.5f);
            sr.anchoredPosition = new Vector2(30, 0); sr.sizeDelta = new Vector2(900, 1000);

            var title = NewText("GTitle", side.transform, 80, TextAnchor.UpperLeft, TL, new Vector2(40, -20), new Vector2(500, 100));
            title.text = "GARAGE"; title.color = new Color(0.3f, 1f, 1f);
            garageCoins = NewText("GCoins", side.transform, 46, TextAnchor.UpperRight, TR, new Vector2(-40, -34), new Vector2(400, 60));
            garageCoins.color = new Color(1f, 0.9f, 0.4f);

            AddButton("GPrev", side.transform, "<", TL, new Vector2(30, -130), new Vector2(110, 110), () => Browse(-1), 70);
            AddButton("GNext", side.transform, ">", TR, new Vector2(-30, -130), new Vector2(110, 110), () => Browse(1), 70);
            garageName = NewText("GName", side.transform, 100, TextAnchor.MiddleCenter, TC, new Vector2(0, -125), new Vector2(620, 120));
            garageBlurb = NewText("GBlurb", side.transform, 34, TextAnchor.UpperCenter, TC, new Vector2(0, -260), new Vector2(780, 120));
            garageBlurb.horizontalOverflow = HorizontalWrapMode.Wrap;
            garageBlurb.color = new Color(0.85f, 0.9f, 1f);

            string[] labels = { "SPEED", "ACCEL", "HANDLING", "WEIGHT" };
            for (int i = 0; i < 4; i++)
            {
                float y = -410 - i * 82;
                var lab = NewText("GBarLbl" + i, side.transform, 36, TextAnchor.MiddleLeft, TL, new Vector2(40, y), new Vector2(270, 44));
                lab.text = labels[i];
                var bg = NewRect("GBar" + i, side.transform);
                bg.anchorMin = bg.anchorMax = TL; bg.pivot = TL; bg.anchoredPosition = new Vector2(320, y - 2); bg.sizeDelta = new Vector2(540, 40);
                bg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.15f);
                var f = NewRect("Fill", bg); f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(0.5f, 1); f.offsetMin = new Vector2(3, 3); f.offsetMax = new Vector2(-3, -3);
                f.gameObject.AddComponent<Image>().color = i == 3 ? new Color(1f, 0.6f, 0.3f) : new Color(0.3f, 0.85f, 1f);
                garageBars[i] = f;
            }

            garageStatus = NewText("GStatus", side.transform, 40, TextAnchor.MiddleCenter, TC, new Vector2(0, -770), new Vector2(800, 60));
            var action = AddButton("GAction", side.transform, "EQUIP", TL, new Vector2(40, -850), new Vector2(520, 110), GarageAction, 52);
            garageActionLabel = action.GetComponentInChildren<Text>();
            AddButton("GBack", side.transform, "BACK", TR, new Vector2(-40, -850), new Vector2(260, 110), CloseGarage, 52);
            garagePanel.SetActive(false);
        }

        void OpenGarage()
        {
            Sfx.Play("click");
            garageIndex = GameSession.SelectedCar;
            welcome.SetActive(false);
            garagePanel.SetActive(true);
            RefreshGarage();
        }

        void CloseGarage()
        {
            Sfx.Play("click");
            PreviewCar?.Invoke(GameSession.SelectedCar);   // put the equipped car back on the track
            garagePanel.SetActive(false);
            welcome.SetActive(true);
        }

        void Browse(int dir)
        {
            Sfx.Play("click");
            int n = CarCatalog.Cars.Length;
            garageIndex = (garageIndex + dir + n) % n;
            RefreshGarage();
        }

        void GarageAction()
        {
            int i = garageIndex;
            if (!GameSession.IsUnlocked(i))
            {
                if (GameSession.TryBuy(i)) Sfx.Play("win", 0.6f); else { Sfx.Play("lose", 0.5f); RefreshGarage(); return; }
            }
            GameSession.SelectedCar = i;
            Sfx.Play("pickup");
            RefreshGarage();
        }

        void RefreshGarage()
        {
            var car = CarCatalog.Get(garageIndex);
            PreviewCar?.Invoke(garageIndex);               // show it on the track behind this panel
            garageName.text = car.name; garageName.color = car.paint;
            garageBlurb.text = car.blurb;
            garageCoins.text = "COINS " + GameSession.Coins;
            garageBars[0].anchorMax = new Vector2(car.speedBar, 1);
            garageBars[1].anchorMax = new Vector2(car.accelBar, 1);
            garageBars[2].anchorMax = new Vector2(car.handlingBar, 1);
            garageBars[3].anchorMax = new Vector2(car.weightBar, 1);

            bool unlocked = GameSession.IsUnlocked(garageIndex);
            bool equipped = GameSession.SelectedCar == garageIndex;
            if (unlocked)
            {
                garageStatus.text = equipped ? "EQUIPPED" : "Unlocked";
                garageStatus.color = equipped ? new Color(0.4f, 1f, 0.5f) : Color.white;
                garageActionLabel.text = equipped ? "EQUIPPED" : "EQUIP";
            }
            else
            {
                int need = car.price - GameSession.Coins;
                garageStatus.text = need > 0 ? "LOCKED  -  " + car.price + " coins  (" + need + " more to earn)" : "LOCKED  -  " + car.price + " coins";
                garageStatus.color = new Color(1f, 0.7f, 0.4f);
                garageActionLabel.text = need > 0 ? "NEED " + car.price : "BUY  " + car.price;
            }
        }

        void StartRace()
        {
            Sfx.Play("click");
            welcome.SetActive(false);
            race.BeginCountdown();
        }

        static void ReloadScene() { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }

        // ----------------------------------------------------------------- update
        void Update()
        {
            // Keep inside the device safe area (notches).
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            bool portrait = Application.isMobilePlatform && Screen.height > Screen.width;
            rotateOverlay.SetActive(portrait);
            Time.timeScale = (portrait || UserPaused) ? 0f : 1f; // the race waits until the phone is in landscape

            bool inMenu = welcome.activeSelf || garagePanel.activeSelf;
            safeGroup.alpha = inMenu ? 0f : 1f;           // no race HUD behind the welcome screen or Garage
            safeGroup.blocksRaycasts = !inMenu;

            foreach (var b in touchButtons) if (b.activeSelf != TouchState.Visible) b.SetActive(TouchState.Visible);

            if (welcome.activeSelf)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.enterKey.wasPressedThisFrame) StartRace();
            }

            // Position: gold / silver / bronze, pops green when you gain a place and red when you lose one.
            if (player.position != lastPosition && race.state == RaceState.Racing)
            {
                UiPop.Play(positionText, player.position < lastPosition ? 1.35f : 1.2f);
                positionFlashUntil = Time.unscaledTime + 0.5f;
                positionFlashGood = player.position < lastPosition;
            }
            lastPosition = player.position;
            positionText.text = Ordinal(player.position) + " <size=60>/ " + race.racers.Count + "</size>";
            positionText.color = Time.unscaledTime < positionFlashUntil
                ? (positionFlashGood ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.35f, 0.35f))
                : UiKit.PositionColor(player.position);

            int lap = player.Lap(race.totalLaps);
            if (lap != lastLap && race.state == RaceState.Racing && player.crossings >= 1)
            {
                UiPop.Play(lapText, 1.4f);
                if (lap == race.totalLaps && !finalLapShown)
                {
                    finalLapShown = true;
                    centerText.text = "<size=150>FINAL LAP!</size>"; centerText.color = UiKit.Magenta;
                    UiPop.Play(centerText, 1.6f); Sfx.Play("overdrive", 0.5f);
                    Invoke(nameof(ClearCenter), 1.6f);
                }
            }
            lastLap = lap;
            lapText.text = "LAP " + lap + " / " + race.totalLaps;
            timeText.text = Format(race.state == RaceState.Menu || race.state == RaceState.Countdown ? 0f : race.raceTime);
            bestLapText.text = player.bestLap < float.MaxValue ? "Best lap " + Format(player.bestLap) : "";
            speedText.text = Mathf.RoundToInt(Mathf.Abs(player.kart.Speed) * 3.6f) + " <size=34>km/h</size>";
            scoreText.text = "SCORE " + GameSession.Score;
            livesText.text = "LIVES " + new string('*', Mathf.Max(0, GameSession.Lives));
            if (coins != null) coinsText.text = "COINS " + coins.count + "<size=30>/" + KartCoins.Max + "   SUPER " + coins.superProgress + "/" + KartCoins.SuperEvery + "</size>";
            UpdateGapsAndPressure();

            // Challenge.
            if (challenge != null)
            {
                bool done = challenge.Check(player, items, 0);
                string tag = challenge.fromAi ? "AI CHALLENGE  " : "CHALLENGE  ";
                challengeText.text = (done ? "CHALLENGE COMPLETE  +300  " : tag) + challenge.text;
                challengeText.color = done ? new Color(0.4f, 1f, 0.5f) : new Color(0.6f, 1f, 0.8f);
                if (done && !challengeAnnounced) { challengeAnnounced = true; Toast("Challenge complete!  +300"); Sfx.Play("win", 0.6f); }
            }

            // Item slot and Supercharge bar.
            bool has = items.held != ItemType.None;
            if (has && Time.unscaledTime < rouletteUntil)
            {
                // Item roulette: flick through the items before revealing the one you got.
                var fake = (ItemType)(1 + (int)(Time.unscaledTime * 14f) % 4);
                itemText.text = ItemRoll.Label(fake); itemText.color = ItemRoll.ColorOf(fake);
                rouletteRevealPending = true;
            }
            else
            {
                if (has && rouletteRevealPending) { rouletteRevealPending = false; UiPop.Play(itemText, 1.6f); UiPop.Play(itemPanel.transform, 1.15f); }
                itemText.text = has ? ItemRoll.Label(items.held) : "-";
                itemText.color = has ? ItemRoll.ColorOf(items.held) : new Color(1, 1, 1, 0.3f);
            }
            float c = items.Overdrive ? items.overdriveTime / KartItems.OverdriveSeconds : items.charge;
            chargeFill.anchorMax = new Vector2(Mathf.Clamp01(c), 1);
            bool ready = items.ChargeFull && !items.Overdrive;
            chargeFillImg.color = items.Overdrive ? new Color(1f, 0.8f, 0.2f)
                : ready ? Color.Lerp(new Color(1f, 0.4f, 0.9f), new Color(1f, 1f, 0.5f), Mathf.PingPong(Time.unscaledTime * 3f, 1f))
                : new Color(0.3f, 0.8f, 1f);
            chargeText.text = items.Overdrive ? "OVERDRIVE!" : ready ? "OVERDRIVE READY!  (Q / tap)" : "SUPERCHARGE";

            if (toastText.text.Length > 0 && Time.unscaledTime > toastUntil) toastText.text = "";

            foreach (var (r, t) in tags)
            {
                Vector3 wp = r.kart.transform.position + Vector3.up * 2.4f;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool visible = sp.z > 2f && sp.z < 70f && race.state != RaceState.Menu;
                t.gameObject.SetActive(visible);
                if (visible)
                {
                    float k = Mathf.Clamp(1f - sp.z / 90f, 0.4f, 1f);
                    t.rectTransform.position = new Vector3(sp.x, sp.y, 0);
                    t.rectTransform.localScale = Vector3.one * k;
                }
            }
        }

        /// <summary>
        /// Live gaps to the karts just ahead and behind (in seconds at your current speed), plus warnings when a rival
        /// is closing on you or you are close enough to attack. Keeps every lap feeling like a fight.
        /// </summary>
        void UpdateGapsAndPressure()
        {
            if (race.state != RaceState.Racing) { gapText.text = ""; return; }
            int i = race.racers.IndexOf(player);
            float speed = Mathf.Max(12f, player.kart.Speed);
            KartRacer ahead = i > 0 ? race.racers[i - 1] : null, behind = i < race.racers.Count - 1 ? race.racers[i + 1] : null;
            string a = ahead != null && !ahead.finished ? $"<color=#FF8080>{(ahead.progress - player.progress) / speed:0.0}s</color> to {ahead.racerName}" : "<color=#7CFF9A>LEADING</color>";
            string b = behind != null ? $"   <color=#9aa0d8>{behind.racerName} +{(player.progress - behind.progress) / speed:0.0}s</color>" : "";
            gapText.text = a + b;

            if (Time.unscaledTime < nextPressureToast) return;
            float behindGap = behind != null ? player.progress - behind.progress : 999f;
            float aheadGap = ahead != null ? ahead.progress - player.progress : 999f;
            if (behindGap < 9f && behind.kart.Speed > player.kart.Speed + 1f)
            { Toast(behind.racerName + " is right behind you!"); nextPressureToast = Time.unscaledTime + 7f; }
            else if (aheadGap < 12f && aheadGap > 3f)
            { Toast("Catch " + ahead.racerName + "! Tuck in to slipstream"); nextPressureToast = Time.unscaledTime + 9f; }
        }

        void OnCountdown(int n)
        {
            centerText.text = n > 0 ? n.ToString() : "GO!";
            centerText.color = n == 3 ? new Color(1f, 0.3f, 0.3f) : n == 2 ? new Color(1f, 0.6f, 0.2f) : n == 1 ? new Color(1f, 0.9f, 0.25f) : new Color(0.35f, 1f, 0.5f);
            UiPop.Play(centerText, n == 0 ? 1.8f : 1.6f);
            Sfx.Play(n > 0 ? "beep" : "go");
            if (n == 0) Invoke(nameof(ClearCenter), 0.9f);
        }
        void ClearCenter() { centerText.text = ""; }

        // ---------------------------------------------------------------- results
        void OnFinished(int pos)
        {
            finishedShown = true;
            challenge?.Check(player, items, pos);
            bool challengeDone = challenge != null && challenge.done;
            var res = GameSession.Finish(pos, player.finishTime, player.bestLap, player.overtakes, items.itemHits, player.kart.DriftBoosts, challengeDone, race.parTime, coins != null ? coins.collected : 0);

            Sfx.Play(res.outcome == GameSession.Outcome.Win ? "win" : "lose");
            resultPanel.SetActive(true);

            // Race ends -> send the summary to Claude (Engineer + Challenge + RAG Coach). The reply fills the coach
            // panel and sets up the next race. The summary carries the previous races; this one joins history after.
            GameSession.LastOutcome = res.outcome == GameSession.Outcome.Win ? "win" : res.outcome == GameSession.Outcome.LostLife ? "lost_life" : "game_over";
            var summary = RaceSummary.Build(race, player, items, challenge);
            GameSession.AddToHistory(summary.ToPast());
            coachText.text = "<color=#9aa0d8>Your AI coach is reviewing the race...</color>";
            AiClient.RequestRaceAi(summary, ShowCoach);
            Invoke(nameof(ShowFeedbackForm), 2.5f); // feedback form appears a moment after the results

            var labels = new StringBuilder(); var pts = new StringBuilder();
            foreach (var l in res.lines) { labels.AppendLine(l.label); pts.AppendLine(l.points > 0 ? "+" + l.points : (l.label.StartsWith("Finished") ? "0" : "")); }
            if (res.outcome == GameSession.Outcome.Win) { labels.AppendLine("\n<b>RACE TOTAL</b>"); pts.AppendLine("\n<b>" + res.total + "</b>"); }
            resultLabels.text = labels.ToString(); resultPoints.text = pts.ToString();

            string tail = "Time " + Format(player.finishTime) + (player.bestLap < float.MaxValue ? "    Best lap " + Format(player.bestLap) : "") +
                          "    +" + res.coinsEarned + " coins\n";
            switch (res.outcome)
            {
                case GameSession.Outcome.Win:
                    resultTitle.text = pos == 1 ? "VICTORY!" : "PODIUM  " + Ordinal(pos);
                    resultTitle.color = new Color(0.4f, 1f, 0.6f);
                    resultFooter.text = tail + "Run score " + GameSession.Score + (res.newBest ? "   NEW BEST!" : "   Best " + GameSession.BestScore) + "\nNeon City cleared. Next tracks are coming soon.";
                    SetResultButton("PLAY AGAIN", () => { GameSession.NewRun(); GameSession.SkipWelcome = true; ReloadScene(); });
                    break;
                case GameSession.Outcome.LostLife:
                    resultTitle.text = "FINISHED  " + Ordinal(pos);
                    resultTitle.color = new Color(1f, 0.7f, 0.3f);
                    resultFooter.text = tail + "Top 3 needed. You lost a life: " + GameSession.Lives + " left.";
                    SetResultButton("RETRY  (" + GameSession.Lives + " lives)", () => { GameSession.SkipWelcome = true; ReloadScene(); });
                    break;
                default:
                    resultTitle.text = "GAME OVER";
                    resultTitle.color = new Color(1f, 0.4f, 0.4f);
                    resultFooter.text = tail + "Run score " + GameSession.Score + "   Best " + GameSession.BestScore;
                    SetResultButton("NEW RUN", () => { GameSession.NewRun(); GameSession.SkipWelcome = true; ReloadScene(); });
                    break;
            }
        }

        /// <summary>Show Claude's coaching tips, what the notes were based on, and what changes in the next race.</summary>
        void ShowFeedbackForm() { if (feedbackPanel != null) feedbackPanel.Show(player.position); }

        void ShowCoach(AiResponse r)
        {
            if (this == null || coachText == null) return; // scene already reloaded
            var sb = new StringBuilder();
            if (r.coach?.tips != null)
                foreach (var t in r.coach.tips)
                    sb.Append("<color=#4DFFFF>></color> ").Append(t.text).Append("\n\n");
            if (r.coach?.basedOn != null && r.coach.basedOn.Length > 0)
                sb.Append("<size=24><color=#9aa0d8>Based on: ").Append(string.Join(", ", r.coach.basedOn)).Append(", your last ").Append(Mathf.Max(1, GameSession.History.Count)).Append(" races</color></size>\n");
            if (r.engineer != null)
                sb.Append("<size=26><color=#FFD54D>Next race:</color> ").Append(r.engineer.reason).Append("</size>\n");
            if (r.challenge != null)
                sb.Append("<size=26><color=#FFD54D>Next challenge:</color> ").Append(r.challenge.text).Append("</size>\n");
            string label = r.source == "claude" ? "Powered by Claude" : r.source == "partial" ? "Partly powered by Claude" : r.source == "fallback" ? "Built-in tips (Claude unavailable)" : "Offline tips";
            sb.Append("<size=22><color=#6b70a0>").Append(label).Append("</color></size>");
            coachText.text = sb.ToString();
            UiPop.Play(coachText, 1.05f);
        }

        void SetResultButton(string label, UnityEngine.Events.UnityAction act)
        {
            resultButton.GetComponentInChildren<Text>().text = label;
            resultButton.onClick.RemoveAllListeners();
            resultButton.onClick.AddListener(() => { Sfx.Play("click"); act(); });
        }

        public void Toast(string msg) { toastText.text = msg; toastUntil = Time.unscaledTime + 1.8f; UiPop.Play(toastText, 1.3f); }

        Image Glass(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = size;
            var img = UiKit.Style(r.gameObject.AddComponent<Image>(), UiKit.Glass);
            img.raycastTarget = false;
            return img;
        }

        // ---------------------------------------------------------------- helpers
        static string Ordinal(int n) => ScoreCalculator.Ordinal(n);
        static string Format(float t) { int m = (int)(t / 60f); return m + ":" + (t - m * 60f).ToString("00.00"); }

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        Text NewText(string name, Transform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = anchor;   // pivot = anchor, so 'pos' is the offset from that corner/edge/centre
            r.anchoredPosition = pos; r.sizeDelta = sizeDelta;
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(3, -3);
            return t;
        }

        GameObject NewPanel(string name, Transform parent, Color color)
        {
            var r = NewRect(name, parent); Stretch(r);
            var img = r.gameObject.AddComponent<Image>(); img.color = color;
            return r.gameObject;
        }

        GameObject AddHold(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, float size, System.Action<bool> cb)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(size, size);
            var img = UiKit.Style(r.gameObject.AddComponent<Image>(), new Color(1, 1, 1, 0.22f));
            var hb = r.gameObject.AddComponent<HoldButton>(); hb.onChange = v => { cb(v); img.color = new Color(1, 1, 1, v ? 0.5f : 0.22f); };
            var t = NewText(name + "Label", r, label.Length > 1 ? 36 : 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            t.text = label;
            return r.gameObject;
        }

        Button AddButton(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, int fontSize)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor.x == 0.5f && anchor.y == 0.5f ? new Vector2(0.5f, 0.5f) : anchor;
            r.anchoredPosition = pos; r.sizeDelta = size;
            var img = UiKit.Style(r.gameObject.AddComponent<Image>(), new Color(0.1f, 0.75f, 0.9f, 0.95f));
            r.gameObject.AddComponent<UiPress>();
            var b = r.gameObject.AddComponent<Button>(); if (onClick != null) b.onClick.AddListener(onClick);
            var t = NewText(name + "Label", r, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            t.text = label;
            return b;
        }
    }
}
