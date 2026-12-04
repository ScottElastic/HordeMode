# HordeMode

Endless, escalating waves of enemies for Valheim. Every wave brings more monsters, tougher
monsters and more stars, until you fall.

> **Prototype (0.1.0):** single player only. Started from the console; a buildable horde totem
> and multiplayer support are next.

## How to play

1. Open the console with **F5** (add `-console` to Valheim's Steam launch options if F5 does nothing).
2. Type `horde start` and get ready: the first wave arrives in 10 seconds.
3. Clear each wave to earn a short break before the next, bigger one.
4. The horde ends when you die, or when you type `horde stop`.

| Command | What it does |
|---|---|
| `horde start [wave]` | Start a horde, optionally from a later wave |
| `horde stop` | End the horde and remove its creatures |
| `horde skip` | Skip the countdown, or abandon the current wave |
| `horde status` | Show the wave, phase and enemies left |
| `horde preview [wave] [count]` | Print what upcoming waves will contain, without spawning |
| `horde check` | Confirm every creature on the roster exists in your game version |

## How difficulty scales

- **Threat budget:** each wave gets points to spend on creatures (a Greyling costs 1, a Troll 18).
  The budget grows 15% per wave and 50% per extra nearby player.
- **Stars:** each creature rolls for extra stars; the chance rises 4% per wave (capped at 75%).
  Once a wave hits the spawn cap, leftover budget turns into stars instead of more bodies.
- **Elite waves** (every 5th) and **champion waves** (every 10th, led by an over-levelled heavy hitter).
- **New creatures** unlock as you defeat bosses, or every 10 waves regardless.

Everything above is configurable in `BepInEx/config/com.hordemode.valheim.cfg`.
