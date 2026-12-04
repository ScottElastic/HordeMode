using HordeMode.Waves;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace HordeMode
{
    /// <summary>
    /// A single line at the top of the host's screen: wave number, countdown, enemies left.
    /// Only the host runs the horde, so only the host has this line; everyone else follows the
    /// horde through on-screen messages.
    /// </summary>
    internal class HordeHud : MonoBehaviour
    {
        private const float RefreshInterval = 0.25f;
        private const int StragglerHintThreshold = 3;

        private static readonly Color TextColor = new Color(1f, 0.72f, 0.3f);

        private GameObject root;
        private Text label;
        private float refreshTimer;

        private void Update()
        {
            HordeDirector director = HordeDirector.Instance;
            Player player = Player.m_localPlayer;
            bool show = director && director.IsActive && player;

            if (!show)
            {
                if (root) root.SetActive(false);
                return;
            }

            if (!EnsureCreated()) return;
            if (!root.activeSelf) root.SetActive(true);

            refreshTimer -= Time.deltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = RefreshInterval;

            label.text = BuildLine(director, player);
        }

        private bool EnsureCreated()
        {
            if (root) return true;
            if (GUIManager.IsHeadless()) return false;

            // CustomGUIFront is rebuilt with each scene, so this runs again after returning to the menu.
            GameObject parent = GUIManager.CustomGUIFront;
            if (!parent) return false;

            root = GUIManager.Instance.CreateText(
                text: string.Empty,
                parent: parent.transform,
                anchorMin: new Vector2(0.5f, 1f),
                anchorMax: new Vector2(0.5f, 1f),
                position: new Vector2(0f, -70f),
                font: GUIManager.Instance.AveriaSerifBold,
                fontSize: 22,
                color: TextColor,
                outline: true,
                outlineColor: Color.black,
                width: 800f,
                height: 40f,
                addContentSizeFitter: false);
            root.name = "HordeMode_WaveLabel";

            label = root.GetComponent<Text>();
            if (label) label.alignment = TextAnchor.MiddleCenter;
            return label;
        }

        private static string BuildLine(HordeDirector director, Player player)
        {
            if (director.Paused)
            {
                return $"Wave {director.Wave} - paused until you return  |  fight {HordeMessages.DistanceAndDirection(player.transform.position, director.Anchor)}";
            }

            switch (director.Phase)
            {
                case HordePhase.Countdown:
                    return $"Wave {director.Wave} in {Mathf.CeilToInt(director.PhaseTimer)}s";

                case HordePhase.Spawning:
                case HordePhase.Fighting:
                    string kind = director.CurrentPlan == null ? "" :
                        director.CurrentPlan.Kind == WaveKind.Boss ? " (boss)" :
                        director.CurrentPlan.Kind == WaveKind.Champion ? " (champion)" :
                        director.CurrentPlan.Kind == WaveKind.Elite ? " (elite)" : "";
                    int remaining = director.AliveCount + director.QueuedCount;
                    string line = $"Wave {director.Wave}{kind} - {remaining} left";

                    if (director.Phase == HordePhase.Fighting &&
                        director.AliveCount > 0 && director.AliveCount <= StragglerHintThreshold &&
                        director.TryGetNearestAlive(player.transform.position, out Vector3 nearest))
                    {
                        line += $"  |  nearest {HordeMessages.DistanceAndDirection(player.transform.position, nearest)}";
                    }
                    return line;

                default:
                    return string.Empty;
            }
        }
    }
}
