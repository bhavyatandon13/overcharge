// Tiny health-check endpoint. Used in Phase 1 to prove Vercel serverless
// functions are deployed and reachable before we add the Claude features.
module.exports = (req, res) => {
  res.status(200).json({ ok: true, game: "Overcharge", time: new Date().toISOString() });
};
