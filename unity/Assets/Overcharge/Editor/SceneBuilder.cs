#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Overcharge.EditorTools
{
    /// <summary>
    /// Builds the project's assets from code so everything is re-runnable (no clicking in the Editor):
    /// generated textures, materials, the post-processing profile, the night skybox, the NeonCity scene, build
    /// settings and player settings.
    /// Run: Unity -batchmode -quit -projectPath unity -executeMethod Overcharge.EditorTools.SceneBuilder.CreateNeonCityScene
    /// </summary>
    public static class SceneBuilder
    {
        const string MatDir = "Assets/Overcharge/Materials";
        const string SettingsDir = "Assets/Overcharge/Settings";
        const string ScenePath = "Assets/Scenes/NeonCity.unity";

        [MenuItem("Overcharge/Create Neon City Scene")]
        public static void CreateNeonCityScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory("Assets/Scenes");
            TextureGen.GenerateAll();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera with post-processing and cheap anti-aliasing.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // Night sky panorama.
            var sky = MatShader("NightSky", "Skybox/Panoramic");
            sky.SetTexture("_MainTex", TextureGen.Load("NightSky"));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;

            // Post-processing.
            var vol = new GameObject("PostFX").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildPostProfile();

            var boot = new GameObject("Game").AddComponent<GameBootstrap>();
            boot.kartBase     = Mat("Kart",         new Color(0.8f, 0.8f, 0.8f), 0.55f, 0.15f, null);
            boot.road         = Road();
            boot.wall         = Mat("Wall",         new Color(0.5f, 0.5f, 0.56f), 0.35f, 0f, null);
            var concrete = TextureGen.LoadPath(TextureGen.PH + "/concrete_wall_003_diff_1k.jpg");
            if (concrete != null)
            {
                boot.wall.SetTexture("_BaseMap", concrete);
                boot.wall.SetTexture("_BumpMap", TextureGen.LoadPath(TextureGen.PH + "/concrete_wall_003_nor_gl_1k.jpg"));
                boot.wall.EnableKeyword("_NORMALMAP");
            }
            boot.neonLeft     = Mat("NeonCyan",     new Color(0.0f, 0.9f, 1f), 0.2f, 0f, new Color(0f, 4.2f, 5f));
            boot.neonRight    = Mat("NeonMagenta",  new Color(1f, 0.1f, 0.8f), 0.2f, 0f, new Color(5f, 0.3f, 4f));
            boot.ground       = Mat("Ground",       new Color(0.02f, 0.02f, 0.035f), 0.3f, 0f, null);
            boot.building     = Building();
            boot.buildingNeon = Mat("BuildingNeon", new Color(1f, 0.5f, 0.1f), 0.2f, 0f, new Color(4.5f, 1.8f, 0.3f));
            boot.centreLine   = Mat("CentreLine",   new Color(1f, 1f, 1f), 0.2f, 0f, new Color(0.9f, 0.9f, 0.9f));
            boot.itemBoxMat   = Mat("ItemBox",      new Color(1f, 0.8f, 0.2f), 0.4f, 0f, new Color(4f, 2f, 4.4f));
            boot.boostPadMat  = Mat("BoostPad",     new Color(0.2f, 1f, 0.4f), 0.2f, 0f, new Color(0.8f, 4.5f, 1.4f));
            boot.oilMat       = Mat("Oil",          new Color(0.03f, 0.02f, 0.06f), 0.98f, 0.2f, new Color(0.25f, 0.1f, 0.5f));
            boot.glowMat      = Mat("Glow",         Color.white, 0.2f, 0f, new Color(1f, 1f, 1f));
            boot.shieldMat    = TransparentLit("ShieldBubble", new Color(0.3f, 1f, 0.6f, 0.28f));
            boot.particleMat  = Particle("SparkParticle", true, TextureGen.Load("Glow"));
            boot.kerbMat      = Mat("Kerb",         Color.white, 0.5f, 0f, null);
            boot.kerbMat.SetTexture("_BaseMap", TextureGen.Load("Kerb"));
            boot.poleMat      = Mat("Pole",         new Color(0.12f, 0.12f, 0.14f), 0.7f, 0.8f, null);
            boot.lampMat      = Mat("Lamp",         new Color(1f, 0.8f, 0.6f), 0.2f, 0f, new Color(6f, 4.2f, 2.6f));
            boot.signGreenMat = Mat("NeonGreen",    new Color(0.2f, 1f, 0.4f), 0.2f, 0f, new Color(0.8f, 5f, 1.6f));
            boot.lightPoolMat = Particle("LightPool", true, TextureGen.Load("Glow"));
            boot.shadowMat    = Particle("BlobShadow", false, TextureGen.Load("Glow"));
            boot.smokeMat     = Particle("TyreSmoke", false, TextureGen.Load("Smoke"));
            boot.skidMat      = Particle("SkidMark", false, TextureGen.Load("Skid"));
            boot.coinMat      = Mat("Coin",         new Color(1f, 0.78f, 0.15f), 0.9f, 1f, new Color(2.2f, 1.5f, 0.2f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // Player settings for a browser game.
            PlayerSettings.companyName = "Overcharge";
            PlayerSettings.productName = "Overcharge";
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.template = "PROJECT:Overcharge";
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] NeonCity scene created.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------ post-processing
        static VolumeProfile BuildPostProfile()
        {
            string path = SettingsDir + "/NeonCityPost.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.15f); bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(false);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.75f); color.contrast.Override(18f); color.saturation.Override(18f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(-8f); wb.tint.Override(6f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.3f); vig.smoothness.Override(0.45f);
            var ca = profile.Add<ChromaticAberration>(true); ca.intensity.Override(0f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ------------------------------------------------------------------ materials
        static Material Road()
        {
            var m = Mat("Road", Color.white, 1f, 0f, null);
            var scan = TextureGen.Load("RoadAlbedo");
            if (scan != null)
            {
                // Scanned asphalt tiles every 4 m (road is 18 m wide; road UV v = metres / 8).
                m.SetTexture("_BaseMap", scan);
                m.SetTexture("_BumpMap", TextureGen.LoadPath(TextureGen.PH + "/asphalt_track_nor_gl_1k.jpg"));
                m.SetTextureScale("_BaseMap", new Vector2(4.5f, 2f));
                m.SetFloat("_BumpScale", 1f);
            }
            else
            {
                m.SetTexture("_BaseMap", TextureGen.Load("Asphalt"));
                m.SetTexture("_BumpMap", TextureGen.Load("AsphaltNormal"));
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetFloat("_BumpScale", 0.7f);
            }
            m.EnableKeyword("_NORMALMAP");
            // Smoothness comes from the texture's alpha: puddles are glossy, dry asphalt less so.
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Building()
        {
            var m = Mat("Building", Color.white, 0.75f, 0.25f, new Color(2.4f, 2.4f, 2.4f));
            m.SetTexture("_BaseMap", TextureGen.Load("Windows"));
            m.SetTexture("_EmissionMap", TextureGen.Load("WindowsEmission"));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MatShader(string name, string shader)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || m.shader.name != shader)
            {
                if (m != null) AssetDatabase.DeleteAsset(path);
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        // URP Lit set to alpha-blended "Transparent" (used for the shield bubble).
        static Material TransparentLit(string name, Color color)
        {
            var m = Mat(name, color, 0.9f, 0f, null);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>URP Particles/Unlit, additive (glows, sparks) or alpha-blended (smoke, shadows, skid marks).</summary>
        static Material Particle(string name, bool additive, Texture2D tex)
        {
            var m = MatShader(name, "Universal Render Pipeline/Particles/Unlit");
            m.SetColor("_BaseColor", Color.white);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", additive ? 1f : 10f); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Mat(string name, Color color, float smooth, float metal, Color? emission)
        {
            var m = MatShader(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
