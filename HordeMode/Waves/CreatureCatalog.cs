using System.Collections.Generic;

namespace HordeMode.Waves
{
    /// <summary>A creature the horde can field.</summary>
    public sealed class HordeCreature
    {
        /// <summary>Vanilla prefab name, as used by ZNetScene and the <c>spawn</c> command.</summary>
        public readonly string Prefab;

        /// <summary>Progression tier: 0 = Meadows ... 7 = Deep North. See <see cref="CreatureCatalog.TierUnlockKeys"/>.</summary>
        public readonly int Tier;

        /// <summary>Threat points this creature costs at 0 stars.</summary>
        public readonly float Cost;

        /// <summary>Relative pick weight among creatures of the same tier.</summary>
        public readonly float Weight;

        /// <summary>Heavy hitter: favoured on elite waves and eligible to be a champion.</summary>
        public readonly bool Elite;

        public HordeCreature(string prefab, int tier, float cost, float weight = 1f, bool elite = false)
        {
            Prefab = prefab;
            Tier = tier;
            Cost = cost > 0f ? cost : 1f;
            Weight = weight > 0f ? weight : 0.01f;
            Elite = elite;
        }

        public override string ToString() => Prefab;
    }

    /// <summary>A boss that can lead a boss wave.</summary>
    public sealed class HordeBoss
    {
        /// <summary>The boss as a spawnable creature (its cost is unused: a boss takes a share of the budget).</summary>
        public readonly HordeCreature Creature;

        /// <summary>
        /// World global key the game sets when this boss is killed. By default a boss only joins
        /// the horde once the players have beaten it for real.
        /// </summary>
        public readonly string DefeatKey;

        public HordeBoss(string prefab, int tier, string defeatKey)
        {
            Creature = new HordeCreature(prefab, tier, 1f, elite: true);
            DefeatKey = defeatKey;
        }

        public string Prefab => Creature.Prefab;

        public int Tier => Creature.Tier;

        public override string ToString() => Prefab;
    }

    /// <summary>
    /// The default creature roster. Hard-coded for the prototype; moves to YAML in a later phase.
    /// Unknown prefab names are skipped at spawn time with a warning, so a typo or a game update
    /// that renames a creature can't break a wave. <c>horde creatures</c> lists what the running
    /// game has, and <c>horde check</c> validates this roster against it.
    /// </summary>
    public static class CreatureCatalog
    {
        /// <summary>Global key that unlocks each tier (index = tier). Tier 0 is always unlocked.</summary>
        public static readonly string[] TierUnlockKeys =
        {
            null,                  // 0 Meadows
            "defeated_eikthyr",    // 1 Black Forest
            "defeated_gdking",     // 2 Swamp
            "defeated_bonemass",   // 3 Mountains
            "defeated_dragon",     // 4 Plains
            "defeated_goblinking", // 5 Mistlands
            "defeated_queen",      // 6 Ashlands
            "defeated_fader",      // 7 Deep North
        };

        public static readonly string[] TierNames =
        {
            "Meadows", "Black Forest", "Swamp", "Mountains", "Plains", "Mistlands", "Ashlands", "Deep North",
        };

        public static int MaxTier => TierUnlockKeys.Length - 1;

