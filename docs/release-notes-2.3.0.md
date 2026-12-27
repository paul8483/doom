# Doom Unity 3D Remake 2.3.0

A visual release for Enhanced mode. Lamps, explosions and missiles now light
the 3D models, missiles glow in flight, and four more objects of Episode 1
become 3D: the three keycards and the candle. Classic mode is unchanged.

### Light

- 3D monsters, items and decorations are lit by nearby lamps, muzzle flashes
  and explosions. Before, only walls, floors and sprites were
- Imp and baron fireballs light the way as they fly, not just when fired
- Rockets, plasma and BFG balls carry their own light and flash on impact

The light runs on any graphics card the game supports. No RTX features are
used.

### New 3D objects

- **Blue, red and yellow keycards.** Each has its own mark, grip pattern and
  blinking lamp, as on the original sprites. They turn slowly so the mark
  comes into view from any side
- **Candle.** In Freedoom it is an iron lantern with an amber rod, and now it
  looks like one

3D objects can still be turned off in Options, under 3D Objects.

### Compatibility

- Save schema unchanged (v10): saves from 1.x and 2.x load
- Settings unchanged (schema v4)

### Download

- `DoomUnity-2.3.0-windows-x64.zip` — unpack and run `DoomUnity.exe`
- `DoomUnity-2.3.0-linux-x64.zip` — unpack and run `DoomUnity.x86_64`
