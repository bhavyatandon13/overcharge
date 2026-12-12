#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Overcharge.EditorTools
{
    /// <summary>
    /// Generates the game's textures in code and saves them as PNG assets (so they are compressed and cost nothing
    /// at run time): night sky panorama, office-window facades, wet asphalt (+ normal map), glow / smoke / kerb
    /// sprites. Re-running gives the same images (fixed random seeds).
    /// </summary>
    public static class TextureGen
    {
        public const string Dir = "Assets/Overcharge/Textures";

        public static void GenerateAll()
        {
            Directory.CreateDirectory(Dir);
            NightSky(); Windows(); Asphalt(); Glow(); Smoke(); Kerb(); Skid();
            AssetDatabase.Refresh();
            Import("NightSky", false, TextureWrapMode.Repeat, 2048);
            Import("Windows", false, TextureWrapMode.Repeat, 512);
            Import("WindowsEmission", false, TextureWrapMode.Repeat, 512);
            Import("Asphalt", false, TextureWrapMode.Repeat, 1024);
            Import("AsphaltNormal", true, TextureWrapMode.Repeat, 1024);
            Import("Glow", false, TextureWrapMode.Clamp, 256);
            Import("Smoke", false, TextureWrapMode.Clamp, 128);
            Import("Kerb", false, TextureWrapMode.Repeat, 128);
            Import("Skid", false, TextureWrapMode.Clamp, 64);

            // Photo-scanned CC0 textures from Poly Haven (see docs/CREDITS.md).
            if (File.Exists(PH + "/asphalt_track_diff_1k.jpg"))
            {
                RoadFromScan();
                AssetDatabase.Refresh();
                Import("RoadAlbedo", false, TextureWrapMode.Repeat, 1024);
                ImportPath(PH + "/asphalt_track_nor_gl_1k.jpg", true);
                ImportPath(PH + "/concrete_wall_003_diff_1k.jpg", false);
                ImportPath(PH + "/concrete_wall_003_nor_gl_1k.jpg", true);
            }
        }

        public const string PH = Dir + "/PolyHaven";
        public static Texture2D LoadPath(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        static void ImportPath(string path, bool normal)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return;
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.maxTextureSize = 1024;
            imp.anisoLevel = 4;
            imp.SaveAndReimport();
        }

        /// <summary>
        /// Scanned race-track asphalt, darkened for night, with a wetness channel in alpha (URP reads smoothness from
        /// there): the scan's roughness gives the base gloss and a noise mask adds glossy puddles.
        /// </summary>
        static void RoadFromScan()
        {
            var diff = new Texture2D(2, 2); diff.LoadImage(File.ReadAllBytes(PH + "/asphalt_track_diff_1k.jpg"));
            var rough = new Texture2D(2, 2); rough.LoadImage(File.ReadAllBytes(PH + "/asphalt_track_rough_1k.jpg"));
            int s = diff.width;
            var d = diff.GetPixels(); var r = rough.GetPixels();
            var outPx = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int i = y * s + x;
                    float u = x / (float)s, v = y / (float)s;
                    float puddle = Mathf.Clamp01((Fbm(u * 2f + 7f, v * 2f + 2f, 3) - 0.5f) * 5f);
                    float smooth = Mathf.Lerp(1f - r[i].r, 0.96f, puddle * 0.8f);
                    Color c = d[i] * Mathf.Lerp(0.8f, 0.55f, puddle); // wet patches read darker
                    c.a = Mathf.Clamp01(smooth * 0.9f + 0.05f);
                    outPx[i] = c;
                }
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            t.SetPixels(outPx); t.Apply();
            Save("RoadAlbedo", t);
        }

        public static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + name + ".png");

        static void Save(string name, Texture2D t) => File.WriteAllBytes(Dir + "/" + name + ".png", t.EncodeToPNG());

        static void Import(string name, bool normal, TextureWrapMode wrap, int maxSize)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(Dir + "/" + name + ".png");
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapMode = wrap;
            imp.maxTextureSize = maxSize;
            imp.mipmapEnabled = name != "NightSky";
            imp.alphaIsTransparency = name == "Glow" || name == "Smoke" || name == "Skid";
            imp.anisoLevel = name == "Asphalt" || name == "AsphaltNormal" ? 4 : 1;
            imp.SaveAndReimport();
        }

        static float Fbm(float x, float y, int oct)
        {
            float s = 0, a = 0.5f, f = 1;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f, y * f); a *= 0.5f; f *= 2.03f; }
            return s;
        }

        // ------------------------------------------------------------------ sky
        static void NightSky()
        {
            int w = 2048, h = 1024;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            var rng = new System.Random(11);
            var px = new Color[w * h];
            Color zenith = new Color(0.005f, 0.008f, 0.03f), mid = new Color(0.05f, 0.03f, 0.14f), horizon = new Color(0.42f, 0.1f, 0.36f), glow = new Color(1f, 0.42f, 0.25f);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float elev = (v - 0.5f) * 2f; // -1 bottom .. +1 top
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    Color c;
                    if (elev < 0f) c = Color.Lerp(horizon * 0.5f, new Color(0.02f, 0.01f, 0.04f), Mathf.Clamp01(-elev * 4f));
                    else
                    {
                        float e = Mathf.Pow(elev, 0.45f);
                        c = e < 0.35f ? Color.Lerp(horizon, mid, e / 0.35f) : Color.Lerp(mid, zenith, (e - 0.35f) / 0.65f);
                        // warm city glow hugging the horizon
                        c += glow * Mathf.Exp(-elev * 22f) * 0.55f;
                        // slow purple clouds lit from below by the city
                        float cl = Fbm(u * 9f, elev * 5f + 3f, 5);
                        float cloud = Mathf.Clamp01((cl - 0.48f) * 3f) * Mathf.Clamp01(1f - elev * 1.6f);
                        c = Color.Lerp(c, new Color(0.3f, 0.1f, 0.3f) * (1.2f - elev), cloud * 0.55f);
                    }
                    px[y * w + x] = c;
                }
            }
            // stars, fewer near the glowing horizon
            for (int i = 0; i < 2600; i++)
            {
                int x = rng.Next(w), y = h / 2 + 30 + rng.Next(h / 2 - 30);
                float elev = (y / (float)h - 0.5f) * 2f;
                float b = (float)rng.NextDouble() * Mathf.Clamp01(elev * 2.5f);
                px[y * w + x] += new Color(b, b, b * 1.1f) * 0.9f;
            }
            t.SetPixels(px); t.Apply();
            Save("NightSky", t);
        }

        // -------------------------------------------------------------- windows
        static void Windows()
        {
            int s = 512, cells = 8, cell = s / cells;
            var albedo = new Texture2D(s, s, TextureFormat.RGB24, false);
            var emis = new Texture2D(s, s, TextureFormat.RGB24, false);
            var rng = new System.Random(5);
            var pa = new Color[s * s]; var pe = new Color[s * s];
            Color wall = new Color(0.07f, 0.075f, 0.1f), glass = new Color(0.05f, 0.07f, 0.11f);
            for (int cy = 0; cy < cells; cy++)
                for (int cx = 0; cx < cells; cx++)
                {
                    double r = rng.NextDouble();
                    Color lit = r < 0.32 ? new Color(1f, 0.82f, 0.52f) : r < 0.45 ? new Color(0.62f, 0.82f, 1f) : r < 0.50 ? new Color(1f, 0.35f, 0.8f) : Color.black;
                    float dim = 0.25f + (float)rng.NextDouble() * 0.75f; // offices at different brightness, not a wall of white
                    for (int y = 0; y < cell; y++)
                        for (int x = 0; x < cell; x++)
                        {
                            int gx = cx * cell + x, gy = cy * cell + y;
                            bool isGlass = x > 8 && x < cell - 8 && y > 10 && y < cell - 6;
                            bool mullion = isGlass && (x == cell / 2);
                            Color a = isGlass && !mullion ? glass + new Color(0.02f, 0.03f, 0.05f) * (y / (float)cell) : wall * (0.9f + 0.2f * Mathf.PerlinNoise(gx * 0.05f, gy * 0.05f));
                            Color e = isGlass && !mullion && lit != Color.black ? lit * dim * (0.85f + 0.15f * (1f - y / (float)cell)) : Color.black;
                            pa[gy * s + gx] = a + e * 0.25f; pe[gy * s + gx] = e;
                        }
                }
            albedo.SetPixels(pa); albedo.Apply(); emis.SetPixels(pe); emis.Apply();
            Save("Windows", albedo); Save("WindowsEmission", emis);
        }

        // -------------------------------------------------------------- asphalt
        static void Asphalt()
        {
            int s = 1024;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var n = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var rng = new System.Random(9);
            var height = new float[s * s];
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s, v = y / (float)s;
                    float grain = (float)rng.NextDouble();
                    float big = Fbm(u * 6f, v * 6f, 4);
                    float hgt = grain * 0.35f + big * 0.65f;
                    height[y * s + x] = hgt;
                    float lum = 0.07f + grain * 0.05f + (big - 0.5f) * 0.05f;
                    // darker tyre-worn racing lines
                    float wear = Mathf.Exp(-Mathf.Pow((u - 0.3f) / 0.06f, 2)) + Mathf.Exp(-Mathf.Pow((u - 0.7f) / 0.06f, 2));
                    lum *= 1f - wear * 0.25f;
                    Color c = new Color(lum, lum, lum * 1.08f);
                    // painted edge lines
                    bool edge = (u > 0.02f && u < 0.035f) || (u > 0.965f && u < 0.98f);
                    if (edge) c = new Color(0.85f, 0.85f, 0.82f) * (0.85f + grain * 0.15f);
                    // puddles: alpha = smoothness (wet patches reflect the neon)
                    float puddle = Mathf.Clamp01((Fbm(u * 3f + 7f, v * 3f + 2f, 3) - 0.52f) * 6f);
                    c.a = Mathf.Lerp(0.55f, 0.97f, puddle);
                    if (puddle > 0.5f) c *= 0.8f;
                    px[y * s + x] = c;
                }
            t.SetPixels(px); t.Apply(); Save("Asphalt", t);

            var np = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float hl = height[y * s + (x - 1 + s) % s], hr = height[y * s + (x + 1) % s];
                    float hd = height[((y - 1 + s) % s) * s + x], hu = height[((y + 1) % s) * s + x];
                    var nn = new Vector3((hl - hr) * 2.2f, (hd - hu) * 2.2f, 1f).normalized;
                    np[y * s + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
                }
            n.SetPixels(np); n.Apply(); Save("AsphaltNormal", n);
        }

        // ---------------------------------------------------------- small sprites
        static void Glow()
        {
            int s = 256; var t = new Texture2D(s, s, TextureFormat.RGBA32, false); var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[y * s + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(); Save("Glow", t);
        }

        static void Smoke()
        {
            int s = 128; var t = new Texture2D(s, s, TextureFormat.RGBA32, false); var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d) * (0.55f + 0.45f * Fbm(x * 0.06f, y * 0.06f, 3));
                    px[y * s + x] = new Color(1, 1, 1, a * a);
                }
            t.SetPixels(px); t.Apply(); Save("Smoke", t);
        }

        static void Kerb()
        {
            int s = 128; var t = new Texture2D(s, s, TextureFormat.RGB24, false); var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                    px[y * s + x] = (y < s / 2) ? new Color(0.85f, 0.08f, 0.12f) : new Color(0.92f, 0.92f, 0.92f);
            t.SetPixels(px); t.Apply(); Save("Kerb", t);
        }

        static void Skid()
        {
            int s = 64; var t = new Texture2D(s, s, TextureFormat.RGBA32, false); var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float u = Mathf.Abs(x - s / 2f) / (s / 2f);
                    float a = Mathf.Clamp01(1f - u * u) * (0.7f + 0.3f * Mathf.PerlinNoise(x * 0.4f, y * 0.1f));
                    px[y * s + x] = new Color(0.02f, 0.02f, 0.02f, a * 0.85f);
                }
            t.SetPixels(px); t.Apply(); Save("Skid", t);
        }
    }
}
#endif
