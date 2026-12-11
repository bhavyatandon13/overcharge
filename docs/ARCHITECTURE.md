# Architecture (Phase 2)

Plain-English tour of how the game works today. Claude AI parts are planned for Phase 4 and marked as such.

## Systems
| System | Files | What it does |
|---|---|---|
| Track path | `Track/TrackPath.cs`, `NeonCityData.cs` | A closed Unity Spline is sampled into evenly spaced waypoints (about every 3 m). Everything that asks "where am I on the track?" uses it. |
| Track builder | `Track/TrackBuilder.cs` | Builds the road, walls (solid), neon strips, centre line, ground and city blocks from the waypoints, all in code. |
| Kart physics | `Kart/KartController.cs` | A hidden sphere Rigidbody rolls and collides; the visible kart follows it. Forces give acceleration, grip, drift and boost. |
| Race bookkeeping | `Race/KartRacer.cs` | Per kart: current waypoint, start-line crossings (a lap needs a full loop, so reversing over the line does nothing), lap times. |
| Race manager | `Race/RaceManager.cs` | Countdown, race clock, positions, overtakes, finish. |
| Rival AI | `Race/AIDriver.cs` | Follows the racing line with a look-ahead that grows with speed, brakes for sharp corners using track curvature, keeps its own lane, avoids karts ahead. No LLM. |
| Controls | `Input/PlayerController.cs`, `TouchState.cs` | Keyboard, gamepad, touch buttons all become one `KartInputState`. |
| Camera | `Camera/ChaseCamera.cs` | Cinemachine camera behind a smoothed target; field of view widens with speed. |
| HUD | `UI/Hud.cs` | Position, lap, timers, speed, rival name tags, touch buttons, rotate-phone screen, finish panel. |
| Bootstrap | `Race/GameBootstrap.cs` | The one scene object: builds the track, spawns 6 karts, wires everything. |
| Editor tools | `Editor/SceneBuilder.cs`, `BuildScript.cs` | Create scene/materials and build WebGL from the command line. |

## Data flow in a race (Phase 2)
1. Scene loads, `GameBootstrap` builds the track and the 6 karts, the race manager starts the countdown.
2. Every frame: the player controller or an AI driver writes a `KartInputState`; `KartController` turns it into forces on the sphere.
3. `KartRacer.Tick` finds the kart's nearest waypoint, counts start-line crossings and updates progress.
4. `RaceManager` sorts karts by finish time, then by distance travelled, giving race positions; the HUD reads them.
5. When the player finishes the last lap the manager fires `OnPlayerFinished` and the HUD shows the result.

## Planned (Phase 4): from race end to next race
Race ends -> Unity sends a race summary JSON to `/api/race-ai` (Vercel) -> the function (holding the Claude key) returns
difficulty settings, a machine-checkable challenge and RAG-based coaching tips, or fallback values on any error ->
Unity applies the settings to `DifficultyProfile`, checks the challenge during the next race and shows the tips.
