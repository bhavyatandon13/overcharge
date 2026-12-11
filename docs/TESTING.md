# Testing

## Automated (Unity Test Runner, batchmode)
| Suite | Result (2026-12-11) | What it checks |
|---|---|---|
| EditMode `TrackPathTests` + `GameRulesTests` | 13 / 13 pass | lap length, even waypoint spacing, ordering, following a kart forward, grid behind the start line, corners vs straights |
| PlayMode `RaceSmokeTests` | 1 / 1 pass | all 5 AI rivals complete a full lap without getting stuck (lap times 44.9 to 47.4 s) |

Commands are in the README. Result XML files are not committed.

## Manual checks done on the live site (https://overcharge-seven.vercel.app)
- Desktop browser: loads, race runs, HUD and name tags show.
- Phone-landscape window (812x375): layout fits, touch buttons placed correctly.
- Portrait window: "Rotate your phone" screen appears.

## Not yet tested
- Real phone (multi-touch steer + drift, frame rate, iOS Safari memory).
- Gamepad.
- API tests (Phase 4), full unit suite for scoring, lives and unlocks (Phase 3).
