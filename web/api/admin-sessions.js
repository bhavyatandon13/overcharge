// GET /api/admin-sessions with header "x-admin-password": lists recent play sessions and simple counts.
// The password lives in the ADMIN_PASSWORD environment variable on Vercel (never in the code).

import crypto from "node:crypto";
import { listSessions, listFeedback } from "./_lib/store.js";
import { rateLimited } from "./_lib/http.js";

function passwordOk(given) {
  const real = process.env.ADMIN_PASSWORD || "";
  if (!real || !given) return false;
  const a = crypto.createHash("sha256").update(String(given)).digest();
  const b = crypto.createHash("sha256").update(real).digest();
  return crypto.timingSafeEqual(a, b);
}

export default async function handler(req, res) {
  if (req.method !== "GET") return res.status(405).json({ error: "method_not_allowed" });
  if (rateLimited(req, res, 20)) return;
  if (!passwordOk(req.headers["x-admin-password"])) return res.status(401).json({ error: "wrong_password" });
  res.setHeader("Cache-Control", "no-store");
  try {
    const { configured, rows } = await listSessions(200);
    const raw = await listFeedback(200);
    // Proof that feedback is real: link each response to the races its player actually finished (same anonymous id).
    const racesBy = rows.reduce((m, r) => ((m[r.session_id] = (m[r.session_id] || 0) + 1), m), {});
    const feedback = raw.map((f) => ({ ...f, races_played: f.session_id ? racesBy[f.session_id] || 0 : 0, verified_player: Boolean(f.session_id && racesBy[f.session_id]) }));
    const count = (k) => rows.reduce((m, r) => ((m[r[k]] = (m[r[k]] || 0) + 1), m), {});
    return res.status(200).json({
      configured,
      totals: { sessions: rows.length, players: new Set(rows.map((r) => r.session_id)).size, byDevice: count("device"), byResult: count("result"), byAiSource: count("ai_source") },
      rows,
      feedback,
      feedbackSummary: { verified: feedback.filter((f) => f.verified_player).length, count: feedback.length, averageRating: feedback.length ? Math.round(feedback.reduce((s, f) => s + f.rating, 0) / feedback.length * 10) / 10 : null },
    });
  } catch (e) {
    return res.status(500).json({ error: "store_unavailable" });
  }
}
