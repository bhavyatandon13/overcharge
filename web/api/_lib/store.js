// Where anonymous play sessions are stored. Uses Supabase (Postgres) through its REST API when
// SUPABASE_URL and SUPABASE_SERVICE_ROLE_KEY are set on Vercel; otherwise sessions are only written to the
// Vercel function logs (so nothing breaks before the database is connected).

const url = () => process.env.SUPABASE_URL;
const key = () => process.env.SUPABASE_SERVICE_ROLE_KEY;
export const storeConfigured = () => Boolean(url() && key());

const headers = () => ({ apikey: key(), Authorization: `Bearer ${key()}`, "Content-Type": "application/json" });

export async function saveSession(row) {
  if (!storeConfigured()) {
    console.log("[play_session]", JSON.stringify(row));
    return { stored: false };
  }
  const r = await fetch(`${url()}/rest/v1/play_sessions`, { method: "POST", headers: { ...headers(), Prefer: "return=minimal" }, body: JSON.stringify(row) });
  if (!r.ok) throw new Error("store_" + r.status);
  return { stored: true };
}

export async function listSessions(limit = 200) {
  if (!storeConfigured()) return { configured: false, rows: [] };
  const r = await fetch(`${url()}/rest/v1/play_sessions?select=*&order=created_at.desc&limit=${limit}`, { headers: headers() });
  if (!r.ok) throw new Error("store_" + r.status);
  return { configured: true, rows: await r.json() };
}

export async function saveFeedback(row) {
  if (!storeConfigured()) {
    console.log("[feedback]", JSON.stringify(row));
    return { stored: false };
  }
  const r = await fetch(`${url()}/rest/v1/feedback`, { method: "POST", headers: { ...headers(), Prefer: "return=minimal" }, body: JSON.stringify(row) });
  if (!r.ok) throw new Error("store_" + r.status);
  return { stored: true };
}

export async function listFeedback(limit = 200) {
  if (!storeConfigured()) return [];
  const r = await fetch(`${url()}/rest/v1/feedback?select=*&order=created_at.desc&limit=${limit}`, { headers: headers() });
  if (!r.ok) throw new Error("store_" + r.status);
  return r.json();
}
