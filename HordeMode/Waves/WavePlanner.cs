using System;
using System.Collections.Generic;
using System.Linq;

namespace HordeMode.Waves
{
    public enum WaveKind
    {
        Normal,
        Elite,
        Champion,
        Boss,
    }

    /// <summary>One creature to spawn.</summary>
    public sealed class SpawnOrder
    {
        public HordeCreature Creature;

        /// <summary>Valheim creature level: 1 = 0 stars, 2 = 1 star, 3 = 2 stars, and so on.</summary>
        public int Level;

        public bool Champion;

        /// <summary>A boss leading a boss wave. Arrives with reduced health.</summary>
        public bool Boss;

        public int Stars => Level - 1;
    }

    /// <summary>Everything needed to run one wave, decided up front.</summary>
    public sealed class WavePlan
    {
        public int Wave;
        public WaveKind Kind;
        public int Tier;
        public int Players;
        public float Budget;
        public float Spent;
        public float StarChance;
        public List<SpawnOrder> Orders = new List<SpawnOrder>();
    }

    /// <summary>
    /// Plain tuning values. Built from the BepInEx config in game, or by hand in tools/WaveSim,
    /// so the planner has no dependency on Unity or Valheim.
    /// </summary>
    public sealed class WaveSettings
    {
        public float BaseBudget = 20f;
        public float BudgetGrowth = 1.15f;
        public float PerExtraPlayer = 0.5f;
        public int MaxSpawnsPerWave = 80;

        public float StarChancePerWave = 0.04f;
        public float MaxStarChance = 0.75f;
        public int MaxLevel = 3;
        public float LevelCostFactor = 0.75f;

        public int EliteWaveEvery = 5;
        public float EliteBudgetMultiplier = 1.25f;
        public float EliteStarBonus = 0.15f;

        public int ChampionWaveEvery = 10;
        public int ChampionBonusLevels = 1;

        public int BossWaveEvery = 15;
        public float BossBudgetShare = 0.4f;

        public int WavesPerTierUnlock = 10;
        public float TierFalloff = 0.45f;
    }

    /// <summary>
    /// Turns a wave number into a list of spawns. Pure and deterministic for a given Random seed.
    /// </summary>
    public static class WavePlanner
    {
        public static WaveKind KindFor(int wave, WaveSettings s)
        {
            if (s.BossWaveEvery > 0 && wave % s.BossWaveEvery == 0) return WaveKind.Boss;
            if (s.ChampionWaveEvery > 0 && wave % s.ChampionWaveEvery == 0) return WaveKind.Champion;
            if (s.EliteWaveEvery > 0 && wave % s.EliteWaveEvery == 0) return WaveKind.Elite;
            return WaveKind.Normal;
        }

        /// <summary>Highest creature tier allowed: the better of boss progress and (optionally) wave count.</summary>
        public static int TierFor(int wave, int bossTier, WaveSettings s)
        {
            int waveTier = s.WavesPerTierUnlock > 0 ? wave / s.WavesPerTierUnlock : 0;
            return Clamp(Math.Max(bossTier, waveTier), 0, CreatureCatalog.MaxTier);
        }

        public static float BudgetFor(int wave, int players, WaveKind kind, WaveSettings s)
        {
            float budget = s.BaseBudget * (float)Math.Pow(s.BudgetGrowth, Math.Max(0, wave - 1));
            budget *= 1f + s.PerExtraPlayer * Math.Max(0, players - 1);
            if (kind != WaveKind.Normal) budget *= s.EliteBudgetMultiplier;
            return budget;
        }

        public static float StarChanceFor(int wave, WaveKind kind, WaveSettings s)
        {
            float chance = Math.Min(s.MaxStarChance, s.StarChancePerWave * wave);
            if (kind != WaveKind.Normal) chance = Math.Min(0.95f, chance + s.EliteStarBonus);
            return Math.Max(0f, chance);
        }

        public static float CostOf(HordeCreature creature, int level, WaveSettings s)
        {
            return creature.Cost * (1f + s.LevelCostFactor * Math.Max(0, level - 1));
        }

