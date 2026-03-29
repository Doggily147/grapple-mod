# Grapple Mod Pack

## What's Included
- **Mod Menu** (F2) — Graphics, shaders, lighting, rendering, water, gameplay tweaks, presets
- **City Mode** — Open world city with buildings, ponds, streets. Grapple between skyscrapers
- **Dual Grapple** — RMB shoots a second grapple with opposite color
- **Speed HUD** — km/h speedometer, altitude, distance tracker, max speed
- **Texture Editor** — Standalone HTML pixel art editor for Minecraft textures

## Controls
- **F2** — Open/close mod menu (works in any level)
- **LMB** — Grapple (game's normal grapple)
- **RMB** — Second grapple (opposite color, city mode)
- **Space** — Jump
- **WASD** — Move
- **ESC** — Exit city back to menu

## Mod Menu Tabs
1. **Graphics** — Bloom, vignette, chromatic aberration, color adjustments, film grain, motion blur, depth of field, lens distortion, white balance, HBAO
2. **Lighting** — Sunshafts/god rays, light streaks, lens flares, fog, color split, gradient, sharpen
3. **Shaders** — Pixelize, scanlines, edge detection, dithering, colorize, posterize, sketch, mosaic, hue shift, kuwahara, CRT, blur, radial blur, black bars, speed lines
4. **Rendering** — Render scale, anti-aliasing (FXAA/SMAA), MSAA, HDR, shadow distance/cascades/bias, post-processing toggle, SRP batcher
5. **World** — Reflections (intensity/bounces/probes), ambient lighting, quality (LOD/aniso/pixel lights), material boost, water (clarity/smoothness/waves/tint + presets)
6. **Gameplay** — Speed/jump/max speed multipliers, FOV, sensitivity
7. **Presets** — Master presets (Absolute Max, Ultra Realistic, Performance, Stylized, Atmospheric, Dark Realism, Vanilla), shader presets, water presets (Blender/Minecraft/Realistic)

## Installation
Run `install.bat` as administrator, or manually:
1. Copy `GrappleArena.dll` to `Grapple_Data/Managed/`
2. Run `patch.bat` to inject the mod into the game
3. Launch Grapple from Steam

## Uninstall
Run `uninstall.bat`, or manually:
1. Copy `Assembly-CSharp.dll.bak` over `Assembly-CSharp.dll` in `Grapple_Data/Managed/`
2. Delete `GrappleArena.dll` from `Grapple_Data/Managed/`
3. Remove `GrappleArena.dll` entry from `ScriptingAssemblies.json`

## Files
- `GrappleArena.dll` — The mod
- `patch_game.py` — IL patcher (injects mod into game code)
- `install.bat` — One-click installer
- `uninstall.bat` — One-click uninstaller
- `source/` — Full C# source code
- `texture-editor/` — Standalone MC texture editor (open index.html)
