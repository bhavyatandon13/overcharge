# Overcharge: AI Kart Racer

A browser-playable 3D kart racing game (Unity 6.3 LTS, URP, WebGL) with AI rivals now and Claude AI features
(race engineer, challenge generator, RAG coach) coming in Phase 4. Built for the Mesa School of Business AI hackathon.

**Play:** https://overcharge-seven.vercel.app (desktop: WASD / arrows, Space = drift, R = respawn; phone: landscape, touch buttons)

## Status
| Phase | What | State |
|---|---|---|
| 1 | Project, WebGL build, Vercel pipeline | done |
| 2 | Neon City track, kart physics, laps/positions, 5 AI rivals, HUD, touch controls | done (being polished) |
| 3 | Lives, scoring, power-ups, garage, all menus, saves | not started |
| 4 | Claude AI: Race Engineer, Challenge Generator, RAG Coach, logging | not started |
| 5 | Blender karts, real assets, lighting, VFX, audio, quality tiers | not started |
| 6 | Dune Canyon and Frost Peak | not started |
| 7 | Polish, full tests, docs | not started |

## Folders
- `unity/` Unity project (code in `Assets/Overcharge/Scripts`, editor tools in `Assets/Overcharge/Editor`)
- `web/` Vercel project: `public/` is the WebGL build, `api/` will hold the Claude serverless functions
- `blender/` Blender Python scripts (Phase 5)
- `docs/` architecture, AI notes, credits, testing

## Run, test, build
Close the Unity Editor first (batchmode cannot share the project). Unity 6000.3.30f1 with the WebGL module.

```powershell
$u = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
# 1. (re)create the scene and materials from code
& $u -batchmode -quit -projectPath unity -executeMethod Overcharge.EditorTools.SceneBuilder.CreateNeonCityScene -logFile -
# 2. tests
& $u -batchmode -projectPath unity -runTests -testPlatform EditMode -testResults editmode-results.xml -logFile -
& $u -batchmode -projectPath unity -runTests -testPlatform PlayMode -testResults playmode-results.xml -logFile -
# 3. WebGL build into web/public (set OVERCHARGE_FAST=1 for a much faster, slower-running build)
& $u -batchmode -quit -projectPath unity -buildTarget WebGL -executeMethod Overcharge.EditorTools.BuildScript.BuildWebGL -logFile -
```

## Deploy
The Vercel project (`overcharge`, root directory `web`) is connected to this GitHub repo: pushing to `main` deploys.
The build output in `web/public` is committed on purpose, because Vercel serves it as-is.
Do not change the Vercel root directory away from `web`: the repo root has no site files and would deploy an empty site.
