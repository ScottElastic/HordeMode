using System.Collections.Generic;
using HordeMode.Waves;
using UnityEngine;

namespace HordeMode
{
    /// <summary>Finds spawn points and turns <see cref="SpawnOrder"/>s into live, hunting creatures.</summary>
    internal static class HordeSpawner
    {
        /// <summary>ZDO key holding the horde session id. Lets us find our creatures again after a reload.</summary>
        public const string SessionKey = "HordeMode_session";

        private const int GroupCenterAttempts = 24;
        private const float GroupScatter = 4f;

        private static readonly HashSet<string> warnedMissing = new HashSet<string>();

        /// <summary>
        /// Picks a point on a ring around <paramref name="origin"/>: on dry, loaded ground, and outside
        /// player bases where possible so the horde has to come to you.
        /// </summary>
        public static bool TryFindGroupCenter(Vector3 origin, float minRadius, float maxRadius, out Vector3 point)
        {
            ZoneSystem zones = ZoneSystem.instance;
            point = origin;
            if (zones == null) return false;

            if (maxRadius < minRadius) maxRadius = minRadius;

            for (int attempt = 0; attempt < GroupCenterAttempts; attempt++)
            {
                bool strict = attempt < GroupCenterAttempts * 2 / 3;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(minRadius, maxRadius);
                Vector3 candidate = origin + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                if (!zones.IsZoneLoaded(candidate)) continue;
                if (!zones.GetGroundHeight(candidate, out float height)) continue;
                if (height < WaterLevel + 0.5f) continue;
                candidate.y = height;

                if (strict)
                {
                    // Skip cliffs far above or below the player, and points inside a player base.
                    if (Mathf.Abs(height - origin.y) > 20f) continue;
                    if (EffectArea.IsPointInsideArea(candidate, EffectArea.Type.PlayerBase, 0f)) continue;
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
            if (!character)
            {
                Jotunn.Logger.LogWarning($"Prefab '{order.Creature.Prefab}' has no Character component, removing it.");
                Despawn(go);
                return null;
            }

            if (order.Level > 1)
            {
                character.SetLevel(order.Level);
            }

            if (HordeConfig.UnifyFaction.Value)
            {
                // Boss faction is hostile to players but not to other monster factions,
                // so a mixed wave fights you instead of itself.
                character.m_faction = Character.Faction.Boss;
            }

            if (!HordeConfig.DropLoot.Value)
            {
                CharacterDrop drops = go.GetComponent<CharacterDrop>();
                if (drops) drops.m_drops = new List<CharacterDrop.Drop>();
            }

            BaseAI ai = go.GetComponent<BaseAI>();
            if (ai is MonsterAI monster)
            {
                // Horde creatures stay until the wave is over, day or night.
                monster.SetDespawnInDay(false);
            }
            MakeHostile(character);

            ZNetView nview = go.GetComponent<ZNetView>();
            if (nview && nview.IsValid())
            {
                nview.GetZDO().Set(SessionKey, sessionId);
            }

            return character;
        }

        /// <summary>
        /// Points a creature at the players. Called at spawn and again every few seconds, so it only
        /// touches the creature's network state when something actually needs changing.
        /// </summary>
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
                if (!nview.IsOwner()) nview.ClaimOwnership();
                nview.Destroy();
            }
            else
            {
                Object.Destroy(go);
            }
        }

        private static float WaterLevel => ZoneSystem.instance.m_waterLevel;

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
