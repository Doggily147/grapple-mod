# Grapple Mod Pack

## What's Included
- **Mod Menu** (F2) — Graphics, shaders, lighting, rendering, water, gameplay tweaks, presets
- **City Mode** — Open world city with buildings, ponds, streets. Grapple between skyscrapers
- **Triple Grapple** — LMB (left hand), RMB (right hand, inverted color, snappy), Middle Click (chest, mega thick, heavy pull)
- **Arm & Fist Models** — Visible hands with arms, Spider-Man style punch animation when shooting webs
- **VR Support** — Auto-detects VR headset, maps to controller triggers/grips, hand tracking, haptic feedback
- **Speed HUD** — km/h speedometer, altitude, distance tracker, max speed
- **Texture Editor** — Standalone HTML pixel art editor for Minecraft textures

## Standalone Installer
Download `GrappleModSetup.exe` from [Releases](../../releases) — installs the full game with mod pre-enabled, no Steam required. Desktop shortcut, Start Menu entry, and clean uninstaller included.

## Controls

### Keyboard/Mouse
| Action | Key |
|---|---|
| Main Grapple | LMB (left hand) |
| Snap Grapple | RMB (right hand, inverted color) |
| Mega Grapple | Middle Click (chest, mega thick) |
| Jump | Space |
| Move | WASD |
| Mod Menu | F2 |
| Exit City | ESC |

### VR Controllers
| Action | Input |
|---|---|
| Main Grapple | Left Trigger |
| Snap Grapple | Right Trigger |
| Mega Grapple | Right Grip |
| Jump | A Button |
| Move | Left Stick |
| Snap Turn | Right Stick |
| Mod Menu | Left Stick Click |
| Exit City | Menu Button |

## Grapple System
Each grapple has unique physics and a Spider-Man style shoot animation:

- **LMB (Left Hand)** — Game's main grapple, rope shoots from left palm
- **RMB (Right Hand)** — Snappy retraction (spring 12, tight leash), inverted color, 3x rope thickness
- **Middle Click (Chest)** — Heavy mega pull (spring 18, massive force), blended color, 8x rope thickness

All ropes shoot outward from the hand/chest with a whip wave animation, taper from thick (origin) to thin (target), and have gravity sag when extended.

Hand colors match grapple colors and update live when you change the customizer. Arms punch forward when firing with finger splay animation.

Toggle arms on/off in F2 > Gameplay > Extras > "Show Arms & Fists".

## Mod Menu Tabs
1. **Graphics** — Bloom, vignette, chromatic aberration, color adjustments, film grain, motion blur, depth of field, lens distortion, white balance, HBAO
2. **Lighting** — Sunshafts/god rays, light streaks, lens flares, fog, color split, gradient, sharpen
3. **Shaders** — Pixelize, scanlines, edge detection, dithering, colorize, posterize, sketch, mosaic, hue shift, kuwahara, CRT, blur, radial blur, black bars, speed lines
4. **Rendering** — Render scale, anti-aliasing (FXAA/SMAA), MSAA, HDR, shadow distance/cascades/bias, post-processing toggle, SRP batcher
5. **World** — Reflections (intensity/bounces/probes), ambient lighting, quality (LOD/aniso/pixel lights), material boost, water (clarity/smoothness/waves/tint + presets)
6. **Gameplay** — Speed/jump/max speed multipliers, FOV, sensitivity, arm toggle
7. **Presets** — Master presets (Absolute Max, Ultra Realistic, Performance, Stylized, Atmospheric, Dark Realism, Vanilla), shader presets, water presets (Blender/Minecraft/Realistic)

## Installation (Steam version)
Run `install.bat` as administrator, or manually:
1. Copy `GrappleArena.dll` to `Grapple_Data/Managed/`
2. Run `python patch_game.py` to inject the mod
3. Launch Grapple from Steam

## Uninstall
Run `uninstall.bat`, or manually:
1. Copy `Assembly-CSharp.dll.bak` over `Assembly-CSharp.dll` in `Grapple_Data/Managed/`
2. Delete `GrappleArena.dll` from `Grapple_Data/Managed/`
3. Remove `GrappleArena.dll` entry from `ScriptingAssemblies.json`

## Files
- `GrappleArena.dll` — The mod
- `patch_game.py` — IL patcher (injects mod into game code)
- `install.bat` — One-click Steam installer
- `uninstall.bat` — One-click uninstaller
- `installer.nsi` — NSIS installer script (builds standalone setup .exe)
- `source/` — Full C# source code
- `texture-editor/` — Standalone MC texture editor (open index.html)

## Building
```
cd source
dotnet build -c Release
```

## Building the Standalone Installer
Requires [NSIS](https://nsis.sourceforge.io):
```
# Stage game files
mkdir installer-stage
xcopy /E "C:\Program Files (x86)\Steam\steamapps\common\Grapple\*" installer-stage\

# Patch the staged copy
python patch_game.py  # (pointed at installer-stage)

# Build installer
makensis installer.nsi
```
