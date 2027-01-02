# UI Suite video packs

UI Suite's title screen videos, one download each (together they're too big for UI Suite's zip, which ChaosGate caps
at 32 MB). UI Suite works without them: a screen without its video shows the game's own background, and UI Suite's
settings page (Windows Basic, under the title art) says which videos it found.

| Pack | Screen | File |
|---|---|---|
| `UiSuite-WorldVideo-1.0.0.zip` | the World screen (behind the sword and the menu) | `TitleArt/world-video.bin` |
| `UiSuite-CharSelectVideo-1.0.0.zip` | character select (round your character, and under it on ChaosGate builds with live texture updates) | `TitleArt/chars-video.bin` |
| `UiSuite-CreationVideo-1.0.0.zip` | character creation (under its buttons and your character; needs live texture updates) | `TitleArt/create-video.bin` |
| `UiSuite-RankingVideo-1.0.0.zip` | RANKING, and BBS and GUILD while they have no video of their own | `TitleArt/ranking-video.bin` |
| `UiSuite-GuildVideo-1.0.0.zip` | GUILD (every page: the character list, Guild Roster / Create Guild, the guild list) | `TitleArt/guild-video.bin` |
| `UiSuite-BbsVideo-1.0.0.zip` | BBS (the character list, the boards, the threads) | `TitleArt/bbs-video.bin` |

## Installing

Unzip a pack into ChaosGate's `data/pluginConfigs/UiSuite` folder, so the file ends up as
`data/pluginConfigs/UiSuite/TitleArt/<name>.bin`. The video shows within a few seconds, without restarting the game.
To remove one, delete its file.

The videos can be turned off in UI Suite's settings (Play the title screen videos) or in Window Control (Title screen
videos). Videos of your own work the same way: build them with `tools/TitleVideo` (see `tools/README.md`) and put them
in the same folder under the same names.
