using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// The one object in the Neon City scene. On start it builds the track from the spline, drops item boxes and
    /// boost pads on it, spawns the player and 5 AI rivals on the grid, and wires up the race manager, camera,
    /// sound and HUD. Materials are assigned in the scene by the SceneBuilder editor script, so they are always
    /// included in the WebGL build.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Materials (assigned by SceneBuilder)")]
        public Material kartBase, road, wall, neonLeft, neonRight, ground, building, buildingNeon, centreLine;
        public Material itemBoxMat, boostPadMat, shieldMat, oilMat, glowMat, particleMat;

        [Header("Race")]
        public int laps = NeonCityData.Laps;
        public DifficultyProfile difficulty = new DifficultyProfile();

        public RaceManager Race { get; private set; }

        struct RivalDef { public string name; public Personality personality; public Color color; public float lane; }

        static readonly RivalDef[] Rivals =
        {
            new RivalDef { name = "Blitz", personality = Personality.Aggressive, color = new Color(1.0f, 0.2f, 0.2f), lane = -0.35f },
            new RivalDef { name = "Nova",  personality = Personality.Defensive,  color = new Color(0.2f, 0.45f, 1f),  lane = 0.30f },
            new RivalDef { name = "Rook",  personality = Personality.ItemHunter, color = new Color(0.2f, 0.9f, 0.3f), lane = -0.10f },
            new RivalDef { name = "Zed",   personality = Personality.Defensive,  color = new Color(1f, 0.85f, 0.1f),  lane = 0.45f },
            new RivalDef { name = "Pixel", personality = Personality.Aggressive, color = new Color(1f, 0.3f, 0.9f),   lane = -0.50f },
        };

        void Start()
        {
            Application.targetFrameRate = 60;

            GameAssets.kartBase = kartBase; GameAssets.glow = glowMat; GameAssets.shield = shieldMat; GameAssets.oil = oilMat;
            GameAssets.boostPad = boostPadMat; GameAssets.itemBox = itemBoxMat; GameAssets.particle = particleMat;

            // Sky and mood: night city.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.03f, 0.09f);
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.3f);

            var slippery = new PhysicsMaterial("Slippery")
            {
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            // --- Track ---
            var trackHost = new GameObject("TrackPath");
            var path = TrackPath.Create(trackHost, NeonCityData.Knots(), NeonCityData.HalfWidth);
            TrackBuilder.Build(path, new TrackBuilder.Materials
            {
                road = road, wall = wall, neonLeft = neonLeft, neonRight = neonRight, ground = ground,
                building = building, buildingNeon = buildingNeon, centreLine = centreLine,
            }, slippery);
            TrackProps.Place(path);

            // --- Race manager ---
            Race = gameObject.AddComponent<RaceManager>();
            Race.path = path; Race.totalLaps = laps; Race.parTime = NeonCityData.ParTimeSeconds;

            // --- Karts on the grid (2 per row, 7 m apart). The player starts in the back row. ---
            const int playerSlot = 4;
            int rival = 0;
            KartRacer player = null; KartItems playerItems = null;
            for (int slot = 0; slot < 6; slot++)
            {
                bool isPlayer = slot == playerSlot;
                string kname = isPlayer ? "You" : Rivals[rival].name;
                CarDef carDef = isPlayer ? CarCatalog.Get(GameSession.SelectedCar) : null; // the car picked in the Garage
                Color col = isPlayer ? carDef.paint : Rivals[rival].color;

                path.GridPose(6f + (slot / 2) * 7f, (slot % 2 == 0 ? -3.4f : 3.4f), out Vector3 gp, out Quaternion gr);

                var kartGo = new GameObject("Kart_" + kname);
                var kart = kartGo.AddComponent<KartController>();
                kart.IsPlayer = isPlayer;
                kart.body = KartController.CreateBody(kartGo.name, gp + Vector3.up * KartController.Radius, slippery);
                kart.body.gameObject.AddComponent<KartBodyRelay>().kart = kart;
                var modelRoot = new GameObject("Model").transform; modelRoot.SetParent(kartGo.transform, false);
                kart.modelRoot = modelRoot;
                KartVisual.Build(modelRoot, kartBase, col, carDef);
                if (isPlayer) CarCatalog.Apply(kart, carDef);
                kart.Place(gp, gr);

                var racer = kartGo.AddComponent<KartRacer>();
                racer.racerName = kname; racer.isPlayer = isPlayer; racer.color = col;
                racer.Init(kart, path, path.NearestIndex(gp));
                Race.racers.Add(racer);

                var items = kartGo.AddComponent<KartItems>();
                items.kart = kart; items.racer = racer;
                KartFx.Attach(kart, items);

                var ai = kartGo.AddComponent<AIDriver>();
                ai.kart = kart; ai.racer = racer; ai.items = items; ai.path = path; ai.race = Race;
                if (isPlayer)
                {
                    // The AI component is dormant for the player until the finish line, then drives the kart in.
                    ai.enabled = false; ai.isFinishedAutopilot = true;
                    ai.personality = Personality.Defensive; ai.difficulty.speedMultiplier = 0.9f;
                    var pc = kartGo.AddComponent<PlayerController>();
                    pc.kart = kart; pc.racer = racer; pc.items = items;
                    player = racer; playerItems = items;
                }
                else
                {
                    ai.personality = Rivals[rival].personality;
                    ai.laneOffset = Rivals[rival].lane;
                    ai.difficulty = new DifficultyProfile
                    {
                        speedMultiplier = difficulty.speedMultiplier,
                        steeringPrecision = difficulty.steeringPrecision,
                        itemAggression = difficulty.itemAggression,
                        reactionDelay = difficulty.reactionDelay,
                    };
                    rival++;
                }
            }
            Race.player = player;
            Race.SortPositions();

            // After the finish the player's kart hands over to the autopilot and coasts round the track.
            Race.OnPlayerFinished += _ =>
            {
                var pc = player.GetComponent<PlayerController>(); if (pc != null) pc.enabled = false;
                var ai = player.GetComponent<AIDriver>(); if (ai != null) ai.enabled = true;
            };

            // --- Camera, light, sound, HUD ---
            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = cg.AddComponent<Camera>();
                cg.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.07f);
            cam.farClipPlane = 600f;
            ChaseCamera.Create(cam, player.kart);

            var sun = new GameObject("Moon").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.55f, 0.6f, 1f);
            sun.intensity = 0.9f;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.shadows = LightShadows.None; // cheap on phones; baked/realtime shadows come in the art pass

            Sfx.Init(player.kart);
            var challenge = Challenge.Pick(new System.Random());
            Hud.PreviewCar = idx => ShowCar(player, idx);   // the Garage swaps the player's car live behind its panel
            Hud.Create(Race, player, playerItems, cam, challenge);
        }

        /// <summary>Swap the player's kart to another car: new look and new handling numbers.</summary>
        void ShowCar(KartRacer racer, int carIndex)
        {
            var def = CarCatalog.Get(carIndex);
            var kart = racer.kart;
            for (int i = kart.modelRoot.childCount - 1; i >= 0; i--) Destroy(kart.modelRoot.GetChild(i).gameObject);
            KartVisual.Build(kart.modelRoot, kartBase, def.paint, def);
            CarCatalog.Apply(kart, def);
            racer.color = def.paint;
        }
    }
}
