using BepInEx.Configuration;
using HordeMode.Waves;

namespace HordeMode
{
    /// <summary>
    /// All tuning knobs, read on the host (the only game that runs the horde). Entries are
    /// admin-only and synced by Jotunn, so a player who also has the mod sees the host's values.
    /// </summary>
    internal static class HordeConfig
    {
        // 1 - Waves
        public static ConfigEntry<float> FirstWaveDelay;
        public static ConfigEntry<float> IntermissionSeconds;
        public static ConfigEntry<float> BaseBudget;
        public static ConfigEntry<float> BudgetGrowth;
        public static ConfigEntry<float> PerExtraPlayer;
        public static ConfigEntry<int> MaxSpawnsPerWave;
        public static ConfigEntry<int> EliteWaveEvery;
        public static ConfigEntry<int> ChampionWaveEvery;
        public static ConfigEntry<int> WavesPerTierUnlock;

        // 2 - Stars
        public static ConfigEntry<float> StarChancePerWave;
        public static ConfigEntry<float> MaxStarChance;
        public static ConfigEntry<int> MaxLevel;
        public static ConfigEntry<int> ChampionBonusLevels;

        // 3 - Spawning
        public static ConfigEntry<float> SpawnRadiusMin;
        public static ConfigEntry<float> SpawnRadiusMax;
        public static ConfigEntry<int> MaxAlive;
        public static ConfigEntry<int> BatchSize;
        public static ConfigEntry<float> SpawnInterval;
        public static ConfigEntry<float> LeashDistance;
        public static ConfigEntry<bool> UnifyFaction;
        public static ConfigEntry<bool> DropLoot;
        public static ConfigEntry<bool> DespawnOnEnd;

        // 4 - Multiplayer
        public static ConfigEntry<float> ArenaRadius;
        public static ConfigEntry<float> WipeGraceSeconds;

        // 5 - Bosses
        public static ConfigEntry<int> BossWaveEvery;
        public static ConfigEntry<float> BossHealth;
        public static ConfigEntry<float> BossBudgetShare;
        public static ConfigEntry<bool> BossesNeedDefeat;
        public static ConfigEntry<bool> BossLoot;

