using System.Collections.Generic;
using HordeMode.Waves;
using UnityEngine;

namespace HordeMode
{
    /// <summary>
    /// Finds spawn points and turns <see cref="SpawnOrder"/>s into live, hunting creatures.
    ///
    /// Multiplayer notes: a creature is simulated by whichever game "owns" it. The host owns what
    /// it spawns for as long as the creature stays inside the host's active area; past that, a
    /// nearby player's game takes over, and that game may be unmodded. So everything that must
    /// survive a hand-off (level, hunting, staying through daylight, our session tag) is stored
    /// on the creature's network object, which every client reads. Faction and loot are plain
    /// prefab fields the network doesn't carry: <see cref="ApplyHostRules"/> re-applies them
    /// whenever the host owns the creature again.
    /// </summary>
    internal static class HordeSpawner
    {
        /// <summary>ZDO key holding the horde session id. Lets us find our creatures again after a reload.</summary>
        public const string SessionKey = "HordeMode_session";

        private const int GroupCenterAttempts = 24;
        private const float GroupScatter = 4f;

        private static readonly HashSet<string> warnedMissing = new HashSet<string>();

        /// <summary>
        /// Picks a point on a ring around <paramref name="origin"/>: on dry, loaded ground inside the
        /// host's active area, and (where possible) outside player bases and away from every player
        /// in <paramref name="keepAway"/>, so the horde has to come to them.
        /// </summary>
        public static bool TryFindGroupCenter(Vector3 origin, float minRadius, float maxRadius,
            IList<Vector3> keepAway, Vector3 hostCenter, out Vector3 point)
        {
            ZoneSystem zones = ZoneSystem.instance;
            point = origin;
            if (zones == null || ZNet.instance == null) return false;

            if (maxRadius < minRadius) maxRadius = minRadius;
            float keepAwayDistance = minRadius * 0.75f;

            for (int attempt = 0; attempt < GroupCenterAttempts; attempt++)
            {
                bool strict = attempt < GroupCenterAttempts * 2 / 3;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(minRadius, maxRadius);
                Vector3 candidate = origin + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                // The host has to simulate a new creature for its first moments to set it up.
                if (!ZNetScene.InActiveArea(candidate, hostCenter)) continue;
                if (!zones.IsZoneLoaded(candidate)) continue;
                if (!zones.GetGroundHeight(candidate, out float height)) continue;
                if (height < WaterLevel + 0.5f) continue;
                candidate.y = height;

                if (strict)
                {
                    // Skip cliffs far above or below the player, points inside a player base,
                    // and points right next to another player in the fight.
                    if (Mathf.Abs(height - origin.y) > 20f) continue;
                    if (EffectArea.IsPointInsideArea(candidate, EffectArea.Type.PlayerBase, 0f)) continue;
                    if (IsNearAny(candidate, keepAway, keepAwayDistance)) continue;
                }

                point = candidate;
                return true;
            }

            return false;
        }

        /// <summary>Spawns one creature near <paramref name="groupCenter"/>. Returns null if it couldn't.</summary>
        public static Character Spawn(SpawnOrder order, Vector3 groupCenter, int sessionId)
        {
            GameObject prefab = ZNetScene.instance ? ZNetScene.instance.GetPrefab(order.Creature.Prefab) : null;
            if (!prefab)
            {
                if (warnedMissing.Add(order.Creature.Prefab))
                {
                    Jotunn.Logger.LogWarning($"Unknown creature prefab '{order.Creature.Prefab}', skipping it.");
                }
                return null;
            }

            Vector3 position = ScatterAround(groupCenter);
            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            GameObject go = Object.Instantiate(prefab, position, rotation);

            Character character = go.GetComponent<Character>();
            ZNetView nview = go.GetComponent<ZNetView>();
            if (!character || !nview || !nview.IsValid())
            {
                Jotunn.Logger.LogWarning($"Prefab '{order.Creature.Prefab}' isn't a networked creature, removing it.");
                Despawn(go);
                return null;
            }

            // Stored on the network object: kept when another player's game takes the creature over.
            if (order.Level > 1)
            {
                character.SetLevel(order.Level);
            }
            if (order.Boss)
            {
                // Current health lives on the network object and only the owner (us, right after
                // spawning) can set it. A creature's game only resets health that's still full,
                // so the boss stays weakened when another player's game takes it over.
                float share = Mathf.Clamp(HordeConfig.BossHealth.Value, 0.01f, 1f);
                character.SetHealth(character.GetMaxHealth() * share);
            }
            if (character.GetBaseAI() is MonsterAI monster)
            {
                // Horde creatures stay until the wave is over, day or night.
                monster.SetDespawnInDay(false);
            }
            nview.GetZDO().Set(SessionKey, sessionId);

            ApplyHostRules(character);
            return character;
        }

