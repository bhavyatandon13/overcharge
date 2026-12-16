using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Sound effects and the engine hum, all synthesised in code at start-up so the game needs no audio files
    /// (real CC0 sounds replace these in the art pass). Browsers only start audio after the first tap or key.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx instance;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource oneShot, engine;
        KartController playerKart;

        public static void Init(KartController player)
        {
            if (instance != null) return;
            var go = new GameObject("Sfx");
            instance = go.AddComponent<Sfx>();
            instance.playerKart = player;
            instance.Build();
        }

        public static void Play(string key, float volume = 1f)
        {
            if (instance == null || !instance.clips.TryGetValue(key, out var clip)) return;
            instance.oneShot.PlayOneShot(clip, volume);
        }

        void Build()
        {
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            clips["beep"] = Tone(440f, 0.18f, 0.5f);
            clips["go"] = Tone(880f, 0.45f, 0.55f);
            clips["click"] = Tone(660f, 0.06f, 0.35f);
            clips["pickup"] = Arp(new[] { 523f, 659f, 784f, 1047f }, 0.07f);
            clips["boost"] = Whoosh(0.7f, 300f, 2200f);
            clips["overdrive"] = Whoosh(1.2f, 150f, 3000f);
            clips["shield"] = Arp(new[] { 784f, 988f, 1175f }, 0.08f);
            clips["oil"] = Whoosh(0.25f, 900f, 200f);
            clips["emp"] = Whoosh(0.5f, 2400f, 120f);
            clips["hit"] = Thud(0.3f);
            clips["win"] = Arp(new[] { 523f, 659f, 784f, 1047f, 1319f }, 0.12f);
            clips["coin"] = Arp(new[] { 1319f, 1976f }, 0.06f);
            clips["slip"] = Whoosh(0.5f, 500f, 2600f);
            clips["lose"] = Arp(new[] { 392f, 330f, 262f }, 0.18f);

            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = EngineLoop();
            engine.loop = true; engine.volume = 0.0f; engine.pitch = 0.8f;
            engine.Play();
        }

        void Update()
        {
            if (playerKart == null || engine == null) return;
            float speed01 = Mathf.Clamp01(Mathf.Abs(playerKart.Speed) / 30f);
            bool boosting = playerKart.BoostTimer > 0f;
            engine.pitch = Mathf.Lerp(0.7f, 2.0f, speed01) + (boosting ? 0.25f : 0f);
            engine.volume = playerKart.controlsLocked ? 0.06f : Mathf.Lerp(0.10f, 0.22f, speed01);
        }

        // ------------------------------------------------------------ synthesis
        const int Rate = 22050;

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip Tone(float freq, float len, float vol)
        {
            int n = (int)(len * Rate); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env = Mathf.Min(1f, i / 200f) * Mathf.Pow(1f - i / (float)n, 1.5f);
                d[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * vol;
            }
            return Make("tone", d);
        }

        static AudioClip Arp(float[] freqs, float noteLen)
        {
            int per = (int)(noteLen * Rate), n = per * freqs.Length; var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)Rate, env = Mathf.Min(1f, i / 150f) * Mathf.Pow(1f - i / (float)per, 1.2f);
                    d[k * per + i] = (Mathf.Sin(2f * Mathf.PI * freqs[k] * t) + 0.4f * Mathf.Sin(4f * Mathf.PI * freqs[k] * t)) * env * 0.3f;
                }
            return Make("arp", d);
        }

        static AudioClip Whoosh(float len, float fromHz, float toHz)
        {
            int n = (int)(len * Rate); var d = new float[n];
            var rng = new System.Random(7); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n, hz = Mathf.Lerp(fromHz, toHz, k);
                float a = Mathf.Clamp01(hz / 6000f);
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * a;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
                d[i] = lp * env * 0.9f;
            }
            return Make("whoosh", d);
        }

        static AudioClip Thud(float len)
        {
            int n = (int)(len * Rate); var d = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n, t = i / (float)Rate;
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 40f, k) * t);
                float noise = (float)(rng.NextDouble() * 2 - 1) * (1f - k) * 0.5f;
                d[i] = (body * 0.8f + noise) * Mathf.Pow(1f - k, 2f);
            }
            return Make("thud", d);
        }

        static AudioClip EngineLoop()
        {
            // 60 Hz base for exactly 30 cycles in 0.5 s, so the loop is seamless.
            int n = Rate / 2; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.5f
                        + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.3f
                        + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.15f
                        + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 240f * t)) * 0.05f;
                d[i] = s;
            }
            return Make("engine", d);
        }
    }
}
