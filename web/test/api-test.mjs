// API tests for /api/race-ai (run: npm test, from /web).
//  - 5 sample race summaries: a great race, a bad race, many wall hits, no drifts, a first-ever race.
//  - every reply must be valid and every number in range, whether it came from Claude or the fallback.
//  - malformed input must be rejected with 400.
//  - with a deliberately wrong API key, every feature must fall back cleanly ("wrong key" test).
//  - LIVE=https://overcharge-seven.vercel.app npm test  -> runs the same 5 races against the deployed API.

import handler from "../api/race-ai.js";
import { ChallengeTypes } from "../api/_lib/schemas.js";
import { buildQuery, retrieve } from "../api/_lib/retrieval.js";

const LIVE = process.env.LIVE;
let failures = 0, checks = 0;
const ok = (cond, msg) => { checks++; if (!cond) { failures++; console.log("  FAIL: " + msg); } };

const corners = (lost) => lost.map((t, i) => ({ id: "C" + (i + 1), timeLost: t, playerTime: 4 + t, bestRivalTime: 4 }));
const base = {
  track: "neon_city", car: "SPARK", finishPosition: 3, totalTime: 140, bestLap: 46, lapTimes: [48, 46, 46],
  corners: corners([0.2, 0.6, 0.1, 0.9, 0.3, 0.4]), wallHits: 2, itemsPickedUp: 4, itemsUsed: 3, itemHits: 1,
  driftBoosts: 4, overtakes: 3, livesLeft: 3, challengeDone: false,
  difficulty: { rivalSpeed: 0.88, aggression: 0.4, itemOdds: "normal", reactionDelay: 0.2 },
  history: [{ track: "neon_city", finishPosition: 4, totalTime: 150, bestLap: 48, wallHits: 4, driftBoosts: 2, itemHits: 0, overtakes: 2 }],
};
const SAMPLES = {
  great_race: { ...base, finishPosition: 1, totalTime: 121, bestLap: 39.5, lapTimes: [41, 40, 39.5], corners: corners([0, 0.1, 0, 0.05, 0, 0.1]), wallHits: 0, driftBoosts: 9, overtakes: 6, itemHits: 3 },
  bad_race: { ...base, finishPosition: 6, totalTime: 175, bestLap: 55, lapTimes: [62, 58, 55], corners: corners([1.2, 2.5, 0.8, 3.1, 1.9, 2.2]), wallHits: 9, driftBoosts: 0, overtakes: 0, itemHits: 0, livesLeft: 2 },
  many_wall_hits: { ...base, finishPosition: 4, wallHits: 14, corners: corners([0.3, 0.4, 1.4, 2.0, 1.7, 0.5]) },
  no_drifts: { ...base, finishPosition: 3, driftBoosts: 0, corners: corners([0.1, 1.8, 0.2, 0.4, 0.3, 2.1]) },
  first_race: { ...base, finishPosition: 5, history: [], lapTimes: [55, 51, 50], bestLap: 50 },
};

function mockRes() {
  return {
    statusCode: 200, headers: {}, body: null,
    setHeader(k, v) { this.headers[k.toLowerCase()] = v; },
    status(c) { this.statusCode = c; return this; },
    json(b) { this.body = b; return this; },
    end() { return this; },
  };
}

async function call(body) {
  if (LIVE) {
    const r = await fetch(LIVE + "/api/race-ai", { method: "POST", headers: { "Content-Type": "application/json", Origin: LIVE }, body: JSON.stringify(body) });
    return { statusCode: r.status, body: await r.json() };
  }
  const res = mockRes();
  await handler({ method: "POST", headers: { host: "localhost" }, body, socket: { remoteAddress: "127.0.0.1" } }, res);
  return res;
}