        public static readonly IReadOnlyList<HordeCreature> Default = new List<HordeCreature>
        {
            // Tier 0: Meadows
            new HordeCreature("Greyling", 0, 1f, 1.2f),
            new HordeCreature("Neck", 0, 1.5f, 0.8f),
            new HordeCreature("Greydwarf", 0, 2f, 1f),

            // Tier 1: Black Forest
            new HordeCreature("Greydwarf_Shaman", 1, 3f, 0.6f),
            new HordeCreature("Skeleton", 1, 3f, 1f),
            new HordeCreature("Greydwarf_Elite", 1, 5f, 0.8f, elite: true),
            new HordeCreature("Skeleton_Poison", 1, 6f, 0.4f, elite: true),
            new HordeCreature("Troll", 1, 18f, 0.25f, elite: true),

            // Tier 2: Swamp
            new HordeCreature("Blob", 2, 3f, 0.7f),
            new HordeCreature("Draugr", 2, 4f, 1f),
            new HordeCreature("Draugr_Ranged", 2, 5f, 0.7f),
            new HordeCreature("BlobElite", 2, 7f, 0.4f),
            new HordeCreature("Draugr_Elite", 2, 9f, 0.6f, elite: true),
            new HordeCreature("Wraith", 2, 10f, 0.3f, elite: true),
            new HordeCreature("Abomination", 2, 25f, 0.2f, elite: true),

            // Tier 3: Mountains
            new HordeCreature("Bat", 3, 1.5f, 0.5f),
            new HordeCreature("Wolf", 3, 5f, 1f),
            new HordeCreature("Hatchling", 3, 6f, 0.6f),
            new HordeCreature("Ulv", 3, 8f, 0.6f),
            new HordeCreature("Fenring", 3, 12f, 0.5f, elite: true),
            new HordeCreature("Fenring_Cultist", 3, 14f, 0.3f, elite: true),
            new HordeCreature("StoneGolem", 3, 30f, 0.15f, elite: true),

            // Tier 4: Plains
            new HordeCreature("Deathsquito", 4, 5f, 0.6f),
            new HordeCreature("Goblin", 4, 6f, 1f),
            new HordeCreature("BlobTar", 4, 6f, 0.5f),
            new HordeCreature("GoblinArcher", 4, 7f, 0.7f),
            new HordeCreature("GoblinShaman", 4, 9f, 0.4f),
            new HordeCreature("GoblinBrute", 4, 16f, 0.4f, elite: true),

            // Tier 5: Mistlands
            new HordeCreature("SeekerBrood", 5, 2f, 0.5f),
            new HordeCreature("Tick", 5, 3f, 0.6f),
            new HordeCreature("Seeker", 5, 10f, 1f),
            new HordeCreature("SeekerBrute", 5, 26f, 0.35f, elite: true),
            new HordeCreature("Gjall", 5, 32f, 0.15f, elite: true),

            // Tier 6: Ashlands
            new HordeCreature("BlobLava", 6, 8f, 0.5f),
            new HordeCreature("Charred_Twitcher", 6, 8f, 0.5f),
            new HordeCreature("Volture", 6, 9f, 0.5f),
            new HordeCreature("Asksvin", 6, 10f, 0.7f),
            new HordeCreature("Charred_Melee", 6, 12f, 1f),
            new HordeCreature("Charred_Archer", 6, 12f, 0.8f),
            new HordeCreature("Charred_Mage", 6, 18f, 0.5f, elite: true),
            new HordeCreature("FallenValkyrie", 6, 38f, 0.15f, elite: true),
            new HordeCreature("Morgen", 6, 42f, 0.15f, elite: true),

            // Tier 7: Deep North. Left out on purpose: Moose (a tameable animal), Seals (passive),
            // and ShadowPerson (a talking story NPC). Shapeless Pulp splits into Tiny Pulps when
            // it dies; those are ordinary creatures, not part of the wave.
            new HordeCreature("BlobMorkMini", 7, 3f, 0.4f),
            new HordeCreature("Greydwarf_Frozen", 7, 6f, 0.8f),
            new HordeCreature("Skeleton_DeepNorth", 7, 6f, 0.8f),
            new HordeCreature("Greydwarf_Shaman_Frozen", 7, 8f, 0.4f),
            new HordeCreature("BlobMork", 7, 9f, 0.4f),
            new HordeCreature("Elaking", 7, 12f, 1f),
            new HordeCreature("ElakingLantern", 7, 13f, 0.4f),
            new HordeCreature("JotunWitch", 7, 24f, 0.5f, elite: true),
            new HordeCreature("JotunWarrior", 7, 34f, 0.6f, elite: true),
            new HordeCreature("JotunWarriorDualWield", 7, 36f, 0.4f, elite: true),
            new HordeCreature("ElakingMole", 7, 36f, 0.25f, elite: true),
            new HordeCreature("Barka", 7, 55f, 0.15f, elite: true),
            new HordeCreature("TrollFrost", 7, 70f, 0.12f, elite: true),
        };

        /// <summary>
        /// Bosses that can lead a boss wave, one per biome. Each boss's tier is its own biome, so
        /// it can appear once the horde fields that biome's creatures.
        /// </summary>
        public static readonly IReadOnlyList<HordeBoss> Bosses = new List<HordeBoss>
        {
            new HordeBoss("Eikthyr", 0, "defeated_eikthyr"),
            new HordeBoss("gd_king", 1, "defeated_gdking"),         // The Elder
            new HordeBoss("Bonemass", 2, "defeated_bonemass"),
            new HordeBoss("Dragon", 3, "defeated_dragon"),          // Moder
            new HordeBoss("GoblinKing", 4, "defeated_goblinking"),  // Yagluth
            new HordeBoss("SeekerQueen", 5, "defeated_queen"),      // The Queen
            new HordeBoss("Fader", 6, "defeated_fader"),

            // Kall Fimbulbringer fights in three phases, and each phase spawns the next when it
            // dies, at full health. The horde fields the final phase on its own, which is also
            // the one whose death counts as beating Kall.
            new HordeBoss("FrozenKing_p3", 7, "defeated_frozenking_p3"),
        };
    }
}
