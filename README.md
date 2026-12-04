# HordeMode

An open-source Valheim mod: endless, escalating waves of enemies. Every wave brings more
monsters, tougher monsters and more stars, until you fall.

**Status: 0.3.0, single player and host-run multiplayer, with boss waves and the Deep North.**
Only the host needs the mod: friends
join with unmodded Valheim. The player-facing description lives in
[HordeMode/README.md](HordeMode/README.md) (it doubles as the Thunderstore page).

## Project layout

```
HordeMode.sln
HordeMode/                 the BepInEx plugin
  HordeModePlugin.cs       entry point: binds config, registers the console command
  HordeDirector.cs         wave state machine (host only): countdown -> spawning -> fighting -> cleared
  HordeSpawner.cs          spawn-point search, creature setup (level, faction, hunting)
  HordePlayers.cs          every player as the host sees them (position, alive), incl. remote ones
  HordeMessages.cs         on-screen messages for all players via the game's own RPC
  HordeHud.cs              on-screen wave line (host)
  HordeCommand.cs          `horde` console command
  HordeConfig.cs           every tuning knob (server-synced, admin-only)
  Waves/                   pure C# wave planning: no Unity or Valheim references
    CreatureCatalog.cs     creature roster, tiers, threat costs, bosses
    WavePlanner.cs         budget, star rolls, elite/champion/boss waves
  Package/                 Thunderstore manifest + icon
tools/WaveSim/             console app that prints wave plans, for balancing
scripts/publish.ps1        post-build: deploy (Debug) or package (Release)
```

`Waves/` deliberately has no game dependencies, so balance changes can be checked with
`tools/WaveSim` in a second instead of a game launch.

## Setup

You need:

