// The three Claude features, each with its own fallback so the game never breaks:
//   1. AI Race Engineer   (claude-haiku-5-5)  -> next race's rival settings
//   2. Challenge Generator (claude-haiku-5-5) -> one machine-checkable challenge
//   3. AI Coach with RAG   (claude-sonnet-5-5) -> 3 tips based only on retrieved notes
// All three run in parallel inside an 8-second budget. Every number Claude returns is clamped to its range.

import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import Anthropic from "@anthropic-ai/sdk";
import { zodOutputFormat } from "@anthropic-ai/sdk/helpers/zod";
import { EngineerOut, ChallengeOut, CoachOut, ChallengeTypes } from "./schemas.js";
import { buildQuery, retrieve } from "./retrieval.js";

export const MODELS = { engineer: "claude-haiku-5-5", challenge: "claude-haiku-5-5", coach: "claude-sonnet-5-5" };
const TIMEOUT_MS = 7500; // leaves headroom inside the 8 s budget

const PROMPT_DIR = fileURLToPath(new URL("../prompts/", import.meta.url));
const prompt = (name) => fs.readFileSync(path.join(PROMPT_DIR, name + ".md"), "utf8");

const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, Number.isFinite(v) ? v : lo));
const round = (v, d = 2) => Math.round(v * 10 ** d) / 10 ** d;
const words = (s, n) => String(s).trim().split(/\s+/).slice(0, n).join(" ");

let client = null;
function getClient() {
  if (!process.env.ANTHROPIC_API_KEY) return null;
  // No automatic retries: a retry would blow the 8 s budget. A failed call just uses the fallback.
  client ??= new Anthropic({ maxRetries: 0, timeout: TIMEOUT_MS });
  return client;
}

/** One structured-output call. Throws on refusal, bad JSON or schema mismatch (the caller falls back). */
async function callJson({ model, system, data, schema, effort, serverFallback }) {
  const c = getClient();
  if (!c) throw new Error("no_api_key");
  const params = {
    model,
    max_tokens: 2000,
    system,
    messages: [{ role: "user", content: JSON.stringify(data) }],
    output_config: { effort, format: zodOutputFormat(schema) },
  };
  // Sonnet 5.5: if a safety classifier declines, the API re-runs the request on a fallback model in the same call.
  const resp = serverFallback
    ? await c.beta.messages.create({ ...params, betas: ["server-side-fallback-2026-07-01"], fallbacks: "default" })
    : await c.messages.create(params);
  if (resp.stop_reason === "refusal") throw new Error("refusal");
  const text = resp.content.filter((b) => b.type === "text").map((b) => b.text).join("");
  const parsed = schema.safeParse(JSON.parse(text));
  if (!parsed.success) throw new Error("schema_mismatch");
  return { data: parsed.data, model: resp.model };
}

// ------------------------------------------------------------------ 1. Engineer
export function clampEngineer(e) {
  return {
    rivalSpeed: round(clamp(e.rivalSpeed, 0.8, 1.05)),
    aggression: round(clamp(e.aggression, 0, 1)),
    itemOdds: ["low", "normal", "high"].includes(e.itemOdds) ? e.itemOdds : "normal",
    reactionDelay: round(clamp(e.reactionDelay, 0.05, 0.4)),
    reason: words(e.reason || "", 25).slice(0, 160),
  };
}

export function fallbackEngineer(s) {
  const d = s.difficulty;
  const step = s.finishPosition === 1 ? 0.03 : s.finishPosition >= 5 ? -0.04 : 0;
  return clampEngineer({
    rivalSpeed: d.rivalSpeed + step,
    aggression: d.aggression + (step > 0 ? 0.1 : step < 0 ? -0.1 : 0),
    itemOdds: d.itemOdds,
    reactionDelay: d.reactionDelay - step,
    reason: step > 0 ? "You won, so the rivals are a little faster." : step < 0 ? "Tough race, so the rivals ease off a little." : "Close race, so the rivals stay the same.",
  });
}

