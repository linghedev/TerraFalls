using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum BrassPhase : byte
{
    Idle = 0,
    Intro = 1,
    Phase1Duel = 2,
    Phase2Shatter = 3,
    Phase3SkyEngine = 4,
    Phase4FinalStand = 5,
    Defeat = 6,
    Restoring = 7
}

internal enum BrassMove : byte
{
    Prowl = 0,
    CrossSlash = 1,
    ClashLunge = 2,
    AnvilDrop = 3,
    ChainBarrage = 4,
    GoldenCleaverSweep = 5,
    SkySyncCut = 6,
    ExecutionerVolley = 7
}

internal enum BrassPacketOp : byte
{
    Snapshot = 0,
    ClashFx = 1,
    GunlineBroadsideFx = 2,
    SkySwordFx = 3,
    PhaseTransitionFx = 4,
    FocusState = 5,
    AnnihilationDetonate = 6,
    VictorySalute = 7
}

internal struct BrassBattleState
{
    public BrassPhase Phase;
    public int PhaseTick;
    public int Age;
    public Vector2 Center;
    public int BossIndex;
    public ushort Serial;
    public int AwayTicks;
    public float Fade;

    // Phase II+: Virtual battlefield fissures, Refuge Wards, and Slag Tide hazard
    public float FissureSplit;       // 0..1 visual opening of battlefield cracks
    public float RefugeLeftX;        // World X of left Steel-Gold Refuge Ward
    public float RefugeRightX;       // World X of right Steel-Gold Refuge Ward
    public int SlagTideTick;         // 0 = idle, 1..150 = warning, 151..210 = active eruption

    // Phase III+: Towering Sky Engine pose & Giant Sky-Sword choreography
    public float SkyEngineRise;      // 0..1 silhouette emergence behind the Murdered Sun
    public float SkySwordTargetX;    // World X of current sky-engine giant sword drop
    public int SkySwordTick;         // 0 = idle, 1..110 = raising/telegraph, 111..135 = cleave, 136..220 = recover
    public int SkyRecoilTicks;       // Visual flinch on distant sky engine when cracked or bombarded

    // Phase IV: Real Annihilation Timer & Visible Allied Gunline Reinforcement
    public int AnnihilationTicks;
    public int AnnihilationMaxTicks;
    public float GunlineDeploy;      // 0..1 flanking troop & artillery deployment animation
    public float GunlineCharge;      // 0..100 interactive broadside charge
    public int GunlineSalvoTick;     // Visual flash timer for regular tracer fire
    public int BroadsideFlashTick;   // Visual flash timer for Full Broadside
    public int GuardBrokenTicks;     // Phase IV armor-shatter window after Full Broadside

    // Shared Boss feedback for HUD & Sky
    public int GoldenSignTicks;      // >0 when boss is telegraphing a deflectable/parryable strike
    public int StaggerTicks;         // >0 when boss is Clash-Staggered
    public bool VictoryOutcome;      // True when Restoring after a win; false after withdrawal/annihilation

    public readonly bool Active => Phase != BrassPhase.Idle;
    public readonly bool Ending => Phase is BrassPhase.Defeat or BrassPhase.Restoring;

    public readonly void Write(BinaryWriter w)
    {
        w.Write((byte)Phase);
        w.Write(PhaseTick);
        w.Write(Age);
        w.Write(Center.X);
        w.Write(Center.Y);
        w.Write((short)BossIndex);
        w.Write(Serial);
        w.Write((ushort)Math.Clamp(AwayTicks, 0, ushort.MaxValue));
        w.Write(Fade);
        w.Write(FissureSplit);
        w.Write(RefugeLeftX);
        w.Write(RefugeRightX);
        w.Write((ushort)Math.Clamp(SlagTideTick, 0, ushort.MaxValue));
        w.Write(SkyEngineRise);
        w.Write(SkySwordTargetX);
        w.Write((ushort)Math.Clamp(SkySwordTick, 0, ushort.MaxValue));
        w.Write((byte)Math.Clamp(SkyRecoilTicks, 0, 255));
        w.Write(AnnihilationTicks);
        w.Write(AnnihilationMaxTicks);
        w.Write(GunlineDeploy);
        w.Write(GunlineCharge);
        w.Write((byte)Math.Clamp(GunlineSalvoTick, 0, 255));
        w.Write((byte)Math.Clamp(BroadsideFlashTick, 0, 255));
        w.Write((ushort)Math.Clamp(GuardBrokenTicks, 0, ushort.MaxValue));
        w.Write((byte)Math.Clamp(GoldenSignTicks, 0, 255));
        w.Write((ushort)Math.Clamp(StaggerTicks, 0, ushort.MaxValue));
        w.Write(VictoryOutcome);
    }

