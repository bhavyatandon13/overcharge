using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Overcharge
{
    /// <summary>
    /// In-game feedback form that pops up after a race: star rating, best part, what to improve and "play again?",
    /// all by tapping (no typing on a phone). Sent to /api/feedback with the player's anonymous id, so every
    /// response is linked to the races that player really finished (proof for the user-testing milestone).
    /// </summary>
    public class FeedbackPanel : MonoBehaviour
    {
        static bool sentThisSession;

        [Serializable]
        class Payload { public string sessionId, name = "", device, fun, boring, bugs = ""; public int rating, bestPosition; public bool wouldPlayAgain; }

        static readonly string[] BestParts = { "Drifting", "Coins & Super Boost", "Power-ups", "Racing the rivals", "Graphics", "Tilt steering" };
        static readonly string[] Improve = { "Too hard", "Too easy", "Controls", "Gets boring", "Bugs / lag", "Nothing!" };

        int rating; bool? again; int position;
        readonly HashSet<string> best = new HashSet<string>(), better = new HashSet<string>();
        readonly List<Image> stars = new List<Image>();
        Text message; Button sendButton;
        Func<string, Transform, string, Vector2, Vector2, Vector2, UnityEngine.Events.UnityAction, int, Button> addButton;
        Func<string, Transform, int, TextAnchor, Vector2, Vector2, Vector2, Text> addText;

        static readonly Color Off = new Color(1f, 1f, 1f, 0.12f), On = new Color(0.1f, 0.75f, 0.9f, 0.95f), Gold = new Color(1f, 0.82f, 0.25f);

        public static FeedbackPanel Build(Transform canvas,
            Func<string, Transform, string, Vector2, Vector2, Vector2, UnityEngine.Events.UnityAction, int, Button> addButton,
            Func<string, Transform, int, TextAnchor, Vector2, Vector2, Vector2, Text> addText)
        {
            var go = new GameObject("FeedbackPanel", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            go.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);   // dim the results behind
            var p = go.AddComponent<FeedbackPanel>();
            p.addButton = addButton; p.addText = addText;
            p.Layout();
            go.SetActive(false);
            return p;
        }

        void Layout()
        {
            var C = new Vector2(0.5f, 0.5f);
            var card = new GameObject("Card", typeof(RectTransform)).GetComponent<RectTransform>();
            card.SetParent(transform, false); card.anchorMin = card.anchorMax = C; card.sizeDelta = new Vector2(1500, 900);
            UiKit.Style(card.gameObject.AddComponent<Image>(), new Color(0.03f, 0.04f, 0.11f, 0.97f));

            var title = addText("FbTitle", card, 70, TextAnchor.MiddleCenter, C, new Vector2(0, 375), new Vector2(1400, 100));
            title.text = "HOW WAS YOUR RACE?"; title.color = UiKit.Cyan;
            var sub = addText("FbSub", card, 32, TextAnchor.MiddleCenter, C, new Vector2(0, 312), new Vector2(1400, 50));
            sub.text = "Rate it 1 (meh) to 5 (awesome), then tap your answers. Takes 10 seconds!"; sub.color = new Color(1f, 0.55f, 0.9f);

            // Stars
            for (int i = 1; i <= 5; i++)
            {
                int v = i;
                var b = addButton("Star" + i, card, i.ToString(), C, new Vector2(-300 + (i - 1) * 150, 210), new Vector2(130, 120), () => SetRating(v), 64);
                var img = b.GetComponent<Image>(); img.color = Off; stars.Add(img);
            }

            Row(card, "BEST PART", BestParts, best, 95);
            Row(card, "MAKE IT BETTER", Improve, better, -45);

            var againLabel = addText("FbAgainLbl", card, 34, TextAnchor.MiddleLeft, C, new Vector2(-420, -175), new Vector2(520, 60));
            againLabel.text = "PLAY AGAIN?";
            Button yes = null, no = null;
            yes = addButton("FbYes", card, "YES", C, new Vector2(-30, -175), new Vector2(200, 80), () => { again = true; Mark(yes, true); Mark(no, false); }, 38);
            no = addButton("FbNo", card, "NO", C, new Vector2(190, -175), new Vector2(200, 80), () => { again = false; Mark(yes, false); Mark(no, true); }, 38);
            Mark(yes, false); Mark(no, false);

            message = addText("FbMsg", card, 30, TextAnchor.MiddleCenter, C, new Vector2(0, -255), new Vector2(1400, 50));
            message.color = new Color(1f, 0.55f, 0.55f);

            sendButton = addButton("FbSend", card, "SEND FEEDBACK", C, new Vector2(-190, -360), new Vector2(560, 110), Send, 48);
            sendButton.GetComponent<Image>().color = new Color(1f, 0.3f, 0.85f, 0.95f);
            addButton("FbSkip", card, "SKIP", C, new Vector2(250, -360), new Vector2(260, 110), () => { Sfx.Play("click"); gameObject.SetActive(false); }, 44);
            addButton("FbMore", card, "WRITE MORE", C, new Vector2(560, -360), new Vector2(300, 110), () => WebLinks.OpenFeedback(position), 36);
        }

        void Row(Transform card, string label, string[] options, HashSet<string> chosen, float y)
        {
            var C = new Vector2(0.5f, 0.5f);
            var l = addText("Lbl" + label, card, 30, TextAnchor.MiddleLeft, C, new Vector2(-420, y + 45), new Vector2(600, 44));
            l.text = label + "  <size=24><color=#9aa0d8>(tap any)</color></size>";
            for (int i = 0; i < options.Length; i++)
            {
                string opt = options[i];
                Button b = null;
                b = addButton("Opt" + opt, card, opt, C, new Vector2(-575 + i * 230, y - 15), new Vector2(220, 70), () =>
                {
                    if (!chosen.Remove(opt)) chosen.Add(opt);
                    Mark(b, chosen.Contains(opt)); Sfx.Play("click");
                }, 26);
                Mark(b, false);
            }
        }

        static void Mark(Button b, bool on) { if (b != null) b.GetComponent<Image>().color = on ? On : Off; }

        void SetRating(int v)
        {
            rating = v; Sfx.Play("click");
            for (int i = 0; i < stars.Count; i++) stars[i].color = i < v ? Gold : Off;
            UiPop.Play(stars[v - 1], 1.3f);
        }

        /// <summary>Show after a race (once per visit after it has been sent).</summary>
        public void Show(int finishPosition)
        {
            if (sentThisSession) return;
            position = finishPosition;
            gameObject.SetActive(true);
            UiPop.Play(transform, 1.06f);
        }

        void Send()
        {
            if (rating == 0) { message.text = "Tap a star rating first."; return; }
            if (again == null) { message.text = "Would you play again? Tap YES or NO."; return; }
            var p = new Payload
            {
                sessionId = GameSession.SessionId, rating = rating, wouldPlayAgain = again.Value, bestPosition = Mathf.Clamp(position, 1, 6),
                device = Application.isMobilePlatform ? (Mathf.Min(Screen.width, Screen.height) > 900 ? "tablet" : "phone") : "desktop",
                fun = best.Count > 0 ? string.Join(", ", best) : "", boring = better.Count > 0 ? string.Join(", ", better) : "",
            };
            sendButton.interactable = false; message.text = "<color=#9aa0d8>Sending...</color>";
            StartCoroutine(Post(JsonUtility.ToJson(p)));
        }

        IEnumerator Post(string json)
        {
            using (var req = new UnityWebRequest(AiClient.Site() + "/api/feedback", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    sentThisSession = true;
                    Sfx.Play("win", 0.6f);
                    message.color = new Color(0.4f, 1f, 0.5f); message.text = "THANK YOU! Your feedback was sent.";
                    yield return new WaitForSecondsRealtime(1.4f);
                    gameObject.SetActive(false);
                }
                else
                {
                    sendButton.interactable = true;
                    message.text = "Could not send right now. Please try again.";
                }
            }
        }
    }
}