// ----------------------------------------------------------------- 2. Challenge
export function clampChallenge(c, s) {
  const type = ChallengeTypes.includes(c.type) ? c.type : "overtakes_at_least";
  let target = Number(c.target), lap = 0;
  switch (type) {
    case "no_wall_hits_lap": target = 0; lap = Math.round(clamp(c.lap, 1, 3)); break;
    case "finish_position_at_least": target = Math.round(clamp(target, 1, 5)); break;
    case "overtakes_at_least": target = Math.round(clamp(target, 1, 8)); break;
    case "drift_boosts_at_least": target = Math.round(clamp(target, 1, 8)); break;
    case "item_hits_at_least": target = Math.round(clamp(target, 1, 4)); break;
    case "lap_time_under": {
      // Fair: between 1% and 8% faster than the player's best lap (or a sensible default on a first race).
      const best = s.bestLap > 20 ? s.bestLap : 55;
      target = round(clamp(target, best * 0.92, best * 0.99), 1);
      break;
    }
  }
  const text = words(c.text || "", 12).slice(0, 80) || defaultText(type, target, lap);
  return { text, type, target, lap };
}

function defaultText(type, target, lap) {
  switch (type) {
    case "no_wall_hits_lap": return `Drive lap ${lap} without touching a wall`;
    case "finish_position_at_least": return `Finish ${target === 1 ? "1st" : "in the top " + target}`;
    case "overtakes_at_least": return `Overtake ${target} rivals`;
    case "drift_boosts_at_least": return `Land ${target} drift boosts`;
    case "item_hits_at_least": return `Hit ${target} rival${target > 1 ? "s" : ""} with a power-up`;
    default: return `Set a lap under ${target.toFixed(1)} s`;
  }
}

export function fallbackChallenge(s) {
  if (s.wallHits >= 3) return clampChallenge({ type: "no_wall_hits_lap", lap: 2, target: 0, text: "" }, s);
  if (s.driftBoosts < 2) return clampChallenge({ type: "drift_boosts_at_least", target: Math.max(2, s.driftBoosts + 1), text: "" }, s);
  if (s.itemsPickedUp > 0 && s.itemHits === 0) return clampChallenge({ type: "item_hits_at_least", target: 1, text: "" }, s);
  return clampChallenge({ type: "overtakes_at_least", target: Math.min(5, s.overtakes + 2), text: "" }, s);
}

// --------------------------------------------------------------------- 3. Coach
export function clampCoach(c, retrieved, s) {
  const allowed = new Set(retrieved.map((r) => r.id));
  const tips = (c.tips || []).slice(0, 3).map((t) => {
    // Claude may write "C4" or "Corner 4: Neon Chicane"; either way the number must be a real corner from the race.
    const m = /c(?:orner)?\s*(\d{1,2})/i.exec(t.corner || "");
    const real = m ? s.corners.find((x) => x.id === "C" + Number(m[1])) : null;
    return { text: words(t.text, 25), corner: real ? real.id : "", secondsLost: real ? round(real.timeLost, 1) : 0 };
  }).filter((t) => t.text.length > 0);
  const used = (c.usedChunkIds || []).filter((id) => allowed.has(id));
  return { tips, usedChunkIds: used.length ? used : retrieved.slice(0, 3).map((r) => r.id) };
}

/** No Claude: build tips straight from the retrieved notes (still retrieval-based, just not written by Claude). */
export function fallbackCoach(retrieved, worst) {
  const tips = [];
  for (const c of worst) {
    const note = retrieved.find((r) => r.corner === c.id);
    if (!note) continue;
    const prefix = `${note.title.split(":")[0]}: you lost ${c.timeLost.toFixed(1)} s.`;
    tips.push({ text: prefix + " " + fitSentence(note.text, 25 - prefix.split(" ").length, 1), corner: c.id, secondsLost: round(c.timeLost, 1) });
  }
  for (const r of retrieved) {
    if (tips.length >= 3) break;
    if (r.corner) continue;
    tips.push({ text: fitSentence(r.text, 25, 0), corner: "", secondsLost: 0 });
  }
  return { tips: tips.slice(0, 3), usedChunkIds: retrieved.slice(0, 3).map((r) => r.id) };
}