        public static void Bind(ConfigFile cfg)
        {
            const string waves = "1 - Waves";
            FirstWaveDelay = Synced(cfg, waves, "FirstWaveDelay", 10f, "Seconds between 'horde start' and the first wave.");
            IntermissionSeconds = Synced(cfg, waves, "IntermissionSeconds", 30f, "Breather between waves, in seconds.");
            BaseBudget = Synced(cfg, waves, "BaseBudget", 20f, "Threat points for wave 1. A Greyling costs 1, a Draugr 4, a Troll 18.");
            BudgetGrowth = Synced(cfg, waves, "BudgetGrowth", 1.15f, "Budget multiplier per wave. 1.15 = +15% threat every wave, compounding.");
            PerExtraPlayer = Synced(cfg, waves, "PerExtraPlayer", 0.5f, "Extra budget per additional nearby player (0.5 = +50% each).");
            MaxSpawnsPerWave = Synced(cfg, waves, "MaxSpawnsPerWave", 80, "Hard cap on creatures per wave. Budget beyond the cap is spent on extra stars instead.");
            EliteWaveEvery = Synced(cfg, waves, "EliteWaveEvery", 5, "Every Nth wave is an elite wave: bigger budget, more stars, favours elite creatures. 0 = off.");
            ChampionWaveEvery = Synced(cfg, waves, "ChampionWaveEvery", 10, "Every Nth wave brings a champion: an over-levelled heavy hitter. Overrides elite. 0 = off.");
            WavesPerTierUnlock = Synced(cfg, waves, "WavesPerTierUnlock", 10, "Unlock the next biome's creatures every N waves, even without the boss kill. 0 = boss kills only.");

            const string stars = "2 - Stars";
            StarChancePerWave = Synced(cfg, stars, "StarChancePerWave", 0.04f, "Chance per wave number to roll each extra star (wave 10 = 40% per star).");
            MaxStarChance = Synced(cfg, stars, "MaxStarChance", 0.75f, "Cap on the per-star chance.");
            MaxLevel = Synced(cfg, stars, "MaxLevel", 3, "Highest normal creature level. 1 = 0 stars, 3 = 2 stars. Higher levels still scale health and damage, but vanilla only draws 2 stars.");
            ChampionBonusLevels = Synced(cfg, stars, "ChampionBonusLevels", 1, "Champions get this many levels above MaxLevel.");

            const string spawning = "3 - Spawning";
            SpawnRadiusMin = Synced(cfg, spawning, "SpawnRadiusMin", 35f, "Closest a group may spawn to a player in the fight, in metres.");
            SpawnRadiusMax = Synced(cfg, spawning, "SpawnRadiusMax", 55f, "Farthest a group may spawn from the player it goes after, in metres.");
            MaxAlive = Synced(cfg, spawning, "MaxAlive", 40, "Most horde creatures alive at once. The rest of the wave waits its turn.");
            BatchSize = Synced(cfg, spawning, "BatchSize", 4, "Creatures per spawn group.");
            SpawnInterval = Synced(cfg, spawning, "SpawnInterval", 2.5f, "Seconds between spawn groups.");
            LeashDistance = Synced(cfg, spawning, "LeashDistance", 120f, "Horde creatures farther than this from every player in the fight are sent back to respawn near the players, so a stuck straggler can't stall a wave.");
            UnifyFaction = Synced(cfg, spawning, "UnifyFaction", true, "Put every horde creature in one faction so mixed waves don't fight each other. Applies while the host's game simulates the creature, which is the case near the host.");
            DropLoot = Synced(cfg, spawning, "DropLoot", true, "Horde creatures drop their normal loot. Turning this off applies while the host's game simulates the creature.");
            DespawnOnEnd = Synced(cfg, spawning, "DespawnOnEnd", true, "Remove surviving horde creatures when the horde ends.");

            const string multiplayer = "4 - Multiplayer";
            ArenaRadius = Synced(cfg, multiplayer, "ArenaRadius", 80f, "Living players within this distance of the fight take part: they count toward wave size, creatures are sent at them, and they get the horde's messages. The fight follows the group. If the host is farther than this from the fight, the horde pauses until they return.");
            WipeGraceSeconds = Synced(cfg, multiplayer, "WipeGraceSeconds", 5f, "Seconds with nobody alive in the fight before the horde ends.");

            const string bosses = "5 - Bosses";
            BossWaveEvery = Synced(cfg, bosses, "BossWaveEvery", 15, "Every Nth wave is led by a weakened boss. Overrides champion and elite waves. With no boss available it becomes a champion wave. 0 = off.");
            BossHealth = Synced(cfg, bosses, "BossHealth", 0.25f, "Health a boss arrives with, as a share of its full health (0.25 = a quarter). Bosses slowly heal over time, as they do in the normal game.");
            BossBudgetShare = Synced(cfg, bosses, "BossBudgetShare", 0.4f, "Share of a boss wave's threat budget the boss uses up. The rest is spent on its escort.");
            BossesNeedDefeat = Synced(cfg, bosses, "BossesNeedDefeat", true, "Only bosses you've already beaten in this world can lead the horde. Turn off to meet bosses early; killing one in the horde then counts as beating it, exactly like the normal boss fight.");
            BossLoot = Synced(cfg, bosses, "BossLoot", false, "Horde bosses drop their trophy and boss items. Off so the horde isn't a cheap boss farm. Applies while the host's game simulates the boss.");
        }

        public static WaveSettings ToWaveSettings()
        {
            return new WaveSettings
            {
                BaseBudget = BaseBudget.Value,
                BudgetGrowth = BudgetGrowth.Value,
                PerExtraPlayer = PerExtraPlayer.Value,
                MaxSpawnsPerWave = MaxSpawnsPerWave.Value,
                StarChancePerWave = StarChancePerWave.Value,
                MaxStarChance = MaxStarChance.Value,
                MaxLevel = MaxLevel.Value,
                EliteWaveEvery = EliteWaveEvery.Value,
                ChampionWaveEvery = ChampionWaveEvery.Value,
                ChampionBonusLevels = ChampionBonusLevels.Value,
                BossWaveEvery = BossWaveEvery.Value,
                BossBudgetShare = BossBudgetShare.Value,
                WavesPerTierUnlock = WavesPerTierUnlock.Value,
            };
        }

        private static ConfigEntry<T> Synced<T>(ConfigFile cfg, string section, string key, T value, string description)
        {
            return cfg.Bind(section, key, value,
                new ConfigDescription(description, null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
        }
    }
}