    public static BrassBattleState Read(BinaryReader r)
    {
        return new BrassBattleState
        {
            Phase = (BrassPhase)r.ReadByte(),
            PhaseTick = r.ReadInt32(),
            Age = r.ReadInt32(),
            Center = new Vector2(r.ReadSingle(), r.ReadSingle()),
            BossIndex = r.ReadInt16(),
            Serial = r.ReadUInt16(),
            AwayTicks = r.ReadUInt16(),
            Fade = r.ReadSingle(),
            FissureSplit = r.ReadSingle(),
            RefugeLeftX = r.ReadSingle(),
            RefugeRightX = r.ReadSingle(),
            SlagTideTick = r.ReadUInt16(),
            SkyEngineRise = r.ReadSingle(),
            SkySwordTargetX = r.ReadSingle(),
            SkySwordTick = r.ReadUInt16(),
            SkyRecoilTicks = r.ReadByte(),
            AnnihilationTicks = r.ReadInt32(),
            AnnihilationMaxTicks = r.ReadInt32(),
            GunlineDeploy = r.ReadSingle(),
            GunlineCharge = r.ReadSingle(),
            GunlineSalvoTick = r.ReadByte(),
            BroadsideFlashTick = r.ReadByte(),
            GuardBrokenTicks = r.ReadUInt16(),
            GoldenSignTicks = r.ReadByte(),
            StaggerTicks = r.ReadUInt16(),
            VictoryOutcome = r.ReadBoolean()
        };
    }
}

/// <summary>
/// Terraria-sprite-workflow palette for the Brass/Blood Domain:
/// bold dark silhouette, 3-value metallic &amp; crimson clusters, single hot white-gold accent for
/// parryable/deflectable signs, and cold Imperial steel-cyan for Phase IV allied gunline contrast.
/// </summary>
internal static class BrassPalette
{
    public static readonly Color Ink = new(14, 9, 12);
    public static readonly Color Void = new(8, 4, 7);

    // 3-tier charred iron / furnace steel
    public static readonly Color IronDark = new(36, 26, 29);
    public static readonly Color IronMid = new(68, 52, 56);
    public static readonly Color IronLight = new(114, 96, 100);

    // 3-tier burnished domain brass
    public static readonly Color BrassDark = new(106, 62, 20);
    public static readonly Color BrassMid = new(184, 118, 36);
    public static readonly Color BrassLight = new(238, 186, 82);

    // 3-tier murdered-sun crimson / coagulated blood slag
    public static readonly Color BloodDeep = new(64, 11, 16);
    public static readonly Color BloodMid = new(148, 22, 26);
    public static readonly Color BloodBright = new(226, 48, 36);

    // Hot molten & parryable golden-sign accent
    public static readonly Color SlagOrange = new(246, 124, 34);
    public static readonly Color ParryGold = new(255, 224, 108);
    public static readonly Color ParryCore = new(255, 250, 224);

    // Allied Imperial Gunline & Refuge Ward palette (distinct readable contrast)
    public static readonly Color AllySteelDark = new(38, 48, 62);
    public static readonly Color AllySteelMid = new(96, 114, 136);
    public static readonly Color AllySteelLight = new(182, 204, 224);
    public static readonly Color AllyCyan = new(124, 232, 255);
    public static readonly Color RefugeMint = new(134, 238, 174);
}

/// <summary>
/// Zero-allocation 2x2 logical-pixel runtime primitives.
/// Never calls SpriteBatch.Begin or SpriteBatch.End on the engine's active batch.
/// </summary>
internal static class BrassDraw
{
    public static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    public static Vector2 Snap2(Vector2 v) => new(Snap2(v.X), Snap2(v.Y));

