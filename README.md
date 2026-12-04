# HordeMode

An open-source Valheim mod: endless, escalating waves of enemies. Every wave brings more
monsters, tougher monsters and more stars, until you fall.

**Status: 0.1.0 prototype, single player.** The player-facing description lives in
[HordeMode/README.md](HordeMode/README.md) (it doubles as the Thunderstore page).

## Project layout

```
HordeMode.sln
HordeMode/                 the BepInEx plugin
  HordeModePlugin.cs       entry point: binds config, registers the console command
  HordeDirector.cs         wave state machine: countdown -> spawning -> fighting -> cleared
  HordeSpawner.cs          spawn-point search, creature setup (level, faction, hunting)
  HordeHud.cs              on-screen wave line
  HordeCommand.cs          `horde` console command
  HordeConfig.cs           every tuning knob (server-synced, admin-only)
  Waves/                   pure C# wave planning: no Unity or Valheim references
    CreatureCatalog.cs     creature roster, tiers, threat costs
    WavePlanner.cs         budget, star rolls, elite/champion waves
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
2. Launch Valheim, then check `BepInEx/LogOutput.log` for `HordeMode 0.1.0 loaded`.
3. Load a throwaway world, press **F5**, and try:
   - `horde check` confirms every roster creature exists in this game version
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
2. **Multiplayer**: a buildable Horde Totem that stores wave state on its network object (survives
   restarts and owner hand-off); levels decided once and synced; player-count scaling
3. **Content**: YAML creature pools and wave styles; Deep North tier; optional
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