- Valheim (Steam), with [BepInExPack_Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/)
  and [Jotunn 2.30.3](https://thunderstore.io/c/valheim/p/ValheimModding/Jotunn/) installed into the game
  folder (or an r2modman profile, see below)
- [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer (no Visual Studio required; Rider or VS work too)

Then:

```powershell
Copy-Item Environment.props.example Environment.props   # edit VALHEIM_INSTALL if needed
dotnet build HordeMode.sln
```

The first build runs Jotunn's pre-build task, which writes "publicized" copies of the game
assemblies to `valheim_Data/Managed/publicized_assemblies` (regenerated after game updates).
A Debug build then copies `HordeMode.dll` to `BepInEx/plugins/HordeMode/`.

Using an r2modman profile instead of the game folder? Set `BEPINEX_PATH` (and `MOD_DEPLOYPATH`)
in `Environment.props` to the profile's BepInEx folder.

Always build the **solution**, not the `.csproj`: Jotunn finds `Environment.props` through the
solution directory.

## Testing in game

1. In Steam, add `-console` to Valheim's launch options (enables the F5 console).
2. Launch Valheim, then check `BepInEx/LogOutput.log` for `HordeMode 0.3.0 loaded`.
3. Load a throwaway world, press **F5**, and try:
   - `horde check` confirms every roster creature exists in this game version
   - `horde creatures [filter]` lists every creature prefab in the game (faction, health, boss key),
     and `horde inspect <prefab>` shows what one drops and spawns on death: use these to vet
     new creatures after a game update
   - `horde preview 1 10` prints waves 1-10 without spawning anything
   - `horde start` starts at wave 1; `horde start 20` jumps ahead
   - `horde skip`, `horde status`, `horde stop`
   - `devcommands` then `god` if you want to watch waves without dying
4. Every wave's full composition is written to `BepInEx/LogOutput.log`.

Things worth watching on a first run:

- [ ] Groups spawn 35-55 m away on dry ground, outside your base, and walk in to attack
- [ ] Mixed waves (e.g. Greydwarfs + Skeletons) attack you, not each other (`UnifyFaction`)
- [ ] Starred creatures show 1-2 stars and hit harder
- [ ] The wave line at the top of the screen counts down and updates
- [ ] Dying ends the horde and removes leftovers; logging out mid-wave and back in cleans them up
- [ ] Any `Unknown creature prefab` warnings in the log (a roster name to fix)

### Testing boss waves

Boss waves only use bosses the world has beaten, so on a throwaway world:

1. `devcommands`, then `setkey defeated_eikthyr` (and `defeated_gdking`, `defeated_bonemass`,
   `defeated_dragon`, `defeated_goblinking`, `defeated_queen`, `defeated_fader`,
   `defeated_frozenking_p3` for the rest)
2. `horde preview 15` shows the boss; `horde start 15` fights it
3. For a boss every wave, set `BossWaveEvery = 1` in the config and use `horde skip` to cycle

- [ ] The boss arrives mid-wave with "has arrived, weakened: 25% health!" and its health bar
      starts at a quarter
- [ ] It hunts you outside its arena; killing it drops no trophy (`BossLoot = false`)
- [ ] `horde skip` or `horde stop` with a live boss doesn't leave portals blocked under the
      No Boss Portals world modifier

## How multiplayer works

HordeMode runs only on the host: single player, or a world hosted from the game with
**Start server**. Nothing in it needs the other players' games to cooperate, so they can join
with unmodded Valheim:

- **Joining:** the plugin is `NetworkCompatibility(VersionCheckOnly)`, and Jotunn itself is
  `VersionCheckOnly`, so Jotunn's connection check never requires the mod on clients. A player
  who *does* have HordeMode must run the same minor version.
- **Creatures** are ordinary networked objects. The host simulates the ones it spawns while
  they're in its active area; past that, a nearby player's game takes them over. Level,
  hunting, alert state, "don't despawn at day" and our session tag live on the network object
  and survive that hand-off. Faction (`UnifyFaction`) and loot (`DropLoot`) are prefab fields the
  network doesn't carry, so they only apply while the host simulates the creature; the director
  re-applies them whenever the host owns it again.
- **Tracking** is by network id (ZDOID), not by local object, so the host sees kills and
  positions even for creatures only another player has loaded.
- **Messages** go through the game's own `ShowMessage` routed RPC, which every client registers
  (`MessageHud.Start`). Text is translated on the receiving end, so `$enemy_troll` works.
- **Spawning** needs ground height and the host's own simulation, so spawn points must be inside
  the host's active area. That's why the horde pauses when the host leaves the fight.

Dedicated servers aren't supported yet: they have no local player or console, and don't load
terrain around players.

### Testing with a friend

You need a second person (one Steam account can't join its own hosted world). The friend
doesn't install anything.

- [ ] Friend joins a world you host with HordeMode installed (no "incompatible mods" error)
- [ ] `horde start`: both of you see "The horde is coming!" and the wave announcements
- [ ] `horde status` lists both players; wave 1 is ~50% bigger than solo (`horde preview 1`)
- [ ] Groups go after both of you; stars show on the friend's screen too
- [ ] The friend kills creatures out of your view: your wave counter still goes down
- [ ] The friend sees "N enemies left, nearest Xm DIR" near the end of a wave
- [ ] One player dies: "X has fallen!"; the horde continues; respawning and running back rejoins
- [ ] Host walks >80 m away: "The horde waits for ... to return", then resumes on return
- [ ] Both die: "The horde overran you on wave N" and leftovers are removed

## Balancing

```powershell
dotnet run --project tools/WaveSim -- 1 30          # waves 1-30, solo, fresh world
dotnet run --project tools/WaveSim -- 1 30 3 4      # 3 players, 4 bosses down
```

Arguments: `fromWave toWave players bossTier seed`. Defaults match `HordeConfig`.

## Releasing

```powershell
dotnet build HordeMode.sln -c Release
```

This produces `HordeMode/bin/Release/net48/HordeMode.zip`, ready to upload to Thunderstore.
Before releasing, bump `PluginVersion` in `HordeModePlugin.cs` and `version_number` in
`Package/manifest.json`, update `HordeMode/CHANGELOG.md`, and keep the Jotunn version in the
manifest equal to the `JotunnLib` package version in `HordeMode.csproj`.

## Roadmap

1. ~~Single-player prototype~~: console commands, budget scaling, stars, elite/champion waves, HUD
2. ~~Host-run multiplayer~~: friends join unmodded; participants, wipe detection, messages for all.
   Next: a way for players without the mod to start or vote on waves (for example chat commands),
   dedicated server support, and resuming a horde after a restart. No custom prefabs or items:
   unmodded players couldn't load them.
3. **Content**: ~~Deep North tier~~ and ~~weakened boss waves~~ (0.3.0); YAML creature pools and
   wave styles; roster gaps (Bear, Vile, Lox and other creatures added in recent updates); optional
   [Star Level System](https://thunderstore.io/c/valheim/p/MidnightMods/StarLevelSystem/) integration
   for 3+ star visuals and affixes; per-wave rewards
4. **Release polish**: sounds/effects, compatibility pass (Custom Raids, Valheim Fortress, SLS),
   Thunderstore listing

## Notes

- Never commit game or BepInEx DLLs (`.gitignore` blocks them); they're copyrighted.
- Windows Smart App Control can block freshly built `.exe` files; the tools here run through
  `dotnet` itself, so they aren't affected.
- Started from the [JotunnModStub](https://github.com/Valheim-Modding/JotunnModStub) template (MIT-0).

## License

[MIT](LICENSE)
