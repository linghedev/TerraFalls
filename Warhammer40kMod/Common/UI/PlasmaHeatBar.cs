using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.UI;

public class PlasmaHeatBar : UIState
{
    private UIElement _area;

    public override void OnInitialize()
    {
        _area = new UIElement
        {
            HAlign = 0.5f,
            Top = StyleDimension.FromPixels(84f),
            Width = StyleDimension.FromPixels(188f),
            Height = StyleDimension.FromPixels(38f),
        };
        Append(_area);
    }

    private static bool ShouldShow(Player player, WarhammerPlayer modPlayer)
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.drawingPlayerChat)
            return false;
        if (player == null || !player.active || player.dead || player.ghost)
            return false;

        bool hotOrOverheated = modPlayer.PlasmaHeat > 0.1f || modPlayer.PlasmaOverheated;
        if (player.GetModPlayer<WalkerPilot>().Model != Order.None && !hotOrOverheated)
            return false;

        return player.HeldItem?.type == ModContent.ItemType<PlasmaGun>() || hotOrOverheated;
    }

    public override void Update(GameTime gameTime)
    {
        Player player = Main.LocalPlayer;
        if (player == null || !player.active)
            return;

        var modPlayer = player.GetModPlayer<WarhammerPlayer>();
        if (!ShouldShow(player, modPlayer))
            return;

        int uiW = (int)(Main.screenWidth / Main.UIScale);
        bool theatreActive = Crusade.World.Theatre != Front.None;
        float targetTop = theatreActive
            ? (uiW < 1410 ? 138f : 78f)
            : 84f;
        float targetWidth = uiW < 960 ? 168f : 188f;

        if (_area.Top.Pixels != targetTop || _area.Width.Pixels != targetWidth)
        {
            _area.Top.Set(targetTop, 0f);
            _area.Width.Set(targetWidth, 0f);
            Recalculate();
        }

        base.Update(gameTime);
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        Player player = Main.LocalPlayer;
        var modPlayer = player.GetModPlayer<WarhammerPlayer>();
        if (!ShouldShow(player, modPlayer))
            return;

        CalculatedStyle dims = _area.GetInnerDimensions();
        int x = TacticalChrome.Snap2(dims.X);
        int y = TacticalChrome.Snap2(dims.Y);
        int w = TacticalChrome.Snap2(dims.Width);
        int h = TacticalChrome.Snap2(dims.Height);

        bool overheated = modPlayer.PlasmaOverheated;
        float ratio = MathHelper.Clamp(modPlayer.PlasmaHeat / WarhammerPlayer.MaxPlasmaHeat, 0f, 1f);
        float displayRatio = ratio;
        int overheatTicks = 0;
        if (overheated)
        {
            int idx = player.FindBuffIndex(ModContent.BuffType<PlasmaOverheat>());
            overheatTicks = idx >= 0 ? player.buffTime[idx] : 0;
            displayRatio = MathHelper.Clamp(overheatTicks / 240f, 0f, 1f);
        }

        Color fillColor;
        Color accent;
        if (overheated)
        {
            float pulse = BattleEffects.Reduced ? 0f : 0.5f + 0.5f * MathF.Sin((float)Main.timeForVisualEffects * 0.25f);
            fillColor = Color.Lerp(TacticalChrome.AlertCrimson, TacticalChrome.EmberAmber, pulse * 0.45f);
            accent = TacticalChrome.AlertCrimson;
        }
        else if (ratio < 0.6f)
        {
            fillColor = Color.Lerp(new Color(45, 206, 252), TacticalChrome.EmberAmber, ratio / 0.6f);
            accent = TacticalChrome.StormCyan;
        }
        else if (ratio < 0.85f)
        {
            fillColor = Color.Lerp(TacticalChrome.EmberAmber, new Color(248, 86, 44), (ratio - 0.6f) / 0.25f);
            accent = TacticalChrome.EmberAmber;
        }
        else
        {
            float pulse = BattleEffects.Reduced ? 0f : 0.5f + 0.5f * MathF.Sin((float)Main.timeForVisualEffects * 0.3f);
            fillColor = Color.Lerp(TacticalChrome.AlertCrimson, Color.White, pulse * 0.35f);
            accent = TacticalChrome.AlertCrimson;
        }

        TacticalChrome.ChamferedFrame(spriteBatch, new Rectangle(x, y, w, h), accent, 1f);

        int innerX = x + 8;
        int innerW = w - 16;

        // Top row: plasma coil micro-glyph + label + value/countdown
        TacticalChrome.DrawPlasmaGlyph(spriteBatch, innerX, y + 7, accent, 1f);

        string label;
        string rightText;
        Color textColor;
        if (overheated)
        {
            float sec = overheatTicks / 60f;
            label = TacticalChrome.SafeText("TacticalHud.PlasmaOverheat", "过热熔毁 {0}s", "OVERHEAT {0}s", sec.ToString("0.0"));
            rightText = string.Empty;
            textColor = TacticalChrome.AlertCrimson;
        }
        else
        {
            int pct = (int)MathF.Round(ratio * 100f);
            label = TacticalChrome.SafeText("UI.PlasmaHeat", "等离子热量", "Plasma Heat");
            rightText = $"{pct}%";
            textColor = ratio >= 0.85f ? TacticalChrome.AlertCrimson
                : ratio >= 0.6f ? TacticalChrome.EmberAmber
                : TacticalChrome.GoldText;
        }

        int rightW = string.IsNullOrEmpty(rightText) ? 0 : 40;
        TacticalChrome.FittedText(
            spriteBatch,
            label,
            new Vector2(innerX + 12, y + 11f),
            textColor,
            innerW - 12 - rightW,
            14f,
            0.70f,
            0.50f);

        if (!string.IsNullOrEmpty(rightText))
        {
            TacticalChrome.FittedText(
                spriteBatch,
                rightText,
                new Vector2(innerX + innerW, y + 11f),
                textColor,
                rightW,
                14f,
                0.70f,
                0.50f,
                1f);
        }

        // Bottom row: mechanical heat gauge with 60% caution & 85% meltdown threshold ticks
        ReadOnlySpan<float> ticks = overheated ? ReadOnlySpan<float>.Empty : stackalloc float[] { 0.60f, 0.85f };
        TacticalChrome.GaugeBar(spriteBatch, new Rectangle(innerX, y + 20, innerW, 10), displayRatio, fillColor, 1f, ticks);

        base.DrawSelf(spriteBatch);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        Player player = Main.LocalPlayer;
        if (player == null || !player.active)
            return;

        var modPlayer = player.GetModPlayer<WarhammerPlayer>();
        if (!ShouldShow(player, modPlayer))
            return;

        base.Draw(spriteBatch);
    }
}
