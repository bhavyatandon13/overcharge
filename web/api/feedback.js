// POST /api/feedback : one player's feedback from the user-testing round (name optional).
// Body: { sessionId?, name?, device, rating 1-5, fun?, boring?, bugs?, wouldPlayAgain?, bestPosition? }

import { z } from "zod";
import { saveFeedback } from "./_lib/store.js";
import { sameOrigin, rateLimited, tooBig } from "./_lib/http.js";

const text = (n) => z.string().trim().max(n).optional().transform((v) => (v ? v : null));
const Feedback = z.object({
  sessionId: z.string().regex(/^[a-zA-Z0-9-]{8,64}$/).optional(),
  name: text(40),
  device: z.enum(["phone", "tablet", "desktop"]),
  rating: z.number().int().min(1).max(5),
  fun: text(500),
  boring: text(500),
  bugs: text(500),
  wouldPlayAgain: z.boolean().optional(),
  bestPosition: z.number().int().min(1).max(6).optional(),
});

export default async function handler(req, res) {
  if (!sameOrigin(req, res)) return;
  if (req.method !== "POST") return res.status(405).json({ error: "method_not_allowed" });
  if (tooBig(req, res, 4096)) return;
  if (rateLimited(req, res, 10)) return;
  const p = Feedback.safeParse(req.body);
  if (!p.success) return res.status(400).json({ error: "invalid_feedback" });
  const f = p.data;
  try {
    const r = await saveFeedback({
      session_id: f.sessionId ?? null, name: f.name, device: f.device, rating: f.rating,
      fun: f.fun, boring: f.boring, bugs: f.bugs, would_play_again: f.wouldPlayAgain ?? null, best_position: f.bestPosition ?? null,
    });
    return res.status(200).json({ ok: true, stored: r.stored });
  } catch (e) {
    console.error("[feedback] store failed", e.message);
    return res.status(500).json({ ok: false });
  }
}
