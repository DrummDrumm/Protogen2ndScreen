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

    private static int Main()
    {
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
            Check(vd.At == mons[1].Device && map.At == mons[0].Device && Rows() == 2, "it stands there, with a row on each");
            Check(Manager.Hub.MoveNext("Virtual Displays"), "and back"); Run(1.5);
            Check(vd.At == mons[0].Device && Rows() == 1, "the empty monitor's row is gone");
        }
        Check(Manager.Edit().StartsWith("Editing"), "the editor opens"); Run(0.8);
        Check(Titles().Count(t => t.Contains("layout")) == 1, "over the monitor in use");
        Manager.Hub.EndEditAny(); Run(0.8);
        Check(Titles().All(t => !t.Contains("layout")), "and closes");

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

    private static int Done() { Console.WriteLine((count - bad) + "/" + count + " checks passed"); return bad; }
    private static bool Clear(Window a, Window b) => a.Box.X + a.Box.W <= b.Box.X || b.Box.X + b.Box.W <= a.Box.X || a.Box.Y + a.Box.H <= b.Box.Y || b.Box.Y + b.Box.H <= a.Box.Y;
    private static int Rows() => Titles().Count(t => t.StartsWith("Protogen Systems - second screen") && !t.Contains("layout"));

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
