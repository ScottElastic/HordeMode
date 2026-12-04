# Changelog

## 0.3.0 (bosses and the Deep North)

- **Boss waves:** every 15th wave is led by a weakened boss. It arrives with 25% of its health,
  without stars, and takes 40% of the wave's budget; the rest is its escort. Only bosses you've
  already beaten in this world can appear (Eikthyr through Fader, and Kall Fimbulbringer).
  The newest biome's boss is the most likely. With no boss available, the wave gets a champion.
- Kall Fimbulbringer appears in his final phase only: his earlier phases each spawn the next one
  at full health when they die.
- Horde bosses don't drop their trophy or boss items by default, so the horde isn't a boss farm.
- **Deep North tier** (tier 7), unlocked by beating Fader or reaching wave 70: frozen Greydwarfs
  and Skeletons, Elakings, Pulps, Hexen, Krigen, the Eyeless One, Barka and the Gammeltroll.
- Removing a live boss (wave skipped, horde ended, straggler sent back) takes it off the world's
  active boss count, so the No Boss Portals world modifier doesn't stay stuck on.
- New config section `5 - Bosses`: `BossWaveEvery`, `BossHealth`, `BossBudgetShare`,
  `BossesNeedDefeat`, `BossLoot`.
- New console commands: `horde creatures [filter]` lists every creature in the running game,
  `horde inspect <prefab>` shows what a creature drops and spawns when it dies.

## 0.2.0 (multiplayer)

- Only the host needs HordeMode. Friends can join with unmodded Valheim (no BepInEx or Jotunn).
- Every living player within `ArenaRadius` (80 m) of the fight takes part: they scale the wave
  size, creatures are sent at them, and they get the horde's messages.
- The fight follows the group. It pauses while the host is farther than `ArenaRadius` away,
  since the host's game has to set up new creatures.
- The horde ends when nobody in the fight is left alive, not when one player dies.
  Fallen players are announced to everyone.
- Players without the mod get on-screen messages: wave start and clear, a 10-second warning,
  champion arrivals, and the distance and direction to the last few enemies.
- Creatures are tracked over the network, so a kill counts wherever it happens. Stragglers that
  wander off or freeze where no player is nearby are sent back to respawn near the players.
- New config section `4 - Multiplayer`: `ArenaRadius`, `WipeGraceSeconds`.
- `horde status` lists the players in the fight. Other players' `horde start/stop/skip/status`
  explain that only the host runs the horde.

## 0.1.0 (prototype)

- Endless waves started from the console with `horde start [wave]`.
- Threat budget per wave that grows every wave and with nearby player count.
- Star chance rises with the wave number; leftover budget past the spawn cap turns into extra stars.
- Elite waves every 5th wave, champion waves every 10th.
- Creature tiers unlock with boss kills, or every 10 waves regardless.
- Groups spawn on a ring outside player bases and hunt the player.
- On-screen wave counter, countdown and "nearest enemy" hint for stragglers.
- `horde preview` prints upcoming waves without spawning anything.
- `horde check` validates the creature roster against the running game.
- Single player only for now.
