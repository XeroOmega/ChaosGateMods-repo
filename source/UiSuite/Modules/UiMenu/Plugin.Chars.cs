using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>Character select (the character's card, Start / Delete, "Xero: Start this character?", "Return to the
/// desktop?" with Confirm / Cancel): the game still runs it, keeps its cursor and acts on its keys; its texts are captured
/// instead of drawn and its lists' panels and cursor bars skipped, and UI Suite draws its own windows in the menu's
/// colours where the game's are: the card (header with the name, the details, the equipment with icons, the character
/// model left showing), an INFO window for the question and the lists with the game's cursor lit, clickable.
/// Places are the game's: its menu units (512 x 448) across the title screens' picture (Title Bars' picture setting).</summary>
internal sealed partial class Plugin
{
    private const string CharCardWindow = "Character##UiMenu", CharInfoWindow = "Character info##UiMenu";
    private const string CharListWindow = "Character list##UiMenu", CharChoiceWindow = "Character choice##UiMenu";
    private readonly List<ScreenHook.Text> _charTexts = new();
    private ushort _charSeen;
    private double _charAt = -10;
    private static readonly HashSet<string> CharChoiceWords = new() { "Confirm", "Cancel", "Yes", "No", "OK" };
    private static readonly HashSet<string> CharCommandWords = new() { "Start", "Delete", "Create", "Create Character" };

    /// <summary>Its windows, which stay where the game's are: the HUD Layout Editor doesn't list or move them.</summary>
    private static readonly string[] CharWindows =
        { CharCardWindow, CharInfoWindow, CharListWindow, CharChoiceWindow, "Character texts##UiMenu" };
    private bool _charFixed;
    /// <summary>Character select's dialogs drawn last frame and this one: one that comes up is raised over the card.</summary>
    private HashSet<string> _charShown = new(), _charShownNow = new();
    /// <summary>When the question or its Confirm / Cancel came up (they open into the card), or -1 while none is up.</summary>
    private double _charDialogSince = -1;
    // The last question and Confirm / Cancel set into the card (they dim away after the pick), and when they went.
    private string _charDlgQuestion = "";
    private readonly List<string> _charDlgChoices = new();
    private int _charDlgCursor = -1;
    private double _charDlgGone = -10;
    private const double CharDlgFade = 0.25;
    private bool _charSprHidden;

    private bool CharsLive => ReplaceCharSelect && _screens.CharHooked && _ctx.Game.Time - _charAt < 0.2;

    /// <summary>A click on an entry of list <paramref name="list"/>: the game's cursor is walked there with its up / down
    /// keys, then confirm is pressed once the mouse is up.</summary>
    private void PickCharEntry(int list, int index)
    {
        if (_step != Step.None || !CharsLive || !_screens.CharListHooked || _screens.CharListNow(list).Cursor < 0)
            return;
        if (_screens.CharListNow(list).Cursor != index)
        {
            StartWalk(new Walk(() => _screens.CharListNow(list).Cursor, () => CharsLive, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => PickCharEntry(list, index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => CharsLive && _screens.CharListNow(list).Cursor == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    private void DrawCharSelect()
    {
        var plus = GameChars.Wanted(_ctx.Game.Time);
        if (!ReplaceCharSelect && !plus)
            return;
        if (!_screens.CanCapture || !_screens.CharHooked)
        {
            GameChars.Status = "character select isn't hooked: " + _screens.Status;
            GameChars.StatusAt = _ctx.Game.Time;
            return;
        }
        GameChars.Status = "found";
        GameChars.StatusAt = _ctx.Game.Time;
        // The game's Options window (F1) opens over character select: leave the screen to the game meanwhile (its own
        // card shows under Options, as the game draws it).
        if ((_optionsWatch ??= new OptionsWatch(_ctx.Memory)).Open(_ctx.Game.Time))
            return;
        // In the game's frames: 8 (about 130 ms) rides out a stall of ours, so the game's own window doesn't flash.
        _screens.CaptureCharsFor(8);
        (_charShown, _charShownNow) = (_charShownNow, _charShown);
        _charShownNow.Clear();
        var now = _ctx.Game.Time;
        var n = _screens.CharCaptures;
        if (n != _charSeen)
        {
            _charSeen = n;
            _charAt = now;
        }
        if (now - _charAt > 0.2)
            return;
        // Its entries' boxes are character select's in Virtual Hitboxes.
        _vhScreen = "Character select";
        if (!_charFixed)
        {
            _charFixed = true;
            foreach (var w in CharWindows)
                AppDomain.CurrentDomain.SetData("HudEditor.Fixed:UiSuite/" + w, true);
        }
        _screens.ReadCaptured(_charTexts);
        if (_charTexts.Count == 0)
            return;

        var (pic0, pic1) = TitleBars.TitlePicture.Rect(_ctx.Game, Ui.DisplaySize);
        var size = pic1 - pic0;
        if (size.X <= 0 || size.Y <= 0)
            return;
        var (hp, hs, hk) = XeroMods.HudSpace.Area(_ctx.Game);
        _charPictureDrawn = $"{pic0.X:0},{pic0.Y:0} to {pic1.X:0},{pic1.Y:0}; HUD area {hp.X:0},{hp.Y:0} size {hs.X:0}x{hs.Y:0} k {hk:0.###}";
        Vector2 U(float x, float y) => pic0 + new Vector2(x / 512f * size.X, y / 448f * size.Y);
        var uy = size.Y / 448f;
        var fs = Math.Clamp(_config.CharTextSize * uy, 8f, 96f);
        var s = fs / 14f;
        var pal = Scheme;
        Look("menu");

        var texts = _charTexts.Where(t => float.IsFinite(t.X) && float.IsFinite(t.Y)).ToList();
        var used = new HashSet<ScreenHook.Text>();
        var question = texts.FirstOrDefault(t => t.Value.EndsWith('?'));
        var choices = texts.Where(t => CharChoiceWords.Contains(t.Value)).OrderBy(t => t.Y).ToList();
        var commands = texts.Where(t => CharCommandWords.Contains(t.Value)).OrderBy(t => t.Y).ToList();
        var name = texts.FirstOrDefault(t => t.Value.StartsWith("Name:"));
        // An empty slot ("Unused") is the same folder with "Name / ----" pairs: read as a card of its own.
        var emptySlot = false;
        if (name.Value == null && EmptySlotPage(texts) is { } page)
        {
            emptySlot = true;
            texts = page;
            name = texts.First(t => t.Value.StartsWith("Name:"));
        }
        if (question.Value != null)
            used.Add(question);
        used.UnionWith(choices);
        used.UnionWith(commands);

        var (c0, shown0) = _screens.CharListNow(0);
        var (c1, shown1) = _screens.CharListNow(1);
        // The question's list is the second (drawn with r8b 1) when both are up, else whichever is shown.
        var choiceList = shown1 || !shown0 ? 1 : 0;
        var commandList = choiceList == 0 ? 1 : 0;
        if (commands.Count > 0 && choices.Count == 0)
            commandList = shown0 || !shown1 ? 0 : 1;

        // A question or its Confirm / Cancel opens into the card: the card dims round the model as it opens.
        var dialogUp = question.Value != null || choices.Count > 0;
        if (!dialogUp)
            _charDialogSince = -1;
        else if (_charDialogSince < 0)
            _charDialogSince = now;
        // Up: opening (PopOpen); just picked: dimming away over a moment, as it was.
        if (dialogUp)
        {
            _charDlgQuestion = question.Value ?? "";
            _charDlgChoices.Clear();
            _charDlgChoices.AddRange(choices.Select(c => c.Value));
            _charDlgCursor = _screens.CharListHooked ? _screens.CharListNow(choiceList).Cursor : -1;
            _charDlgGone = now;
        }
        var dialogT = dialogUp ? PopOpen(_charDialogSince)
            : _charDlgChoices.Count + _charDlgQuestion.Length > 0 ? (float)Math.Clamp(1 - (now - _charDlgGone) / CharDlgFade, 0, 1) : 0f;
        var onCard = name.Value != null;
        // The game's own question panel (its INFO window over the model) is held back while ours is in the card.
        var hideGame = onCard;
        if (hideGame != _charSprHidden)
        {
            _charSprHidden = hideGame;
            _screens.SetCharSprites(hideGame ? 1 : 0);
        }

        // For the title art's video: character select is up, and where the character's box is (left open).
        if (name.Value != null)
        {
            _artCharsAt = now;
            // An empty slot's box holds no character (the game's flat grey): the video covers it too.
            // With the video under the character the hole is the whole 3D view (from its top edge, where tall models'
            // heads reach; measured at 1920 x 1080: y 248, the box's own top 33 px lower).
            // With the video under the character the game's parchment shows it over the whole picture (one copy, held
            // still, lined up with the video), so the hole is all of it: nothing of the video is drawn over the game's.
            _artCharsHole = emptySlot ? (U(0, 0), U(0, 0))
                : _underShown ? (U(0, 0), U(512, 448))
                : (U(name.X - 148.5f, name.Y - 1.5f), U(name.X - 7, name.Y + 325.5f));
        }

        if (plus)
        {
            CharsPlusFill(texts, used, name, question, choices, commands, commandList, choiceList, U, fs, now);
            return;
        }

        // The card: the game's frame round "Name:" (measured on its screen), the model's box left open.
        if (name.Value != null)
        {
            // A plain card right of the model (no strip left of it or under it); the model stands on its own.
            var p0 = U(name.X - 8, name.Y - 66);
            var p1 = U(name.X + 192, name.Y + 358);
            var hole0 = U(name.X - 151, name.Y - 6);
            var hole1 = U(name.X - 8, name.Y + 335);
            var title = texts.Where(t => !used.Contains(t) && t.Y < name.Y - 10 && t.X < name.X).OrderBy(t => t.Y).FirstOrDefault();
            if (title.Value != null)
                used.Add(title);
            var details = texts.Where(t => !used.Contains(t) && t.Y >= name.Y - 2 && Math.Abs(t.X - name.X) < 6 && !t.Value.StartsWith("Equipment"))
                .OrderBy(t => t.Y).ToList();
            var equip = texts.FirstOrDefault(t => t.Value == "Equipment");
            var items = equip.Value == null ? new List<ScreenHook.Text>()
                : texts.Where(t => !used.Contains(t) && t.Y > equip.Y + 2 && t.X >= equip.X - 6).OrderBy(t => t.Y).ToList();
            details.RemoveAll(items.Contains);
            used.UnionWith(details);
            used.UnionWith(items);
            if (equip.Value != null)
                used.Add(equip);
            // The lines where the game has them, but never closer than UI Suite's font needs (its text is larger
            // than the game's, so at the game's spacing the lines ran into each other).
            var lineH = SuiteText.Measure("Ag", Font.Body, fs * _tk).Y * 1.12f;
            var lastY = float.NegativeInfinity;
            float Line(ScreenHook.Text t, float gap = 0)
            {
                var y = MathF.Max(U(t.X, t.Y).Y, lastY + lineH + gap);
                lastY = y;
                return y;
            }
            var detailY = details.Select(t => Line(t)).ToList();
            var equipY = equip.Value != null ? Line(equip, lineH * 0.3f) : 0;
            var itemY = items.Select(t => Line(t)).ToList();
            // Nothing else to choose on the card: a click on it is the game's confirm (it brings up Start / Delete).
            var cardClick = commands.Count == 0 && question.Value == null && choices.Count == 0;
            CharWindow(CharCardWindow, p0, p1, title.Value ?? "CHARACTER", s, pal, false, (hole0, hole1), () =>
            {
                if (cardClick)
                {
                    Ui.CursorScreenPos = p0;
                    Ui.PushId("charcard");
                    Ui.Dummy(p1 - p0);
                    var over = Ui.IsItemHovered();
                    var clicked = Ui.IsItemClicked();
                    Ui.PopId();
                    Clickable("Card", name.Value ?? "Character", p0, p1, "UiSuite/" + CharCardWindow, clicked,
                        () => Press(_config.ConfirmKey));
                    if (over)
                        ChaosGate.Draw.Rect(p0 + new Vector2(3 * s), p1 - new Vector2(3 * s), pal.TrimBright with { W = 0.9f * _config.Opacity },
                            6f * s, 2f * s);
                }
                for (var i = 0; i < details.Count; i++)
                    SuiteText.Text(new Vector2(U(details[i].X, 0).X, detailY[i]), pal.Text, details[i].Value, Font.Body, fs * _tk);
                if (equip.Value != null)
                    SuiteText.Text(new Vector2(U(equip.X, 0).X, equipY), pal.TrimBright, equip.Value, Font.Body, fs * _tk);
                for (var k = 0; k < items.Count; k++)
                {
                    var t = items[k];
                    var p = new Vector2(U(t.X, 0).X, itemY[k]);
                    if (_catalog?.CategoryOf(t.Value) is >= 0 and var cat && cat < CategoryIcon.Length && _icons.Texture is { } tex)
                    {
                        var ih = fs;
                        var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
                        var (uv0, uv1) = _icons.Uv(CategoryIcon[cat].Row, CategoryIcon[cat].Col);
                        var i0 = new Vector2(p.X - iw - 4 * s, p.Y);
                        ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, Vector4.One);
                    }
                    SuiteText.Text(p, pal.Text, t.Value, Font.Body, fs * _tk);
                }
                // The card's blank space at its top right: right of its lines, from the first one down.
                var textR = details.Select(t => U(t.X, 0).X + SuiteText.Measure(t.Value, Font.Body, fs * _tk).X)
                    .Concat(items.Select(t => U(t.X, 0).X + SuiteText.Measure(t.Value, Font.Body, fs * _tk).X))
                    .DefaultIfEmpty(p0.X).Max();
                (float X0, float Y0, float X1)? free = detailY.Count > 0 ? (textR + 24f * s, detailY[0], p1.X - 14f * s) : null;
                // The question and its Confirm / Cancel are set into the card as the shop's are into its window: the
                // card dims (not over the model's box: nothing is drawn there), the buttons in its bottom right corner,
                // the question in a box over them in its right column.
                if (dialogT > 0)
                {
                    ChaosGate.Draw.RectFilled(p0, p1, new Vector4(0, 0, 0, 0.6f * dialogT));
                    DrawCardConfirm(p0, p1, U(name.X - 6, 0).X, s, fs, pal, dialogT, dialogUp ? choiceList : -1,
                        _charDlgChoices, _charDlgCursor, _charDlgQuestion, CharChoiceWindow, lastY + lineH + 4f * s, free);
                }
                // Start / Delete: the same buttons in the card's corner, the card not dimmed.
                else if (commands.Count > 0)
                    DrawCardConfirm(p0, p1, U(name.X - 6, 0).X, s, fs, pal, 1f, commandList, commands.Select(c => c.Value).ToList(),
                        _screens.CharListHooked ? _screens.CharListNow(commandList).Cursor : -1, "", CharListWindow);
            });
        }

        if (commands.Count > 0 && !onCard)
            CharList(CharListWindow, commands, commandList, null, U, fs, s, pal);

        if (question.Value != null && !onCard)
        {
            var w = MathF.Max(SuiteText.Measure(question.Value, Font.Body, fs * _tk).X + 40 * s, U(424, 0).X - U(87, 0).X);
            var q0 = new Vector2(U(question.X, 0).X - 20 * s, U(0, question.Y - 40).Y);
            var q1 = new Vector2(q0.X + w, U(0, question.Y + 74).Y);
            CharWindow(CharInfoWindow, q0, q1, "INFO", s, pal, true, null,
                () => SuiteText.Text(U(question.X, question.Y), pal.Text, question.Value, Font.Body, fs * _tk));
        }

        if (choices.Count > 0 && !onCard)
            CharList(CharChoiceWindow, choices, choiceList, "CHOICE", U, fs, s, pal);

        // Anything else the screen drew (a text this doesn't know): where the game put it, so nothing is lost.
        var rest = texts.Where(t => !used.Contains(t)).ToList();
        if (rest.Count > 0)
        {
            Ui.SetNextWindowPos(pic0, Cond.Always);
            Ui.SetNextWindowSize(size, Cond.Always);
            try
            {
                if (Ui.Begin("Character texts##UiMenu", WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings
                        | WindowFlags.NoNav | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs))
                    foreach (var t in rest)
                        SuiteText.Text(U(t.X, t.Y), ShopColour(t.Colour, pal), t.Value, Font.Body, fs * _tk);
            }
            finally
            {
                Ui.End();
            }
        }
    }

    /// <summary>Windows+ draws character select: what the screen shows, into <see cref="GameChars.View"/> (the card's
    /// lines found as UI Suite's card finds them).</summary>
    /// <summary>Character select's slots (the game's six): the slot whose page the game draws, from its tab's title
    /// (x 102 + 14 per slot in client 0.1.825a: its tab slides along the folder's top), or 0 when not known.</summary>
    internal static int CharSlot(List<ScreenHook.Text> texts)
    {
        var tab = texts.Where(t => t.Y is > 40 and < 70).OrderBy(t => t.Y).FirstOrDefault();
        if (tab.Value == null)
            return 0;
        var k = (tab.X - 102f) / 14f;
        return MathF.Abs(k - MathF.Round(k)) < 0.2f && k is > -0.5f and < 5.5f ? (int)MathF.Round(k) + 1 : 0;
    }

    /// <summary>An empty slot's page ("Unused", then Name / Level / Class each with "----", label and value apart):
    /// its texts with the pairs as one line each where a character's details are ("Name: ----" at 244,90, 18 apart),
    /// so it is drawn as the card is. Null when it isn't one.</summary>
    private static List<ScreenHook.Text>? EmptySlotPage(List<ScreenHook.Text> texts)
    {
        var labels = texts.Where(t => t.Value is "Name" or "Level" or "Class" && t.Y > 70).OrderBy(t => t.Y).ToList();
        if (labels.Count == 0 || labels[0].Value != "Name")
            return null;
        var page = texts.Where(t => !labels.Contains(t) && !(t.Value == "----" && labels.Any(l => Math.Abs(l.Y - t.Y) < 3))).ToList();
        for (var i = 0; i < labels.Count; i++)
        {
            var l = labels[i];
            var value = texts.Where(t => Math.Abs(t.Y - l.Y) < 3 && t.X > l.X + 4).OrderBy(t => t.X).FirstOrDefault().Value ?? "";
            page.Add(l with { X = 244, Y = 90 + 18 * i, Value = l.Value + (l.Value == "Class" ? " " : ": ") + value });
        }
        return page;
    }

    private void CharsPlusFill(List<ScreenHook.Text> texts, HashSet<ScreenHook.Text> used, ScreenHook.Text name,
        ScreenHook.Text question, List<ScreenHook.Text> choices, List<ScreenHook.Text> commands, int commandList, int choiceList,
        Func<float, float, Vector2> U, float fs, double now)
    {
        var v = GameChars.View;
        v.Clear();
        v.At = now;
        v.Body = fs;
        if (name.Value != null)
        {
            var title = texts.Where(t => !used.Contains(t) && t.Y < name.Y - 10 && t.X < name.X).OrderBy(t => t.Y).FirstOrDefault();
            if (title.Value != null)
                used.Add(title);
            v.Title = title.Value ?? "";
            var equip = texts.FirstOrDefault(t => t.Value == "Equipment");
            var items = equip.Value == null ? new List<ScreenHook.Text>()
                : texts.Where(t => !used.Contains(t) && t.Y > equip.Y + 2 && t.X >= equip.X - 6).OrderBy(t => t.Y).ToList();
            var details = texts.Where(t => !used.Contains(t) && t.Y >= name.Y - 2 && Math.Abs(t.X - name.X) < 6 && !t.Value.StartsWith("Equipment"))
                .OrderBy(t => t.Y).Where(t => !items.Contains(t)).ToList();
            v.Details.AddRange(details.Select(t => t.Value));
            v.EquipHeading = equip.Value ?? "";
            v.Items.AddRange(items.Select(t => t.Value));
            v.Anchor = U(name.X - 8, name.Y - 66);
            v.Size = U(name.X + 192, name.Y + 358) - v.Anchor;
        }
        else
        {
            // No card (a moment between screens): where the question or the list is.
            var at = question.Value != null ? question : commands.Count > 0 ? commands[0] : choices.Count > 0 ? choices[0] : default;
            v.Anchor = at.Value != null ? U(at.X - 20, at.Y - 40) : U(300, 120);
            v.Size = U(200, 160) - U(0, 0);
        }
        v.Commands.AddRange(commands.Select(c => c.Value));
        v.CommandCursor = v.Commands.Count > 0 && _screens.CharListHooked ? _screens.CharListNow(commandList).Cursor : -1;
        v.Question = question.Value ?? "";
        v.Choices.AddRange(choices.Select(c => c.Value));
        v.ChoiceCursor = v.Choices.Count > 0 && _screens.CharListHooked ? _screens.CharListNow(choiceList).Cursor : -1;
        v.ConfirmKey = _config.ConfirmKey;
        v.BackKey = _config.BackKey;
        v.PressNow = vk =>
        {
            if (_step != Step.None || _walk != null || _plusKey != 0)
                return false;
            Press(vk);
            return true;
        };
        v.Press = vk =>
        {
            if (_step == Step.None && _walk == null && _plusKey == 0)
                Press(vk);
            else if (_plusKey == 0)
                _plusKey = vk;
        };
    }

    /// <summary>One of character select's windows: the plate (round a hole left open, if any), the edge, a header with
    /// the title, then <paramref name="body"/>.</summary>
    private void CharWindow(string id, Vector2 p0, Vector2 p1, string title, float s, MenuColors.Palette pal, bool small,
        (Vector2 Min, Vector2 Max)? hole, Action body, bool passive = false)
    {
        var a = _config.Opacity;

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        // The card stays under everything: a click on it (it brings up Start / Delete) used to raise it over the
        // dialogs after it, so "Start this character?", its Confirm / Cancel and "Return to the desktop?" were drawn
        // behind it. A dialog is raised over it the frame it comes up.
        // A passive window (the login box) never takes ImGui's focus and lets the mouse through, so the game's box gets
        // every click and key. (Focus alone doesn't keep keys from the game: the overlay holds them back only on
        // io.WantCaptureKeyboard, an item held with the mouse or a modal, as keyboard nav is off; TODO.md, 2026-12-27.)
        if (passive)
            flags |= WindowFlags.NoInputs | WindowFlags.NoBringToFrontOnFocus;
        else if (hole != null)
            flags |= WindowFlags.NoBringToFrontOnFocus;
        else
        {
            _charShownNow.Add(id);
            if (!_charShown.Contains(id))
                Ui.SetNextWindowFocus();
        }
        Ui.SetNextWindowPos(p0, Cond.Always);
        Ui.SetNextWindowSize(p1 - p0, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (Ui.Begin(id, flags | UiSuite.ModuleContext.Pass(id)))
            {
                RegisterWindow("UiSuite/" + id);
                // The card (the window with a hole) is solid: it covers the game's box completely, only the
                // character's picture shows. The overlay can't draw under the game's 3D model, so nothing is drawn where
                // the model reaches: the hole is open to the card's left side (a spear or staff held out past the box
                // shows whole), and the card's edge and the hole's trim leave that side out.
                // The dialogs sit over the card: solid too, so the card's lines don't read through them.
                var plate = pal.Plate with { W = 1f };
                if (hole != null)
                {
                    // The card: a plain card beside the model (it starts at the model's right edge), square, edged.
                    ChaosGate.Draw.RectFilled(p0, p1, plate, 0f);
                    ChaosGate.Draw.Rect(p0, p1, pal.Edge with { W = a }, 0f, 2f * s);
                }

                else
                {
                    ChaosGate.Draw.RectFilled(p0, p1, plate, 6f * s);
                    DrawEdge(p0, p1, s, pal, a);
                }
                var headH = (small ? 20f : HeaderH) * s;
                ChaosGate.Draw.Gradient(p0 + new Vector2(2 * s), new Vector2(p1.X - 2 * s, p0.Y + headH), pal.Tab with { W = a },
                    pal.Tab with { W = 0.4f * a }, pal.Tab with { W = 0.4f * a }, pal.Tab with { W = a });
                HeaderTitle(p0, p1, s, pal, a, title, 10 * s, id.GetHashCode(), small ? 13f : 18f, small ? 20f : HeaderH);
                body();
                // A frame picture would cross the model: the card keeps its plain edge.
                if (hole == null)
                    DrawWindowFrame();
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }

    /// <summary>The question and its Confirm / Cancel on the card (inside its window, over its dim), as the shop's: small
    /// buttons one under the other in its bottom right corner inside its border, with the game's cursor (a click walks
    /// the cursor there and confirms), and the question in a box over them in the card's right column (from
    /// <paramref name="columnX"/>). <paramref name="t"/>: opening, or dimming away after the pick (<paramref name="list"/>
    /// -1: not clickable then).</summary>
    private void DrawCardConfirm(Vector2 p0, Vector2 p1, float columnX, float s, float fs, MenuColors.Palette pal, float t, int list,
        List<string> rows, int cursor, string question, string id, float freeFrom = float.NegativeInfinity,
        (float X0, float Y0, float X1)? free = null)
    {
        var a = _config.Opacity * Math.Min(1f, t * 1.5f);
        var bfs = fs * 0.8f * _tk;
        var rowH = bfs * 1.45f;
        var gap = 3f * s;
        var pad = 8f * s;
        var inner = 10f * s;
        var textW = rows.Select(r => SuiteText.Measure(r, Font.Body, bfs).X).DefaultIfEmpty(0).Max();
        var w = Math.Max(textW + pad * 2.5f, bfs * 5f);
        var b1 = new Vector2(p1.X - inner, p1.Y - inner);
        var b0 = new Vector2(b1.X - w, b1.Y - rows.Count * rowH - Math.Max(0, rows.Count - 1) * gap);
        var y = b0.Y;
        for (var i = 0; i < rows.Count; i++)
        {
            var h0 = new Vector2(b0.X, y);
            var h1 = new Vector2(b1.X, y + rowH);
            var hovered = false;
            if (list >= 0)
            {
                Ui.CursorScreenPos = h0;
                Ui.PushId("card" + id + i);
                Ui.Dummy(h1 - h0);
                hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                Clickable(id + i, rows[i], h0, h1, "UiSuite/" + CharCardWindow, clicked, () => PickCharEntry(list, idx));
            }
            var lit = i == cursor;
            ChaosGate.Draw.RectFilled(h0, h1, pal.Plate with { W = a }, 4f * s);
            if (lit)
                BasicStyle.LitRow(h0, h1, s, pal, a, diamond: false, rim: false);
            else if (hovered)
                BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 4f);
            ChaosGate.Draw.Rect(h0, h1, (lit ? pal.TrimBright : pal.Edge) with { W = a }, 4f * s, (lit ? 1.5f : 1f) * s);
            var tw = SuiteText.Measure(rows[i], Font.Body, bfs).X;
            SuiteText.Text(new Vector2((h0.X + h1.X - tw) * 0.5f, y + (rowH - bfs) * 0.5f), (lit ? pal.TrimBright : pal.Text) with { W = a },
                rows[i], Font.Body, bfs);
            y += rowH + gap;
        }
        if (question.Length == 0)
            return;
        // The question: a box in the right column, over the buttons, as wide as the column.
        var qfs = fs * _tk;
        var lineH = qfs * 1.3f;
        // In the card's blank space at its top right, wrapped there (no box), when it is wide enough.
        if (free is { } f && f.X1 - f.X0 >= qfs * 5)
        {
            var fl = Wrap(question, f.X1 - f.X0, qfs);
            for (var i = 0; i < fl.Count; i++)
                SuiteText.Text(new Vector2(f.X0, f.Y0 + i * lineH), pal.Text with { W = a }, fl[i], Font.Body, qfs);
            return;
        }
        var lines = Wrap(question, Math.Max(qfs * 4, b1.X - columnX - pad * 2), qfs);
        var q1 = new Vector2(b1.X, (rows.Count > 0 ? b0.Y : b1.Y) - 6f * s);
        var q0 = new Vector2(columnX - pad, q1.Y - lines.Count * lineH - pad * 2);
        // No room over the buttons (the card's lines reach down there): beside them, its bottom at theirs.
        if (q0.Y < freeFrom && rows.Count > 0)
        {
            lines = Wrap(question, Math.Max(qfs * 4, b0.X - 6f * s - columnX - pad * 2), qfs);
            q1 = new Vector2(b0.X - 6f * s, b1.Y);
            q0 = new Vector2(columnX - pad, Math.Min(b0.Y, q1.Y - lines.Count * lineH - pad * 2));
        }
        ChaosGate.Draw.RectFilled(q0, q1, pal.Plate with { W = a }, 4f * s);
        ChaosGate.Draw.Gradient(q0, q1, pal.Tab with { W = 0.35f * a }, pal.Tab with { W = 0.1f * a }, pal.Tab with { W = 0.1f * a },
            pal.Tab with { W = 0.35f * a });
        ChaosGate.Draw.Rect(q0, q1, pal.Line with { W = a }, 4f * s, 1.25f * s);
        for (var i = 0; i < lines.Count; i++)
            SuiteText.Text(new Vector2(q0.X + pad, q0.Y + pad + i * lineH), pal.Text with { W = a }, lines[i], Font.Body, qfs);
    }

    /// <summary><paramref name="text"/> broken into lines no wider than <paramref name="width"/> at <paramref name="fs"/>.</summary>
    private static List<string> Wrap(string text, float width, float fs)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && SuiteText.Measure(next, Font.Body, fs).X > width)
            {
                lines.Add(line);
                line = word;
            }
            else
                line = next;
        }
        if (line.Length > 0)
            lines.Add(line);
        return lines;
    }

    /// <summary>A list of character select (Start / Delete, Confirm / Cancel) with the game's cursor lit, each entry a
    /// button.</summary>
    private void CharList(string id, List<ScreenHook.Text> rows, int list, string? title, Func<float, float, Vector2> u, float fs,
        float s, MenuColors.Palette pal)
    {
        var cursor = _screens.CharListHooked ? _screens.CharListNow(list).Cursor : -1;
        var step = rows.Count > 1 ? u(0, rows[1].Y).Y - u(0, rows[0].Y).Y : fs * 1.6f;
        if (step < fs * 1.1f)
            step = fs * 1.6f;
        var headH = title != null ? 20f * s : 0f;
        var pad = 10f * s;
        var x0 = rows.Min(r => u(r.X, r.Y).X);
        var y0 = u(0, rows[0].Y).Y;
        var w = MathF.Max(rows.Max(r => SuiteText.Measure(r.Value, Font.Body, fs * _tk).X), 70 * s);
        var p0 = new Vector2(x0 - pad * 1.5f, y0 - (step - fs) * 0.5f - pad - headH);
        var p1 = new Vector2(x0 + w + pad * 1.5f, y0 + step * rows.Count - (step - fs) * 0.5f + pad);
        CharWindow(id, p0, p1, title ?? "", s, pal, true, null, () =>
        {
            var a = _config.Opacity;
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var p = new Vector2(u(r.X, r.Y).X, y0 + i * step);
                var h0 = new Vector2(p0.X + pad * 0.5f, p.Y - (step - fs) * 0.5f);
                var h1 = new Vector2(p1.X - pad * 0.5f, h0.Y + step);
                Ui.CursorScreenPos = h0;
                Ui.PushId(id + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                Clickable(id + i, r.Value, h0, h1, "UiSuite/" + id, clicked, () => PickCharEntry(list, idx));
                if (hovered && i != cursor)
                    BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 3f);
                if (i == cursor)
                {
                    BasicStyle.LitRow(h0, h1, s, pal, a, diamond: false);
                    ChaosGate.Draw.Rect(h0, h1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                }
                SuiteText.Text(p, i == cursor ? pal.TrimBright : pal.Text, r.Value, Font.Body, fs * _tk);
            }
        });
    }
}
