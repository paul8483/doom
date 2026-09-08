# Doom Unity 3D Remake 2.2

The 2.1 backlog, closed in full: a difficulty menu, the Classic texture
animations, and every vanilla-fidelity tail the 2.1.0 code review had
deferred. No new assets; Episode 1 with Freedoom Phase 1 as before.

### New

**Difficulty menu**
- New Game opens the skill menu (I'm too young to die … Nightmare!) with
  the vanilla rows and the Nightmare confirmation. The skill is fixed for
  the campaign, survives level changes and death restarts, and rides in
  the save
- Things spawn by their skill bits, so the easy and medium layers finally
  differ from Ultra-Violence (the port always ran UV: E1M1 fields 17
  monsters on easy against 39)
- Vanilla modifiers: I'm too young to die halves the damage the player
  takes; it and Nightmare double every ammo pickup. Nightmare's fast
  monsters and respawns are not ported

### Fixes (both modes)

**Classic**
- Animated textures cycle in Classic too — nukage, water, lava, blood,
  waterfalls, fire — with the 8-tic hard cuts of P_UpdateSpecials. Enhanced
  keeps its cross-fading fluids on top
- A surface built on a later frame of a sequence runs that many frames
  ahead of its neighbours (texturetranslation), in both modes

**Sector specials**
- Raise-and-change / lower-and-change floors rewrite the sector's flat and
  special (the raised nukage pit on E1M3 becomes a floor and stops hurting)
- Perpetual plats (53/87) bob between their lowest and highest neighbours
  forever with the PLATWAIT dwell; stop lines (54/89) freeze them in
  place and a later perpetual line wakes them (E1M7)
- Stairs follow EV_BuildStairs: only lines whose front is the current
  step continue the chain, and a step already moving still counts its
  height
- Raise-to-shortest-lower-texture (30/96) and the donut (9) execute, with
  vanilla's texture-0 quirk for a missing lower texture
- The stair switch no longer leaks an un-begun mover that threw every
  frame

**Combat and effects**
- Teleports spawn the fog and play the cue at BOTH ends, and the player
  is frozen for 18 tics on arrival
- Splash damage is measured the vanilla way (Chebyshev, no height term):
  a target on a ledge or on the diagonal inside the square is hit
- Bullet puffs start on their third frame for punches and the chainsaw;
  light hits bleed shorter
- A pending weapon on an idle gun switches at once after a load

**Saves**
- Schema v10: campaign skill (v9) and every sector's live flat and special
  (v10); older saves still load. Perpetual plats save their stasis. A
  1.x save taken while a door opened now restores that door as a door
  (it used to come back one-shot and never close)

### Enhanced

- The texture pack on disk is indexed, not read whole: a hit reads one
  entry from the file, a flush copies the untouched entries as raw bytes.
  Load and flush no longer hold the whole pack in memory, and packs over
  2 GB work
- The five 3D presentation models share one base; a dead lighting path
  was removed. No visual change
- Runtime wall rebuilds walk only the moving sector's own lines

### Compatibility

- Saves from 1.x, 2.0 and 2.1.x load (schemas v1–v9 migrate on read; v10
  adds per-sector flat and special)
- Settings unchanged (schema v4)

### Download

- `DoomUnity-2.2.0-windows-x64.zip` — unpack and run `DoomUnity.exe`
- `DoomUnity-2.2.0-linux-x64.zip` — unpack and run `DoomUnity.x86_64`
