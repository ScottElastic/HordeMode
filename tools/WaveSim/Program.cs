using System;
using System.Linq;
using HordeMode.Waves;

// Prints the planned composition of a range of waves using the same planner the mod uses,
// so balance changes can be checked without launching Valheim.
//
//   dotnet run --project tools/WaveSim -- [fromWave] [toWave] [players] [bossTier] [seed]
//
int from = ArgInt(args, 0, 1);
int to = ArgInt(args, 1, 30);
int players = ArgInt(args, 2, 1);
int bossTier = ArgInt(args, 3, 0);
int seed = ArgInt(args, 4, 1234);

var settings = new WaveSettings();
var roster = CreatureCatalog.Default.ToList();
// Beating a biome's boss unlocks the next tier, so boss tier N means bosses 0..N-1 are down.
var bosses = CreatureCatalog.Bosses.Where(b => b.Tier < bossTier).ToList();
var rng = new Random(seed);

Console.WriteLine($"Waves {from}-{to}, {players} player(s), boss tier {bossTier}, seed {seed}");
Console.WriteLine();
Console.WriteLine("wave  kind      tier  budget  spawns  avg*   max*  top creatures");
for (int wave = from; wave <= to; wave++)
{
    WavePlan plan = WavePlanner.Plan(wave, players, bossTier, roster, bosses, settings, rng);
    double avgStars = plan.Orders.Count > 0 ? plan.Orders.Average(o => o.Stars) : 0;
    int maxStars = plan.Orders.Count > 0 ? plan.Orders.Max(o => o.Stars) : 0;
    string boss = plan.Orders.Where(o => o.Boss).Select(o => $"BOSS {o.Creature.Prefab}, ").FirstOrDefault() ?? "";
    string top = boss + string.Join(", ", plan.Orders
        .Where(o => !o.Boss)
        .GroupBy(o => o.Creature.Prefab)
        .OrderByDescending(g => g.Count())
        .Take(4)
        .Select(g => $"{g.Count()} {g.Key}"));
    Console.WriteLine($"{wave,4}  {plan.Kind,-8}  {plan.Tier,4}  {plan.Budget,6:0}  {plan.Orders.Count,6}  {avgStars,4:0.0}  {maxStars,5}  {top}");
}

static int ArgInt(string[] a, int i, int fallback) => a.Length > i && int.TryParse(a[i], out int v) ? v : fallback;
