// GET /api/health : proves the functions are deployed and shows which services are configured
// (never the secret values themselves).
export default function handler(req, res) {
  res.status(200).json({
    ok: true,
    game: "Overcharge",
    time: new Date().toISOString(),
    claudeConfigured: Boolean(process.env.ANTHROPIC_API_KEY),
    storeConfigured: Boolean(process.env.SUPABASE_URL && process.env.SUPABASE_SERVICE_ROLE_KEY),
    adminConfigured: Boolean(process.env.ADMIN_PASSWORD),
  });
}
