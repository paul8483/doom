# Doom Unity 3D Remake 2.5.0

A new status bar for Enhanced mode, and two items that used to lie on the
floor for nothing can now be picked up.

### New status bar (Enhanced)

- AMMO, HEALTH, ARMS and ARMOR are easy to read, and so are the digits
- The six key icons, cards and skulls, were redrawn and no longer blur into
  coloured spots
- Bullets, shells, rockets and cells have recognisable pictures next to their
  counters
- It is still pixel art, in keeping with the marine's face and the rest of the
  game. Pale specks around the marine's head are gone

### Partial invisibility works (both modes)

- The sphere can be picked up. For 60 seconds monsters aim much worse at you,
  and your weapon turns see-through. It blinks when the effect is about to end
- Monsters also aim worse at a Spectre when they fight each other, as in the
  original game
- In Enhanced the sphere is now a plain round ball that spins in place. It used
  to turn after the player

### Computer area map (both modes)

- It can be picked up and counts towards the level's items. It has no other
  effect yet, because the game has no automap

### Compatibility

- Saves from 1.x and 2.x load. Save schema is now v11, so saves made in 2.5.0
  do not open in older versions
- Settings unchanged (schema v4)

### Download

- `DoomUnity-2.5.0-windows-x64.zip` — unpack and run `DoomUnity.exe`
- `DoomUnity-2.5.0-linux-x64.zip` — unpack and run `DoomUnity.x86_64`
