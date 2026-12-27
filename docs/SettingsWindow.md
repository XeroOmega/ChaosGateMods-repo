# Xero's Mods: the shared settings window

Every one of Xero's mods shows its settings in one window, **Xero's Mods**. The list on the left has every Xero mod
installed, with the open mod's pages under it, and the search box searches every mod's settings. Mod Tools isn't in it:
it keeps a window of its own.

| The mod is... | In the window |
|---|---|
| installed and on | listed, with its pages and settings |
| installed but turned off | listed, dimmed and marked OFF, with how to turn it on |
| on, but it didn't start (or an older version with its own window) | listed, dimmed, with where to look |
| uninstalled | gone |
| none of them installed | no window at all |

## Adding a mod (and keeping it up to date)

The window is part of the settings kit every mod compiles in (`source/Shared/SettingsKit.cs`, with `Tips.cs`). A mod
needs four lines:

```csharp
// The mod's pages: name and a one-line description. Assign Window.Pages again at any time to change them.
private XeroMods.SettingsWindow? _window;
private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("My Mod", "v" + _ctx.Manifest.Version, "MyMod",
    ("General", "What the mod does."),
    ("Advanced", "The rest.")) { ConfigDirectory = _ctx.ConfigDirectory };

public bool HasSettings => true;
public void DrawSettings() => Window.DrawLauncher(() => XeroMods.Kit.Status("Working", Colors.Good)); // ChaosGate's Settings button
public void Draw() { Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage); /* then the mod's own drawing */ }
public void Dispose() { _window?.Dispose(); /* then the mod's own clean-up */ }

private void DrawPage(int page)   // draws one page with Kit's cards and rows
{
    XeroMods.Kit.Card("Look");
    XeroMods.Kit.Toggle("Glow", ref _config.Glow, true, "Help shown on mouse-over.");
    XeroMods.Kit.EndCard();
}
```

- The id (third argument) is the mod's `InternalName` from `plugin.json`, so the window matches it with the mod
  installed but turned off.
- `Window.Draw` must run every frame, first thing in `Draw()`, whether or not the menu is open: that is how the window
  knows the mod is there. A mod that stops calling it for 1.5 seconds leaves the list.
- `Window.Pages` can be replaced whenever the mod's settings change shape. The window reads it every frame.
- `ConfigDirectory` lets the window find the installed mods that are turned off. Without it the mod still joins.
- `Standalone = true` keeps a window of its own (Mod Tools only).
- `plugin.json` must have `"Author": "Xero"` for the mod to be listed while it's turned off.

## How it works

Each mod has its own copy of the kit, maybe an older or newer one, so everything they share is in AppDomain data under
`XeroMods.SettingsHub.v1`, using only .NET's own types:

- `"Mods"`: id → entry. The entry's keys:
  - `"Id"`, `"Title"`, `"Version"`: strings.
  - `"HubVersion"`: int.
  - `"Pages"`: `Func<(string, string)[]>`.
  - `"Draw"`: `Func<int, string, int>`: draws a page, or every page for a search; returns the rows the search matched.
  - `"Beat"`: `long[1]`, the `Environment.TickCount64` of the mod's last frame.
- `"Host"`: the mod that draws the window. It is the newest `HubVersion` among the mods drawing (ties go to the first
  id). It keeps the job until it stops drawing or a newer copy joins.
- `"State"`: the window's state (open, minimized, the mod shown, each mod's page, the search). The window stays as it
  was when another mod takes over drawing it.
  Hub 2 adds `"Pinned"` (bool: drawn with the ChaosGate menu closed too, from **Keep on screen** under the mod list),
  `"Pos"` / `"Size"` (Vector2: the window's place) and `"Loaded"` (bool: the saved state was read this session). Hub 2
  keeps open, minimized, pinned, the mod shown, the place and the size in `pluginConfigs/XeroMods/settings-window.txt`
  between launches.
- Standalone windows (Mod Tools) can keep the same in a file of their own: `StateFile` on `SettingsWindow`.

Each mod draws its own pages with its own `Kit`. A mod that throws while drawing shows the error in its page and
doesn't break the window for the others. A change to the kit that the other copies must follow raises
`SettingsHub.HubVersion`. Keys may be added; none may change meaning.

Tests: `source/ModTools-diagnostics/tests/SettingsHub/SettingsHubTest` (`dotnet build -c Release`, then
`dotnet bin/Release/net8.0/SettingsHubTest.dll`).
