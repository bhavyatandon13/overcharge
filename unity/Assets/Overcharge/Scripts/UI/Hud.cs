using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Overcharge
{
    /// <summary>
    /// Phase 2 HUD: position, lap, timers, speed, countdown, rival name tags, touch buttons, a
    /// "rotate your phone" overlay and a simple finish panel. All built in code with uGUI
    /// (Canvas Scaler = Scale With Screen Size, safe-area aware). Full menus arrive in Phase 3.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        RaceManager race; KartRacer player; Camera cam;
        RectTransform safe;
        Text positionText, lapText, timeText, speedText, centerText, toastText, bestLapText;
        GameObject finishPanel, rotateOverlay;
        Text finishText;
        float toastUntil;
        readonly List<(KartRacer racer, Text tag)> tags = new List<(KartRacer, Text)>();
        Font font;

        public static Hud Create(RaceManager race, KartRacer player, Camera cam)
        {
            var go = new GameObject("HUD");
            var hud = go.AddComponent<Hud>();
            hud.race = race; hud.player = player; hud.cam = cam;
            hud.Build();
            race.OnCountdownTick += hud.OnCountdown;
            race.OnPlayerFinished += hud.OnFinished;
            race.OnOvertake += (a, b) => hud.Toast("Overtook " + b.racerName + "!");
            return hud;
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

            positionText = NewText("Position", safe, 110, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -20), new Vector2(520, 140));
            lapText = NewText("Lap", safe, 52, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(44, -150), new Vector2(520, 70));
            timeText = NewText("Time", safe, 56, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(600, 80));
            bestLapText = NewText("BestLap", safe, 38, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -95), new Vector2(600, 60));
            speedText = NewText("Speed", safe, 64, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-40, -20), new Vector2(420, 90));
            centerText = NewText("Center", safe, 260, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(800, 400));
            toastText = NewText("Toast", safe, 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(1000, 90));
            speedText.color = new Color(0.4f, 1f, 1f);
            centerText.color = new Color(1f, 0.9f, 0.3f);
            toastText.color = new Color(1f, 0.5f, 0.9f);
            bestLapText.color = new Color(0.75f, 0.85f, 1f);

            // Touch buttons (shown on phones/tablets).
            TouchState.Visible = Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
            AddHold("BtnLeft", safe, "<", new Vector2(0, 0), new Vector2(60, 60), 230, v => TouchState.Left = v);
            AddHold("BtnRight", safe, ">", new Vector2(0, 0), new Vector2(320, 60), 230, v => TouchState.Right = v);
            AddHold("BtnBrake", safe, "BRAKE", new Vector2(1, 0), new Vector2(-40, 60), 200, v => TouchState.Brake = v);
            AddHold("BtnDrift", safe, "DRIFT", new Vector2(1, 0), new Vector2(-260, 60), 200, v => TouchState.Drift = v);
            foreach (Transform c in safe) if (c.name.StartsWith("Btn")) c.gameObject.SetActive(TouchState.Visible);

            // Rival name tags.
            foreach (var r in race.racers)
            {
                if (r.isPlayer) continue;
                var t = NewText("Tag_" + r.racerName, canvasGo.transform, 34, TextAnchor.MiddleCenter, new Vector2(0, 0), Vector2.zero, new Vector2(260, 50));
                t.text = r.racerName; t.color = r.color;
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tags.Add((r, t));
            }

            // Finish panel.
            finishPanel = NewPanel("Finish", canvasGo.transform, new Color(0, 0, 0, 0.78f));
            finishText = NewText("FinishText", finishPanel.transform, 84, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1400, 520));
            AddButton("Again", finishPanel.transform, "RACE AGAIN", new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(420, 110), () => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            finishPanel.SetActive(false);

            // Portrait warning for phones.
            rotateOverlay = NewPanel("Rotate", canvasGo.transform, Color.black);
            var rt = NewText("RotateText", rotateOverlay.transform, 80, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 300));
            rt.text = "Rotate your phone\nto landscape";
            rotateOverlay.SetActive(false);
        }

        // ----------------------------------------------------------------- update
        void Update()
        {
            // Keep inside the device safe area (notches).
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            rotateOverlay.SetActive(Application.isMobilePlatform && Screen.height > Screen.width);

            positionText.text = Ordinal(player.position) + " <size=60>/ " + race.racers.Count + "</size>";
            lapText.text = "LAP " + player.Lap(race.totalLaps) + " / " + race.totalLaps;
            timeText.text = Format(race.state == RaceState.Countdown ? 0f : race.raceTime);
            bestLapText.text = player.bestLap < float.MaxValue ? "Best lap " + Format(player.bestLap) : "";
            speedText.text = Mathf.RoundToInt(Mathf.Abs(player.kart.Speed) * 3.6f) + " <size=34>km/h</size>";

            if (toastText.text.Length > 0 && Time.time > toastUntil) toastText.text = "";

            foreach (var (r, t) in tags)
            {
                Vector3 wp = r.kart.transform.position + Vector3.up * 2.4f;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool visible = sp.z > 2f && sp.z < 70f;
                t.gameObject.SetActive(visible);
                if (visible)
                {
                    float k = Mathf.Clamp(1f - sp.z / 90f, 0.4f, 1f);
                    t.rectTransform.position = new Vector3(sp.x, sp.y, 0);
                    t.rectTransform.localScale = Vector3.one * k;
                }
            }
        }

        void OnCountdown(int n)
        {
            centerText.text = n > 0 ? n.ToString() : "GO!";
            if (n == 0) Invoke(nameof(ClearCenter), 0.9f);
        }
        void ClearCenter() { centerText.text = ""; }

        void OnFinished(int pos)
        {
            finishPanel.SetActive(true);
            string best = player.bestLap < float.MaxValue ? "\nBest lap " + Format(player.bestLap) : "";
            finishText.text = (pos <= 3 ? "PODIUM!" : "FINISHED") + "\n" + Ordinal(pos) + " of " + race.racers.Count +
                              "\nTime " + Format(player.finishTime) + best;
        }

        public void Toast(string msg) { toastText.text = msg; toastUntil = Time.time + 1.8f; }

        // ---------------------------------------------------------------- helpers
        static string Ordinal(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";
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
            var t =r.gameObject.AddComponent<Text>();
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

        void AddHold(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, float size, System.Action<bool> cb)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(size, size);
            var img = r.gameObject.AddComponent<Image>(); img.color = new Color(1, 1, 1, 0.22f);
            var hb = r.gameObject.AddComponent<HoldButton>(); hb.onChange = v => { cb(v); img.color = new Color(1, 1, 1, v ? 0.5f : 0.22f); };
            var t = NewText(name + "Label", r, label.Length > 1 ? 40 : 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f); t.rectTransform.anchoredPosition = Vector2.zero; t.text = label;
        }

        Button AddButton(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            var img = r.gameObject.AddComponent<Image>(); img.color = new Color(0.1f, 0.8f, 0.9f, 0.9f);
            var b = r.gameObject.AddComponent<Button>(); b.onClick.AddListener(onClick);
            var t = NewText(name + "Label", r, 48, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f); t.rectTransform.anchoredPosition = Vector2.zero; t.text = label;
            return b;
        }
    }
}
