#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Overcharge.EditorTools
{
    /// <summary>
    /// Builds the project's assets from code so everything is re-runnable (no clicking in the Editor):
    /// materials, the NeonCity scene, build settings and player settings.
    /// Run: Unity -batchmode -quit -projectPath unity -executeMethod Overcharge.EditorTools.SceneBuilder.CreateNeonCityScene
    /// </summary>
    public static class SceneBuilder
    {
        const string MatDir = "Assets/Overcharge/Materials";
        const string ScenePath = "Assets/Scenes/NeonCity.unity";

        [MenuItem("Overcharge/Create Neon City Scene")]
        public static void CreateNeonCityScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.07f);
            camGo.AddComponent<AudioListener>();

            var boot = new GameObject("Game").AddComponent<GameBootstrap>();
            boot.kartBase     = Mat("Kart",         new Color(0.8f, 0.8f, 0.8f), 0.55f, 0.15f, null);
            boot.road         = Mat("Road",         new Color(0.05f, 0.05f, 0.07f), 0.9f, 0f, null);        // wet-looking asphalt
            boot.wall         = Mat("Wall",         new Color(0.10f, 0.10f, 0.14f), 0.3f, 0f, null);
            boot.neonLeft     = Mat("NeonCyan",     new Color(0.0f, 0.9f, 1f), 0.2f, 0f, new Color(0f, 2.6f, 3f));
            boot.neonRight    = Mat("NeonMagenta",  new Color(1f, 0.1f, 0.8f), 0.2f, 0f, new Color(3f, 0.2f, 2.4f));
            boot.ground       = Mat("Ground",       new Color(0.015f, 0.015f, 0.03f), 0.1f, 0f, null);
            boot.building     = Mat("Building",     new Color(0.04f, 0.04f, 0.08f), 0.5f, 0f, null);
            boot.buildingNeon = Mat("BuildingNeon", new Color(1f, 0.5f, 0.1f), 0.2f, 0f, new Color(2.8f, 1.1f, 0.2f));
            boot.centreLine   = Mat("CentreLine",   new Color(1f, 0.95f, 0.7f), 0.2f, 0f, new Color(1.6f, 1.5f, 1.0f));
            boot.itemBoxMat   = Mat("ItemBox",      new Color(1f, 0.8f, 0.2f), 0.4f, 0f, new Color(3.2f, 1.6f, 3.4f));
            boot.boostPadMat  = Mat("BoostPad",     new Color(0.2f, 1f, 0.4f), 0.2f, 0f, new Color(0.6f, 3.4f, 1.1f));
            boot.oilMat       = Mat("Oil",          new Color(0.03f, 0.02f, 0.06f), 0.98f, 0.2f, new Color(0.25f, 0.1f, 0.5f));
            boot.glowMat      = Mat("Glow",         Color.white, 0.2f, 0f, new Color(1f, 1f, 1f));
            boot.shieldMat    = TransparentLit("ShieldBubble", new Color(0.3f, 1f, 0.6f, 0.28f));
            boot.particleMat  = AdditiveParticle("SparkParticle");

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

        // URP Particles/Unlit with additive blending (drift sparks and boost flames glow).
        static Material AdditiveParticle(string name)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 1f); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Mat(string name, Color color, float smooth, float metal, Color? emission)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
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
