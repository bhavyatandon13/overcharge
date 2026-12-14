// Small request guards shared by the API endpoints: same-origin CORS, body size limit, per-IP rate limit.

const hits = new Map(); // ip -> timestamps. Per server instance: a basic guard, not a global quota.

export function clientIp(req) {
  return String(req.headers["x-forwarded-for"] || req.socket?.remoteAddress || "unknown").split(",")[0].trim();
}

/** Only the game's own site may call the API from a browser. Returns false (and responds) if blocked. */
export function sameOrigin(req, res) {
  const origin = req.headers.origin;
  const host = req.headers["x-forwarded-host"] || req.headers.host;
  if (origin && host && origin !== `https://${host}` && origin !== `http://${host}`) {
    res.status(403).json({ error: "origin_not_allowed" });
    return false;
  }
  if (origin) res.setHeader("Access-Control-Allow-Origin", origin);
  res.setHeader("Vary", "Origin");
  if (req.method === "OPTIONS") {
    res.setHeader("Access-Control-Allow-Methods", "POST, OPTIONS");
    res.setHeader("Access-Control-Allow-Headers", "Content-Type");
    res.status(204).end();
    return false;
  }
  return true;
}

export function rateLimited(req, res, max = 30, windowMs = 10 * 60 * 1000) {
  const ip = clientIp(req), now = Date.now();
  const list = (hits.get(ip) || []).filter((t) => now - t < windowMs);
  if (list.length >= max) {
    res.setHeader("Retry-After", String(Math.ceil(windowMs / 1000)));
    res.status(429).json({ error: "rate_limited" });
    return true;
  }
  list.push(now); hits.set(ip, list);
  if (hits.size > 5000) hits.clear(); // keep memory bounded
  return false;
}

export function tooBig(req, res, maxBytes) {
  const len = Number(req.headers["content-length"] || 0) || Buffer.byteLength(JSON.stringify(req.body ?? {}));
  if (len > maxBytes) { res.status(413).json({ error: "too_large" }); return true; }
  return false;
}
