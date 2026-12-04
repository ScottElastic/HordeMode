using System.Collections.Generic;
using System.Linq;
using HordeMode.Waves;
using UnityEngine;

namespace HordeMode
{
    public enum HordePhase
    {
        Idle,
        Countdown,
        Spawning,
        Fighting,
    }

    /// <summary>
    /// Runs the horde: countdown, spawn the wave in groups, wait for it to be cleared, repeat
    /// with a bigger wave until the player dies or stops it.
    ///
    /// Prototype scope: runs on the local client, anchored to the local player, state in memory.
    /// Multiplayer (server-decided waves, state stored on a placed totem) is the next phase.
    /// </summary>
    internal class HordeDirector : MonoBehaviour
    {
        public static HordeDirector Instance { get; private set; }

        private const float MaintenanceInterval = 2f;
        private const float SweepInterval = 10f;
        private const float PlayerCountRange = 100f;
        private const int MaxPlacementFailures = 15;

        public HordePhase Phase { get; private set; } = HordePhase.Idle;
        public int Wave { get; private set; }
        public WavePlan CurrentPlan { get; private set; }
        public float PhaseTimer { get; private set; }
        public int AliveCount => alive.Count;
        public int QueuedCount => queue.Count;
        public int TotalKills { get; private set; }

        private readonly List<Character> alive = new List<Character>();
        private readonly Queue<SpawnOrder> queue = new Queue<SpawnOrder>();
        private readonly System.Random rng = new System.Random();

        private int sessionId;
        private float spawnTimer;
        private float maintenanceTimer;
        private float sweepTimer;
        private int placementFailures;

        private void Awake()
        {
            Instance = this;
        }

        public bool IsActive => Phase != HordePhase.Idle;

        public string StartHorde(int startWave)
        {
            Player player = Player.m_localPlayer;
            if (!player) return "You need to be in a world to start a horde.";
            if (player.IsDead()) return "You can't start a horde while dead.";

            if (IsActive) End("Horde restarted.", announce: false);

            sessionId = rng.Next(1, int.MaxValue);
            Wave = Mathf.Max(1, startWave);
            TotalKills = 0;
            BeginCountdown(HordeConfig.FirstWaveDelay.Value);
            Announce($"The horde is coming. Wave {Wave} in {Mathf.CeilToInt(PhaseTimer)}s.");

            if (ZNet.instance && !ZNet.instance.IsServer())
            {
                Jotunn.Logger.LogWarning("HordeMode prototype is built for single player. On a server, spawns run on your client only.");
            }

            return $"Horde started at wave {Wave}.";
        }

        public string StopHorde()
        {
            if (!IsActive) return "No horde is running.";
            End($"The horde retreats. You held out to wave {Wave}.");
            return "Horde stopped.";
        }

        /// <summary>Skip the countdown, or abandon the current wave and move to the next.</summary>
        public string SkipWave()
        {
            switch (Phase)
            {
                case HordePhase.Idle:
                    return "No horde is running.";
                case HordePhase.Countdown:
                    PhaseTimer = 0f;
                    return $"Starting wave {Wave} now.";
                default:
                    DespawnAll();
                    queue.Clear();
                    int skipped = Wave;
                    Wave++;
                    BeginCountdown(3f);
                    return $"Skipped wave {skipped}. Wave {Wave} in 3s.";
            }
        }

        public WavePlan Preview(int wave)
        {
            return WavePlanner.Plan(wave, CountPlayers(), BossTier(), CreatureCatalog.Default.ToList(), HordeConfig.ToWaveSettings(), new System.Random(wave));
        }

        public string Status()
        {
            if (!IsActive) return "No horde is running. Start one with: horde start [wave]";
            string plan = CurrentPlan != null ? $" [{CurrentPlan.Kind}, {CreatureCatalog.TierNames[CurrentPlan.Tier]}]" : "";
            return $"Wave {Wave}{plan} | phase {Phase} | alive {alive.Count} | queued {queue.Count} | kills {TotalKills}";
        }

        public bool TryGetNearestAlive(Vector3 from, out Vector3 position)
        {
            position = from;
            float best = float.MaxValue;
            foreach (Character c in alive)
            {
                if (!c || c.IsDead()) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    position = c.transform.position;
                }
            }
            return best < float.MaxValue;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            sweepTimer -= dt;
            if (sweepTimer <= 0f)
            {
                sweepTimer = SweepInterval;
                SweepOrphans();
            }

            if (!IsActive) return;

            Player player = Player.m_localPlayer;
            if (!player || ZNetScene.instance == null)
            {
                // Logged out or world unloading. Creatures left behind are cleaned up by the orphan sweep next time.
                ResetState();
                return;
            }

            if (player.IsDead())
            {
                End($"You fell on wave {Wave}. {TotalKills} kills.");
                return;
            }

            maintenanceTimer -= dt;
            if (maintenanceTimer <= 0f)
            {
                maintenanceTimer = MaintenanceInterval;
                Maintain(player);
            }

            switch (Phase)
            {
                case HordePhase.Countdown:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 0f) BeginWave(player);
                    break;

                case HordePhase.Spawning:
                    spawnTimer -= dt;
                    if (spawnTimer <= 0f)
                    {
                        spawnTimer = Mathf.Max(0.1f, HordeConfig.SpawnInterval.Value);
                        SpawnGroup(player);
                    }
                    if (queue.Count == 0) Phase = HordePhase.Fighting;
                    break;

