// RAG retrieval for the AI Coach: a small BM25 search over the knowledge base notes, written in plain JS
// (no vector database needed for a few dozen notes). The query comes from the race data: the 3 corners where
// the player lost the most time, plus "problem tags" such as wall_hits or few_drifts.

import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

// Resolve next to this file (works locally and on Vercel, where files live under /var/task/web/...).
const KB_DIR = fileURLToPath(new URL("../kb/", import.meta.url));
const STOP = new Set(["the", "a", "an", "and", "or", "to", "of", "in", "on", "at", "is", "it", "you", "your", "for", "with", "this", "that", "as", "by", "be", "are", "from", "so", "if", "than", "then", "after", "before", "into", "out", "up", "m", "s"]);

let cache = null;

export function loadKb() {
  if (cache) return cache;
  const docs = [];
  for (const f of fs.readdirSync(KB_DIR).filter((f) => f.endsWith(".json")).sort()) {
    for (const d of JSON.parse(fs.readFileSync(path.join(KB_DIR, f), "utf8"))) docs.push(d);
  }
  // Tags count three times so a tag match outweighs a passing mention in the text.
  const tokenized = docs.map((d) => tokenize([d.title, ...d.tags, ...d.tags, ...d.tags, d.text].join(" ")));
  const df = new Map();
  for (const toks of tokenized) for (const t of new Set(toks)) df.set(t, (df.get(t) || 0) + 1);
  const avgLen = tokenized.reduce((s, t) => s + t.length, 0) / Math.max(1, tokenized.length);
  cache = { docs, tokenized, df, avgLen };
  return cache;
}

export function tokenize(text) {
  return String(text).toLowerCase().split(/[^a-z0-9_]+/).filter((t) => t && !STOP.has(t));
}

/** Build the search query from a validated race summary. Returns { terms, tags, worstCorners }. */
export function buildQuery(s) {
  const worstCorners = [...s.corners].filter((c) => c.timeLost >= 0.05).sort((a, b) => b.timeLost - a.timeLost).slice(0, 3);
  const tags = new Set(["neon_city", s.car.toLowerCase()]);
  for (const c of worstCorners) tags.add(c.id.toLowerCase());
  if (s.wallHits >= 3) tags.add("wall_hits");
  if (s.driftBoosts < 2) tags.add("few_drifts");
  if (s.itemsPickedUp > 0 && s.itemsUsed < s.itemsPickedUp * 0.5) tags.add("items_unused");
  if (s.itemHits === 0) tags.add("item_hits");
  if (s.finishPosition > 3) tags.add("overtake");
  if (s.history.length === 0) tags.add("first_race");
  const terms = [...tags, ...(worstCorners.length ? ["corner"] : [])];
  return { terms, tags: [...tags], worstCorners };
}

/** BM25 (k1 = 1.2, b = 0.75) plus a bonus for each exact tag match. Returns the top k notes. */
export function retrieve(query, k = 5) {
  const { docs, tokenized, df, avgLen } = loadKb();
  const N = docs.length, k1 = 1.2, b = 0.75;
  const qTerms = query.terms.flatMap(tokenize);
  const scored = docs.map((doc, i) => {
    const toks = tokenized[i];
    const tf = new Map();
    for (const t of toks) tf.set(t, (tf.get(t) || 0) + 1);
    let score = 0;
    for (const q of new Set(qTerms)) {
      const f = tf.get(q) || 0;
      if (!f) continue;
      const idf = Math.log(1 + (N - (df.get(q) || 0) + 0.5) / ((df.get(q) || 0) + 0.5));
      score += idf * (f * (k1 + 1)) / (f + k1 * (1 - b + b * toks.length / avgLen));
    }
    const docTags = new Set(doc.tags.map((t) => t.toLowerCase()));
    for (const t of query.tags) if (docTags.has(t)) score += t.startsWith("c") && /^c\d+$/.test(t) ? 4 : 1.5; // corner notes matter most
    return { doc, score };
  });
  return scored.filter((s) => s.score > 0).sort((a, b) => b.score - a.score).slice(0, k)
    .map((s) => ({ id: s.doc.id, title: s.doc.title, corner: s.doc.corner || "", text: s.doc.text, score: Math.round(s.score * 100) / 100 }));
}