/** The first whole sentence (from index 'from' on) that fits in maxWords; otherwise a shortened one ending in "...". */
function fitSentence(text, maxWords, from) {
  const sentences = text.split(/(?<=\.)\s+/);
  for (const s of sentences.slice(from).concat(sentences.slice(0, from)))
    if (s.split(/\s+/).length <= maxWords) return s;
  return words(sentences[from] || sentences[0], Math.max(4, maxWords - 1)).replace(/[,:;]$/, "") + "...";
}

// ------------------------------------------------------------------ orchestrate
/** Runs all three features for one race summary. Each part reports its own source ("claude" or "fallback"). */
export async function raceAi(s) {
  const query = buildQuery(s);
  const retrieved = retrieve(query, 5);
  const notes = retrieved.map((r) => ({ id: r.id, title: r.title, text: r.text }));
  const raceData = {
    track: "Neon City", car: s.car, finishPosition: s.finishPosition, of: 6, totalTime: s.totalTime, bestLap: s.bestLap,
    lapTimes: s.lapTimes, cornerTimeLost: s.corners.map((c) => ({ corner: c.id, secondsLost: round(c.timeLost, 2) })),
    wallHits: s.wallHits, itemsPickedUp: s.itemsPickedUp, itemsUsed: s.itemsUsed, itemHits: s.itemHits,
    driftBoosts: s.driftBoosts, overtakes: s.overtakes, livesLeft: s.livesLeft, challengeDone: s.challengeDone,
  };

  const [eng, chal, coach] = await Promise.allSettled([
    callJson({ model: MODELS.engineer, system: prompt("engineer"), schema: EngineerOut, effort: "low",
      data: { lastRace: raceData, recentRaces: s.history, currentSettings: s.difficulty } }),
    callJson({ model: MODELS.challenge, system: prompt("challenge"), schema: ChallengeOut, effort: "low",
      data: { lastRace: raceData, recentRaces: s.history } }),
    callJson({ model: MODELS.coach, system: prompt("coach"), schema: CoachOut, effort: "low", serverFallback: true,
      data: { raceData, biggestLosses: query.worstCorners.map((c) => ({ corner: c.id, secondsLost: round(c.timeLost, 2) })), retrievedNotes: notes, recentRaces: s.history } }),
  ]);

  const errors = [];
  const part = (res, name, clampFn, fallbackFn) => {
    if (res.status === "fulfilled") {
      try { return { ...clampFn(res.value.data), source: "claude", model: res.value.model }; }
      catch (e) { errors.push(`${name}:clamp`); }
    } else errors.push(`${name}:${errName(res.reason)}`);
    return { ...fallbackFn(), source: "fallback" };
  };

  const engineer = part(eng, "engineer", clampEngineer, () => fallbackEngineer(s));
  const challenge = part(chal, "challenge", (d) => clampChallenge(d, s), () => fallbackChallenge(s));
  const coachOut = part(coach, "coach", (d) => clampCoach(d, retrieved, s), () => fallbackCoach(retrieved, query.worstCorners));
  coachOut.basedOn = coachOut.usedChunkIds.map((id) => retrieved.find((r) => r.id === id)?.title).filter(Boolean);

  const sources = [engineer.source, challenge.source, coachOut.source];
  return {
    source: sources.every((x) => x === "claude") ? "claude" : sources.every((x) => x === "fallback") ? "fallback" : "partial",
    engineer, challenge, coach: coachOut,
    retrieval: { tags: query.tags, chunks: retrieved.map((r) => ({ id: r.id, score: r.score })) },
    errors,
  };
}

function errName(e) {
  if (!e) return "unknown";
  if (e instanceof Anthropic.AuthenticationError) return "auth";
  if (e instanceof Anthropic.RateLimitError) return "rate_limited";
  if (e instanceof Anthropic.BadRequestError) return "bad_request";
  if (e instanceof Anthropic.APIConnectionTimeoutError) return "timeout";
  if (e instanceof Anthropic.APIError) return "api_" + (e.status ?? "error");
  return String(e.message || e).slice(0, 40);
}
