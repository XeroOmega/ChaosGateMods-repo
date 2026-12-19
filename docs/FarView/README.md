# Far View 1.0.0 for ChaosGate 0.8.36

Shows players and monsters farther away, keeps far ones fully animated, and draws their shadows at any distance. It only
uses display settings the game client already has (its own console commands `draw_distance`, `distant_lod` and
`shadow_distance`). It changes no game files and nothing sent to the server.

## Install

1. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`).
2. Start ChaosGate and the game. Press Insert, open **All plugins**, then install **Far View** and enable it. It shows
   UNVERIFIED because it isn't signed.

No restart is needed. Settings are saved, then sent to the game at every start and again 10, 30 and 60 seconds later,
in case the game applies its own options after loading.

## Settings (Insert, Far View, Settings)

- **Animate far players and monsters fully** (on by default). By default the game moves far characters at a lower rate.
  This keeps them as smooth as near ones. It costs a little CPU in busy towns.
- **Draw distance for players and monsters** (on, 24000). This is how far away animated characters are still drawn. The
  game's Options menu goes up to 8000 (Player draw distance, Max). The game's own console allows 250 to 24000, and so
  does this slider. Turn it off to let the Options menu decide again.
- **Shadow distance** (on, 24000). This is how far away characters still cast shadows.
- **Apply again** sends every setting again, for example after you change the game's own Options.

## Draw distance needs the project's core files

Vanilla ChaosGate 0.8.36 only lets plugins change a fixed list of display settings, and `draw_distance` isn't on it.
The core files from HUD Layout 1.3.1 or Smooth Fields 1.2.0 (the same files) add it. With vanilla core files, the draw
distance line says so, and the other two settings still work.

## Turning it off

Disable the plugin. Far characters go back to the game's lower animation rate right away. The draw and shadow
distances stay until you restart the game or change them in the game's Options.

## Notes

- Display Toggles sets distant LOD and shadow distance too. If both are on, whichever changed last wins.
- Far View doesn't change far terrain. The blocky far mountains and trees in fields come from the game's distance blur.
  For full-detail far terrain, use Smooth Fields 1.2.0 with Softness at 0 (sharp).
- Seeing more characters at once costs some GPU and CPU time in crowded places. Lower the draw distance if towns slow down.
