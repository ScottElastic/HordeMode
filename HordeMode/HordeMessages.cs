using UnityEngine;

namespace HordeMode
{
    /// <summary>
    /// On-screen messages that reach every player, modded or not. Remote players get them
    /// through the game's own "ShowMessage" RPC, which every Valheim client registers; the
    /// receiving game translates any $tokens (like creature names) into its own language.
    /// </summary>
    internal static class HordeMessages
    {
        private const string VanillaShowMessageRpc = "ShowMessage";

        private static readonly string[] CompassPoints = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        public static void Send(HordePlayer player, MessageHud.MessageType type, string text)
        {
            if (player.IsLocal) ShowLocal(type, text);
            else SendToPeer(player.PeerId, type, text);
        }

        public static void ShowLocal(MessageHud.MessageType type, string text)
        {
            if (MessageHud.instance) MessageHud.instance.ShowMessage(type, text);
        }

        public static void SendToPeer(long peerId, MessageHud.MessageType type, string text)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(peerId, VanillaShowMessageRpc, (int)type, text);
        }

        public static string Localize(string text)
        {
            return Localization.instance != null ? Localization.instance.Localize(text) : text;
        }

        /// <summary>"42m NE". World +Z is north and +X is east, matching the in-game map.</summary>
        public static string DistanceAndDirection(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            int metres = Mathf.RoundToInt(new Vector2(delta.x, delta.z).magnitude);
            float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            if (bearing < 0f) bearing += 360f;
            return $"{metres}m {CompassPoints[Mathf.RoundToInt(bearing / 45f) % 8]}";
        }
    }
}