    public static Color Additive(Color c, float alpha) =>
        new Color(c.R, c.G, c.B, 0) * MathHelper.Clamp(alpha, 0f, 1f);

    public static float Hash01(int seed)
    {
        uint u = (uint)seed;
        u ^= u >> 16;
        u *= 0x7feb352du;
        u ^= u >> 15;
        u *= 0x846ca68bu;
        u ^= u >> 16;
        return (u & 0xFFFF) / 65535f;
    }

    public static float HashSigned(int seed) => Hash01(seed) * 2f - 1f;

    public static void RectScreen(SpriteBatch sb, float x, float y, float w, float h, Color color, float grid = 2f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float gx = MathF.Floor(x / grid) * grid;
        float gy = MathF.Floor(y / grid) * grid;
        float gw = MathF.Max(grid, MathF.Round(w / grid) * grid);
        float gh = MathF.Max(grid, MathF.Round(h / grid) * grid);
        sb.Draw(TextureAssets.MagicPixel.Value, new Vector2(gx, gy), new Rectangle(0, 0, 1, 1),
            color, 0f, Vector2.Zero, new Vector2(gw, gh), SpriteEffects.None, 0f);
    }

    public static void LineScreen(SpriteBatch sb, Vector2 from, Vector2 to, float thickness, Color color, float grid = 2f)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f) return;
        float thick = MathF.Max(grid, MathF.Round(thickness / grid) * grid);
        sb.Draw(TextureAssets.MagicPixel.Value, new Vector2(MathF.Floor(from.X / grid) * grid, MathF.Floor(from.Y / grid) * grid),
            new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0f, 0.5f),
            new Vector2(len, thick), SpriteEffects.None, 0f);
    }

    public static void RectWorld(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color color, float rotation = 0f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        Vector2 pos = Snap2(worldCenter) - Main.screenPosition;
        float gw = MathF.Max(2f, MathF.Round(w * 0.5f) * 2f);
        float gh = MathF.Max(2f, MathF.Round(h * 0.5f) * 2f);
        sb.Draw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1), color, rotation,
            new Vector2(0.5f, 0.5f), new Vector2(gw, gh), SpriteEffects.None, 0f);
    }

    public static void BoxOutlinedWorld(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color fill, Color highlight, float rotation = 0f)
    {
        RectWorld(sb, worldCenter, w + 4f, h + 4f, BrassPalette.Ink, rotation);
        RectWorld(sb, worldCenter, w, h, fill, rotation);
        if (w >= 6f && h >= 6f)
        {
            Vector2 up = (rotation - MathHelper.PiOver2).ToRotationVector2() * (h * 0.5f - 2f);
            RectWorld(sb, worldCenter + up, w - 4f, 2f, highlight, rotation);
        }
    }

    public static void LineWorld(SpriteBatch sb, Vector2 from, Vector2 to, float thickness, Color color)
    {
        Vector2 a = Snap2(from);
        Vector2 b = Snap2(to);
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f || thickness <= 0f) return;
        float thick = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        sb.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1), color,
            d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, thick), SpriteEffects.None, 0f);
    }

    public static void RingWorld(SpriteBatch sb, Vector2 center, float radius, float thickness, Color color, int edges = 20, float start = 0f, float span = MathHelper.TwoPi)
    {
        if (radius <= 2f || edges < 4) return;
        Vector2 prev = center + start.ToRotationVector2() * radius;
        for (int i = 1; i <= edges; i++)
        {
            float a = start + span * i / edges;
            Vector2 next = center + a.ToRotationVector2() * radius;
            LineWorld(sb, prev, next, thickness, color);
            prev = next;
        }
    }

    /// <summary>
    /// High-contrast golden-white cross-star glint used exclusively to telegraph deflectable / parryable
    /// strikes. Stays crisply readable even when ReduceFlashes is enabled or ShowBattleSky is off.
    /// </summary>
    public static void DrawParryGlint(SpriteBatch sb, Vector2 worldPos, float radius, float pulse, float spin)
    {
        float flash = BattleEffects.Reduced ? 0.80f : 1f;
        float r = MathF.Max(10f, radius * (0.85f + 0.30f * pulse));
        Color halo = Additive(BrassPalette.ParryGold, 0.32f * pulse * flash);

        // Dark backing cross so gold pops cleanly against any Terraria sky or daytime backdrop
        LineWorld(sb, worldPos - Vector2.UnitX * (r + 4f), worldPos + Vector2.UnitX * (r + 4f), 8f, BrassPalette.Ink * 0.90f);
        LineWorld(sb, worldPos - Vector2.UnitY * (r + 4f), worldPos + Vector2.UnitY * (r + 4f), 8f, BrassPalette.Ink * 0.90f);

        // Soft additive bloom (muted under ReduceFlashes)
        if (!BattleEffects.Reduced)
        {
            LineWorld(sb, worldPos - Vector2.UnitX * (r * 1.25f), worldPos + Vector2.UnitX * (r * 1.25f), 10f, halo);
            LineWorld(sb, worldPos - Vector2.UnitY * (r * 1.25f), worldPos + Vector2.UnitY * (r * 1.25f), 10f, halo);
        }

        // Primary white-gold star arms
        LineWorld(sb, worldPos - Vector2.UnitX * r, worldPos + Vector2.UnitX * r, 4f, BrassPalette.ParryGold);
        LineWorld(sb, worldPos - Vector2.UnitY * r, worldPos + Vector2.UnitY * r, 4f, BrassPalette.ParryGold);
        LineWorld(sb, worldPos - Vector2.UnitX * (r * 0.65f), worldPos + Vector2.UnitX * (r * 0.65f), 2f, BrassPalette.ParryCore);
        LineWorld(sb, worldPos - Vector2.UnitY * (r * 0.65f), worldPos + Vector2.UnitY * (r * 0.65f), 2f, BrassPalette.ParryCore);

        // Diagonal rotating X-ticks
        float d = r * 0.58f;
        for (int i = 0; i < 4; i++)
        {
            float a = MathHelper.PiOver4 + i * MathHelper.PiOver2 + spin;
            Vector2 dir = a.ToRotationVector2();
            LineWorld(sb, worldPos + dir * 4f, worldPos + dir * d, 4f, BrassPalette.Ink * 0.85f);
            LineWorld(sb, worldPos + dir * 4f, worldPos + dir * d, 2f, BrassPalette.ParryCore);
        }

        // Converging geometric parry ring
        RingWorld(sb, worldPos, r * 0.82f, 2f, BrassPalette.ParryGold * (0.90f * flash), 16, spin);
        RectWorld(sb, worldPos, 6f, 6f, BrassPalette.ParryCore);
    }

    public static void DrawDiscScreen(SpriteBatch sb, Vector2 center, float rx, float ry, Color color, float step = 4f)
    {
        if (rx <= step || ry <= step) return;
        int span = (int)MathF.Ceiling(ry / step);
        for (int i = -span; i <= span; i++)
        {
            float t = (i * step) / ry;
            if (t * t >= 1f) continue;
            float hw = rx * MathF.Sqrt(1f - t * t);
            RectScreen(sb, center.X - hw, center.Y + i * step, hw * 2f, step, color, step);
        }
    }

    public static void DrawChainSegmentWorld(SpriteBatch sb, Vector2 from, Vector2 to, Color iron, Color brass, float alpha = 1f)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist < 4f) return;
        Vector2 dir = delta / dist;
        float rot = dir.ToRotation();
        const float linkStep = 14f;
        int links = Math.Clamp((int)(dist / linkStep), 1, 72);
        for (int i = 0; i <= links; i++)
        {
            Vector2 p = from + dir * (i * (dist / links));
            bool wide = (i & 1) == 0;
            float w = wide ? 12f : 8f;
            float h = wide ? 8f : 12f;
            RectWorld(sb, p, w + 4f, h + 4f, BrassPalette.Ink * alpha, rot);
            RectWorld(sb, p, w, h, (wide ? iron : brass) * alpha, rot);
            if (wide)
                RectWorld(sb, p, 4f, 4f, BrassPalette.Ink * (alpha * 0.9f), rot);
        }
    }
}
