# Chatbox Replacer 1.0.3 for ChaosGate

A cleaner chat box for Re-Fragmented, in place of the game's own chat log. It looks like the game's chat by default, with a cleaner text layout. You can click it, scroll it and collapse
it, and it has tabs for each channel.

- Tabs: All, Area, Party, World, Tell and System.
- Scroll with the mouse wheel. When you scroll up, a "new" button shows how many lines came in. Click it to jump back
  to the newest line.
- Collapse it to a slim bar at its bottom edge with the arrow at the top right, a click on the bar, or a key you pick. The bar shows the
  newest line and how many lines you haven't read.
- Click the input line, or press Enter, to chat. The A, P, W and T buttons type the channel command
  (`/a`, `/p`, `/w`, `/t`) for you.
- Drag the tab bar to move it and the bottom-right corner to resize it. It can go anywhere in the game window, also into the black bars beside a 16:9 picture on a wide screen.
- Two styles: **Original** (like the game's chat) and **Clean** (rounded).
- Follows **Menu Colours** (MenuSkin) for its background and highlights while that plugin is on, and uses the game's own
  chat colours when it is off or not installed.
- Settings: text size, background opacity, text shadow, timestamps, channel tags, colours per channel, collapse when
  idle, and lock position.

## Install

Works on the official ChaosGate 0.8.36 (it needs plugin API level 18, so ChaosGate 0.8.33 or later). HUD Layout is
not needed.

1. Close the game and ChaosGate.
2. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`). Nothing is replaced.
3. Start ChaosGate and the game. Press Insert, open **All plugins**, and install **Chatbox Replacer**. It shows
   UNVERIFIED because it isn't signed. Then enable it.

The box shows up once you're in a town or field.

Turn on **Direct Input** in the game's Options, on the Chat page under "Input and visibility". Then Enter lets you type
straight into the chat box's input line. With it off, the game opens its own text dialog when you press Enter. Tells
need Direct Input too.

Keep **Enable Chat** on in the game's Options (Game page). The game still keeps the chat; Chatbox Replacer only stops
it drawing its own window and shows the messages itself.

## With HUD Layout Editor

With HUD Layout Editor 1.1.0 or later, the chat box gets its own box in edit mode, named `ChatboxReplacer/Chat`.
Move and resize it there like any other piece. It stays clickable where it is drawn. The editor's own "Chat" piece
(the game's chat) has nothing to show while Chatbox Replacer is on.

## Settings

Press Insert and open the Chatbox Replacer card's **Settings**.

- **Hide the game's own chat**: on by default. Turn it off to see both, for example to check that every line is there.
- **Collapsed**, **Collapse down to the bottom edge**, **Collapse key** (F5 to F12), **Collapse when idle** after some seconds without new lines.
- **Lock position and size**, **Reset position and size**.
- **Style**, **Text size**, **Background**, **Text shadow**, **Timestamps**, **Channel tags**, **Names in their channel's colour**.
- **Follow Menu Colours**: on by default. While Menu Colours is enabled and not set to Off, the chat window takes its
  menus' look: the window colour from its menu art, its edge colour and accent, with its own background opacity (0.85).
  Otherwise it uses the game's black window and white highlights at 0.55.
- **Colours** for Area, Party, World, Tell and System.
- **Status** says whether it's connected to the game's chat.

Settings are saved in `data\pluginConfigs\ChatboxReplacer\config.json`.

## How it works

ChaosGate never changes game files, and neither does this plugin. While it runs:

- It reads the messages the game already keeps in memory: names, text, channel and time. It never writes to them.
- It puts a small jump just inside the game's chat log drawing code (through ChaosGate's own code patch service),
  so the game skips drawing its chat window. Turning the plugin off, or **Hide the game's own chat** off, puts the
  game's chat back at once.
- It doesn't send anything by itself. The A, P, W and T buttons only type the channel command into the chat input after
  you click them. You still press Enter to send.

It finds the game's chat code by a text that belongs to it, not by a fixed address, so it should keep working after
most game updates. If an update breaks it, the box shows "Chat is not connected" with the reason, and the game's own
chat stays as it was.

## Limits

- Typing shows in the box's input line. If the game also lets you paste or move the cursor in ways the box can't
  follow, the line can be off for a moment; what you send is always what the game has.
- Tells (`/t name message`) need **Direct Input** on in the game's Chat options. That's the game's rule.
- The tabs come from the channel number each line carries (0 Area, 1 Party, 2 World, 3 Tell, and System lines). If a
  line lands in the wrong tab, turn on **Show channel numbers** in Settings and send a screenshot.
- The text uses ChaosGate's font, so it looks like the ChaosGate menus rather than the game's own font.

## Uninstall

Uninstall the plugin in the Insert menu. The game's chat comes back right away.
