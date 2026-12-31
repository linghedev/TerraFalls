using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>One native artwork in the item, on the ground and in the hands of a player.</summary>
internal static partial class ArmorySprites
{
    private const string Root = "Warhammer40kMod/Assets/Arsenal/";
    private static readonly Asset<Texture2D>[] Weapons = new Asset<Texture2D>[110];
    private static readonly Asset<Texture2D>[] Pieces = new Asset<Texture2D>[102];
    private static Asset<Texture2D> plates;
    internal static string WeaponPath(int id) => $"{Root}Items/W{id:000}";
    internal static string PiecePath(int id, int slot) => $"{Root}Pieces/A{id:00}_{slot}";

    private static Asset<Texture2D> Request(string path) =>
        ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);

    private static Texture2D Image(int id) => (Weapons[id] ??= Request(WeaponPath(id))).Value;
    internal static Texture2D LoadedWear => plates?.Value;
    internal static Texture2D Wear => (plates ??= Request(Root + "Regalia")).Value;

    private static readonly Asset<Texture2D>[] Backing = new Asset<Texture2D>[3];

    internal static Texture2D BaseArt(int slot)
    {
        string file = slot switch { 0 => "Helmet_Head", 1 => "Breastplate_Body", _ => "Greaves_Legs" };
        return (Backing[slot] ??= Request("Warhammer40kMod/Content/Items/Armor/Astartes" + file)).Value;
    }

    internal static void Clear()
    {
        Array.Clear(Weapons);
        Array.Clear(Pieces);
        Array.Clear(Backing);
        plates = null;
    }

    internal static void Icon(SpriteBatch batch, int id, Vector2 center, Color color, float angle, float scale)
    {
        if (Main.dedServ) return;
        var tex = Image(id);
        batch.Draw(tex, center, null, color, angle, tex.Size() * .5f, scale, SpriteEffects.None, 0f);
    }

    internal static void Piece(SpriteBatch batch, int id, int slot, Vector2 center, Color color, float angle, float scale)
    {
        if (Main.dedServ) return;
        var tex = (Pieces[id * 3 + slot] ??= Request(PiecePath(id, slot))).Value;
        batch.Draw(tex, center, null, color, angle, tex.Size() * .5f, scale, SpriteEffects.None, 0f);
    }

    // The source graphic always points right. Left-facing rotations are already pi radians
    // apart, so only the vertical axis and its corresponding origin need to be mirrored.
    private static DrawData Place(int id, Vector2 at, float angle, bool mirror, Color tint,
        float scale, Vector2 pivot)
    {
        Texture2D tex = Image(id);
        if (mirror) pivot.Y = tex.Height - pivot.Y;
        return new DrawData(tex, ArsenalFx.Snap2(at) - Main.screenPosition, null, tint, angle, pivot,
            scale, mirror ? SpriteEffects.FlipVertically : SpriteEffects.None, 0);
    }

    internal static void InHand(List<DrawData> cache, int id, Vector2 grip, float angle, bool mirror,
        Color light, float scale = 1f, float pulse = 0f)
    {
        if (Main.dedServ) return;
        var m = Anchors[id];
        Color tint = Color.Lerp(light, Color.White, MathHelper.Clamp(pulse, 0f, 1f) * .22f * BattleEffects.Flash);
        cache.Add(Place(id, grip, angle, mirror, tint, scale, new Vector2(m.GripX, m.GripY)));
    }

    internal static void AtCenter(List<DrawData> cache, int id, Vector2 center, float angle, bool mirror,
        Color tint, float scale)
    {
        if (!Main.dedServ)
            cache.Add(Place(id, center, angle, mirror, tint, scale, Image(id).Size() * .5f));
    }

    internal static void AtMuzzle(List<DrawData> cache, int id, Vector2 muzzle, float angle, bool mirror,
        Color color, float length)
    {
        if (Main.dedServ) return;
        var m = Anchors[id];
        float k = MathHelper.Clamp(length / MathF.Max(1f, m.TipX - m.GripX), .6f, 1.2f);
        cache.Add(Place(id, muzzle, angle, mirror, color, k, new Vector2(m.TipX, m.TipY)));
    }

    internal static void Strike(int id, Vector2 at, float angle, bool mirror, Color tint,
        float scale, bool center = false)
    {
        if (Main.dedServ) return;
        var m = Anchors[id];
        var pivot = center ? Image(id).Size() * .5f : new Vector2(m.GripX, m.GripY);
        var data = Place(id, at, angle, mirror, tint, scale, pivot);
        Main.EntitySpriteDraw(data);
    }
}