                case HordePhase.Fighting:
                    if (alive.Count == 0) WaveCleared();
                    break;
            }
        }

        private void BeginCountdown(float seconds)
        {
            Phase = HordePhase.Countdown;
            PhaseTimer = Mathf.Max(0f, seconds);
        }

        private void BeginWave(Player player)
        {
            CurrentPlan = WavePlanner.Plan(Wave, CountPlayers(), BossTier(), CreatureCatalog.Default.ToList(), HordeConfig.ToWaveSettings(), rng);
            queue.Clear();
            foreach (SpawnOrder order in CurrentPlan.Orders) queue.Enqueue(order);

            placementFailures = 0;
            spawnTimer = 0f;
            Phase = HordePhase.Spawning;

            Jotunn.Logger.LogInfo(WavePlanner.Describe(CurrentPlan));

            switch (CurrentPlan.Kind)
            {
                case WaveKind.Champion:
                    Announce($"Wave {Wave}: a champion leads the horde!");
                    break;
                case WaveKind.Elite:
                    Announce($"Wave {Wave}: elite wave!");
                    break;
                default:
                    Announce($"Wave {Wave}");
                    break;
            }
        }

        private void SpawnGroup(Player player)
        {
            int room = Mathf.Max(1, HordeConfig.MaxAlive.Value) - alive.Count;
            int count = Mathf.Min(room, Mathf.Max(1, HordeConfig.BatchSize.Value), queue.Count);
            if (count <= 0) return;

            if (!HordeSpawner.TryFindGroupCenter(player.transform.position, HordeConfig.SpawnRadiusMin.Value, HordeConfig.SpawnRadiusMax.Value, out Vector3 center))
            {
                placementFailures++;
                if (placementFailures == MaxPlacementFailures)
                {
                    Jotunn.Logger.LogWarning("Couldn't find dry ground around the player for a while. Spawning closer.");
                }
                if (placementFailures < MaxPlacementFailures) return;

                // Surrounded by water or unloaded zones: fall back to a tighter ring.
                if (!HordeSpawner.TryFindGroupCenter(player.transform.position, 12f, 25f, out center)) return;
            }

            for (int i = 0; i < count; i++)
            {
                SpawnOrder order = queue.Dequeue();
                Character character = HordeSpawner.Spawn(order, center, sessionId);
                if (!character) continue;

                alive.Add(character);
                if (order.Champion)
                {
                    Announce($"A champion {Localize(character.m_name)} has arrived!");
                }
            }
        }

        /// <summary>Drop dead or missing creatures, leash runaways, and keep the rest hunting.</summary>
        private void Maintain(Player player)
        {
            Vector3 origin = player.transform.position;
            float leash = HordeConfig.LeashDistance.Value;

            for (int i = alive.Count - 1; i >= 0; i--)
            {
                Character c = alive[i];
                if (!c || c.IsDead())
                {
                    alive.RemoveAt(i);
                    TotalKills++;
                    continue;
                }

                if (leash > 0f && Vector3.Distance(c.transform.position, origin) > leash)
                {
                    HordeSpawner.Despawn(c);
                    alive.RemoveAt(i);
                    continue;
                }

                HordeSpawner.MakeHostile(c);
            }
        }

        private void WaveCleared()
        {
            Announce($"Wave {Wave} cleared!");
            Wave++;
            BeginCountdown(HordeConfig.IntermissionSeconds.Value);
        }

        private void End(string message, bool announce = true)
        {
            if (HordeConfig.DespawnOnEnd.Value) DespawnAll();
            if (announce) Announce(message);
            Jotunn.Logger.LogInfo($"Horde ended at wave {Wave} with {TotalKills} kills.");
            ResetState();
        }

        private void ResetState()
        {
            Phase = HordePhase.Idle;
            CurrentPlan = null;
            queue.Clear();
            alive.Clear();
            sessionId = 0;
        }

        private void DespawnAll()
        {
            foreach (Character c in alive) HordeSpawner.Despawn(c);
            alive.Clear();
        }

        /// <summary>
        /// Removes horde creatures that aren't part of the running horde, e.g. ones saved into the
        /// world when the player logged out mid-wave and loaded back in with their zone.
        /// </summary>
        private void SweepOrphans()
        {
            if (ZNetScene.instance == null) return;

            foreach (Character c in Character.GetAllCharacters().ToList())
            {
                if (!c || c.IsPlayer()) continue;
                int id = HordeSpawner.GetSessionId(c);
                if (id == 0) continue;
                if (IsActive && id == sessionId) continue;

                ZNetView nview = c.GetComponent<ZNetView>();
                if (nview && nview.IsValid() && nview.IsOwner())
                {
                    HordeSpawner.Despawn(c);
                }
            }
        }

        private static int CountPlayers()
        {
            Player local = Player.m_localPlayer;
            if (!local) return 1;
            var players = new List<Player>();
            Player.GetPlayersInRange(local.transform.position, PlayerCountRange, players);
            return Mathf.Max(1, players.Count);
        }

        /// <summary>Highest tier unlocked by boss kills (world global keys).</summary>
        private static int BossTier()
        {
            if (ZoneSystem.instance == null) return 0;
            int tier = 0;
            for (int i = 1; i < CreatureCatalog.TierUnlockKeys.Length; i++)
            {
                if (ZoneSystem.instance.GetGlobalKey(CreatureCatalog.TierUnlockKeys[i])) tier = i;
            }
            return tier;
        }

        private static string Localize(string token)
        {
            return Localization.instance != null ? Localization.instance.Localize(token) : token;
        }

        private static void Announce(string message)
        {
            if (MessageHud.instance)
            {
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, message);
            }
            Jotunn.Logger.LogInfo(message);
        }
    }
}
