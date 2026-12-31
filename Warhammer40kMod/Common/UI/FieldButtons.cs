using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.UI;

/// <summary>
/// Chunky 2px-grid dark-gold and cold-iron gothic UI primitives shared by FieldPage screens.
/// </summary>
internal static class GothicChrome
{
    internal static readonly Color Ink = new(10, 11, 16);
    internal static readonly Color IronDeep = new(20, 23, 32);
    internal static readonly Color IronMid = new(33, 38, 50);
    internal static readonly Color IronBevel = new(58, 66, 82);
    internal static readonly Color GoldShadow = new(90, 63, 22);
    internal static readonly Color GoldMid = new(166, 124, 46);
    internal static readonly Color GoldBright = new(230, 190, 96);
    internal static readonly Color GoldText = new(246, 218, 138);
    internal static readonly Color Parchment = new(234, 228, 214);
    internal static readonly Color MutedSteel = new(164, 174, 192);
    internal static readonly Color ActiveMint = new(156, 238, 172);
    internal static readonly Color DisabledFace = new(28, 31, 40);
    internal static readonly Color DisabledText = new(132, 138, 152);

    internal static void Rect(SpriteBatch b, Rectangle r, Color c) => PanelInk.Fill(b, r, c);

    internal static void PanelFrame(SpriteBatch b, Rectangle r)
    {
        if (r.Width < 16 || r.Height < 16) return;

        // 2px solid dark ink outline
        Rect(b, r, Ink * 0.96f);

        // 2px metallic dark-gold outer rim (3-tier shading: bright top-left, mid body, deep shadow bottom-right)
        var rim = r;
        rim.Inflate(-2, -2);
        Rect(b, rim, GoldShadow);
        Rect(b, new Rectangle(rim.X, rim.Y, rim.Width, 2), GoldMid);
        Rect(b, new Rectangle(rim.X, rim.Y, 2, rim.Height), GoldMid);
        if (rim.Width > 20)
            Rect(b, new Rectangle(rim.X + 8, rim.Y, rim.Width - 16, 2), GoldBright * 0.78f);

        // 2px recessed dark ink groove
        var groove = rim;
        groove.Inflate(-2, -2);
        Rect(b, groove, Ink);

        // Cold-iron plate body
        var plate = groove;
        plate.Inflate(-2, -2);
        Rect(b, plate, IronDeep * 0.96f);
        Rect(b, new Rectangle(plate.X, plate.Y, plate.Width, 2), IronBevel * 0.55f);
        Rect(b, new Rectangle(plate.X, plate.Y, 2, plate.Height), IronBevel * 0.35f);
        Rect(b, new Rectangle(plate.X, plate.Bottom - 2, plate.Width, 2), Ink * 0.7f);

        // Gothic stepped corner brackets (2x2 pixel grid) + gold corner rivets
        DrawCornerBracket(b, r.X, r.Y, 1, 1);
        DrawCornerBracket(b, r.Right - 2, r.Y, -1, 1);
        DrawCornerBracket(b, r.X, r.Bottom - 2, 1, -1);
        DrawCornerBracket(b, r.Right - 2, r.Bottom - 2, -1, -1);

        // Small centered gothic diamond crest along the top border
        int cx = (r.X + r.Width / 2) & ~1;
        Rect(b, new Rectangle(cx - 10, r.Y, 20, 4), Ink);
        Rect(b, new Rectangle(cx - 8, r.Y + 2, 16, 2), GoldMid);
        Rect(b, new Rectangle(cx - 4, r.Y, 8, 6), GoldMid);
        Rect(b, new Rectangle(cx - 2, r.Y + 2, 4, 2), GoldBright);
    }

    private static void DrawCornerBracket(SpriteBatch b, int x, int y, int dx, int dy)
    {
        void Px(int ox, int oy, Color c) =>
            Rect(b, new Rectangle(x + ox * dx * 2, y + oy * dy * 2, 2, 2), c);

        // 4-step gothic L-cap in dark gold with bright inner glint
        Px(0, 0, Ink);
        Px(1, 0, GoldBright); Px(2, 0, GoldBright); Px(3, 0, GoldMid); Px(4, 0, GoldShadow);
        Px(0, 1, GoldBright); Px(0, 2, GoldBright); Px(0, 3, GoldMid); Px(0, 4, GoldShadow);
        Px(1, 1, GoldMid);
        Px(2, 2, Ink);
        Px(3, 3, GoldShadow);
    }

    internal static void PlateRule(SpriteBatch b, int x, int y, int width)
    {
        if (width < 8) return;
        Rect(b, new Rectangle(x, y, width, 2), Ink);
        Rect(b, new Rectangle(x + 2, y + 2, width - 4, 2), GoldShadow * 0.9f);
        if (width > 36)
            Rect(b, new Rectangle(x + width / 4, y + 2, width / 2, 2), GoldMid * 0.85f);
    }

