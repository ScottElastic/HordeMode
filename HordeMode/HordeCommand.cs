using System.Collections.Generic;
using HordeMode.Waves;
using Jotunn.Entities;
using UnityEngine;

namespace HordeMode
{
    /// <summary>
    /// <c>horde start [wave] | stop | skip | status | preview [wave] [count] | check</c> in the F5 console.
    /// </summary>
    internal class HordeCommand : ConsoleCommand
    {
        public override string Name => "horde";

        public override string Help => "Horde mode: start [wave] | stop | skip | status | preview [wave] [count] (sample roll) | check (validate roster)";

        public override List<string> CommandOptionList() =>
            new List<string> { "start", "stop", "skip", "status", "preview", "check" };

        public override void Run(string[] args)
        {
            HordeDirector director = HordeDirector.Instance;
            if (!director)
            {
                Print("HordeMode isn't initialised yet.");
                return;
            }

            string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "status";

            // The horde lives on the host. A player who joined someone else's world can still
            // preview waves and check the roster, but can't drive the horde from their console.
            bool controlsHorde = sub == "start" || sub == "stop" || sub == "skip" || sub == "status";
            if (controlsHorde && ZNet.instance && !ZNet.instance.IsServer())
            {
                Print(HordeDirector.NotHostMessage);
                return;
            }

            switch (sub)
            {
                case "start":
                    Print(director.StartHorde(ParseInt(args, 1, 1)));
                    break;

                case "stop":
                    Print(director.StopHorde());
                    break;

                case "skip":
                    Print(director.SkipWave());
                    break;

                case "status":
                    Print(director.Status());
                    break;

                case "preview":
                    int from = ParseInt(args, 1, director.IsActive ? director.Wave : 1);
                    int count = UnityEngine.Mathf.Clamp(ParseInt(args, 2, 1), 1, 20);
                    for (int wave = from; wave < from + count; wave++)
                    {
                        Print(WavePlanner.Describe(director.Preview(wave)));
                    }
                    break;

                case "check":
                    Print(CheckRoster());
                    break;

                default:
                    Print(Help);
                    break;
            }
        }

        /// <summary>Confirms every roster creature exists in this game version and is a creature.</summary>
        private static string CheckRoster()
        {
            if (ZNetScene.instance == null) return "Load a world first: creature prefabs aren't available from the main menu.";

            var missing = new List<string>();
            var notCreatures = new List<string>();
            foreach (HordeCreature creature in CreatureCatalog.Default)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(creature.Prefab);
                if (!prefab) missing.Add(creature.Prefab);
                else if (!prefab.GetComponent<Character>() || !prefab.GetComponent<BaseAI>()) notCreatures.Add(creature.Prefab);
            }

            int total = CreatureCatalog.Default.Count;
            if (missing.Count == 0 && notCreatures.Count == 0) return $"Roster OK: all {total} creatures found.";

            string result = $"Roster problems ({missing.Count + notCreatures.Count} of {total}).";
            if (missing.Count > 0) result += " Missing: " + string.Join(", ", missing.ToArray()) + ".";
            if (notCreatures.Count > 0) result += " Not creatures: " + string.Join(", ", notCreatures.ToArray()) + ".";
            return result;
        }

        private static int ParseInt(string[] args, int index, int fallback)
        {
            return args.Length > index && int.TryParse(args[index], out int value) && value > 0 ? value : fallback;
        }

        private static void Print(string message)
        {
            if (Console.instance) Console.instance.Print(message);
            Jotunn.Logger.LogInfo(message);
        }
    }
}
