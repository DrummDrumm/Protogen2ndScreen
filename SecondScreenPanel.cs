#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;

/// <summary>
/// Adds a panel to the Protogen Systems second screen from any Space Engineers client plugin. Copy this one file; there
/// is nothing to reference and nothing to ask for. Free to use, change and share, without credit.
///
///     // in Init
///     SecondScreenPanel.Add("My Panel", () => MySession.Static != null, (g, w, h) =>
///         g.DrawString("Hello", SystemFonts.DefaultFont, Brushes.White, 10, 10));
///     // in Dispose
///     SecondScreenPanel.Remove("My Panel");
///
/// The panel gets its own window, a button in the second screen's row, a place in the layout editor and a choice of
/// monitor. It shows while a Protogen plugin with the second screen (version 5 or later) is loaded and running, and there
/// is a monitor besides the game's. Without one nothing happens.
/// </summary>
internal static class SecondScreenPanel
{
    private const string Key = "Protogen.SecondScreen.Panels.1";

    /// <param name="name">Shown on its button; must be unique. Keep it: the player's layout is saved under it.</param>
    /// <param name="wanted">True while the panel should be there. Called often: keep it quick.</param>
    /// <param name="draw">Draws the panel into (graphics, width, height), already cleared to dark.</param>
    /// <param name="input">Optional: (0 down, 1 move, 2 up; x; y) from a mouse or finger.</param>
    /// <param name="fps">How often it is drawn, 1-20. A slow draw is called less often.</param>
    /// <remarks>Everything is called on the game thread, so reading game state is safe.</remarks>
    public static void Add(string name, Func<bool> wanted, Action<Graphics, int, int> draw, Action<int, int, int> input = null, int fps = 4)
    {
        List<object[]> list;
        lock (typeof(AppDomain))
        {
            list = AppDomain.CurrentDomain.GetData(Key) as List<object[]>;
            if (list == null) AppDomain.CurrentDomain.SetData(Key, list = new List<object[]>());
        }
        lock (list)
        {
            list.RemoveAll(e => e[0] as string == name);
            list.Add(new object[] { name, wanted, draw, input, fps });
        }
    }

    public static void Remove(string name)
    {
        if (AppDomain.CurrentDomain.GetData(Key) is List<object[]> list) lock (list) list.RemoveAll(e => e[0] as string == name);
    }
}
#endif
