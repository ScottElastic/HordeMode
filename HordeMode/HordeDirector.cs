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
    /// with a bigger wave until everyone in the fight has fallen or the host stops it.
    ///
    /// Only the host runs this: single player, or the player who hosts the world from their game.
    /// Other players need nothing installed. The creatures are ordinary networked objects, and
    /// messages use the game's own message RPC (see <see cref="HordeMessages"/>).
    ///
    /// The fight follows the group: every living player within ArenaRadius of the fight takes
    /// part. New creatures can only be set up inside the area the host's game simulates, so the
    /// horde pauses while the host is away from the fight.
    /// </summary>
    internal class HordeDirector : MonoBehaviour
    {
        public static HordeDirector Instance { get; private set; }

        public const string NotHostMessage =
            "Only the host can run the horde. HordeMode runs on the host's game; other players don't need it.";

        private const float MaintenanceInterval = 1f;
        private const float SweepInterval = 10f;
        private const float StuckSeconds = 20f;
        private const float RecentDeathSeconds = 30f;
        private const float CountdownWarningSeconds = 10f;
        private const float StragglerReminderSeconds = 15f;
        private const int StragglerHintThreshold = 3;
        private const int MaxPlacementFailures = 15;

        public HordePhase Phase { get; private set; } = HordePhase.Idle;
        public int Wave { get; private set; }
        public WavePlan CurrentPlan { get; private set; }
        public float PhaseTimer { get; private set; }
        public int AliveCount => mobs.Count;
        public int QueuedCount => queue.Count;
        public int TotalKills { get; private set; }

        /// <summary>Centre of the fight: the middle of the players taking part.</summary>
        public Vector3 Anchor { get; private set; }

        /// <summary>True while the host is too far from the fight to spawn creatures near it.</summary>
        public bool Paused { get; private set; }

        public IReadOnlyList<HordePlayer> Participants => participants;

        public bool IsActive => Phase != HordePhase.Idle;

        /// <summary>A creature this horde spawned, tracked by its network id so it can be followed anywhere.</summary>
        private sealed class Mob
        {
            public ZDOID Id;
            public SpawnOrder Order;
            public float OwnerlessSeconds;
        }

        private readonly List<Mob> mobs = new List<Mob>();
        private readonly Queue<SpawnOrder> queue = new Queue<SpawnOrder>();
        private readonly List<HordePlayer> players = new List<HordePlayer>();
        private readonly List<HordePlayer> participants = new List<HordePlayer>();
        private readonly List<Vector3> participantPositions = new List<Vector3>();
        private readonly HashSet<long> joined = new HashSet<long>();
        private readonly HashSet<long> aliveLastTick = new HashSet<long>();
        private readonly System.Random rng = new System.Random();

        private int sessionId;
        private float spawnTimer;
        private float maintenanceTimer;
        private float sweepTimer;
        private int placementFailures;
        private float emptySeconds;
        private float lastDeathTime = float.NegativeInfinity;
        private bool countdownWarned;
        private bool leaderAnnounced;
        private int lastStragglerCount;
        private float stragglerTimer;

        private void Awake()
        {
            Instance = this;
        }

        public string StartHorde(int startWave)
        {
            if (!ZNet.instance || !ZNetScene.instance) return "Load a world first.";
            if (!ZNet.instance.IsServer()) return NotHostMessage;
            if (ZNet.instance.IsDedicated()) return "HordeMode doesn't support dedicated servers yet. Host the world from your game instead.";

            Player player = Player.m_localPlayer;
            if (!player) return "You need to be in a world to start a horde.";
            if (player.IsDead()) return "You can't start a horde while dead.";

            if (IsActive) End("Horde restarted.", announce: false);

            sessionId = rng.Next(1, int.MaxValue);
            Wave = Mathf.Max(1, startWave);
            TotalKills = 0;
            Anchor = player.transform.position;
            Paused = false;
            emptySeconds = 0f;
            lastDeathTime = float.NegativeInfinity;
            maintenanceTimer = 0f;

            BeginCountdown(HordeConfig.FirstWaveDelay.Value);
            RefreshParticipants(quiet: true);
            Announce($"The horde is coming! Wave {Wave} in {Mathf.CeilToInt(PhaseTimer)}s.");

            return $"Horde started at wave {Wave} with {participants.Count} player(s) in the fight: {ParticipantNames()}.";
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
            int playerCount = IsActive ? participants.Count : CountPlayersNearHost();
            return WavePlanner.Plan(wave, Mathf.Max(1, playerCount), BossTier(), CreatureCatalog.Default.ToList(),
                AvailableBosses(), HordeConfig.ToWaveSettings(), new System.Random(wave));
        }

        public string Status()
        {
            if (!IsActive) return "No horde is running. Start one with: horde start [wave]";
            string plan = CurrentPlan != null ? $" [{CurrentPlan.Kind}, {CreatureCatalog.TierNames[CurrentPlan.Tier]}]" : "";
            string paused = Paused ? " | PAUSED: host away from the fight" : "";
            return $"Wave {Wave}{plan} | phase {Phase}{paused} | alive {mobs.Count} | queued {queue.Count} | kills {TotalKills}" +
                   $" | players {participants.Count}: {ParticipantNames()}";
        }

        public bool TryGetNearestAlive(Vector3 from, out Vector3 position)
        {
            position = from;
            float best = float.MaxValue;
            if (ZDOMan.instance == null) return false;

            foreach (Mob mob in mobs)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(mob.Id);
                if (zdo == null) continue;
                Vector3 p = zdo.GetPosition();
                float d = (p - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    position = p;
                }
            }
            return best < float.MaxValue;
        }

        private void Update()
        {
            if (!ZNet.instance || !ZNetScene.instance || ZDOMan.instance == null || !ZNet.instance.IsServer())
            {
                // Logged out or world unloading. Creatures left behind are cleaned up by the orphan sweep next time.
                if (IsActive) ResetState();
                return;
            }

            float dt = Time.deltaTime;

            sweepTimer -= dt;
            if (sweepTimer <= 0f)
            {
                sweepTimer = SweepInterval;
                SweepOrphans();
            }

            if (!IsActive) return;

            maintenanceTimer -= dt;
            if (maintenanceTimer <= 0f)
            {
                maintenanceTimer = MaintenanceInterval;
                RefreshParticipants(quiet: false);
                if (!IsActive) return;
                Maintain();
            }

            // While the host is away, nothing new starts or spawns, but players can still finish off
            // the creatures already out there and clear the wave.
            switch (Phase)
            {
                case HordePhase.Countdown:
                    if (Paused) break;
                    PhaseTimer -= dt;
                    if (!countdownWarned && PhaseTimer <= CountdownWarningSeconds)
                    {
                        countdownWarned = true;
                        Announce($"Wave {Wave} in {Mathf.CeilToInt(CountdownWarningSeconds)} seconds!");
                    }
                    if (PhaseTimer <= 0f) BeginWave();
                    break;

                case HordePhase.Spawning:
                    if (Paused) break;
                    spawnTimer -= dt;
                    if (spawnTimer <= 0f)
                    {
                        spawnTimer = Mathf.Max(0.1f, HordeConfig.SpawnInterval.Value);
                        SpawnGroup();
                    }
                    if (queue.Count == 0) Phase = HordePhase.Fighting;
                    break;

                case HordePhase.Fighting:
                    if (queue.Count > 0) Phase = HordePhase.Spawning; // stragglers sent back to the queue
                    else if (mobs.Count == 0) WaveCleared();
                    break;
            }
        }

        private void BeginCountdown(float seconds)
        {
            Phase = HordePhase.Countdown;
            PhaseTimer = Mathf.Max(0f, seconds);
            // Only warn when the countdown is long enough for the warning to mean something.
            countdownWarned = PhaseTimer <= CountdownWarningSeconds + 2f;
        }

        private void BeginWave()
        {
            int playerCount = Mathf.Max(1, participants.Count);
            CurrentPlan = WavePlanner.Plan(Wave, playerCount, BossTier(), CreatureCatalog.Default.ToList(),
                AvailableBosses(), HordeConfig.ToWaveSettings(), rng);
            queue.Clear();
            foreach (SpawnOrder order in CurrentPlan.Orders) queue.Enqueue(order);

            placementFailures = 0;
            spawnTimer = 0f;
            leaderAnnounced = false;
            lastStragglerCount = 0;
            Phase = HordePhase.Spawning;

            Jotunn.Logger.LogInfo($"{WavePlanner.Describe(CurrentPlan)} ({playerCount} player(s): {ParticipantNames()})");

            switch (CurrentPlan.Kind)
            {
                case WaveKind.Boss:
                    SpawnOrder boss = CurrentPlan.Orders.FirstOrDefault(o => o.Boss);
                    Announce($"Wave {Wave}: {DisplayName(boss)} leads the horde!");
                    break;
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

        private void SpawnGroup()
        {
            int room = Mathf.Max(1, HordeConfig.MaxAlive.Value) - mobs.Count;
            int count = Mathf.Min(room, Mathf.Max(1, HordeConfig.BatchSize.Value), queue.Count);
            if (count <= 0 || participants.Count == 0) return;

            // Each group goes after a random player in the fight.
            Vector3 target = participants[rng.Next(participants.Count)].Position;
            Vector3 host = ZNet.instance.GetReferencePosition();

            if (!HordeSpawner.TryFindGroupCenter(target, HordeConfig.SpawnRadiusMin.Value, HordeConfig.SpawnRadiusMax.Value,
                    participantPositions, host, out Vector3 center))
            {
                placementFailures++;
                if (placementFailures == MaxPlacementFailures)
                {
                    Jotunn.Logger.LogWarning("Couldn't find dry ground around the players for a while. Spawning closer.");
                }
                if (placementFailures < MaxPlacementFailures) return;

                // Surrounded by water or unloaded zones: fall back to a tighter ring.
                if (!HordeSpawner.TryFindGroupCenter(target, 12f, 25f, null, host, out center)) return;
            }

            for (int i = 0; i < count; i++)
            {
                SpawnOrder order = queue.Dequeue();
                Character character = HordeSpawner.Spawn(order, center, sessionId);
                if (!character) continue;

                mobs.Add(new Mob { Id = character.GetComponent<ZNetView>().GetZDO().m_uid, Order = order });
                if ((order.Champion || order.Boss) && !leaderAnnounced)
                {
                    leaderAnnounced = true;
                    Announce(order.Boss
                        ? $"{character.m_name} has arrived, weakened: {Mathf.RoundToInt(character.GetHealthPercentage() * 100f)}% health!"
                        : $"A champion {character.m_name} has arrived!");
                }
            }
        }

        /// <summary>
        /// Works out who is in the fight, moves the fight's centre with them, announces deaths,
        /// pauses while the host is away, and ends the horde when nobody is left alive in it.
        /// </summary>
        private void RefreshParticipants(bool quiet)
        {
            HordePlayers.Collect(players);
            float radius = ArenaRadius;

            participants.Clear();
            participantPositions.Clear();
            foreach (HordePlayer p in players)
            {
                if (!p.Alive || HordePlayers.FlatDistance(p.Position, Anchor) > radius) continue;
                participants.Add(p);
                participantPositions.Add(p.Position);
            }

            foreach (HordePlayer p in players)
            {
                if (p.Alive || !aliveLastTick.Contains(p.PeerId)) continue;
                lastDeathTime = Time.time;
                if (!quiet && participants.Count > 0) Announce($"{p.Name} has fallen!");
            }

            aliveLastTick.Clear();
            foreach (HordePlayer p in participants)
            {
                aliveLastTick.Add(p.PeerId);
                if (joined.Add(p.PeerId) && !quiet && !p.IsLocal)
                {
                    HordeMessages.Send(p, MessageHud.MessageType.Center, $"You joined the horde! Wave {Wave}.");
                }
            }

            if (participants.Count == 0)
            {
                if (quiet) return;
                emptySeconds += MaintenanceInterval;
                if (emptySeconds >= Mathf.Max(0f, HordeConfig.WipeGraceSeconds.Value))
                {
                    bool wiped = Time.time - lastDeathTime < RecentDeathSeconds;
                    End(wiped
                        ? $"The horde overran you on wave {Wave}. {TotalKills} kills."
                        : $"The horde ended on wave {Wave}: nobody is left in the fight. {TotalKills} kills.");
                }
                return;
            }

            emptySeconds = 0f;
            Anchor = Centroid(participantPositions);

            // The host's game can only set up creatures in the area it simulates.
            bool away = HordePlayers.FlatDistance(ZNet.instance.GetReferencePosition(), Anchor) > radius;
            if (away != Paused)
            {
                Paused = away;
                if (!quiet)
                {
                    Announce(away
                        ? $"The horde waits for {HostName()} to return."
                        : $"{HostName()} is back. The horde resumes!");
                }
            }
        }

        /// <summary>Drops dead creatures, recycles runaways and frozen ones, and keeps the rest hunting.</summary>
        private void Maintain()
        {
            float leash = HordeConfig.LeashDistance.Value;

            for (int i = mobs.Count - 1; i >= 0; i--)
            {
                Mob mob = mobs[i];
                ZDO zdo = ZDOMan.instance.GetZDO(mob.Id);
                if (zdo == null)
                {
                    // Killed (whoever's game it died in) or otherwise gone.
                    mobs.RemoveAt(i);
                    TotalKills++;
                    continue;
                }

                if (leash > 0f && participants.Count > 0 && NearestParticipantDistance(zdo.GetPosition()) > leash)
                {
                    Recycle(i, zdo);
                    continue;
                }

                // Nobody's game is simulating it (no player nearby), so it's frozen in place.
                mob.OwnerlessSeconds = zdo.HasOwner() ? 0f : mob.OwnerlessSeconds + MaintenanceInterval;
                if (mob.OwnerlessSeconds >= StuckSeconds)
                {
                    Recycle(i, zdo);
                    continue;
                }

                ZNetView view = ZNetScene.instance.FindInstance(zdo);
                if (view && view.IsValid() && view.IsOwner())
                {
                    HordeSpawner.ApplyHostRules(view.GetComponent<Character>());
                }
            }

            UpdateStragglerHints();
        }

        /// <summary>Removes a straggler and puts it back in the queue to spawn near the players again.</summary>
        private void Recycle(int index, ZDO zdo)
        {
            SpawnOrder order = mobs[index].Order;
            mobs.RemoveAt(index);
            HordeSpawner.Destroy(zdo);
            queue.Enqueue(order);
        }

        /// <summary>
        /// The host has the on-screen wave line; everyone else gets a top-left hint with the
        /// distance and direction to the nearest of the last few creatures.
        /// </summary>
        private void UpdateStragglerHints()
        {
            int count = Phase == HordePhase.Fighting && queue.Count == 0 ? mobs.Count : 0;
            if (count == 0 || count > StragglerHintThreshold)
            {
                lastStragglerCount = 0;
                return;
            }

            stragglerTimer -= MaintenanceInterval;
            if (count == lastStragglerCount && stragglerTimer > 0f) return;
            lastStragglerCount = count;
            stragglerTimer = StragglerReminderSeconds;

            string left = count == 1 ? "1 enemy left" : $"{count} enemies left";
            foreach (HordePlayer p in participants)
            {
                if (p.IsLocal) continue;
                string text = TryGetNearestAlive(p.Position, out Vector3 nearest)
                    ? $"{left}, nearest {HordeMessages.DistanceAndDirection(p.Position, nearest)}"
                    : left;
                HordeMessages.Send(p, MessageHud.MessageType.TopLeft, text);
            }
        }

        private void WaveCleared()
        {
            Announce($"Wave {Wave} cleared! Next wave in {Mathf.CeilToInt(HordeConfig.IntermissionSeconds.Value)}s.");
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
            Paused = false;
            queue.Clear();
            mobs.Clear();
            participants.Clear();
            participantPositions.Clear();
            joined.Clear();
            aliveLastTick.Clear();
            sessionId = 0;
        }

        private void DespawnAll()
        {
            if (ZDOMan.instance != null)
            {
                foreach (Mob mob in mobs) HordeSpawner.Destroy(ZDOMan.instance.GetZDO(mob.Id));
            }
            mobs.Clear();
        }

        /// <summary>
        /// Removes horde creatures that aren't part of the running horde, e.g. ones saved into the
        /// world when the host logged out mid-wave and loaded back in with their zone.
        /// </summary>
        private void SweepOrphans()
        {
            foreach (Character c in Character.GetAllCharacters().ToList())
            {
                if (!c || c.IsPlayer()) continue;
                int id = HordeSpawner.GetSessionId(c);
                if (id == 0) continue;
                if (IsActive && id == sessionId) continue;
                HordeSpawner.Despawn(c);
            }
        }

        /// <summary>
        /// Sends a message to the host and to every player who is, or was, in the fight.
        /// Players far away on the same server aren't bothered.
        /// </summary>
        private void Announce(string message)
        {
            HordeMessages.ShowLocal(MessageHud.MessageType.Center, message);

            float reach = ArenaRadius * 1.5f;
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (!peer.IsReady()) continue;
                if (joined.Contains(peer.m_uid) || HordePlayers.FlatDistance(peer.m_refPos, Anchor) <= reach)
                {
                    HordeMessages.SendToPeer(peer.m_uid, MessageHud.MessageType.Center, message);
                }
            }

            Jotunn.Logger.LogInfo(HordeMessages.Localize(message));
        }

        private float NearestParticipantDistance(Vector3 point)
        {
            float best = float.MaxValue;
            foreach (Vector3 p in participantPositions)
            {
                best = Mathf.Min(best, HordePlayers.FlatDistance(point, p));
            }
            return best;
        }

        private int CountPlayersNearHost()
        {
            if (!ZNet.instance) return 1;
            HordePlayers.Collect(players);
            Vector3 host = ZNet.instance.GetReferencePosition();
            return players.Count(p => p.Alive && HordePlayers.FlatDistance(p.Position, host) <= ArenaRadius);
        }

        private string ParticipantNames()
        {
            return participants.Count == 0 ? "nobody" : string.Join(", ", participants.Select(p => p.Name).ToArray());
        }

        private static float ArenaRadius => Mathf.Max(10f, HordeConfig.ArenaRadius.Value);

        private static string HostName()
        {
            Player local = Player.m_localPlayer;
            return local ? local.GetPlayerName() : "the host";
        }

        private static Vector3 Centroid(List<Vector3> points)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 p in points) sum += p;
            return sum / points.Count;
        }

        /// <summary>
        /// Bosses that may lead a boss wave: by default only ones already beaten in this world,
        /// so the horde never hands out a boss kill (and its progression) early.
        /// </summary>
        private static List<HordeBoss> AvailableBosses()
        {
            if (!HordeConfig.BossesNeedDefeat.Value) return CreatureCatalog.Bosses.ToList();
            if (ZoneSystem.instance == null) return new List<HordeBoss>();
            return CreatureCatalog.Bosses.Where(b => ZoneSystem.instance.GetGlobalKey(b.DefeatKey)).ToList();
        }

        /// <summary>A creature's in-game name token (translated where it's shown), or its prefab name.</summary>
        private static string DisplayName(SpawnOrder order)
        {
            if (order == null) return "a boss";
            GameObject prefab = ZNetScene.instance ? ZNetScene.instance.GetPrefab(order.Creature.Prefab) : null;
            Character character = prefab ? prefab.GetComponent<Character>() : null;
            return character ? character.m_name : order.Creature.Prefab;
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
    }
}
