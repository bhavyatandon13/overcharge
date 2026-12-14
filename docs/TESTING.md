# Testing

## Automated: Unity Test Runner (batchmode)
| Suite | Result (2026-12-14) | What it checks |
|---|---|---|
| EditMode `TrackPathTests` | 6 / 6 pass | lap length, even waypoint spacing, ordering, following a kart forward, grid behind the start line, corners vs straights, **6 corners found in race order, Corner 4 is the right-hander (matches the RAG notes)** |
| EditMode `GameRulesTests` | 10 / 10 pass | position points, full score breakdown, no time bonus over par, top 3 wins, lives and game over, banking score and best score, item odds by position, challenge types, Garage unlocks and purchases, car character |
| PlayMode `RaceSmokeTests` | 1 / 1 pass | all 5 AI rivals complete a full lap without getting stuck (47.6 to 52.9 s with an idle player, 0-1 wall hits) |
| PlayMode `SnapshotTests` (explicit) | tool | renders screenshots headlessly |

## Automated: Claude API (`web/test/api-test.mjs`)
Run from `web/`: `npm test` (local handler) or `LIVE=https://overcharge-seven.vercel.app npm test` (deployed API).

| Case | Expectation | Result (local, no key: fallback path) |
|---|---|---|
| great race (1st, no wall hits, 9 drift boosts) | engineer makes rivals faster | pass: rivalSpeed 0.88 -> 0.91 |
| bad race (6th, 9 wall hits, no drifts) | engineer eases off; coach names the biggest losses | pass: 0.84; tips name Corner 4 (3.1 s), Corner 2 (2.5 s), Corner 6 (2.2 s) |
| many wall hits (14) | `wall_hits` tag; notes for the worst corners retrieved | pass: retrieved nc_c3, nc_c5, nc_c4; challenge "Drive lap 2 without touching a wall" |
| no drifts | drift tip retrieved | pass: tip_drift retrieved; challenge "Land 2 drift boosts" |
| first-ever race (no history) | valid reply | pass |
| malformed input (position 9, car "TANK") | 400 | pass |
| wrong API key | every feature falls back, errors reported | pass: errors `engineer:auth, challenge:auth, coach:auth` |
| all replies | rivalSpeed 0.80-1.05, aggression 0-1, itemOdds valid, reactionDelay 0.05-0.4, challenge type allowed and text <= 12 words, 1-3 tips <= 25 words, "based on" present | 78 / 78 checks pass |

The live run with Claude (once `ANTHROPIC_API_KEY` is set on Vercel) is recorded below when done.

## Manual / visual checks
- Real-frame screenshots from a Windows test build (`-autoshots`): desktop quality runs at about 57-60 fps at 1280x720.
- Live site in a desktop browser: loads, welcome screen, race starts, HUD shows.
- Phone-landscape window (812x375): layout fits. Portrait window: "Rotate your phone" screen and the race pauses.

## Not yet tested
- Real phone (multi-touch steer + drift, frame rate, iOS Safari memory).
- Gamepad.
- Live Claude replies (needs the API key on Vercel).
