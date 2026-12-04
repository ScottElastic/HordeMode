# HordeMode

Endless, escalating waves of enemies for Valheim. Every wave brings more monsters, tougher
monsters and more stars, until you fall.

**Only the host needs this mod.** Play solo, or host a world from your game and let your friends
join with plain, unmodded Valheim. They see the creatures, the stars and the horde's messages
like anything else in the game.

> **Early version (0.3.0):** started from the console. Dedicated servers aren't supported yet.

## How to play

1. Open the console with **F5** (add `-console` to Valheim's Steam launch options if F5 does nothing).
2. Type `horde start` and get ready: the first wave arrives in 10 seconds.
3. Clear each wave to earn a short break before the next, bigger one.
4. The horde ends when everyone in the fight has fallen, or when the host types `horde stop`.

| Command | What it does |
|---|---|
| `horde start [wave]` | Start a horde, optionally from a later wave |
| `horde stop` | End the horde and remove its creatures |
| `horde skip` | Skip the countdown, or abandon the current wave |
| `horde status` | Show the wave, phase, enemies left and who is in the fight |
| `horde preview [wave] [count]` | Print what upcoming waves will contain, without spawning |
| `horde check` | Confirm every creature on the roster exists in your game version |
| `horde creatures [filter]` | List every creature in your game version (name, faction, health, boss key) |
| `horde inspect <prefab>` | Show what a creature drops and leaves behind when it dies |

## Playing with friends

1. Install HordeMode (with BepInEx and Jotunn) on your own game. Your friends install nothing.
2. Start your world with **Start server** ticked (crossplay works too), and let your friends join.
3. Stand together and type `horde start`.

How it works with a group:

- **Who's in the fight:** every living player within 80 m of the fight. Each one makes waves
  bigger (+50% threat per extra player), and groups of creatures go after random players.
- **The fight follows the group,** so you can fall back to your base mid-wave.
- **Stay near the host.** The host's game runs the horde. If the host is more than 80 m from the
  fight, no new creatures arrive until they return. Anyone can still finish off what's already
  out there.
- **Dying:** when a player falls, everyone is told. The horde only ends when nobody in the fight
  is left alive. Respawn and run back to rejoin.
- **Messages:** everyone in the fight gets the wave announcements. When only a few enemies are
  left, each player gets a hint with the distance and direction to the nearest one. The host
  also has a wave counter at the top of the screen.

## How difficulty scales

- **Threat budget:** each wave gets points to spend on creatures (a Greyling costs 1, a Troll 18).
  The budget grows 15% per wave and 50% per extra player in the fight.
- **Stars:** each creature rolls for extra stars; the chance rises 4% per wave (capped at 75%).
  Once a wave hits the spawn cap, leftover budget turns into stars instead of more bodies.
- **Elite waves** (every 5th) and **champion waves** (every 10th, led by an over-levelled heavy hitter).
- **Boss waves** (every 15th, see below).
- **New creatures** unlock as you defeat bosses, or every 10 waves regardless: Meadows, Black
  Forest, Swamp, Mountains, Plains, Mistlands, Ashlands, and finally the Deep North (after Fader,
  or from wave 70).

## Boss waves

Every 15th wave, a boss leads the horde: Eikthyr, The Elder, Bonemass, Moder, Yagluth, The Queen,
Fader or Kall Fimbulbringer. It arrives mid-wave with **a quarter of its health**, surrounded by
its escort.

- Only bosses you've already beaten in this world can appear, and the newest one is the most
  likely. On a fresh world, boss waves bring a champion instead.
- Kall Fimbulbringer comes in his final phase.
- Horde bosses don't drop their trophies or boss items.

Want to meet bosses before you've beaten them? Set `BossesNeedDefeat = false`. Be aware that
killing one in the horde then counts as beating it, just like the normal boss fight (it unlocks
the same progress).

Everything above is configurable in `BepInEx/config/com.hordemode.valheim.cfg` on the host.
