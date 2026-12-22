using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Sandbox;
using Sandbox.Game.World;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using VRage.Game;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace Protogen2ndScreen;

/// <summary>
/// The settings window: Pulsar's Config button, or /screens in game. The Screens tab has every window on the second screen
/// with its own plugin's settings for it, and the monitors as laid out, where the windows are dragged and sized. Changes
/// apply and are saved at once. Laid out like the other Protogen plugins' windows.
/// </summary>
internal sealed class SettingsScreen : MyGuiScreenBase
{
    private const float RowH = 0.046f, W = 0.86f, H = 0.94f, CtrlW = 0.17f, MinBack = 0.96f;
    private const int RowsAPage = 9;
    private static readonly Vector4 Tint = new Vector4(0.02f, 0.03f, 0.05f, 0.82f), Gold = new Vector4(1f, 0.75f, 0.35f, 1), Grey = new Vector4(0.75f, 0.75f, 0.75f, 1);
    private static readonly string[] Pages = { "Screens", "Help" };
    private static readonly string[] Sides = { "right", "left", "top", "bottom" }, SideNames = { "Right", "Left", "Top", "Bottom" };

    private static SettingsScreen open;
    // kept while the game runs
    private static int page, listPage, screen;
    private static string picked;

    private readonly SecondScreenHub.Editor editor = new SecondScreenHub.Editor();
    private Vector4? preview;         // x, y (from the window's middle), width, height
    private RectangleF area;          // below the row of buttons in the preview, in screen pixels
    private string hover, note, seen;
    private bool remake;
    private long nextLook, noteUntil;
    private Action pending;           // a slider's new value, written once the mouse is let go
    private int columnStart;
    private float columnTop, y, labelX, controlX;

    public static void Open()
    {
        if (open != null) return;
        try { open = new SettingsScreen(); MyGuiSandbox.AddScreen(open); }
        catch (Exception e) { open = null; Plugin.Log.Write("can't open the settings window: " + e.Message); }
    }

    private SettingsScreen() : base(new Vector2(0.5f, 0.5f), MyGuiConstants.SCREEN_BACKGROUND_COLOR, new Vector2(W, H), false, null,
        Math.Max(MinBack, MySandboxGame.Config.UIBkOpacity), Math.Max(MinBack, MySandboxGame.Config.UIOpacity))
    {
        EnabledBackgroundFade = true;
        CloseButtonEnabled = true;
        Closed += (s, unloading) => { open = null; Flush(); };
        RecreateControls(true);
    }

    public override string GetFriendlyName() => "Protogen2ndScreenSettings";

    /// <summary>A message for the line at the bottom.</summary>
    private string Say { set { note = value; noteUntil = 0; } }

    private void Flush()
    {
        var p = pending;
        pending = null;
        try { p?.Invoke(); } catch (Exception e) { Plugin.Log.Throttled("setting failed: " + e.Message); }
    }

    public override void RecreateControls(bool constructor)
    {
        Flush();
        base.RecreateControls(constructor);
        preview = null;
        area = default;
        var caption = AddCaption("Protogen Systems 2nd Screen");
        float top = caption.Position.Y + caption.Size.Y / 2 + 0.02f;

        float tabW = (W - 0.06f) / Pages.Length;
        for (int i = 0; i < Pages.Length; i++)
        {
            int p = i;
            var tab = new MyGuiControlButton(new Vector2(-W / 2 + 0.03f + tabW * i + tabW / 2, top), text: new StringBuilder(Pages[i]),
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP, onButtonClick: b => { page = p; remake = true; })
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(tabW - 0.006f, 0.04f), Checked = i == page };
            Controls.Add(tab);
            if (i == page)
                Controls.Add(new MyGuiControlPanel(new Vector2(tab.Position.X, top + 0.04f), new Vector2(tabW - 0.006f, 0.005f), Gold,
                    MyGuiConstants.BLANK_TEXTURE, originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP));
        }
        top += 0.065f;
        if (page == 1) HelpPage(top); else ScreensPage(top);

