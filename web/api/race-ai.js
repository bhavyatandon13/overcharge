// POST /api/race-ai
// Body: the race summary from the game (see _lib/schemas.js RaceSummary).
// Reply: { source, engineer, challenge, coach, retrieval, errors }. Always 200 with fallbacks if Claude fails,
// so the game never breaks; 400 only for malformed input. The Claude key lives in ANTHROPIC_API_KEY on Vercel.

import { RaceSummary } from "./_lib/schemas.js";
import { raceAi, fallbackEngineer, fallbackChallenge, fallbackCoach } from "./_lib/ai.js";
import { buildQuery, retrieve } from "./_lib/retrieval.js";
import { sameOrigin, rateLimited, tooBig } from "./_lib/http.js";

export default async function handler(req, res) {
  if (!sameOrigin(req, res)) return;
  if (req.method !== "POST") return res.status(405).json({ error: "method_not_allowed" });
  if (tooBig(req, res, 16 * 1024)) return;
  if (rateLimited(req, res)) return;

  const parsed = RaceSummary.safeParse(req.body);
  if (!parsed.success) {
    return res.status(400).json({ error: "invalid_summary", issues: parsed.error.issues.slice(0, 5).map((i) => i.path.join(".") + ": " + i.message) });
  }
  const s = parsed.data;

  // Hard 8-second budget for the whole request; whatever is not back by then uses its fallback.
  const budget = new Promise((resolve) => setTimeout(() => resolve(null), 8000));
  let out;
  try {
    out = await Promise.race([raceAi(s), budget]);
  } catch (e) {
    out = null;
  }
  if (!out) {
    const q = buildQuery(s), retrieved = retrieve(q, 5);
    const coach = { ...fallbackCoach(retrieved, q.worstCorners), source: "fallback" };
    coach.basedOn = coach.usedChunkIds.map((id) => retrieved.find((r) => r.id === id)?.title).filter(Boolean);
    out = {
      source: "fallback",
      engineer: { ...fallbackEngineer(s), source: "fallback" },
      challenge: { ...fallbackChallenge(s), source: "fallback" },
      coach,
      retrieval: { tags: q.tags, chunks: retrieved.map((r) => ({ id: r.id, score: r.score })) },
      errors: ["budget_timeout"],
    };
  }
  res.setHeader("Cache-Control", "no-store");
  return res.status(200).json(out);
}