    internal static void RecessedTray(SpriteBatch b, Rectangle r)
    {
        if (r.Width < 8 || r.Height < 8) return;
        Rect(b, r, Ink);
        var inner = r;
        inner.Inflate(-2, -2);
        Rect(b, inner, new Color(15, 18, 26, 245));
        Rect(b, new Rectangle(inner.X, inner.Y, inner.Width, 2), Ink * 0.8f);
        Rect(b, new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), GoldShadow * 0.45f);
    }

    internal static void ButtonPlate(SpriteBatch b, Rectangle r, Color fill, bool hover, bool selected, bool featured, bool disabled)
    {
        if (r.Width < 8 || r.Height < 8) return;

        // Outer 2px solid ink outline
        Rect(b, r, Ink);
        var inner = r;
        inner.Inflate(-2, -2);

        if (disabled)
        {
            Color face = hover ? Color.Lerp(DisabledFace, IronMid, 0.35f) : DisabledFace;
            Rect(b, inner, face);
            Rect(b, new Rectangle(inner.X, inner.Y, inner.Width, 2), IronBevel * 0.35f);
            Rect(b, new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), Ink * 0.7f);
            return;
        }

        if (featured || selected)
        {
            Color trimTop = featured ? GoldBright : ActiveMint;
            Color trimBody = featured ? GoldMid : new Color(68, 152, 132);
            Color trimBot = featured ? GoldShadow : new Color(28, 72, 66);

            // 2px metallic trim
            Rect(b, inner, trimBot);
            Rect(b, new Rectangle(inner.X, inner.Y, inner.Width, 2), trimTop);
            Rect(b, new Rectangle(inner.X, inner.Y, 2, inner.Height), trimBody);

            var core = inner;
            core.Inflate(-2, -2);
            Color coreFace = featured
                ? Color.Lerp(fill, GoldMid, hover ? 0.32f : 0.14f)
                : Color.Lerp(new Color(34, 88, 86), GoldMid, hover ? 0.2f : 0.06f);
            Rect(b, core, coreFace);
            Rect(b, new Rectangle(core.X, core.Y, core.Width, 2), Color.Lerp(coreFace, trimTop, 0.35f));
            Rect(b, new Rectangle(core.X, core.Bottom - 2, core.Width, 2), Color.Lerp(coreFace, Ink, 0.45f));

            // 2x2 gothic rivets inside corners on featured banners
            if (featured && core.Width >= 40 && core.Height >= 16)
            {
                Rect(b, new Rectangle(core.X + 4, core.Y + 4, 2, 2), GoldBright);
                Rect(b, new Rectangle(core.Right - 6, core.Y + 4, 2, 2), GoldBright);
                Rect(b, new Rectangle(core.X + 4, core.Bottom - 6, 2, 2), GoldShadow);
                Rect(b, new Rectangle(core.Right - 6, core.Bottom - 6, 2, 2), GoldShadow);
            }
            return;
        }

        // Standard 3-tier cold-iron / faction metallic plate
        Color plateFace = hover ? Color.Lerp(fill, GoldBright, 0.17f) : fill;
        Color hi = Color.Lerp(plateFace, hover ? GoldBright : Color.White, hover ? 0.38f : 0.20f);
        Color side = Color.Lerp(plateFace, Color.White, 0.10f);
        Color lo = Color.Lerp(plateFace, Ink, 0.52f);

        Rect(b, inner, plateFace);
        Rect(b, new Rectangle(inner.X, inner.Y, inner.Width, 2), hi);
        Rect(b, new Rectangle(inner.X, inner.Y + 2, 2, Math.Max(0, inner.Height - 4)), side);
        Rect(b, new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), lo);
        Rect(b, new Rectangle(inner.Right - 2, inner.Y + 2, 2, Math.Max(0, inner.Height - 2)), lo);

        if (hover)
        {
            // Dark-gold hover bottom accent + corner glints
            Rect(b, new Rectangle(inner.X + 2, inner.Bottom - 2, Math.Max(0, inner.Width - 4), 2), GoldBright * 0.88f);
            Rect(b, new Rectangle(inner.X, inner.Y, 4, 2), GoldBright);
            Rect(b, new Rectangle(inner.Right - 4, inner.Y, 4, 2), GoldBright);
        }
    }

    /// <summary>
    /// Draws pixel-snapped centered text clamped to both available width and height to prevent clipping.
    /// </summary>
    internal static void CenteredText(SpriteBatch b, string label, Rectangle bounds, Color color,
        float maxScale = 0.85f, int padX = 12, int padY = 6)
    {
        if (string.IsNullOrEmpty(label) || bounds.Width <= 4 || bounds.Height <= 4) return;
        Vector2 size = FontAssets.MouseText.Value.MeasureString(label);
        float availW = Math.Max(8f, bounds.Width - padX);
        float availH = Math.Max(8f, bounds.Height - padY);
        float scale = Math.Min(maxScale, Math.Min(availW / Math.Max(1f, size.X), availH / Math.Max(1f, size.Y)));
        float cx = MathF.Round(bounds.X + bounds.Width * 0.5f);
        float cy = MathF.Round(bounds.Y + bounds.Height * 0.5f + Systems.Words.CenterOffset(label) * scale);
        Utils.DrawBorderString(b, label, new Vector2(cx, cy), color, scale, 0.5f, 0.5f);
    }
}

