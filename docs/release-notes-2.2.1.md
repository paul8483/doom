# Doom Unity 3D Remake 2.2.1

A patch release over 2.2.0 that finishes the difficulty menu: Nightmare now
plays like Nightmare. Until this release it was Ultra-Violence with double
ammo, which made it the easier of the two. No new assets; Episode 1 with
Freedoom Phase 1 as before.

### Nightmare (both modes)

**Fast monsters**
- Demons and spectres run, bite and recover from pain twice as fast
- Imp and baron fireballs fly at speed 20 (10 and 15 on other skills)
- Monsters may attack on any step instead of only between moves, do not
  turn away after an attack, and fire without the usual delay after
  waking up

**Respawning**
- A killed monster can rise again. After at least 12 seconds it comes back
  at a random moment at its original map spot, with teleport fog and sound
  at the corpse and at the spot
- If the player, a live monster or a barrel stands there, it tries again
  later
- Gibbed monsters rise too, in 2D and in 3D
- Every kill counts, so the intermission can show more than 100% kills, as
  in vanilla

Other skills are unchanged.

### Compatibility

- Save schema unchanged (v10): saves from 1.x and 2.x load. The respawn
  timers and repeat kills are saved
- In a Nightmare save made with 2.2.0, monsters that are already dead will
  start to respawn
- Settings unchanged (schema v4)

### Download

- `DoomUnity-2.2.1-windows-x64.zip` — unpack and run `DoomUnity.exe`
- `DoomUnity-2.2.1-linux-x64.zip` — unpack and run `DoomUnity.x86_64`
