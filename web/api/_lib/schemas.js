// Shapes of everything that crosses the network, checked with zod.
// Input from the game is validated strictly; output from Claude is parsed, then every number is clamped.

import { z } from "zod";

const num = (min, max) => z.number().finite().min(min).max(max);
const int = (min, max) => z.number().int().min(min).max(max);

export const ChallengeTypes = ["no_wall_hits_lap", "finish_position_at_least", "overtakes_at_least", "drift_boosts_at_least", "item_hits_at_least", "lap_time_under"];

const PastRace = z.object({
  track: z.enum(["neon_city"]),
  finishPosition: int(1, 6),
  totalTime: num(0, 1200),
  bestLap: num(0, 600),
  wallHits: int(0, 500),
  driftBoosts: int(0, 200),
  itemHits: int(0, 100),
  overtakes: int(0, 200),
});

/** The race summary the game sends when a race ends. */
export const RaceSummary = z.object({
  track: z.enum(["neon_city"]),
  car: z.enum(["SPARK", "BRICK", "VIPER"]),
  finishPosition: int(1, 6),
  totalTime: num(0, 1200),
  bestLap: num(0, 600),
  lapTimes: z.array(num(0, 600)).max(5),
  corners: z.array(z.object({
    id: z.string().regex(/^C\d{1,2}$/),
    timeLost: num(0, 60),
    playerTime: num(0, 120),
    bestRivalTime: num(0, 120),
  })).max(12),
  wallHits: int(0, 500),
  itemsPickedUp: int(0, 100),
  itemsUsed: int(0, 100),
  itemHits: int(0, 100),
  driftBoosts: int(0, 200),
  overtakes: int(0, 200),
  livesLeft: int(0, 3),
  challengeDone: z.boolean(),
  difficulty: z.object({
    rivalSpeed: num(0.5, 1.5),
    aggression: num(0, 1),
    itemOdds: z.enum(["low", "normal", "high"]),
    reactionDelay: num(0, 1),
  }),
  history: z.array(PastRace).max(5),
});

// ---- What Claude must return (structured outputs). Ranges are enforced by clamping afterwards. ----
export const EngineerOut = z.object({
  rivalSpeed: z.number(),
  aggression: z.number(),
  itemOdds: z.enum(["low", "normal", "high"]),
  reactionDelay: z.number(),
  reason: z.string(),
});

export const ChallengeOut = z.object({
  text: z.string(),
  type: z.enum(ChallengeTypes),
  target: z.number(),
  lap: z.number(),
});

export const CoachOut = z.object({
  tips: z.array(z.object({ text: z.string(), corner: z.string(), secondsLost: z.number() })),
  usedChunkIds: z.array(z.string()),
});
