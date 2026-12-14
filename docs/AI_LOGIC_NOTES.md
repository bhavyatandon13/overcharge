# AI logic notes

Overcharge has two kinds of AI:

1. **In-game AI rivals** (no LLM): five drivers that run every frame in Unity (`Race/AIDriver.cs`).
2. **Claude AI between races** (LLM): after every race the game sends a race summary to the game's own Vercel
   function `/api/race-ai`, which runs three Claude features and sends back the next race's settings,
   a personal challenge and coaching tips.

## 1. In-game rivals (every frame, plain maths)
- Follow the racing line from the track spline with a look-ahead that grows with speed, keep their own lane.
- Brake for corners by measuring how sharply the spline turns ahead (`TrackPath.TurnAhead`).
- Personalities: Aggressive (Blitz, Pixel: chase the kart ahead, drift, fire EMP from further away),
  Defensive (Nova, Zed: hold their line, drop Oil when someone is close behind), Item-hunter (Rook: steers to item boxes).
- Item logic: Boost on straights, EMP when a kart is ahead in range, Oil / Shield when someone is close behind.
- Avoid karts directly ahead; respawn if stuck.
- **Rubber-banding**: rivals far ahead of you slow down slightly (to 0.92x), rivals far behind speed up (to 1.07x).
- They obey a `DifficultyProfile` (speed, aggression, item odds, reaction delay) that the Claude Race Engineer sets.

## 2. Claude features (between races)

| Feature | Model | Why this model | Output |
|---|---|---|---|
| AI Race Engineer | `claude-haiku-5-5` | small structured decision, must be fast and cheap | `rivalSpeed` 0.80-1.05, `aggression` 0-1, `itemOdds` low/normal/high, `reactionDelay` 0.05-0.4 s, `reason` |
| Challenge Generator | `claude-haiku-5-5` | short creative text with a strict format | one challenge: `type` (6 allowed, machine-checkable), `target`, `lap`, `text` |
| AI Coach (RAG) | `claude-sonnet-5-5` | needs better reasoning to turn race data + notes into specific, correct advice | 3 tips under 25 words + ids of the notes used |

All three run **in parallel** with `effort: "low"` (fast replies) and **structured outputs** (a JSON schema via
`zodOutputFormat`), inside an **8-second budget**. The Coach also uses Anthropic's server-side refusal fallback
(`fallbacks: "default"`): if a safety classifier declines, the same request is re-run on a fallback model.

### Prompts
Every prompt is its own file so it can be read and explained: `web/api/prompts/engineer.md`,
`web/api/prompts/challenge.md`, `web/api/prompts/coach.md`. Claude receives the race data as JSON in the user turn.

### Where and how RAG is used
RAG is used only by the **AI Coach**, in `web/api/_lib/retrieval.js`:
1. **Knowledge base**: `web/api/kb/neon_city.json` has one note per real corner of the track (6 corners, found from
   the spline's curvature by `TrackPath.FindCorners` and printed by `Editor/KbExport.cs`, so notes match the track),
   plus the main straight. `web/api/kb/general.json` has car stats, power-up tactics and racecraft tips. Each note has tags.
2. **Query**: built from the race. The 3 corners where the player lost the most time against the fastest rival,
   plus problem tags: `wall_hits` (3+ wall hits), `few_drifts` (under 2 drift boosts), `items_unused`, `item_hits`,
   `overtake` (finished outside the top 3), `first_race`, and the car.
3. **Retrieval**: BM25 written in plain JavaScript (no vector database) over title + tags + text, plus a bonus for
   exact tag matches (biggest for corner tags). Top 5 notes.
4. **Generation**: the Coach prompt says to use **only** the retrieved notes and data, name the corner and the
   seconds lost, and return the ids of the notes it used. The server keeps only ids that were really retrieved.
5. **Shown to the player**: the results screen lists the tips and "Based on: Corner 4: Neon Chicane, ...,
   your last N races".

### How "time lost per corner" is measured
Each kart times its fastest clean pass through every corner (`KartRacer.TrackCorners`; entered near the start and
left near the end, so respawns don't count). Time lost = your best pass minus the fastest rival's best pass.

### Safety net: validation, clamping, fallbacks
- Input from the game is validated with zod (types, ranges, max sizes; unknown tracks or cars rejected with 400).
- Every number Claude returns is **clamped** to its range; challenge targets are made fair (for example a lap-time
  target must be 1-8% faster than your best lap); text is cut to its word limit.
- Any error, timeout, refusal or bad JSON gives a **fallback** for that feature only, marked `"source": "fallback"`:
  rule-based difficulty (ease off after 5th/6th, push after a win), a built-in challenge aimed at your weakest area,
  and tips built straight from the retrieved notes. If the game cannot reach the server at all it uses its own
  offline rules (`"offline"`). The game never breaks.
- The Claude key exists only as `ANTHROPIC_API_KEY` on Vercel. The game calls its own site (same origin).
- Basic protection: 30 requests per IP per 10 minutes (per server instance), 16 KB max body, same-origin CORS.

### What changed in the game after adding the AI
- Rivals now adapt between races to keep you finishing 2nd-4th, with a one-line reason on the results screen.
- The challenge for the next race targets your weak spot (shown as "AI CHALLENGE" in the HUD), worth +300.
- The results screen has an AI Coach panel naming the corners where you lost time.
- Every race logs an anonymous play session (`/api/log`) for the usage milestone.

## 3. How it was tested
See `docs/TESTING.md`. `web/test/api-test.mjs` runs five sample races (great race, bad race, many wall hits,
no drifts, first-ever race) and checks the reply is valid and in range, that retrieval picks the right corner notes,
that bad input gets a 400, and that a wrong API key falls back cleanly. `LIVE=<site> npm test` runs the same races
against the deployed API.
