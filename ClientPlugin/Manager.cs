using System;
using System.Collections.Generic;
using System.Linq;

namespace Protogen2ndScreen;

/// <summary>
/// Leads the shared second screen (<see cref="SecondScreenHub"/>) for every window on it. It leads while a second screen is
/// on and there is a monitor for it; otherwise it steps back, and the plugins look after themselves as they do without it.
/// </summary>
internal static class Manager
{
    public const string Name = "2nd Screen";

    private static bool leading;    // cached: the hub asks while its list is being read
    private static string device = ""; // the monitor for the windows on Auto, as last laid out
    private static long next;

    public static readonly SecondScreenHub Hub = new SecondScreenHub(Name, SecondScreenHub.ManagerOrder, () => leading, () => false, _ => { },
        () => 30, (d, x, y, w, h) => { }, () => false, Get, Set);

    public static bool Leading => leading;

    public static void Load() => Hub.Load();

    public static void Unload()
    {
        leading = false;
        Hub.EndLead();
        Hub.Unload();
    }

    /// <summary>The world was closed: the rows and the editor go at once, not a few seconds later.</summary>
    public static void WorldLeft()
    {
        leading = false;
        Hub.EndEdit();
        Hub.EndLead();
    }

    private static object Get(string key)
    {
        switch (key)
        {
            case "On": return Config.Enabled;
            case "Monitor": return Config.Monitor;
            case "Device": return device;
            case "Side": return Side(Hub.All());
            default: return null;
        }
    }

    private static void Set(string key, object value)
    {
        if (key == "On" && value is bool on) SetEnabled(on);
        else if (key == "Monitor" && value is string d) { Config.Monitor = d; next = 0; }
    }

    public static void SetEnabled(bool on)
    {
        Config.Enabled = on;
        if (!on) Hub.EndEdit();
        next = 0;
    }

    /// <summary>Where the map puts the others: its own setting, if it is there.</summary>
    private static string Side(List<SecondScreenHub.Member> all)
    {
        foreach (var m in all) if (m.Read<string>("Side", null) is string s) return s;
        return "right";
    }

    /// <summary>Every frame: the hub's clicks and panels; every half second, the layout.</summary>
    public static void Update()
    {
        Hub.Tick();
        long now = DateTime.UtcNow.Ticks;
        if (now < next) return;
        next = now + TimeSpan.TicksPerSecond / 2;

        var on = Hub.Members();
        // the first window is set to a normal window the player moves: its own plugin leads, as it alone knows when to fill
        leading = Config.Enabled && on.Count > 0 && on[0].Read("Fill", true) && SecondScreenHub.Available;
        if (!leading || !Hub.Leads()) { Hub.EndLead(); return; }
        var mon = SecondScreenHub.Pick(Config.Monitor, on[0].Read("Monitor", ""), on[0].Read("Device", ""));
        if (mon == null) { Hub.EndLead(); return; }
        device = mon.Device;
        var b = mon.Bounds;
        Hub.Lead(device, b.X, b.Y, b.W, b.H, Side(on), false);
    }

    /// <summary>The next frame lays the screens out again.</summary>
    public static void Relayout() => next = 0;

    /// <summary>Starts the editor on the second screens, or ends it; returns what to tell the player.</summary>
    public static string Edit()
    {
        if (!SecondScreenHub.Available) return "The editor needs a second monitor: it would cover the game.";
        if (SecondScreenHub.EditingAny) { Hub.EndEditAny(); return "Editing the layout has ended."; }
        return Hub.StartEdit() ? "Editing the layout on the second screen: Done (top right), or the same again, ends it." : "No second screen is on to edit.";
    }

    /// <summary>A window by its name or the start of it; null, and why, when there isn't exactly one.</summary>
    public static SecondScreenHub.Member Find(string name, out string why)
    {
        why = null;
        name = (name ?? "").Trim();
        if (name.Length == 0) { why = "Which window? " + List(); return null; }
        var all = Hub.All();
        var hit = all.FindAll(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (hit.Count == 0) hit = all.FindAll(m => m.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
        if (hit.Count == 1) return hit[0];
        why = hit.Count == 0 ? "No window called " + name + ". " + List() : "Which one? " + string.Join(", ", hit.Select(m => m.Name));
        return null;
    }

    public static string ShowWindow(string name, bool show)
    {
        var m = Find(name, out string why);
        if (m == null) return why;
        if (!m.Wanted) return m.Name + " is off, or has nothing to show here.";
        m.SetShown(show);
        Relayout();
        return m.Name + (show ? ": shown." : ": hidden.");
    }

    public static string State(SecondScreenHub.Member m) =>
        !m.Read("On", m.Wanted) ? "off" : !m.Wanted ? "waiting" : m.Shown ? "shown" : m.Read("Auto", false) ? "comes up by itself" : "hidden";

    public static string List()
    {
        var all = Hub.All();
        return all.Count == 0 ? "No plugin with a second-screen window is loaded." : string.Join(", ", all.Select(m => m.Name + " (" + State(m) + ")"));
    }
}
