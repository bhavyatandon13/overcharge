using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Overcharge
{
    /// <summary>
    /// Shared UI look: a rounded-corner panel sprite generated in code (9-sliced so any size stays crisp),
    /// colour palette, and small animation helpers (pop, pulse, press feedback).
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Cyan = new Color(0.25f, 0.95f, 1f);
        public static readonly Color Magenta = new Color(1f, 0.3f, 0.85f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        public static readonly Color Silver = new Color(0.82f, 0.86f, 0.92f);
        public static readonly Color Bronze = new Color(0.9f, 0.55f, 0.3f);
        public static readonly Color Glass = new Color(0.02f, 0.025f, 0.07f, 0.78f);

        static Sprite rounded;

        /// <summary>White rounded rectangle, 9-sliced. Tint it with Image.color.</summary>
        public static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            const int s = 64, r = 22;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255);
                    px[y * s + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px); t.Apply();
            rounded = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return rounded;
        }

        public static Image Style(Image img, Color c)
        {
            img.sprite = Rounded(); img.type = Image.Type.Sliced; img.color = c;
            return img;
        }

        public static Color PositionColor(int pos) => pos == 1 ? Gold : pos == 2 ? Silver : pos == 3 ? Bronze : Color.white;
    }

    /// <summary>Scale "pop": jumps to a bigger size and settles back. Works while the game is paused.</summary>
    public class UiPop : MonoBehaviour
    {
        float t = 1f, from = 1.4f;
        public static void Play(Component c, float from = 1.4f)
        {
            if (c == null) return;
            var p = c.GetComponent<UiPop>();
            if (p == null) p = c.gameObject.AddComponent<UiPop>();
            p.t = 0f; p.from = from;
        }
        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime * 4f);
            float e = 1f - Mathf.Pow(1f - t, 3f);           // ease out
            transform.localScale = Vector3.one * Mathf.Lerp(from, 1f, e);
        }
    }

    /// <summary>Gentle breathing scale, for titles and "ready" prompts.</summary>
    public class UiPulse : MonoBehaviour
    {
        public float amount = 0.04f, speed = 2f;
        void Update() { transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * speed) * amount); }
    }

    /// <summary>Buttons shrink slightly while pressed, so taps feel physical.</summary>
    public class UiPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public void OnPointerDown(PointerEventData e) => transform.localScale = Vector3.one * 0.94f;
        public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
        public void OnPointerExit(PointerEventData e) => transform.localScale = Vector3.one;
    }
}
