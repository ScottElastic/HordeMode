using System.Collections.Generic;
using HordeMode.Waves;
using Jotunn.Entities;
using UnityEngine;

namespace HordeMode
{
    /// <summary>
    /// <c>horde start [wave] | stop | skip | status | preview [wave] [count] | check | creatures [filter] | inspect &lt;prefab&gt;</c>
    /// in the F5 console.
    /// </summary>
    internal class HordeCommand : ConsoleCommand
    {
        public override string Name => "horde";

        public override string Help => "Horde mode: start [wave] | stop | skip | status | preview [wave] [count] (sample roll) | check (validate roster) | creatures [filter] (list game creatures) | inspect <prefab>";

        public override List<string> CommandOptionList() =>
            new List<string> { "start", "stop", "skip", "status", "preview", "check", "creatures", "inspect" };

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

                case "creatures":
                    ListCreatures(args.Length > 1 ? args[1] : null);
                    break;

                case "inspect":
                    if (args.Length > 1) InspectCreature(args[1]);
                    else Print("Usage: horde inspect <prefab>");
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

        /// <summary>
        /// Lists every creature prefab in the running game (name, display name, faction, base
        /// health, AI, boss key) so the roster can be checked against a new game version.
        /// </summary>
        private static void ListCreatures(string filter)
        {
            if (ZNetScene.instance == null)
            {
                Print("Load a world first: creature prefabs aren't available from the main menu.");
                return;
            }

            var inRoster = new HashSet<string>();
            foreach (HordeCreature c in CreatureCatalog.Default) inRoster.Add(c.Prefab);

            var rows = new List<string>();
            foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
            {
                if (!prefab) continue;
                Character character = prefab.GetComponent<Character>();
                BaseAI ai = prefab.GetComponent<BaseAI>();
                if (!character || !ai || character is Player) continue;

                string display = HordeMessages.Localize(character.m_name);
                string row = $"{prefab.name} | {display} | {character.m_faction} | hp {character.m_health:0} | {ai.GetType().Name}";
                if (character.m_boss) row += $" | BOSS {character.m_defeatSetGlobalKey}";
                if (inRoster.Contains(prefab.name)) row += " | in roster";

                if (!string.IsNullOrEmpty(filter) && row.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                rows.Add(row);
            }

            rows.Sort(System.StringComparer.OrdinalIgnoreCase);
            Print($"{rows.Count} creature prefab(s){(string.IsNullOrEmpty(filter) ? "" : $" matching '{filter}'")}: prefab | name | faction | base hp | AI | boss key | roster");
            foreach (string row in rows) Print(row);
        }

        /// <summary>
        /// Prints what a creature prefab is made of: its components, what it leaves behind when it
        /// dies (death effects, drops) and its boss fields. Used to vet new creatures and bosses.
        /// </summary>
        private static void InspectCreature(string name)
        {
            GameObject prefab = ZNetScene.instance ? ZNetScene.instance.GetPrefab(name) : null;
            if (!prefab)
            {
                Print($"No prefab named '{name}' (names are case-sensitive; see horde creatures).");
                return;
            }

            var components = new List<string>();
            foreach (Component component in prefab.GetComponents<Component>())
            {
                if (component && !(component is Transform)) components.Add(component.GetType().Name);
            }
            Print($"{prefab.name}: {string.Join(", ", components.ToArray())}");

            Character character = prefab.GetComponent<Character>();
            if (character)
            {
                Print($"  name {HordeMessages.Localize(character.m_name)} | faction {character.m_faction} | hp {character.m_health:0} | boss {character.m_boss} | key '{character.m_defeatSetGlobalKey}' | flying {character.m_flying}");
                Print($"  death effects: {DescribeEffects(character.m_deathEffects)}");
            }

            CharacterDrop drop = prefab.GetComponent<CharacterDrop>();
            if (drop)
            {
                var drops = new List<string>();
                foreach (CharacterDrop.Drop d in drop.m_drops)
                {
                    if (d.m_prefab) drops.Add($"{d.m_prefab.name} {d.m_amountMin}-{d.m_amountMax} @{d.m_chance:0.##}");
                }
                Print($"  drops: {(drops.Count == 0 ? "none" : string.Join(", ", drops.ToArray()))}");
            }
        }

        private static string DescribeEffects(EffectList effects)
        {
            if (effects?.m_effectPrefabs == null || effects.m_effectPrefabs.Length == 0) return "none";
            var names = new List<string>();
            foreach (EffectList.EffectData effect in effects.m_effectPrefabs)
            {
                if (effect?.m_prefab) names.Add(effect.m_prefab.name + (effect.m_enabled ? "" : " (off)"));
            }
            return string.Join(", ", names.ToArray());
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
