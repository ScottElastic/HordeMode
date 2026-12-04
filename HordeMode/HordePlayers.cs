using System.Collections.Generic;
using UnityEngine;

namespace HordeMode
{
    /// <summary>A player as the host sees them: its own player, or a connected peer's character.</summary>
    internal struct HordePlayer
    {
        /// <summary>The peer's id, or 0 for the host's own player.</summary>
        public long PeerId;
        public string Name;
        public Vector3 Position;
        public bool Alive;

        public bool IsLocal => PeerId == 0;
    }

    /// <summary>
    /// Lists every player in the world from the host's point of view. Works for players far
    /// from the host too: the host keeps every player's network object, so their position and
    /// death flag are available even when their character isn't loaded on the host.
    /// </summary>
    internal static class HordePlayers
    {
        public static void Collect(List<HordePlayer> into)
        {
            into.Clear();

            ZNet net = ZNet.instance;
            if (!net || ZDOMan.instance == null) return;

            Player local = Player.m_localPlayer;
            if (local)
            {
                into.Add(new HordePlayer
                {
                    PeerId = 0,
                    Name = local.GetPlayerName(),
                    Position = local.transform.position,
                    Alive = !local.IsDead(),
                });
            }
            else if (!net.IsDedicated() && Game.instance != null && Game.instance.GetPlayerProfile() != null)
            {
                // The host's player object is destroyed a few seconds after death and only comes
                // back on respawn. Keep the host listed (as dead) so a wipe is still noticed.
                into.Add(new HordePlayer
                {
                    PeerId = 0,
                    Name = Game.instance.GetPlayerProfile().GetName(),
                    Position = net.GetReferencePosition(),
                    Alive = false,
                });
            }

            foreach (ZNetPeer peer in net.GetPeers())
            {
                if (!peer.IsReady()) continue;

                // m_characterID is cleared while a player is dead or still loading in.
                ZDO character = peer.m_characterID.IsNone() ? null : ZDOMan.instance.GetZDO(peer.m_characterID);
                into.Add(new HordePlayer
                {
                    PeerId = peer.m_uid,
                    Name = string.IsNullOrEmpty(peer.m_playerName) ? "A viking" : peer.m_playerName,
                    Position = character != null ? character.GetPosition() : peer.m_refPos,
                    Alive = character != null && !character.GetBool(ZDOVars.s_dead),
                });
            }
        }

        /// <summary>Horizontal distance, so standing on a roof doesn't take you out of the fight.</summary>
        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
