# Title Screen Black Bars 1.0.2 for ChaosGate

On a screen wider than 16:9, the game's title screen draws things past the edges of its 16:9 picture that you normally
never see. This plugin covers the sides with black bars on the title screen, so it looks the way it does on a 16:9
screen. Once you log in, the bars fade out and you get your full wide screen back.

- The bar size comes from your window: at 3440x1440 (21:9) each bar is 440 pixels wide and the picture in the middle is
  2560x1440. It works the same at 2560x1080, 3840x1600, 5120x1440 (32:9) and any other size wider than 16:9, up to the
  largest the game runs at, and follows the window when it's resized.
- At 16:9 or narrower it draws nothing.
- Made for Fragment Ultrawide, and needs nothing else. It changes nothing in the game.

## Install

Works on ChaosGate 0.8.36 (plugin API level 16, so ChaosGate 0.8.32 or later), on client 0.1.825.

1. Close the game and ChaosGate.
2. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`).
3. Start ChaosGate and the game. Press Insert, open **All plugins**, and install **Title Screen Black Bars**. It shows
   UNVERIFIED because it isn't signed. Then enable it.

It doesn't need the core files from HUD Layout or Smooth Fields, and works with or without them.

## Settings

Press Insert and open the plugin's **Settings**.

- **Show bars on**: *Title screen* (default), *Every menu before the world* (title, login, desktop and character
  select, until you're in a town or field), *Always*, or *Never*.
- **Picture shape**: 16:9 (default), 16:10 or 4:3, the shape left visible in the middle.
- **Opacity** and **Fade in and out**.
- **Bars on this screen** shows or hides the bars on the screen you're on, if the plugin guessed wrong. It goes back to
  automatic at the next screen change. There is no hotkey.
- **Preview the bars while this menu is open**, to see them right away.
- At the bottom: your window size and shape, the bar size, which screen the plugin thinks you're on, and what it sees
  (HUD watch, game log, text box). Include these in a bug report.

## How it knows you're on the title screen

ChaosGate can't tell plugins which screen the game shows, so the plugin goes by things the game does anyway:

- **The game's HUD.** It watches the game draw its in-world HUD, the same way Status Effects Layout and Custom HUD do
  (one of ChaosGate's four memory watch slots, only read, nothing changed). Once the HUD is drawn with your character
  in it, you're in the world and the bars go away.
- **The login box.** The game starts on the title screen, and the login box has the keyboard. Once the keyboard has
  been off for 1.5 seconds after the login box had it, you've logged in and the bars fade out.
- **Back at the title.** When the HUD has been gone for 3 seconds and a text box has the keyboard, you're back at the
  login box and the bars come back. A disconnect line in the game's own log
  (`Logs\Public\client-<number>.log` in the Re-Fragmented folder) does the same.

## Good to know

- The bars are drawn over the game but under every window, so the ChaosGate menu, notifications and other plugins'
  windows stay on top.
- While the game's UI is hidden with F12, ChaosGate hides everything plugins draw, the bars too.
- If you turn the plugin on while you're already logged in but not yet in the world, it thinks you're on the title
  screen until you enter a town or field. Untick **Bars on this screen** in the settings to hide them.
- If all four memory watch slots are taken by other plugins, it waits for one and goes by the login box and the log
  meanwhile. The settings say so under **HUD watch**.
- If a wrong password message takes the keyboard away from the login box for more than 1.5 seconds, the bars go away
  early. Tick **Bars on this screen** to bring them back.

## Uninstall

Uninstall it in the Insert menu. Its settings are in `data\pluginConfigs\TitleBars\config.json`.

## Source

In `source/TitleBars`. Build it with the .NET 8 SDK against `framework\ChaosGate.Framework.dll` from ChaosGate 0.8.36:

```
dotnet build source/TitleBars -c Release -p:ChaosGateFramework=<ChaosGate>\framework\ChaosGate.Framework.dll
```

Add `-p:ChaosGateData=<ChaosGate>\data` to copy the build into the running game, where hot reload picks it up.
