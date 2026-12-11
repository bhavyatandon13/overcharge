using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overcharge.Tests
{
    /// <summary>
    /// Not a pass/fail test: renders screenshots of the game (welcome, grid, mid-race) to /shots so visual changes
    /// can be checked without a 15-minute WebGL build. Run on its own:
    ///   Unity -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter SnapshotTests -logFile -
    /// </summary>
    public class SnapshotTests
    {
        const int W = 1280, H = 720;
        string outDir;

        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator CaptureShots()
        {
            outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "shots"));
            Directory.CreateDirectory(outDir);
            Time.captureDeltaTime = 1f / 60f;
            GameSession.SkipWelcome = false;

            SceneManager.LoadScene("NeonCity");
            for (int i = 0; i < 10; i++) yield return null;
            var race = Object.FindFirstObjectByType<RaceManager>();
            yield return Shot("01_welcome");

            race.BeginCountdown();
            for (int i = 0; i < 150; i++) yield return null;
            yield return Shot("02_grid");

            // Let the autopilot drive the player's kart so we get real racing shots.
            var p = race.player;
            p.GetComponent<PlayerController>().enabled = false;
            var ai = p.GetComponent<AIDriver>(); ai.enabled = true;
            p.GetComponent<KartItems>().charge = 1f;
            for (int i = 0; i < 420; i++) yield return null;
            yield return Shot("03_racing");
            p.GetComponent<KartItems>().TryOverdrive();
            for (int i = 0; i < 60; i++) yield return null;
            yield return Shot("04_overdrive");
            for (int i = 0; i < 900; i++) yield return null;
            yield return Shot("05_later");
            Time.captureDeltaTime = 0f;
        }

        IEnumerator Shot(string name)
        {
            yield return null; // (WaitForEndOfFrame never fires in batchmode, so we render the camera ourselves)
            // Render the game camera into a texture (works in batchmode), then save it as a PNG.
            var cam = Camera.main;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            // A URP render request runs the full pipeline, including post-processing (bloom, tone mapping...).
            var req = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, req))
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
            else { var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev; }
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            Debug.Log("[Snapshot] " + name);
        }
    }
}