        /// <param name="bosses">
        /// Bosses allowed to lead a boss wave (the caller filters out ones not yet beaten). Only
        /// bosses up to the wave's tier are used. Null or empty: boss waves get a champion instead.
        /// </param>
        public static WavePlan Plan(int wave, int players, int bossTier, IList<HordeCreature> roster, IList<HordeBoss> bosses,
            WaveSettings s, Random rng)
        {
            wave = Math.Max(1, wave);
            players = Math.Max(1, players);
            int maxLevel = Math.Max(1, s.MaxLevel);

            var plan = new WavePlan
            {
                Wave = wave,
                Players = players,
                Kind = KindFor(wave, s),
            };
            plan.Tier = TierFor(wave, bossTier, s);

            HordeBoss boss = null;
            if (plan.Kind == WaveKind.Boss)
            {
                boss = PickBoss(bosses, plan.Tier, s, rng);
                if (boss == null) plan.Kind = s.ChampionWaveEvery > 0 ? WaveKind.Champion : WaveKind.Elite;
            }

            plan.Budget = BudgetFor(wave, players, plan.Kind, s);
            plan.StarChance = StarChanceFor(wave, plan.Kind, s);

            List<HordeCreature> candidates = roster.Where(c => c.Tier <= plan.Tier).ToList();
            if (candidates.Count == 0) return plan;

            float remaining = plan.Budget;

            // A wave has at most one leader, who arrives mid-wave: a boss or a champion.
            SpawnOrder leader = null;
            if (boss != null)
            {
                // The boss takes a fixed share of the budget; its escort gets the rest. It comes
                // without stars: the boss itself is the threat.
                leader = new SpawnOrder { Creature = boss.Creature, Level = 1, Boss = true };
                remaining -= plan.Budget * Math.Max(0f, Math.Min(1f, s.BossBudgetShare));
            }
            else if (plan.Kind == WaveKind.Champion)
            {
                // One over-levelled heavy hitter: a random elite from the highest tier that has
                // one. It's charged at base cost so the rest of the wave still shows up.
                List<HordeCreature> elites = candidates.Where(c => c.Elite).ToList();
                HordeCreature pick;
                if (elites.Count > 0)
                {
                    int topTier = elites.Max(c => c.Tier);
                    List<HordeCreature> top = elites.Where(c => c.Tier == topTier).ToList();
                    pick = top[rng.Next(top.Count)];
                }
                else
                {
                    pick = candidates.OrderByDescending(c => c.Cost).First();
                }

                leader = new SpawnOrder { Creature = pick, Level = maxLevel + Math.Max(0, s.ChampionBonusLevels), Champion = true };
                remaining -= pick.Cost;
            }

            // Fill the budget with weighted picks. Lower tiers fade out as new ones unlock,
            // so late waves aren't padded with Greylings.
            float cheapest = candidates.Min(c => c.Cost);
            int cap = Math.Max(1, s.MaxSpawnsPerWave) - (leader != null ? 1 : 0);
            while (remaining >= cheapest && plan.Orders.Count < cap)
            {
                HordeCreature pick = PickWeighted(candidates, plan, remaining, s, rng);
                if (pick == null) break;

                int level = RollLevel(plan.StarChance, maxLevel, rng);
                while (level > 1 && CostOf(pick, level, s) > remaining) level--;

                plan.Orders.Add(new SpawnOrder { Creature = pick, Level = level });
                remaining -= CostOf(pick, level, s);
            }

            // Hit the spawn cap with budget left over? Spend it on stars instead of bodies,
            // so endless waves keep getting harder without melting the server.
            if (plan.Orders.Count >= cap && remaining > 0f)
            {
                bool upgraded = true;
                while (upgraded)
                {
                    upgraded = false;
                    foreach (SpawnOrder order in plan.Orders.OrderBy(_ => rng.Next()))
                    {
                        if (order.Level >= maxLevel) continue;
                        float step = order.Creature.Cost * s.LevelCostFactor;
                        if (step > remaining) continue;
                        order.Level++;
                        remaining -= step;
                        upgraded = true;
                    }
                }
            }

            Shuffle(plan.Orders, rng);
            if (leader != null)
            {
                // The leader arrives once the first groups are already in the fight.
                plan.Orders.Insert(plan.Orders.Count / 2, leader);
            }

            plan.Spent = plan.Budget - remaining;
            return plan;
        }

        /// <summary>
        /// A random boss up to <paramref name="tier"/>, favouring the newest biome's boss the same
        /// way creature picks do (<see cref="WaveSettings.TierFalloff"/>).
        /// </summary>
        public static HordeBoss PickBoss(IList<HordeBoss> bosses, int tier, WaveSettings s, Random rng)
        {
            if (bosses == null) return null;
            List<HordeBoss> eligible = bosses.Where(b => b != null && b.Tier <= tier).ToList();
            if (eligible.Count == 0) return null;

            var weights = eligible.Select(b => Math.Pow(s.TierFalloff, tier - b.Tier)).ToList();
            double roll = rng.NextDouble() * weights.Sum();
            for (int i = 0; i < eligible.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return eligible[i];
            }
            return eligible[eligible.Count - 1];
        }

        private static HordeCreature PickWeighted(List<HordeCreature> candidates, WavePlan plan, float remaining, WaveSettings s, Random rng)
        {
            float total = 0f;
            var weights = new float[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                HordeCreature c = candidates[i];
                if (c.Cost > remaining) continue;
                float w = c.Weight * (float)Math.Pow(s.TierFalloff, plan.Tier - c.Tier);
                if (plan.Kind != WaveKind.Normal && c.Elite) w *= 3f;
                weights[i] = w;
                total += w;
            }

            if (total <= 0f) return null;

            double roll = rng.NextDouble() * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0 && weights[i] > 0f) return candidates[i];
            }

            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                if (weights[i] > 0f) return candidates[i];
            }

            return null;
        }

        /// <summary>Each extra star is another roll at <paramref name="chance"/>, up to the level cap.</summary>
        public static int RollLevel(float chance, int maxLevel, Random rng)
        {
            int level = 1;
            while (level < maxLevel && rng.NextDouble() < chance) level++;
            return level;
        }

        public static string Describe(WavePlan plan)
        {
            var groups = plan.Orders
                .GroupBy(o => o.Creature.Prefab + (o.Stars > 0 ? " " + new string('*', o.Stars) : "") +
                              (o.Champion ? " (champion)" : "") + (o.Boss ? " (boss)" : ""))
                .OrderByDescending(g => g.Count())
                .Select(g => g.Count() + "x " + g.Key);
            return string.Format(
                "Wave {0} [{1}] tier {2} ({3}) | budget {4:0} spent {5:0} | star chance {6:P0} | {7} spawns: {8}",
                plan.Wave,
                plan.Kind,
                plan.Tier,
                plan.Tier < CreatureCatalog.TierNames.Length ? CreatureCatalog.TierNames[plan.Tier] : "?",
                plan.Budget,
                plan.Spent,
                plan.StarChance,
                plan.Orders.Count,
                string.Join(", ", groups.ToArray()));
        }

        private static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }
}