        /// <summary>
        /// Settings that only work while the host's game simulates the creature. Safe to call
        /// repeatedly: it only touches network state when something actually needs changing.
        /// </summary>
        public static void ApplyHostRules(Character character)
        {
            if (!character) return;

            if (HordeConfig.UnifyFaction.Value && character.m_faction != Character.Faction.Boss)
            {
                // Boss faction is hostile to players but not to other monster factions,
                // so a mixed wave fights you instead of itself.
                character.m_faction = Character.Faction.Boss;
            }

            if (!HordeConfig.DropLoot.Value || (character.IsBoss() && !HordeConfig.BossLoot.Value))
            {
                CharacterDrop drops = character.GetComponent<CharacterDrop>();
                if (drops && drops.m_drops.Count > 0) drops.m_drops = new List<CharacterDrop.Drop>();
            }

            MakeHostile(character);
        }

        /// <summary>Points a creature at the players.</summary>
        public static void MakeHostile(Character character)
        {
            BaseAI ai = character.GetBaseAI();
            if (!ai) return;

            // m_huntPlayer is private in the game; the publicized reference assemblies expose it.
            if (!ai.m_huntPlayer) ai.SetHuntPlayer(true);
            if (!ai.IsAlerted()) ai.Alert();
        }

        public static int GetSessionId(Character character)
        {
            ZNetView nview = character ? character.GetComponent<ZNetView>() : null;
            if (!nview || !nview.IsValid()) return 0;
            return nview.GetZDO().GetInt(SessionKey, 0);
        }

        public static void Despawn(Character character)
        {
            if (character) Despawn(character.gameObject);
        }

        public static void Despawn(GameObject go)
        {
            if (!go) return;
            ZNetView nview = go.GetComponent<ZNetView>();
            if (nview && nview.IsValid())
            {
                ReleaseBoss(nview.GetZDO());
                if (!nview.IsOwner()) nview.ClaimOwnership();
                nview.Destroy();
            }
            else
            {
                Object.Destroy(go);
            }
        }

        /// <summary>
        /// Removes a creature by its network object, whether or not the host has it loaded and
        /// whoever simulates it. The host takes ownership first: only the owner may destroy it.
        /// </summary>
        public static void Destroy(ZDO zdo)
        {
            if (zdo == null || ZDOMan.instance == null) return;

            ZNetView view = ZNetScene.instance ? ZNetScene.instance.FindInstance(zdo) : null;
            if (view)
            {
                Despawn(view.gameObject);
                return;
            }

            ReleaseBoss(zdo);
            zdo.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(zdo);
        }

        /// <summary>
        /// An alerted boss counts toward the world's "active bosses" (which blocks portals with
        /// the No Boss Portals world modifier) until it dies. Removing one without killing it
        /// has to take it off that count, or the portals would stay blocked.
        /// </summary>
        private static void ReleaseBoss(ZDO zdo)
        {
            if (zdo == null || ZoneSystem.instance == null || !zdo.GetBool(ZDOVars.s_bossCount)) return;
            zdo.Set(ZDOVars.s_bossCount, false);
            ZoneSystem.instance.GetGlobalKey(GlobalKeys.activeBosses, out float active);
            ZoneSystem.instance.SetGlobalKey(GlobalKeys.activeBosses, Mathf.Max(0f, active - 1f));
        }

        private static float WaterLevel => ZoneSystem.instance.m_waterLevel;

        private static bool IsNearAny(Vector3 point, IList<Vector3> others, float distance)
        {
            if (others == null) return false;
            foreach (Vector3 other in others)
            {
                if (HordePlayers.FlatDistance(point, other) < distance) return true;
            }
            return false;
        }

        private static Vector3 ScatterAround(Vector3 center)
        {
            Vector2 offset = Random.insideUnitCircle * GroupScatter;
            Vector3 position = center + new Vector3(offset.x, 0f, offset.y);
            if (ZoneSystem.instance.GetGroundHeight(position, out float height) && height >= WaterLevel)
            {
                position.y = height;
            }
            else
            {
                position = center;
            }

            position.y += 0.25f;
            return position;
        }
    }
}
