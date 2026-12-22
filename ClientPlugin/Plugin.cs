using System;
using System.Linq;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.Plugins;
using VRage.Utils;

namespace Protogen2ndScreen;

/// <summary>
/// Protogen Systems 2nd Screen: runs the second screens the Protogen plugins share. It has no window of its own; it lays
/// the others' windows out on every monitor but the game's, keeps the rows of buttons, hosts the panels other plugins add,
/// and has one settings window for all of it. Everything is on this PC.
/// </summary>
// ReSharper disable once UnusedType.Global
public class Plugin : IPlugin
{
    public const string Id = "Protogen2ndScreen";

    public void Init(object gameInstance)
    {
        try { Manager.Load(); } catch (Exception e) { Log.Write("couldn't join the second screen: " + e.Message); }
    }

    public void Update()
    {
        try { Manager.Update(); } catch (Exception e) { Log.Throttled("update failed: " + e.Message); }
    }

    /// <summary>Pulsar's Config button.</summary>
    // ReSharper disable once UnusedMember.Global
    public void OpenConfigDialog() => SettingsScreen.Open();

    public void Dispose()
    {
        try { Manager.Unload(); } catch { }
    }

    internal static class Log
    {
        private static DateTime next;
        public static void Write(string msg)
        {
            try { MyLog.Default?.WriteLineAndConsole(Id + ": " + msg); } catch { }
        }
        public static void Throttled(string msg)
        {
            if (DateTime.UtcNow < next) return;
            next = DateTime.UtcNow.AddSeconds(10);
            Write(msg);
        }
    }
}

/// <summary>The /screens chat commands.</summary>
[MySessionComponentDescriptor(MyUpdateOrder.NoUpdate)]
public class ScreensSession : MySessionComponentBase
{
    private const string Prefix = "/screens";

    public override void BeforeStart() => MyAPIUtilities.Static.MessageEntered += OnMessage;

    protected override void UnloadData()
    {
        MyAPIUtilities.Static.MessageEntered -= OnMessage;
        try { Manager.WorldLeft(); } catch { }
        base.UnloadData();
    }

    private static void OnMessage(string message, ref bool sendToOthers)
    {
        var p = (message ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length == 0 || !p[0].Equals(Prefix, StringComparison.OrdinalIgnoreCase)) return;
        sendToOthers = false;
        try { Say(Run(p.Length > 1 ? p[1].ToLowerInvariant() : "", string.Join(" ", p.Skip(2)))); }
        catch (Exception e) { Say("That didn't work: " + e.Message); Plugin.Log.Write("command failed: " + e); }
    }

    private static string Run(string a, string rest)
    {
        switch (a)
        {
            case "": case "settings": SettingsScreen.Open(); return null;
            case "on": case "off": Manager.SetEnabled(a == "on"); return "Second screen manager: " + a + ".";
            case "edit": return Manager.Edit();
            case "reset": SecondScreenHub.ResetLayout(); return "Every window is back in its automatic place.";
            case "show": case "hide": return Manager.ShowWindow(rest, a == "show");
            case "next":
                var w = Manager.Find(rest, out string why);
                return w == null ? why : Manager.Hub.MoveNext(w.Name) ? w.Name + " moved to the next monitor." : w.Name + " has no other monitor to go to, or its window is off.";
            case "list": return Manager.List();
            default: return "/screens opens the settings. /screens list | show <window> | hide <window> | next <window> | edit | reset | on | off";
        }
    }

    private static void Say(string text)
    {
        if (!string.IsNullOrEmpty(text)) MyAPIGateway.Utilities?.ShowMessage("2nd Screen", text);
    }
}
