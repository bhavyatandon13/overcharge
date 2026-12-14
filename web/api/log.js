// POST /api/log : records one anonymous play session (no names, no emails, no IP stored).
// Body: { sessionId, device, track, car, result, position, duration, aiSource, errors }

import { z } from "zod";
import { saveSession } from "./_lib/store.js";
import { sameOrigin, rateLimited, tooBig } from "./_lib/http.js";

const Session = z.object({
  sessionId: z.string().regex(/^[a-zA-Z0-9-]{8,64}$/),
  device: z.enum(["phone", "tablet", "desktop"]),
  track: z.enum(["neon_city"]),
  car: z.enum(["SPARK", "BRICK", "VIPER"]),
  result: z.enum(["win", "lost_life", "game_over", "quit"]),
  position: z.number().int().min(1).max(6),
  duration: z.number().min(0).max(3600),
  aiSource: z.enum(["claude", "partial", "fallback", "offline", "none"]),
  errors: z.number().int().min(0).max(1000),
});

export default async function handler(req, res) {
  if (!sameOrigin(req, res)) return;
  if (req.method !== "POST") return res.status(405).json({ error: "method_not_allowed" });
  if (tooBig(req, res, 2048)) return;
  if (rateLimited(req, res, 60)) return;
  const p = Session.safeParse(req.body);
  if (!p.success) return res.status(400).json({ error: "invalid_session" });
  const s = p.data;
  try {
    const r = await saveSession({
      session_id: s.sessionId, device: s.device, track: s.track, car: s.car, result: s.result,
      position: s.position, duration: Math.round(s.duration * 10) / 10, ai_source: s.aiSource, errors: s.errors,
    });
    return res.status(200).json({ ok: true, stored: r.stored });
  } catch (e) {
    console.error("[log] store failed", e.message);
    return res.status(200).json({ ok: false }); // never break the game over logging
  }
}
