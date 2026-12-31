using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// Animation is selected locally from the normal, synced attack state. The bestiary,
// overworld, clones and afterimages all use rects from the same eight-frame strip.
[Autoload(Side = ModSide.Client)]
public sealed class EncounterSprites : ModSystem
{
    internal const int Count = 8;
    internal const string Root = "Warhammer40kMod/Assets/Apparitions/";
    internal const string Cantor = Root + "VelvetCantor";
    internal const string Hive = Root + "Broodheart";
    internal const string Prism = Root + "Refraction";
    private static Asset<Texture2D> cantorLight, hiveLight, prismLight;

    public override void Unload() => cantorLight = hiveLight = prismLight = null;

    private static Texture2D Mask(NPC npc)
    {
        const AssetRequestMode mode = AssetRequestMode.ImmediateLoad;
        if (npc.ModNPC is VelvetCantorNpc)
            return (cantorLight ??= ModContent.Request<Texture2D>(Cantor + "_Light", mode)).Value;
        if (npc.ModNPC is BroodheartMatriarch)
            return (hiveLight ??= ModContent.Request<Texture2D>(Hive + "_Light", mode)).Value;
        return (prismLight ??= ModContent.Request<Texture2D>(Prism + "_Light", mode)).Value;
    }

    internal static int Breathe(int interval) =>
        (int)((Main.GameUpdateCount / (uint)interval) & 1);

    internal static void Set(NPC npc, int frameHeight, int pose)
    {
        npc.frame.Y = frameHeight * (npc.IsABestiaryIconDummy ? Breathe(22) : pose);
    }

    // All glow pixels come from the painted optics, veins or crystal. The glow frame
    // has the same pivot as the body, including when a dash turns the character around.
    internal static void Draw(SpriteBatch sb, NPC npc, Vector2 at, int dir,
        Color tint, float alpha = 1f, float charge = 0f, Color? flare = null, bool echo = false,
        float? pitY = null)
    {
        if (Main.dedServ || alpha <= .002f) return;
        Texture2D texture = TextureAssets.Npc[npc.type].Value;
        int h = texture.Height / Count;
        Rectangle src = new(0, Math.Clamp(npc.frame.Y / h, 0, Count - 1) * h, texture.Width, h);
        Vector2 pivot = new(texture.Width / 2, h / 2);
        var flip = dir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 pos = new(2f * MathF.Round(at.X * .5f), 2f * MathF.Round(at.Y * .5f));
        if (pitY is float floor)
        {
            // Hide legs that have yet to emerge. Crop both layers at the same pixel row
            // without moving the centre or stretching the body.
            int rows = (int)MathF.Floor((pivot.Y + (floor - pos.Y) / npc.scale) * .5f);
            if (rows <= 0) return;
            src.Height = Math.Min(h, rows * 2);
        }
        sb.Draw(texture, pos, src, tint * alpha, 0f, pivot, npc.scale, flip, 0f);
        if (echo || npc.IsABestiaryIconDummy || charge <= 0) return;
        float power = MathHelper.Clamp(charge, 0f, 1f) * BattleEffects.Flash * alpha;
        if (power <= 0) return;
        Color light = (flare ?? Color.White) * power;
        // Premultiplied additive accents in the current Terraria batch, without a blend-state change.
        light.A = 0;
        sb.Draw(Mask(npc), pos, src, light, 0f, pivot, npc.scale, flip, 0f);
    }
}