        float bottom = H / 2 - 0.025f;
        Controls.Add(new MyGuiControlButton(new Vector2(0, bottom), text: new StringBuilder("Close"),
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM, onButtonClick: b => CloseScreen()));
        Controls.Add(new MyGuiControlButton(new Vector2(W / 2 - 0.03f, bottom), text: new StringBuilder("Discord"), toolTip: DiscordLink.Tip,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_BOTTOM, onButtonClick: b => DiscordLink.Open()));
        Controls.Add(new MyGuiControlLabel(new Vector2(0, bottom - 0.052f), text: note ?? "Changes apply and are saved at once. /screens opens this window in game.",
            textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM) { ColorMask = new Vector4(0.7f, 0.7f, 0.7f, 1) });
        // a message stays a few seconds, also when the controls are made again meanwhile
        long now = DateTime.UtcNow.Ticks;
        if (note == null) noteUntil = 0;
        else if (noteUntil == 0) noteUntil = now + 6 * TimeSpan.TicksPerSecond;
        seen = Signature();
    }

    // ------------------------------------------------------------------ the Screens tab

    private void ScreensPage(float top)
    {
        float leftL = -W / 2 + 0.03f, leftC = -0.2f, rightL = 0.04f;
        var all = Manager.Hub.All();
        if (all.All(m => m.Name != picked)) picked = all.Count > 0 ? all[0].Name : null;

        // ---- left: this plugin, and the windows
        Column(leftL, leftC, top);
        Section("SECOND SCREEN");
        Check("Run the second screen", "This plugin lays out every window on the second screens and keeps the rows of buttons.\n" +
            "Off: the plugins do it among themselves, as without this one.", Config.Enabled, v => { Manager.SetEnabled(v); remake = true; });
        var mons = SecondScreenHub.Choices();
        Combo("Monitor for Auto", "Where the windows whose own Monitor is Auto stand. The monitor the game is on is never used, so it isn't listed.",
            mons.Select((c, i) => i == 0 ? "Where the first window is" : c.Value).ToList(), Math.Max(0, mons.FindIndex(c => c.Key == Config.Monitor)),
            i => { Config.Monitor = mons[i].Key; Manager.Relayout(); });
        if (!SecondScreenHub.Available) Note("Needs a second monitor: nothing opens over the game.");
        Section("WINDOWS");
        int pages = Math.Max(1, (all.Count + RowsAPage - 1) / RowsAPage);
        listPage = Math.Max(0, Math.Min(listPage, pages - 1));
        if (all.Count == 0) { Note("No plugin with a second-screen window is loaded."); Note("The Help tab lists those that have one."); }
        foreach (var m in all.Skip(listPage * RowsAPage).Take(RowsAPage)) WindowRow(m);
        if (pages > 1)
            Buttons(("Previous", "", () => { listPage = Math.Max(0, listPage - 1); remake = true; }),
                ("Page " + (listPage + 1) + " of " + pages + ": next", "", () => { listPage = (listPage + 1) % pages; remake = true; }));
        else if (all.Any(m => m.Wanted))
            Buttons(("Show all", "Shows every window that is on.", () => ShowAll(all, true)), ("Hide all", "Hides every window for now; the buttons on the second screen stay.", () => ShowAll(all, false)));
        EndColumn();

        // ---- right: the monitors, and the picked window's settings
        Column(rightL, rightL + 0.14f, top);
        var screens = Manager.Hub.Previews();
        screen = Math.Max(0, Math.Min(screen, screens.Count - 1));
        if (screens.Count > 1)
            Buttons(screens.Take(4).Select((s, i) => ((i == screen ? "> " : "") + s.Title, "Shows " + s.Title + " below.", (Action)(() => { screen = i; remake = true; }))).ToArray());
        const float ph = 0.27f;
        preview = new Vector4(rightL, y - 0.012f, W / 2 - rightL - 0.03f, ph);
        y += ph + 0.006f;
        Buttons(("Edit on 2nd screen", "Puts the layout editor over the second screens: drag each window, an edge or corner to size it, by mouse or touch. Done (top right), or this button again, ends it.",
                () => { Say = Manager.Edit(); remake = true; }),
            ("Reset layout", "Every window back to its automatic place.", () => { SecondScreenHub.ResetLayout(); Manager.Relayout(); Say = "Every window is back in its automatic place."; remake = true; }));
        var w = all.Find(m => m.Name == picked);
        if (w != null) WindowSettings(w, mons);
        EndColumn();
    }

    private void ShowAll(List<SecondScreenHub.Member> all, bool show)
    {
        foreach (var m in all) if (m.Wanted && m.Shown != show) try { m.SetShown(show); } catch { }
        Manager.Relayout();
        remake = true;
    }

    /// <summary>A window in the list: its name picks it, then what it is doing and a button to show or hide it.</summary>
    private void WindowRow(SecondScreenHub.Member m)
    {
        float nameW = 0.17f, x = labelX + 0.004f, end = controlX + CtrlW + 0.045f, showW = 0.075f;
        Controls.Add(new MyGuiControlButton(new Vector2(x + nameW / 2, y), text: new StringBuilder(Short(m.Name, 19)), toolTip: m.Name + ": shows its settings on the right.",
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_CENTER, onButtonClick: _ => { picked = m.Name; remake = true; })
            { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(nameW - 0.004f, 0.038f), Checked = m.Name == picked });
        Controls.Add(new MyGuiControlLabel(new Vector2(x + nameW + 0.01f, y), text: Manager.State(m), textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER)
            { ColorMask = m.Shown ? Gold : Grey });
        bool on = m.Read("On", m.Wanted);
        string text = !on ? "Turn on" : m.Wanted ? m.Shown ? "Hide" : "Show" : null;
        if (text != null)
            Controls.Add(new MyGuiControlButton(new Vector2(end - showW / 2, y), text: new StringBuilder(text),
                toolTip: on ? "For now only: the next world opens it again." : "Switches its second-screen window on, in its own plugin's settings.",
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_CENTER, onButtonClick: _ =>
                {
                    if (!on) Write(m, "On", true); else try { m.SetShown(!m.Shown); } catch { }
                    Manager.Relayout();
                    remake = true;
                }) { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(showW, 0.038f) });
        y += RowH;
    }

    private void Write(SecondScreenHub.Member m, string key, object value)
    {
        if (!m.Write(key, value)) Say = "That is changed in " + m.Name + "'s own settings.";
        Manager.Relayout();
        remake = true;
    }

    /// <summary>The settings the window's plugin answers for; those it doesn't have are left out.</summary>
    private void WindowSettings(SecondScreenHub.Member m, List<KeyValuePair<string, string>> mons)
    {
        Section(m.Name.ToUpperInvariant());
        if (m.Get == null) { Note("Set in its own plugin (it is older than this one)."); return; }
        if (m.Read<object>("On", null) is bool on)
            Check("On", "Its second-screen window is on. Saved in its own plugin's settings, like everything here.", on, v => Write(m, "On", v));
        if (m.Read<string>("Monitor", null) is string mon)
            Combo("Monitor", "Which monitor it stands on. Auto: with the others.", mons.ConvertAll(c => c.Value), Math.Max(0, mons.FindIndex(c => c.Key == mon)), i => Write(m, "Monitor", mons[i].Key));
        if (m.Read<string>("Side", null) is string side)
            Combo("Others' side", "Where the other windows stand beside it.", SideNames, Math.Max(0, Array.IndexOf(Sides, side)), i => Write(m, "Side", Sides[i]));
        else if (m.Read<object>("Share", null) is int share)
            Slider("Share", share, 10, 70, v => Write(m, "Share", (int)Math.Round(v)), v => (int)Math.Round(v) + "%",
                "How much of the monitor the column beside the 3D Star Map takes (the biggest share of the windows in it counts). A window placed by hand keeps its size.");
        if (m.Read<object>("Fill", null) is bool fill)
            Check("Fill its place", "Without a border, in its place. Off: a normal window you move, while it is the only one.", fill, v => Write(m, "Fill", v));
        if (m.Read<object>("Auto", null) is bool auto)
            Check("Hide until needed", "It comes up by itself when it has something to show.", auto, v => Write(m, "Auto", v));
    }

    /// <summary>What the page shows of the windows: when it changes (one opened, a monitor went), the controls are made again.</summary>
    private static string Signature()
    {
        var sb = new StringBuilder();
        foreach (var m in Manager.Hub.All()) sb.Append(m.Name).Append(Manager.State(m)).Append('|');
        foreach (var m in SecondScreenHub.Monitors()) sb.Append(m.Device).Append('|');
        return sb.Append(Manager.Hub.Previews().Count).ToString();
    }

    // ------------------------------------------------------------------ the preview

    public override bool Draw()
    {
        if (pending != null && MyInput.Static?.IsLeftMousePressed() != true) Flush();
        long now = DateTime.UtcNow.Ticks;
        if (page == 0 && now >= nextLook && MyInput.Static?.IsLeftMousePressed() != true && !Controls.Any(c => c is MyGuiControlCombobox b && b.IsOpen))
        {
            nextLook = now + TimeSpan.TicksPerSecond / 2;
            try { if (Signature() != seen) remake = true; } catch { }
        }
        if (noteUntil != 0 && now > noteUntil) { note = null; remake = true; }
        if (remake) { remake = false; RecreateControls(false); }
        if (!base.Draw()) return false;
        // an open list hangs over the preview
        if (preview is Vector4 pv && !Controls.Any(c => c is MyGuiControlCombobox b && b.IsOpen))
            try { DrawPreview(pv); }
            catch (Exception e) { preview = null; Plugin.Log.Throttled("the preview failed: " + e.Message); }
        return true;
    }

    private void DrawPreview(Vector4 pv)
    {
        var tl = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X, pv.Y));
        var br = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(GetPosition() + new Vector2(pv.X + pv.Z, pv.Y + pv.W));
        float bw = br.X - tl.X, bh = br.Y - tl.Y, u = MyGuiManager.GetSafeFullscreenRectangle().Height / 1080f;
        Protogen2ndScreen.Draw.Rect(tl.X, tl.Y, bw, bh, new Color(0, 0, 0, 150));
        var l = Manager.Hub.Previews();
        if (l.Count == 0)
        {
            area = default;
            editor.Set(new List<SecondScreenHub.Editor.Item>());
            string why = !SecondScreenHub.Available ? "Only one monitor is connected." : MySession.Static == null ? "The windows show here once a world is loaded." : "No second-screen window is on.";
            Protogen2ndScreen.Draw.Text(why, tl.X + bw / 2, tl.Y + bh / 2 - 8 * u, 16 * u, new Color(200, 200, 200, 200), true);
            return;
        }
        var s = l[Math.Max(0, Math.Min(screen, l.Count - 1))];
        float dw = Math.Min(bw - 8, (bh - 8) * s.Aspect), dh = dw / s.Aspect;
        float ox = (float)Math.Round(tl.X + (bw - dw) / 2), oy = (float)Math.Round(tl.Y + (bh - dh) / 2);
        Protogen2ndScreen.Draw.Rect(ox, oy, dw, dh, new Color(10, 12, 16, 230));
        Protogen2ndScreen.Draw.Outline(ox, oy, dw, dh, 1, new Color(255, 255, 255, 60));
        Protogen2ndScreen.Draw.Rect(ox + s.Bar.X * dw, oy + s.Bar.Y * dh, s.Bar.W * dw, s.Bar.H * dh, new Color(30, 40, 50, 230));
        area = new RectangleF(ox + s.Area.X * dw, oy + s.Area.Y * dh, s.Area.W * dw, s.Area.H * dh);
        editor.Set(SecondScreenHub.EditorItems(s.Area, s.Boxes));
        foreach (var it in editor.Items)
        {
            float x = (float)Math.Round(area.X + it.Box.X * area.Width), yy = (float)Math.Round(area.Y + it.Box.Y * area.Height);
            float w = (float)Math.Round(it.Box.W * area.Width), h = (float)Math.Round(it.Box.H * area.Height);
            bool mine = it.Name == picked, hot = it.Name == hover || (editor.Busy && it.Name == editor.Picked);
            Protogen2ndScreen.Draw.Rect(x, yy, w, h, mine ? new Color(40, 28, 8, 210) : new Color(30, 80, 140, 90));
            var line = hot ? new Color(255, 210, 140, 255) : mine ? new Color(255, 176, 0, 220) : new Color(110, 180, 255, 220);
            Protogen2ndScreen.Draw.Outline(x, yy, w, h, hot ? 2 : 1, line);
            float px = Math.Max(9 * u, Math.Min(16 * u, h * 0.2f));
            Protogen2ndScreen.Draw.Text(it.Name, x + w / 2, yy + h / 2 - px, px, mine ? new Color(255, 220, 170, 255) : new Color(190, 220, 255, 255), true, w - 6);
            Protogen2ndScreen.Draw.Text(it.Custom ? (int)Math.Round(it.Box.W * 100) + "% x " + (int)Math.Round(it.Box.H * 100) + "%" : "automatic", x + w / 2, yy + h / 2 + px * 0.2f, px * 0.75f,
                new Color(170, 190, 210, 200), true, w - 6);
            float hs = Math.Max(4, 6 * u);
            Protogen2ndScreen.Draw.Rect(x + w - hs, yy + h - hs, hs, hs, line);
        }
    }

    public override void HandleInput(bool receivedFocusInThisUpdate)
    {
        bool taken = false;
        try { taken = PreviewInput(); } catch (Exception e) { Plugin.Log.Throttled("preview mouse: " + e.Message); }
        if (!taken) base.HandleInput(receivedFocusInThisUpdate);
    }

    /// <summary>Drag a box to move it, an edge or corner to size it, the wheel to scale it, right-click for its automatic place.</summary>
    private bool PreviewInput()
    {
        var input = MyInput.Static;
        if (input == null || preview == null || area.Width <= 0 || area.Height <= 0 || Controls.Any(c => c is MyGuiControlCombobox b && b.IsOpen)) { hover = null; return false; }
        var m = MyGuiManager.GetScreenCoordinateFromNormalizedCoordinate(MyGuiManager.MouseCursorPosition);
        float fx = (m.X - area.X) / area.Width, fy = (m.Y - area.Y) / area.Height, hx = 6f / area.Width, hy = 6f / area.Height;
        if (editor.Busy)
        {
            if (input.IsLeftMousePressed()) { editor.Move(fx, fy); return true; }
            editor.Up();
            Manager.Relayout();
            return true;
        }
        hover = editor.EdgesAt(fx, fy, hx, hy, out var item) != 0 ? item?.Name : null;
        if (hover == null) return false;
        if (input.IsNewLeftMousePressed())
        {
            if (picked != hover) { picked = hover; remake = true; }
            editor.Down(fx, fy, hx, hy);
            return true;
        }
        if (input.IsNewRightMousePressed())
        {
            SecondScreenHub.ClearPart(hover);
            Manager.Relayout();
            Say = hover + " is back in its automatic place.";
            remake = true;
            return true;
        }
        int wheel = input.DeltaMouseScrollWheelValue();
        if (wheel == 0) return false;
        editor.Picked = hover;
        if (editor.Scale(wheel > 0 ? 1.1f : 1 / 1.1f)) Manager.Relayout();
        return true;
    }

    // ------------------------------------------------------------------ the Help tab

    private static readonly (string Title, string Text)[] Help =
    {
        ("WHAT IT DOES", "Runs the second screens the Protogen plugins share: it places their windows on your other monitors, keeps a row of buttons at the top of each to show or hide them, " +
            "and has every window's settings in one place. It draws nothing itself. The monitor the game is on is never used, so it needs a second one."),
        ("WINDOWS IT RUNS", "3D Star Map, Damage Control, Docking Solutions, Virtual Displays, and the Route Planner's Route Plan and Flight Info, whichever are loaded. " +
            "Other plugins can add panels too: the README has the one file they copy. None of them needs this plugin; without it they share the screen among themselves."),
        ("PLACING THEM", "In the preview, or with Edit on 2nd screen: drag a window to move it, an edge or corner to size it, the mouse wheel to scale it, right-click for its automatic place. " +
            "By touch in the editor: one finger moves, two size, a double tap puts it back. Next screen moves the picked window to another monitor. Windows left on automatic share the free space."),
        ("A NORMAL WINDOW", "When the first window in the list has Fill its place off, this plugin steps back and that window's own plugin runs the screen, as it does without this one."),
        ("CHAT COMMANDS", "/screens opens this window. /screens list, show <window>, hide <window>, next <window> (to the next monitor), edit, reset (the layout), on, off. " +
            "The start of a window's name is enough: /screens hide route."),
    };

    private void HelpPage(float top)
    {
        float x = -W / 2 + 0.04f;
        Column(x, W / 2 - 0.03f - CtrlW - 0.055f, top);
        foreach (var (title, text) in Help)
        {
            Section(title);
            foreach (var line in Wrap(text, 118).Split('\n'))
            {
                Controls.Add(new MyGuiControlLabel(new Vector2(x + 0.01f, y), text: line, textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = Grey });
                y += 0.026f;
            }
            y += 0.01f;
        }
        EndColumn();
    }

    // ------------------------------------------------------------------ layout helpers (as in the other plugins' windows)

    private void Column(float label, float control, float top) { labelX = label; controlX = control; y = top; columnTop = top; columnStart = Controls.Count; }

    /// <summary>A dark panel behind the column just laid out, so its text reads on a bright screen.</summary>
    private void EndColumn()
    {
        float x0 = labelX - 0.012f, x1 = Math.Min(W / 2 - 0.015f, controlX + CtrlW + 0.05f), y0 = columnTop - 0.012f, y1 = y - RowH * 0.35f;
        Controls.Add(new MyGuiControlPanel(new Vector2(x0, y0), new Vector2(x1 - x0, y1 - y0), Tint, MyGuiConstants.BLANK_TEXTURE,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP), columnStart);
    }

    private static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "...";

    private static string Wrap(string text, int width = 76)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= width) return text;
        var sb = new StringBuilder();
        foreach (var part in text.Split('\n'))
        {
            if (sb.Length > 0) sb.Append('\n');
            int line = 0;
            foreach (var word in part.Split(' '))
            {
                if (line > 0 && line + 1 + word.Length > width) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word); line += word.Length;
            }
        }
        return sb.ToString();
    }

    private void Section(string title)
    {
        y += 0.012f;
        Controls.Add(new MyGuiControlLabel(new Vector2(labelX, y), text: title, textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = Gold });
        var sep = new MyGuiControlSeparatorList();
        sep.AddHorizontal(new Vector2(labelX, y + 0.018f), Math.Min(W / 2 - 0.03f, controlX + CtrlW + 0.04f) - labelX);
        Controls.Add(sep);
        y += RowH * 0.9f;
    }

    private void Note(string text)
    {
        Controls.Add(new MyGuiControlLabel(new Vector2(labelX + 0.01f, y), text: text, textScale: 0.7f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { ColorMask = Grey });
        y += RowH * 0.75f;
    }

    private void Label(string text, string tip)
    {
        var l = new MyGuiControlLabel(new Vector2(labelX + 0.01f, y), text: text, textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        l.SetToolTip(Wrap(tip));
        Controls.Add(l);
    }

    private static void Try(Action a)
    {
        try { a(); } catch (Exception e) { Plugin.Log.Throttled("setting failed: " + e.Message); }
    }

    private void Check(string text, string tip, bool value, Action<bool> set)
    {
        Label(text, tip);
        var c = new MyGuiControlCheckbox(new Vector2(controlX, y), toolTip: Wrap(tip), isChecked: value, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        c.IsCheckedChanged += cb => Try(() => set(cb.IsChecked));
        Controls.Add(c);
        y += RowH;
    }

    private void Slider(string text, float value, float min, float max, Action<float> set, Func<float, string> show, string tip)
    {
        Label(text, tip);
        var sl = new MyGuiControlSlider(new Vector2(controlX, y), min, max, CtrlW - 0.03f, value, toolTip: Wrap(tip), originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        sl.Value = value;
        var v = new MyGuiControlLabel(new Vector2(controlX + CtrlW - 0.02f, y), text: show(value), textScale: 0.75f, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER);
        sl.ValueChanged += x => { float to = x.Value; v.Text = show(to); pending = () => set(to); };
        Controls.Add(sl); Controls.Add(v);
        y += RowH;
    }

    private void Combo(string text, string tip, IList<string> items, int selected, Action<int> set)
    {
        Label(text, tip);
        var c = new SolidCombobox(new Vector2(controlX, y), new Vector2(CtrlW + 0.03f, 0.04f), Wrap(tip));
        for (int i = 0; i < items.Count; i++) c.AddItem(i, items[i], sort: false);
        c.SelectItemByKey(selected, sendEvent: false);
        c.ItemSelected += () => Try(() => set((int)c.GetSelectedKey()));
        Controls.Add(c);
        y += RowH;
    }

    /// <summary>A drop-down whose open list has a solid backing: the game's list is see-through.</summary>
    private sealed class SolidCombobox : MyGuiControlCombobox
    {
        private static readonly System.Reflection.MethodInfo OpenedArea = typeof(MyGuiControlCombobox).GetMethod("GetOpenedArea",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public SolidCombobox(Vector2 position, Vector2 size, string tip)
            : base(position, size, toolTip: tip, originAlign: MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER) { }

        public override void Draw(float transitionAlpha, float backgroundTransitionAlpha)
        {
            if (IsOpen && OpenedArea != null)
                try
                {
                    var a = (MyRectangle2D)OpenedArea.Invoke(this, null);
                    MyGuiManager.DrawSpriteBatch(MyGuiConstants.BLANK_TEXTURE, GetPositionAbsoluteTopLeft() + a.LeftTop, new Vector2(Size.X, a.Size.Y + 0.004f),
                        new Color(16, 22, 27) * transitionAlpha, MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP);
                }
                catch { }
            base.Draw(transitionAlpha, backgroundTransitionAlpha);
        }
    }

    private void Buttons(params (string Text, string Tip, Action Click)[] buttons)
    {
        float x = labelX + 0.004f, bw = (Math.Min(W / 2 - 0.03f, controlX + CtrlW + 0.045f) - x) / buttons.Length;
        foreach (var b in buttons)
        {
            var click = b.Click;
            Controls.Add(new MyGuiControlButton(new Vector2(x + bw / 2, y + 0.008f), text: new StringBuilder(b.Text), toolTip: Wrap(b.Tip),
                originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_CENTER, onButtonClick: _ => Try(click))
                { VisualStyle = MyGuiControlButtonStyleEnum.Rectangular, Size = new Vector2(bw - 0.006f, 0.038f) });
            x += bw;
        }
        y += RowH * 1.3f;
    }
}
