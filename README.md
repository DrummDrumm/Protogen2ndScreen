# Protogen Systems 2nd Screen

A Pulsar client plugin for Space Engineers that runs the second screens the Protogen Systems plugins share. It lays their
windows out on your other monitors, keeps a row of buttons at the top of each, and has one settings window for all of them.

It draws nothing itself. It needs a monitor besides the one the game is on, and at least one plugin with a window:
3D Star Map, Damage Control, Docking Solutions, Virtual Displays or the Route Planner, or any plugin that adds a panel.
Everything is on your own PC.

The other plugins don't need it. Without it, the first one with a window on lays out the screen, and each has its own
2nd Screen tab. With it, one plugin always does that, and panels from other plugins work with no other Protogen plugin loaded.

Status: 0.1.0, tested in game with mouse and chat commands on three monitors. Touch, and unplugging a monitor while playing, are not tested yet.

## Settings

`/screens` in game, or Pulsar's Config button.

- **Run the second screen:** off, the plugins do it among themselves.
- **Monitor for Auto:** where the windows whose own Monitor is Auto stand. The game's monitor is never used, so it isn't listed.
- **Windows:** every window, each with a key that switches it on or off. Click a name for its settings: monitor, fill, hide
  until needed. They are saved by the window's own plugin, so they show there too.
- **Preview:** each monitor as laid out. Drag a window to move it, an edge or corner to size it, the wheel to scale it,
  right-click for its automatic place. Windows stand on a grid, and those left on automatic are sized to fit the monitor and
  what they show. **Edit on 2nd screen** does the same on the monitor itself, also by touch; **Displays** there switches
  windows on and off.
- **Switching screens:** with more than one monitor to use, each window has a strip above it: the arrows send it to the
  previous or next monitor, the cross hides it.

When the first window in the list has **Fill its place** off, this plugin steps back and that window's own plugin runs the screen.

## Chat commands

`/screens` opens the settings. `/screens list`, `show <window>`, `hide <window>`, `next <window>` (to the next monitor),
`edit` (again to end it), `reset` (the layout), `on`, `off`. The start of a window's name is enough: `/screens hide route`.

## Adding a panel from your own plugin

Copy [SecondScreenPanel.cs](SecondScreenPanel.cs) into it. There is nothing to reference and nothing to ask for:

```csharp
// in Init
SecondScreenPanel.Add("My Panel", () => MySession.Static != null, (g, w, h) =>
    g.DrawString("Hello", SystemFonts.DefaultFont, Brushes.White, 10, 10));
// in Dispose
SecondScreenPanel.Remove("My Panel");
```

The panel gets a window, a button, a place in the layout, a choice of monitor, and touch.

## Files

In the game's user data folder (normally `%AppData%\SpaceEngineers`), under `Storage`:
- `Protogen2ndScreen\Settings.ini`: this plugin's two settings.
- `Protogen\SecondScreenLayout.txt`: windows placed by hand, shared by all the plugins.
- `Protogen\SecondScreenPanels.txt`: the panels' settings.

## Build

`.\Deploy-LocalDev.ps1` builds net10.0 and copies it to Pulsar's `Local\Protogen2ndScreen` folder; close the game first.
Then select **Protogen Systems 2nd Screen** in Pulsar. It also builds for net48.

`dotnet run --project Tests` runs the checks outside the game. With a second monitor it opens test windows there for about half a minute.

`ClientPlugin\SecondScreenHub.cs` is the hub every Protogen plugin carries (version 7); its class comment is the contract between them.

## Discord

Help, bugs and requests: https://discord.gg/7385kKGj8T

## Disclaimer

Protogen Systems is an unofficial fan project. I made these plugins for my own personal use on the Sigma Draconis
Expanse 2 server; they are free, and anyone is welcome to use and enjoy them. The name is a nod to *The Expanse*.
This project is not affiliated with, endorsed by or sponsored by the creators or rights holders of *The Expanse*,
Keen Software House (Space Engineers), or the Sigma Draconis server. All trademarks belong to their respective owners.
