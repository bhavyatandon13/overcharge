using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Developer tool, off unless the game is started with "-autoshots". It skips the menu, lets the autopilot drive
    /// the player's kart, takes real screenshots (with all post-processing and effects) at set moments, measures the
    /// frame rate, writes everything to "-shotdir" and quits. Used to check visuals without a person playing.
    /// Add "-mobilelook" to see the phone quality tier.
    /// </summary>
    public class AutoShots : MonoBehaviour
    {
        public static bool Active, MobileLook;
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-autoshots") < 0) return;
            Active = true;
            MobileLook = Array.IndexOf(args, "-mobilelook") >= 0;
            GameSession.SkipWelcome = true;
            var go = new GameObject("AutoShots");
            DontDestroyOnLoad(go);
            var s = go.AddComponent<AutoShots>();
            int i = Array.IndexOf(args, "-shotdir");
            s.dir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.dataPath, "shots");
            Directory.CreateDirectory(s.dir);
        }

        IEnumerator Start()
        {
            while (RaceManager.Current == null) yield return null;
            var race = RaceManager.Current;
            yield return new WaitForSeconds(1.6f);
            yield return Shot("01_countdown");
            while (race.state != RaceState.Racing) yield return null;

            var p = race.player;
            p.GetComponent<PlayerController>().enabled = false;
            var ai = p.GetComponent<AIDriver>();
            ai.personality = Personality.Aggressive; // drifts in the corners, for the effects
            ai.enabled = true;

            float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
            yield return new WaitForSeconds(4f); yield return Shot("02_start");
            yield return new WaitForSeconds(5f); yield return Shot("03_racing");
            yield return new WaitForSeconds(6f); yield return Shot("04_racing");
            p.GetComponent<KartItems>().charge = 1f; p.GetComponent<KartItems>().TryOverdrive();
            yield return new WaitForSeconds(1.2f); yield return Shot("05_overdrive");
            yield return new WaitForSeconds(8f); yield return Shot("06_later");
            float fps = (Time.frameCount - f0) / (Time.realtimeSinceStartup - t0);
            File.WriteAllText(Path.Combine(dir, "fps.txt"), "average fps over the race: " + fps.ToString("0.0") + "\nresolution " + Screen.width + "x" + Screen.height + "\nquality " + QualitySettings.names[QualitySettings.GetQualityLevel()]);
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
            Debug.Log("[AutoShots] " + name);
        }
    }
}
