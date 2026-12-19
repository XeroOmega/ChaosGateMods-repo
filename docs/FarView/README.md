# Far View 1.1.0 for ChaosGate 0.8.36

Keeps far players and monsters fully animated and draws their shadows farther out. It only uses display settings the
game client already has (its own console commands `distant_lod` and `shadow_distance`), both on ChaosGate's own list
of settings plugins may change. It changes no game files and nothing sent to the server.

Far View does not change how far away characters are drawn. That stays the game's own setting (Options, Player draw
distance, at most 8000), so nobody sees farther than the game allows.

## Install

1. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`).
2. Start ChaosGate and the game. Press Insert, open **All plugins**, then install **Far View** and enable it. It shows
   UNVERIFIED because it isn't signed.

No restart is needed, and it needs no core files. Settings are saved, then sent to the game at every start and again
10, 30 and 60 seconds later, in case the game applies its own options after loading.

## Settings (Insert, Far View, Settings)

- **Animate far players and monsters fully** (on by default). By default the game moves far characters at a lower rate.
  This keeps them as smooth as near ones. It costs a little CPU in busy towns.
- **Shadow distance** (on, 24000). This is how far away characters still cast shadows. Characters are only drawn, and
  so only cast shadows, within the game's own draw distance.
- **Apply again** sends every setting again, for example after you change the game's own Options.

## Turning it off

Disable the plugin. Far characters go back to the game's lower animation rate right away. The shadow distance stays
until you restart the game or change it in the game's Options.

## Notes

- Display Toggles sets distant LOD and shadow distance too. If both are on, whichever changed last wins.
- Far View doesn't change far terrain. The blocky far mountains and trees in fields come from the game's distance blur.
- Seeing more characters animated at once costs some CPU time in crowded places.
