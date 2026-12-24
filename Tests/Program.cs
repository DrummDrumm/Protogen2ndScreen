using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Protogen2ndScreen;
using New = Protogen2ndScreen.SecondScreenHub;
using Old = OlderHub.SecondScreenHub;

namespace Protogen2ndScreen { internal static class Plugin { internal static class Log { public static void Write(string s) => Console.WriteLine("  log: " + s); } } }

internal static class Program
{
    private static int bad, count;
    private static void Check(bool ok, string what) { count++; if (!ok) bad++; Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); }

    /// <summary>A plugin with one window and version 6 of the hub, as the five plugins do it: it leads when it is first.</summary>
    private sealed class Window
    {
        public readonly Old Hub; public readonly string Name; public string At = "", Monitor = "", Side;
        public bool On = true, Shown = true, Fill = true; public int Placed;
        private long next; private bool shared; // kept from the last look: the hub must not be asked from Full
        public Window(string name, int order, int share, string side = null)
        {
            Name = name; Side = side;
            Hub = new Old(name, order, () => On, () => Shown, v => Shown = v, () => share, (d, x, y, w, h) => { At = d; Box = new New.Box(x, y, w, h); Placed++; },
                () => Fill || shared, Get, Set);
            Hub.Load();
        }
        public New.Box Box;
        private object Get(string k) => k == "On" ? On : k == "Fill" ? Fill : k == "Monitor" ? Monitor : k == "Device" ? At : k == "Side" ? Side : null;
        private void Set(string k, object v) { if (k == "On") On = (bool)v; if (k == "Fill") Fill = (bool)v; if (k == "Monitor") Monitor = (string)v; if (k == "Side") Side = (string)v; }
        public void Update()
        {
            Hub.Tick();
            if (DateTime.UtcNow.Ticks < next) return;
            next = DateTime.UtcNow.AddSeconds(0.5).Ticks;
            shared = Hub.Shared;
            if (On && Hub.Leads()) Hub.Lead(Old.Pick(Monitor, At)?.Device, 0, 0, 0, 0, Side ?? "right", false); else Hub.EndLead();
        }
    }

    private static readonly List<Window> windows = new List<Window>();
    private static void Run(double seconds, bool manager = true)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end) { if (manager) Manager.Update(); foreach (var w in windows) w.Update(); Thread.Sleep(10); }
    }

    /// <summary>Pictures of the row with its strips, and of the editor, for a look: dotnet run -- pictures folder.</summary>
    private static int Pictures(string to)
    {
        string dir = Path.Combine(Path.GetTempPath(), "Protogen2ndScreenPictures");
        Directory.CreateDirectory(dir);
        VRage.FileSystem.MyFileSystem.Init(dir, dir);
        string[] names = { "3D Star Map", "Damage Control", "DC: Ship", "DC: Damage log", "DC: Status board", "Docking Solutions", "Virtual Displays", "Route Plan", "Flight Info", "Camera One", "Camera Two", "Target" };
        for (int i = 0; i < names.Length; i++) windows.Add(new Window(names[i], i, i == 0 ? 0 : 30) { On = i != 1 && i != 10 });
        Manager.Load();
        Run(1.5);
        Save("row");
        Manager.Edit(); Run(0.8); Save("editor");
        New.SetPart("3D Star Map", new New.Part(0, 0, 0.5f, 0.5f)); New.SetPart("Virtual Displays", new New.Part(0.5f, 0, 0.5f, 0.5f)); Run(0.8);
        foreach (var f in Forms()) if (f.Text.Contains("layout")) f.Invoke(new Action(() => { var b = (System.Drawing.Rectangle)f.GetType().GetField("listBtn", (System.Reflection.BindingFlags)36).GetValue(f); f.GetType().GetMethod("Press", (System.Reflection.BindingFlags)36).Invoke(f, new object[] { new System.Drawing.Point(b.X + 5, b.Y + 5), 10f }); }));
        Run(0.6); Save("list");
        New.ResetLayout();
        Manager.WorldLeft(); foreach (var w in windows) w.Hub.Unload(); Manager.Unload();
        return 0;
        void Save(string what)
        {
            int k = 0;
            foreach (var f in Forms()) f.Invoke(new Action(() => { using (var b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(to, what + (f.Text.Contains("layout") ? "-edit" : "-row") + k++ + ".png")); } }));
        }
        List<System.Windows.Forms.Form> Forms()
        {
            var l = new List<System.Windows.Forms.Form>(); int me = Environment.ProcessId;
            EnumWindows((h, x) => { GetWindowThreadProcessId(h, out int q); if (q == me && IsWindowVisible(h) && System.Windows.Forms.Control.FromHandle(h) is System.Windows.Forms.Form f) l.Add(f); return true; }, IntPtr.Zero);
            return l;
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "pictures") return Pictures(args[1]);
        // ---- the layout alone
        New.Mon M(string d, int n, int x, bool p = false) => new New.Mon { Device = d, Number = n, Primary = p, Bounds = new New.Box(x, 0, 1000, 800) };
        New.Member Mem(string n, int order, Dictionary<string, object> s) => new New.Member { Name = n, Order = order, Wanted = true, Shown = order >= 0, Full = order >= 0, Share = 30,
            Get = k => s.TryGetValue(k, out var v) ? v : null, Set = (k, v) => s[k] = v };
        Dictionary<string, object> D(string m) => new Dictionary<string, object> { ["Monitor"] = m };
        var two = new List<New.Mon> { M("2", 2, 1000), M("3", 3, -1000) };
        var sMap = D("3"); var sDc = D("");
        var ms = new List<New.Member> { Mem(Manager.Name, New.ManagerOrder, D("")), Mem("map", 0, sMap), Mem("dc", 10, sDc) };
        var g = New.Group(ms, two[0], two);
        Check(g.Count == 2 && g.All(x => x.Members.All(m => !m.Manager)), "the manager is in no group");
        Check(g[1].Members.Single().Name == "map" && g[0].Members.Single().Name == "dc", "the first window's own monitor counts under a manager");
        Check(New.Group(new List<New.Member> { ms[0], ms[1] }, two[0], two).Single().Mon.Device == "3", "a monitor with nothing on it gets no row");
        Check(New.Group(new List<New.Member> { ms[0] }, two[0], two).Count == 0, "a manager alone lays nothing out");
        Check(New.Buttons(new New.Box(0, 0, 1000, 36), g[0].Members).Count == 2, "a row: its windows' buttons and Edit layout");
        sMap["Monitor"] = "";
        Check(New.MoveNext("map", ms, two[0], two) && (string)sMap["Monitor"] != "" && (string)sDc["Monitor"] == "2", "manager on Auto: moving the first window leaves the others where they are");
        sMap["Monitor"] = ""; sDc["Monitor"] = ""; ms[0].Write("Monitor", "2");
        Check(New.MoveNext("map", ms, two[0], two) && (string)sDc["Monitor"] == "", "manager on a set monitor: the others stay on Auto");

        // ---- the automatic places: on the grid, no gaps, no overlaps, quick
        string[] names = { "3D Star Map", "Damage Control", "DC: Ship", "DC: Damage log", "DC: Status board", "Docking Solutions", "Virtual Displays", "Route Plan", "Flight Info", "A", "B", "C", "D", "E", "F" };
        var rnd = new Random(5);
        int wrong = 0, wide = 0; long slow = 0;
        string worst = "";
        for (int round = 0; round < 400; round++)
        {
            int n = 1 + round % names.Length;
            var auto = names.OrderBy(_ => rnd.Next()).Take(n).OrderBy(x => Array.IndexOf(names, x)).Select(x => new New.Member { Name = x, Share = x == names[0] ? 0 : 30 }).ToList();
            var hand = new List<New.Part>();
            for (int i = 0; round % 3 == 0 && i < 1 + round % 4; i++) hand.Add(New.Clamp(new New.Part((float)rnd.NextDouble(), (float)rnd.NextDouble(), 0.1f + (float)rnd.NextDouble() * 0.4f, 0.1f + (float)rnd.NextDouble() * 0.4f)));
            var area = round % 5 == 4 ? new New.Box(0, 0, 1200, 1870) : new New.Box(0, 0, 2560, 1550);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = New.AutoPlaces(area, auto, hand, new[] { "right", "left", "top", "bottom" }[round / 7 % 4]);
            slow = Math.Max(slow, sw.ElapsedMilliseconds);
            var cells = new int[New.Grid, New.Grid];
            foreach (var h in hand) Fill(cells, h, 1000);
            foreach (var p in r) Fill(cells, p, 1);
            var flat = cells.Cast<int>().ToList();
            bool full = hand.Count > 0 || flat.All(c => c == 1);
            if (r.Length != n || !full || (hand.Count == 0 && flat.Any(c => c > 1))) { wrong++; worst = n + " windows, round " + round; }
            if (hand.Count == 0 && n > 2) foreach (var (p, m) in r.Zip(auto)) { double a = p.W * area.W / (p.H * area.H) / New.ShapeOf(m).Aspect; if (a > 3 || a < 1 / 3.0) wide++; }
        }
        Check(wrong == 0, "automatic places fill the screen without overlaps (400 mixes) " + worst);
        Check(wide <= 40, "of three or more, few windows are far from the shape they want: " + wide);
        Check(slow < 60, "worked out quickly: " + slow + " ms at most");
        var on = New.Clamp(new New.Part(0.123f, 0.456f, 0.31f, 0.29f));
        Check(new[] { on.X, on.Y, on.X + on.W, on.Y + on.H }.All(v => Math.Abs(v * New.Grid - Math.Round(v * New.Grid)) < 0.001), "a box by hand goes on the grid");
        var t = D(""); t["On"] = false; var tm = Mem("t", 50, t); tm.SetShown = v => tm.Shown = v; tm.Shown = false;
        Check(New.Toggle(tm) && (bool)t["On"] && tm.Shown, "one press switches a window on and shows it");
        tm.Shown = false; Check(New.Toggle(tm) && (bool)t["On"] && tm.Shown, "a hidden one comes back");
        Check(New.Toggle(tm) && !(bool)t["On"], "a shown one is switched off");
        Check(New.Next(two, "2", -1).Device == "3" && New.Next(new List<New.Mon> { M("a", 1, 0), M("b", 2, 1000), M("c", 3, 2000) }, "a", -1).Device == "c", "previous monitor, round the end");

        // ---- with real windows
        string dir = Path.Combine(Path.GetTempPath(), "Protogen2ndScreenTests");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        VRage.FileSystem.MyFileSystem.Init(dir, dir);
        if (!Path.GetFullPath(New.LayoutPath).StartsWith(Path.GetFullPath(dir))) { Console.WriteLine("the layout file isn't in the test folder: stopped"); return 9; }
        var mons = New.Monitors();
        if (mons.Count == 0) { Console.WriteLine("one monitor: the rest is skipped"); return Done(); }

        var map = new Window("3D Star Map", 0, 0, "left"); var dc = new Window("Damage Control", 10, 30); var vd = new Window("Virtual Displays", 30, 40);
        windows.AddRange(new[] { map, dc, vd });
        Run(1.5, false);
        Check(Rows() == 1, "without the manager: the first plugin keeps the row");
        Manager.Load();
        Run(2.5);
        Check(Manager.Leading && Manager.Hub.Leads() && !map.Hub.Leads(), "the manager leads older copies");
        Check(Rows() == 1, "one row, not two: " + Rows());
        Check(Entries() == 1, "the row is the one entry in Alt+Tab: " + Entries());
        Raising();
        Check(map.At == mons[0].Device && dc.At == map.At && vd.At == map.At, "all on one monitor, not the game's");
        Check(Clear(map, dc) && Clear(map, vd) && Clear(dc, vd), "nothing overlaps");
        Check(dc.Box.X < map.Box.X, "the map's own side setting is kept (left)");
        Check(Manager.Hub.All().Count == 3 && Manager.Hub.Previews().Sum(p => p.Boxes.Count) == 3, "the list and the preview leave the manager out");
        Check(Manager.ShowWindow("damage", false).Contains("hidden") && !dc.Shown, "hidden by the start of its name");
        Run(1.2);
        Check(vd.Box.H > mons[0].Bounds.H / 2, "the others take its place");
        Manager.ShowWindow("Damage Control", true); Run(0.8);
        if (mons.Count > 1)
        {
            Check(Manager.Hub.MoveNext("Virtual Displays"), "a window moves to the next monitor"); Run(1.5);
            Check(vd.At == New.Next(mons, mons[0].Device).Device && map.At == mons[0].Device && Rows() == 2, "it stands there, with a row on each");
            Check(Entries() == 1, "two rows, one entry in Alt+Tab: " + Entries());
            Check(Manager.Hub.MoveNext("Virtual Displays", -1), "and back"); Run(1.5);
            Check(vd.At == mons[0].Device && Rows() == 1, "the empty monitor's row is gone");
        }
        Check(Manager.Edit().StartsWith("Editing"), "the editor opens"); Run(0.8);
        Check(Titles().Count(t => t.Contains("layout")) == 1, "over the monitor in use");
        Manager.Hub.EndEditAny(); Run(0.8);
        Check(Titles().All(t => !t.Contains("layout")), "and closes");

        // ---- version 9: the editor's windows
        var sw9 = System.Diagnostics.Stopwatch.StartNew();
        bool up = Manager.Hub.StartEdit(); long took = sw9.ElapsedMilliseconds;
        Check(up && took < 150, "the editor opens without the game waiting for its window: " + took + " ms");
        Manager.Hub.EndEdit();
        Check(Manager.Hub.StartEdit(), "ended before it was up and started again"); Run(1.2);
        Check(New.EditingAny && Titles().Count(t => t.Contains("layout")) == 1, "the first one's closing doesn't end the second");
        foreach (var f in Layouts()) f.BeginInvoke(new Action(f.Close)); // as Done does
        Thread.Sleep(500);
        Check(!New.EditingAny, "closed by itself: the editing has ended, without a Tick");
        Check(Manager.Hub.StartEdit(), "and starts again without a Tick in between"); Run(0.8);
        Check(Titles().Count(t => t.Contains("layout")) == 1, "with its window");
        Thread.Sleep(5500); // the plugin stops running: a world closing, or the wrong kind of world
        Check(Titles().All(t => !t.Contains("layout")) && !New.EditingAny, "nobody running it: it closes and the editing ends");
        Check(!Manager.Hub.StartEdit() && !New.EditingAny, "refused while the plugin isn't running");
        Run(1.5);
        Check(Rows() == 1, "running again: the row is back");
        Check(Manager.Hub.StartEdit(), "and the editor opens again"); Run(0.6); Manager.Hub.EndEdit(); Run(0.6);

        // ---- version 9: the layout file
        New.SetPart("Damage Control", new New.Part(0, 0, 0.5f, 0.5f)); New.SetPart("Damage Control", new New.Part(0.5f, 0, 0.5f, 0.5f));
        string file = New.LayoutPath;
        Check(File.ReadAllText(file).Contains("Damage Control|0.5|0|0.5|0.5") && !File.Exists(file + ".tmp"), "the layout is replaced in one step");
        Check(Old.GetPart("Damage Control", out var seen) && seen.X == 0.5f, "an older copy reads it");
        string before = File.ReadAllText(file);
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            AppDomain.CurrentDomain.SetData(New.LayoutKey, "changed"); // another plugin wrote it
            New.SetPart("Virtual Displays", new New.Part(0, 0, 0.5f, 0.5f));
        }
        Check(File.ReadAllText(file) == before, "a layout that can't be read isn't written over");
        Thread.Sleep(2100);
        Check(New.GetPart("Damage Control", out var again) && again.X == 0.5f, "and is read once it can be");
        New.ResetLayout(); Run(1);

        map.Fill = false; Run(1.8);
        Check(!Manager.Leading && map.Hub.Leads() && Rows() == 1, "first window set to a normal window: its own plugin leads");
        map.Fill = true; Run(1.8);
        Check(Manager.Leading && Rows() == 1, "back to filling: the manager leads again");
        Manager.SetEnabled(false); Run(1.8);
        Check(!Manager.Leading && map.Hub.Leads() && Rows() == 1, "switched off: the plugins do it themselves");
        Manager.SetEnabled(true); Run(1.5);
        foreach (var w in windows) w.On = false;
        Run(1.5);
        Check(!Manager.Leading && Rows() == 0, "every window off: no row left");
        windows[1].On = true; Run(1.5); Check(Rows() == 1, "one on again: its row is back");
        Manager.WorldLeft(); foreach (var w in windows) w.On = false; Thread.Sleep(600);
        Check(Rows() == 0, "the world left: the row goes at once");
        Manager.Unload(); foreach (var w in windows) w.Hub.Unload(); Thread.Sleep(600);
        Check(Titles().Count == 0, "no window left: " + string.Join(", ", Titles()));
        Check(File.ReadAllText(Path.Combine(dir, "Storage", "Protogen2ndScreen", "Settings.ini")).Contains("Enabled=on"), "the settings are saved");
        return Done();
    }

    private static void Fill(int[,] c, New.Part p, int by)
    {
        for (int x = (int)Math.Round(p.X * New.Grid); x < (int)Math.Round((p.X + p.W) * New.Grid); x++)
            for (int y = (int)Math.Round(p.Y * New.Grid); y < (int)Math.Round((p.Y + p.H) * New.Grid); y++) c[x, y] += by;
    }

    private static int Done() { Console.WriteLine((count - bad) + "/" + count + " checks passed"); return bad; }
    private static bool Clear(Window a, Window b) => a.Box.X + a.Box.W <= b.Box.X || b.Box.X + b.Box.W <= a.Box.X || a.Box.Y + a.Box.H <= b.Box.Y || b.Box.Y + b.Box.H <= a.Box.Y;
    private static List<System.Windows.Forms.Form> Layouts()
    {
        var l = new List<System.Windows.Forms.Form>(); int me = Environment.ProcessId;
        EnumWindows((h, x) => { GetWindowThreadProcessId(h, out int q); if (q == me && IsWindowVisible(h) && System.Windows.Forms.Control.FromHandle(h) is System.Windows.Forms.Form f && f.Text.Contains("layout")) l.Add(f); return true; }, IntPtr.Zero);
        return l;
    }
    private static int Rows() => Titles().Count(t => t.StartsWith("Protogen Systems - second screen") && !t.Contains("layout"));

    // ---- one entry in Alt+Tab (version 10)
    private sealed class Plain : System.Windows.Forms.Form
    {
        public bool Fills = true;
        public Plain(string name) { Text = name; FormBorderStyle = System.Windows.Forms.FormBorderStyle.None; StartPosition = System.Windows.Forms.FormStartPosition.Manual; Bounds = new System.Drawing.Rectangle(-20000, -20000, 200, 100); HandleCreated += (s, e) => New.TouchReady(this); }
        protected override bool ShowWithoutActivation => true;
        protected override System.Windows.Forms.CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle = New.Listed(cp.ExStyle, Fills); return cp; } }
    }

    /// <summary>What picking the row does, without taking the focus: windows that fill come up under it, a normal one stays where it is.</summary>
    private static void Raising()
    {
        Check(New.Listed(0x00040000, true) == 0x08000080 && New.Listed(0x00000080, false) == 0x08040000, "the styles");
        var made = new List<Plain>();
        var up = new ManualResetEvent(false);
        var t = new Thread(() =>
        {
            for (int i = 0; i < 3; i++) made.Add(new Plain("raise " + i) { Fills = i < 2 });
            foreach (var f in made) { f.Show(); SetWindowPos(f.Handle, (IntPtr)1, 0, 0, 0, 0, 0x0013); } // to the bottom
            up.Set();
            System.Windows.Forms.Application.Run();
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); up.WaitOne(5000);
        IntPtr h0 = made[0].Handle2(), h1 = made[1].Handle2(), h2 = made[2].Handle2(), row = IntPtr.Zero;
        foreach (var h in Order()) if (System.Windows.Forms.Control.FromHandle(h) is System.Windows.Forms.Form f && f.Text == "Protogen Systems - second screen") row = h;
        typeof(New).GetMethod("RaiseAll", (System.Reflection.BindingFlags)40).Invoke(null, new object[] { row });
        var o = Order();
        int r = o.IndexOf(row), a = o.IndexOf(h0), b = o.IndexOf(h1), c = o.IndexOf(h2);
        Check(r >= 0 && r < a && r < b, "picked: the windows are under the row " + r + " " + a + " " + b);
        Check(Math.Max(a, b) - r <= 2, "and right under it");
        Check(c > Math.Max(a, b), "a normal window isn't raised with them " + c);
        int before = Entries();
        made[0].Invoke(new Action(() => { made[0].Fills = false; made[0].FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable; New.Relist(made[0]); }));
        Check(Entries() == before + 1 && made[0].Visible, "made a normal window: it has its own entry");
        made[0].Invoke(new Action(() => { made[0].Fills = true; made[0].FormBorderStyle = System.Windows.Forms.FormBorderStyle.None; New.Relist(made[0]); }));
        Check(Entries() == before && made[0].Visible, "filling again: it has none");
        made[0].Invoke(new Action(() => { foreach (var f in made) f.Close(); System.Windows.Forms.Application.ExitThread(); }));
        t.Join(3000);
    }
    private static IntPtr Handle2(this System.Windows.Forms.Form f) => (IntPtr)f.Invoke(new Func<IntPtr>(() => f.Handle));
    private static List<IntPtr> Order() { var l = new List<IntPtr>(); EnumWindows((h, x) => { l.Add(h); return true; }, IntPtr.Zero); return l; }
    /// <summary>This process's windows that Alt+Tab lists.</summary>
    private static int Entries()
    {
        int n = 0, me = Environment.ProcessId;
        EnumWindows((h, x) => { GetWindowThreadProcessId(h, out int q); if (q == me && IsWindowVisible(h) && (GetWindowLong(h, -20) & 0x40000) != 0) n++; return true; }, IntPtr.Zero);
        return n;
    }
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    private static List<string> Titles()
    {
        var l = new List<string>(); int me = Environment.ProcessId;
        EnumWindows((h, x) =>
        {
            GetWindowThreadProcessId(h, out int p);
            if (p == me && IsWindowVisible(h)) { var b = new StringBuilder(200); GetWindowText(h, b, 200); if (b.Length > 0) l.Add(b.ToString()); }
            return true;
        }, IntPtr.Zero);
        return l;
    }
}