function checkReply(name, r, s) {
  ok(r.statusCode === 200, `${name}: status ${r.statusCode}`);
  const b = r.body || {};
  ok(["claude", "partial", "fallback"].includes(b.source), `${name}: source ${b.source}`);
  const e = b.engineer || {};
  ok(e.rivalSpeed >= 0.8 && e.rivalSpeed <= 1.05, `${name}: rivalSpeed ${e.rivalSpeed}`);
  ok(e.aggression >= 0 && e.aggression <= 1, `${name}: aggression ${e.aggression}`);
  ok(["low", "normal", "high"].includes(e.itemOdds), `${name}: itemOdds ${e.itemOdds}`);
  ok(e.reactionDelay >= 0.05 && e.reactionDelay <= 0.4, `${name}: reactionDelay ${e.reactionDelay}`);
  ok(typeof e.reason === "string" && e.reason.length > 0, `${name}: engineer reason`);
  const c = b.challenge || {};
  ok(ChallengeTypes.includes(c.type), `${name}: challenge type ${c.type}`);
  ok(typeof c.text === "string" && c.text.length > 0 && c.text.split(/\s+/).length <= 12, `${name}: challenge text "${c.text}"`);
  if (c.type === "lap_time_under") ok(c.target < s.bestLap && c.target > s.bestLap * 0.9, `${name}: lap target ${c.target} vs best ${s.bestLap}`);
  if (c.type === "no_wall_hits_lap") ok(c.lap >= 1 && c.lap <= 3, `${name}: lap ${c.lap}`);
  const k = b.coach || {};
  ok(Array.isArray(k.tips) && k.tips.length >= 1 && k.tips.length <= 3, `${name}: ${k.tips?.length} tips`);
  for (const t of k.tips || []) ok(t.text.split(/\s+/).length <= 25, `${name}: tip too long "${t.text}"`);
  ok(Array.isArray(k.basedOn) && k.basedOn.length > 0, `${name}: basedOn`);
  return b;
}

console.log(LIVE ? `LIVE tests against ${LIVE}` : `Local tests (ANTHROPIC_API_KEY ${process.env.ANTHROPIC_API_KEY ? "set" : "not set: expecting fallbacks"})`);

// 1. Retrieval picks the right corner notes.
{
  const q = buildQuery(SAMPLES.many_wall_hits);
  const hits = retrieve(q, 5).map((h) => h.id);
  ok(q.tags.includes("wall_hits"), "retrieval: wall_hits tag from 14 wall hits");
  ok(hits.includes("nc_c4") && hits.includes("nc_c5"), "retrieval: worst corners C4 and C5 retrieved: " + hits.join(","));
  const q2 = buildQuery(SAMPLES.no_drifts);
  ok(retrieve(q2, 5).some((h) => h.id === "tip_drift"), "retrieval: drift tip for a race with no drifts");
  console.log("retrieval for many_wall_hits:", hits.join(", "));
}

// 2. The five sample races.
for (const [name, s] of Object.entries(SAMPLES)) {
  const t0 = Date.now();
  const r = await call(s);
  const b = checkReply(name, r, s);
  console.log(`${name.padEnd(15)} ${String(Date.now() - t0).padStart(5)} ms  source=${b.source}  speed=${b.engineer?.rivalSpeed}  challenge="${b.challenge?.text}"  tips=${b.coach?.tips?.length}  errors=${(b.errors || []).join("|") || "-"}`);
  if (name === "bad_race") for (const t of b.coach?.tips || []) console.log("    tip: " + t.text);
}

// 3. Malformed input is rejected.
{
  const r = await call({ ...base, finishPosition: 9, car: "TANK" });
  ok(r.statusCode === 400, "invalid summary rejected with 400 (got " + r.statusCode + ")");
}

// 4. Wrong API key -> clean fallback (local only).
if (!LIVE) {
  const saved = process.env.ANTHROPIC_API_KEY;
  process.env.ANTHROPIC_API_KEY = "sk-ant-wrong-key-for-testing";
  const mod = await import("../api/_lib/ai.js?wrongkey");
  const out = await mod.raceAi(SAMPLES.bad_race);
  ok(out.source === "fallback", "wrong key: everything falls back (source " + out.source + ")");
  ok(out.engineer.rivalSpeed < 0.88, "wrong key: fallback engineer eases off after 6th place");
  console.log("wrong key errors:", out.errors.join(", "));
  if (saved === undefined) delete process.env.ANTHROPIC_API_KEY; else process.env.ANTHROPIC_API_KEY = saved;
}

console.log(`\n${checks - failures}/${checks} checks passed`);
process.exit(failures ? 1 : 0);
