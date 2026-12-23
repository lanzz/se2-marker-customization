# SE2MarkerCustomization

Space Engineers 2 prototype plugin: lets you change how big, how opaque and how far away HUD markers are drawn, from **Settings > Interface**.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

1. Unzip anywhere.
2. Double-click `launch.cmd`. It finds Space Engineers 2 through Steam and starts it with the plugin.
   If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell.
3. Open **Settings > Interface**. Eight new sliders sit at the bottom of the page. Load a world with
   some GPS markers (or antennas in range) and drag the sliders. Changes show immediately.

Prefer starting from Steam? Add this to the game's Launch Options instead:
`-plugins:"C:\full\path\to\SE2MarkerCustomization.dll"`

## What it does

- **HUD marker icon scale (%)**: 25-300, default 100. Size of marker icons.
- **HUD marker text scale (%)**: 25-300, default 100. Size of marker names, distances and counts
  (kept separate so small icons can keep readable text).
- **HUD marker opacity (%)**: 5-100, default 100.
- **HUD arrow icon scale (%)**, **HUD arrow text scale (%)**: 25-300, default 100, and
  **HUD arrow opacity (%)**: 0-100, default 100 (0 hides the arrows completely). The same three settings for the arrows at the edge
  of the HUD that point to markers that are off screen, so they can be smaller or fainter than
  the on-screen markers. The marker sliders above don't affect the arrows.
- **HUD marker max distance (km)**: 0-500, default 0 (no limit). Markers farther away are hidden.
  500 km covers a planet and its moon.
- **HUD marker clear zone (%)**: 0-100, default 0 (off). Keeps a circle at the screen centre free of
  markers; its diameter is this share of the screen height (100 = as tall as the screen). Markers
  that would land inside it, or whose text would reach into it, are moved straight out to its
  edge. Each marker that was inside gets a small dot in its own colour where it really is, joined
  to the moved marker by a thin line (dot and line are drawn as one shape, so they're evenly
  translucent). When a dot is near the screen centre, tiny aiming moves would swing the moved
  marker around the circle, so its direction is eased there (settles in about 0.1 s at dead
  centre, fading to instant by half the circle's radius). The dot itself never lags.
- Applies to everything on the HUD marker layer: GPS markers, antenna markers, ore detector
  markers, mission/objective markers. The map screen is left alone.
- Settings are saved to `%APPDATA%\SpaceEngineers2\MarkerCustomization\settings.json` when you
  leave the Interface page, and kept across game restarts and plugin updates.

## Keys

None. Everything is in Settings > Interface.

## Known limits

- Client-side only (it only changes drawing). Expected to work in multiplayer, but not tested there.
- Markers that overlap on screen are grouped into one "bunch" by the game. Far markers are removed
  from a bunch's list and count, but the bunch stays where the game placed it, at the average
  position of all its markers, near and far.
- The grouping distance is not scaled, so at large scales neighbouring markers can overlap.
- Clear zone: a moved marker shows its enlarged label when its dot is under the crosshair, just as
  it would without the zone. Markers moved to the same part of
  the circle's edge can overlap each other. The text size used to keep text out of the circle is
  an estimate (name + distance), so expanded group lists can still reach in. At large sizes,
  markers near the top or bottom of the screen are kept on screen and may overlap the circle.
- The slider labels and descriptions are plain English text, not localized.
- Slider changes are saved when you leave the Interface page; if the game crashes while it is open,
  they are lost.
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\MarkerCustomization\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
`package.ps1` makes the shareable zip in `dist\`.