internal sealed class FieldButton : UIElement
{
    internal Func<string> Caption;
    internal Func<bool> Selected;
    internal Action Press;
    internal Color Fill;
    internal float FontScale;
    internal bool Featured;
    internal bool Disabled;

    internal FieldButton(int x, int y, int w, int h, Func<string> caption, Action press,
        Color color, float scale = .81f, Func<bool> selected = null, bool featured = false, bool disabled = false)
    {
        Caption = caption;
        Press = press;
        Fill = color;
        Selected = selected;
        FontScale = scale;
        Featured = featured;
        Disabled = disabled;
        Left.Set(x, 0);
        Top.Set(y, 0);
        Width.Set(w, 0);
        Height.Set(h, 0);
        SetPadding(0);
    }

    public override void LeftClick(UIMouseEvent evt)
    {
        base.LeftClick(evt);
        if (Press == null || Main.LocalPlayer.dead || Main.gameMenu) return;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = Disabled ? .32f : .53f });
        Press();
    }

    protected override void DrawSelf(SpriteBatch b)
    {
        if (Caption == null) return;
        Rectangle r = GetDimensions().ToRectangle();
        bool selected = !Disabled && Selected?.Invoke() == true;
        GothicChrome.ButtonPlate(b, r, Fill, IsMouseHovering, selected, Featured, Disabled);

        Color textColor = Disabled
            ? GothicChrome.DisabledText
            : Featured
                ? (IsMouseHovering ? Color.White : GothicChrome.GoldText)
                : selected
                    ? GothicChrome.ActiveMint
                    : IsMouseHovering
                        ? GothicChrome.GoldText
                        : GothicChrome.Parchment;

        int padX = Featured ? 18 : 10;
        int padY = Featured ? 8 : 6;
        GothicChrome.CenteredText(b, Caption(), r, textColor, FontScale, padX, padY);
    }
}

internal abstract class FieldPage : UIState
{
    // Draw panels above loot labels and passive chat. Active chat and the mouse
    // cursor must remain usable, even when other mods insert extra HUD layers.
    internal static int OverlayIndex(System.Collections.Generic.List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Cursor");
        int at = cursor < 0 ? layers.Count : cursor;
        if (Main.drawingPlayerChat)
        {
            int chat = layers.FindIndex(layer => layer.Name == "Vanilla: Player Chat");
            if (chat >= 0) at = Math.Min(at, chat);
        }
        return at;
    }

    protected readonly UIElement Body = new();
    protected static readonly Color Teal = new(32, 64, 78);
    protected static readonly Color Purple = new(62, 46, 86);
    protected static readonly Color Enemy = new(96, 36, 44);
    protected static readonly Color Slate = new(40, 47, 62);
    protected static readonly Color Brass = new(104, 72, 30);
    protected static readonly Color Gilded = new(118, 84, 30);
    protected static readonly Color Iron = new(34, 40, 52);
    protected abstract void Paint(SpriteBatch b, Rectangle r);

    protected void Create(int width, int height, bool centered)
    {
        Body.SetPadding(0);
        Body.HAlign = centered ? .5f : 0;
        Body.VAlign = .5f;
        Body.Left.Set(centered ? 0 : 12, 0);
        Body.Width.Set(width, 0);
        Body.Height.Set(height, 0);
        Append(Body);
    }

    protected void Button(int x, int y, int w, int h, Func<string> label, Action press, Color color,
        float scale = .81f, Func<bool> selected = null, bool featured = false, bool disabled = false)
        => Body.Append(new FieldButton(x, y, w, h, label, press, color, scale, selected, featured, disabled));

    public override void Update(GameTime gameTime)
    {
        if (Body.ContainsPoint(Main.MouseScreen))
        {
            Main.LocalPlayer.mouseInterface = true;
            Terraria.GameInput.PlayerInput.LockVanillaMouseScroll("Warhammer40kMod: Field guide");
        }
        base.Update(gameTime);
    }

    protected override void DrawSelf(SpriteBatch sb)
    {
        var r = Body.GetDimensions().ToRectangle();
        GothicChrome.PanelFrame(sb, r);
        Paint(sb, r);
    }
}
