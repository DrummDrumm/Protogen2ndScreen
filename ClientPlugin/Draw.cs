using System;
using VRage.Game;
using VRage.Game.Definitions;
using VRage.Utils;
using VRageMath;
using VRageRender;

namespace Protogen2ndScreen;

/// <summary>Boxes and text on the game's screen, in its pixels.</summary>
internal static class Draw
{
    private static readonly string Font = MyFontEnum.White;
    private static float lineH;

    public static void Rect(float x, float y, float w, float h, Color c)
    {
        if (w <= 0 || h <= 0) return;
        var r = new RectangleF(x, y, w, h);
        MyRenderProxy.DrawSprite("Textures\\GUI\\Blank.dds", ref r, null, Premul(c), 0, true, false);
    }

    public static void Outline(float x, float y, float w, float h, float t, Color c)
    {
        Rect(x, y, w, t, c); Rect(x, y + h - t, w, t, c); Rect(x, y, t, h, c); Rect(x + w - t, y, t, h, c);
    }

    /// <summary>A line px high, its middle or left end at x; cut to fit a width when given one.</summary>
    public static void Text(string text, float x, float y, float px, Color c, bool centre, float width = 0)
    {
        if (lineH <= 0) lineH = Math.Max(1, MyFontDefinition.MeasureStringRaw(Font, "Ag", 1f).Y);
        float scale = px / lineH, w = Width(text, scale);
        if (width > 0)
            while (w > width && text.Length > 1) { text = text.TrimEnd('.'); text = text.Substring(0, text.Length - 1) + "..."; w = Width(text, scale); if (text.Length <= 4) break; }
        var at = new Vector2((float)Math.Round(centre ? x - w / 2 : x), (float)Math.Round(y));
        MyRenderProxy.DrawString((int)MyStringHash.GetOrCompute(Font), at, Premul(c), text, scale, float.PositiveInfinity, true);
    }

    private static float Width(string text, float scale) => MyFontDefinition.MeasureStringRaw(Font, text, scale).X;

    private static Color Premul(Color c) => new Color(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, c.A);
}
