using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal enum KineticsShardKind : byte
{
    ArmorPlate = 0,
    ChitinScale = 1,
    BrassShell = 2,
    NecroRib = 3,
    WarpEmber = 4,
    SporeChunk = 5,
    MirrorShard = 6
}

internal enum KineticsPulseKind : byte
{
    HitSpark = 0,
    ArmorCrack = 1,
    MeleeSmear = 2,
    TreadPuff = 3,
    MuzzlePip = 4,
    ReanimateGrid = 5
}

/// <summary>
/// Client-only bounded visual pool for Module Kinetics: animated deaths, bouncing armor-break plates,
/// chitin scales, brass shell casings, tread dust puffs, and compact directional hit impacts.
/// Hooks On_Main.DrawNPCs so everything renders directly on the active world SpriteBatch
/// with zero SpriteBatch.Begin/End calls and zero per-frame heap allocations.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class KineticsWorldFx : ModSystem
{
    internal static KineticsWorldFx Current { get; private set; }

    private const int MaxShards = 72;
    private const int MaxPulses = 40;
    private const int MaxCorpses = 28;
    private const float CullRangeSq = 1650f * 1650f;

    private struct KineticsShard
    {
        public bool Active;
        public KineticsShardKind Kind;
        public Vector2 Pos, Vel;
        public float Rot, Spin;
        public byte SizeW, SizeH, Bounces;
        public int Age, MaxAge;
        public Color Ink, Body, Highlight, Hot;
    }

    private struct KineticsPulse
    {
        public bool Active;
        public KineticsPulseKind Kind;
        public Vector2 Pos, Vel;
        public float Angle, Radius, Thickness;
        public sbyte Facing;
        public int Age, MaxAge;
        public Color Outer, Core;
    }

    private struct KineticsCorpse
    {
        public bool Active;
        public KineticsUnit Unit;
        public KineticsSpecies Species;
        public KineticsPalette Palette;
        public Vector2 Pos, Vel;
        public float Width, Height, Scale;
        public sbyte Facing, HitDir;
        public bool IsBoss, Compact;
        public int Age, MaxAge;
    }

    private readonly KineticsShard[] _shards = new KineticsShard[MaxShards];
    private readonly KineticsPulse[] _pulses = new KineticsPulse[MaxPulses];
    private readonly KineticsCorpse[] _corpses = new KineticsCorpse[MaxCorpses];
    private int _shardHead, _pulseHead, _corpseHead;

    public override void Load()
    {
        Current = this;
        On_Main.DrawNPCs += DrawWithNpcs;
    }

    public override void Unload()
    {
        On_Main.DrawNPCs -= DrawWithNpcs;
        ClearAll();
        Current = null;
    }

    public override void ClearWorld() => ClearAll();
    public override void OnWorldUnload() => ClearAll();

    internal void ClearAll()
    {
        Array.Clear(_shards);
        Array.Clear(_pulses);
        Array.Clear(_corpses);
        _shardHead = _pulseHead = _corpseHead = 0;
    }

    private static bool InView(Vector2 worldPos)
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return false;
        return Main.LocalPlayer.DistanceSQ(worldPos) <= CullRangeSq;
    }

    private static Color SampleLight(Vector2 worldPos)
    {
        int tx = Math.Clamp((int)(worldPos.X / 16f), 1, Math.Max(1, Main.maxTilesX - 2));
        int ty = Math.Clamp((int)(worldPos.Y / 16f), 1, Math.Max(1, Main.maxTilesY - 2));
        return Lighting.GetColor(tx, ty);
    }

    internal void SpawnShard(
        Vector2 origin,
        Vector2 vel,
        KineticsShardKind kind,
        byte w,
        byte h,
        Color ink,
        Color body,
        Color highlight,
        Color hot,
        int maxAge)
    {
        if (!InView(origin)) return;
        _shards[_shardHead] = new KineticsShard
        {
            Active = true,
            Kind = kind,
            Pos = origin,
            Vel = vel,
            Rot = Main.rand.NextFloat(MathHelper.TwoPi),
            Spin = Main.rand.NextFloat(-0.24f, 0.24f),
            SizeW = w,
            SizeH = h,
            Bounces = 0,
            Age = 0,
            MaxAge = BattleEffects.Reduced ? Math.Max(14, maxAge * 2 / 3) : maxAge,
            Ink = ink,
            Body = body,
            Highlight = highlight,
            Hot = hot
        };
        _shardHead = (_shardHead + 1) % MaxShards;
    }

    internal void SpawnShellCasing(Vector2 breech, int facing, float scale = 1f)
    {
        if (!InView(breech)) return;
        // Eject hot brass shell up and slightly backward from the bolter breech.
        Vector2 vel = new(-facing * Main.rand.NextFloat(1.6f, 3.1f), -Main.rand.NextFloat(3.0f, 4.6f));
        SpawnShard(
            breech,
            vel,
            KineticsShardKind.BrassShell,
            (byte)Math.Clamp((int)(4 * scale), 4, 6),
            (byte)Math.Clamp((int)(2 * scale), 2, 4),
            new Color(32, 22, 12),
            new Color(216, 172, 64),
            new Color(255, 232, 138),
            new Color(255, 244, 188),
            44);
    }

    internal void SpawnArmorBreakBurst(Vector2 center, in KineticsSpec spec, int hitDir, float scale, int stage)
    {
        if (!InView(center)) return;
        int count = spec.IsBoss ? (stage >= 2 ? 6 : 4) : (spec.HeavyArmor ? 3 : 2);
        if (BattleEffects.Reduced) count = Math.Max(1, count / 2);

        KineticsShardKind kind = spec.Species switch
        {
            KineticsSpecies.Marine => KineticsShardKind.ArmorPlate,
            KineticsSpecies.Tyranid => KineticsShardKind.ChitinScale,
            KineticsSpecies.Necron => KineticsShardKind.NecroRib,
            KineticsSpecies.DaemonPlague => KineticsShardKind.SporeChunk,
            KineticsSpecies.DaemonSecrets => KineticsShardKind.MirrorShard,
            _ => KineticsShardKind.WarpEmber
        };

        var pal = spec.Palette;
        float spread = spec.IsBoss ? 22f * scale : 10f * scale;
        int dirSign = hitDir == 0 ? 1 : hitDir;

        for (int i = 0; i < count; i++)
        {
            float vx = dirSign * Main.rand.NextFloat(1.6f, 4.8f) + Main.rand.NextFloat(-1.8f, 1.8f);
            float vy = -Main.rand.NextFloat(2.4f, 5.6f);
            byte w = (byte)(spec.IsBoss ? (i % 2 == 0 ? 8 : 6) : (i % 2 == 0 ? 6 : 4));
            byte h = (byte)(spec.IsBoss ? 4 : 4);
            SpawnShard(
                center + Main.rand.NextVector2Circular(spread, spread * 0.7f),
                new Vector2(vx, vy),
                kind,
                w,
                h,
                pal.Ink,
                i == 0 ? pal.Trim : pal.Mid,
                pal.Highlight,
                pal.Accent,
                spec.IsBoss ? 48 : 36);
        }

        // Crisp fracture spark pulse right on the breached armor seam.
        SpawnPulse(
            KineticsPulseKind.ArmorCrack,
            center + new Vector2(dirSign * 6f * scale, -4f * scale),
            Vector2.Zero,
            dirSign > 0 ? 0f : MathHelper.Pi,
            (spec.IsBoss ? 24f : 12f) * scale,
            spec.IsBoss ? 4f : 2f,
            (sbyte)dirSign,
            pal.Accent,
            pal.AccentHot,
            14);
    }

    internal void SpawnPulse(
        KineticsPulseKind kind,
        Vector2 pos,
        Vector2 vel,
        float angle,
        float radius,
        float thickness,
        sbyte facing,
        Color outer,
        Color core,
        int maxAge)
    {
        if (!InView(pos)) return;
        _pulses[_pulseHead] = new KineticsPulse
        {
            Active = true,
            Kind = kind,
            Pos = pos,
            Vel = vel,
            Angle = angle,
            Radius = radius,
            Thickness = thickness,
            Facing = facing,
            Age = 0,
            MaxAge = Math.Max(5, maxAge),
            Outer = outer,
            Core = core
        };
        _pulseHead = (_pulseHead + 1) % MaxPulses;
    }

    internal void SpawnTreadPuff(Vector2 footPos, int facing, in KineticsPalette pal, float scale = 1f)
    {
        if (!InView(footPos) || BattleEffects.Reduced) return;
        SpawnPulse(
            KineticsPulseKind.TreadPuff,
            footPos + new Vector2(-facing * 4f * scale, -2f),
            new Vector2(-facing * 0.9f, -0.45f),
            0f,
            6f * scale,
            2f,
            (sbyte)facing,
            pal.Shadow,
            pal.Highlight,
            16);
    }

    internal void SpawnHitImpact(Vector2 pos, in KineticsSpec spec, int hitDir, bool crit, float scale)
    {
        if (!InView(pos)) return;
        int dir = hitDir == 0 ? 1 : hitDir;
        float baseAngle = dir > 0 ? -0.35f : MathHelper.Pi + 0.35f;
        var pal = spec.Palette;
        Color outer = crit ? pal.Accent : (spec.HeavyArmor ? pal.Trim : pal.Ichor);
        Color core = crit ? pal.AccentHot : pal.Highlight;

        SpawnPulse(
            KineticsPulseKind.HitSpark,
            pos,
            new Vector2(dir * 1.1f, -0.4f),
            baseAngle + Main.rand.NextFloat(-0.35f, 0.35f),
            (crit ? 15f : 10f) * scale,
            crit ? 4f : 2f,
            (sbyte)dir,
            outer,
            core,
            crit ? 12 : 9);

        // One or two tiny directional chips on heavy armor or crits (strictly capped).
        if (crit || (spec.HeavyArmor && !BattleEffects.Reduced))
        {
            KineticsShardKind sk = spec.Species switch
            {
                KineticsSpecies.Tyranid => KineticsShardKind.ChitinScale,
                KineticsSpecies.Necron => KineticsShardKind.NecroRib,
                KineticsSpecies.Marine => KineticsShardKind.ArmorPlate,
                _ => KineticsShardKind.WarpEmber
            };
            SpawnShard(
                pos,
                new Vector2(dir * Main.rand.NextFloat(2.1f, 4.4f), -Main.rand.NextFloat(1.8f, 3.8f)),
                sk,
                4,
                2,
                pal.Ink,
                crit ? pal.Accent : pal.Mid,
                pal.Highlight,
                pal.AccentHot,
                24);
        }
    }

    internal void SpawnAnimatedDeath(NPC npc, in KineticsSpec spec, int hitDir, bool compactBoss)
    {
        if (!InView(npc.Center)) return;

        int duration = spec.IsBoss
            ? (compactBoss ? 26 : 52)
            : (spec.Species == KineticsSpecies.Necron ? 30 : 38);
        if (BattleEffects.Reduced) duration = Math.Max(18, duration * 2 / 3);

        int dir = hitDir == 0 ? (npc.direction == 0 ? 1 : -npc.direction) : hitDir;
        Vector2 foot = new(npc.Center.X, npc.Bottom.Y + npc.gfxOffY + 4f);

        _corpses[_corpseHead] = new KineticsCorpse
        {
            Active = true,
            Unit = spec.Unit,
            Species = spec.Species,
            Palette = spec.Palette,
            Pos = foot,
            Vel = new Vector2(dir * (spec.IsBoss ? 1.4f : 2.1f), spec.IsBoss ? -1.2f : -1.8f),
            Width = spec.BodyWidth,
            Height = spec.BodyHeight,
            Scale = npc.scale,
            Facing = (sbyte)(npc.spriteDirection != 0 ? npc.spriteDirection : (npc.direction != 0 ? npc.direction : 1)),
            HitDir = (sbyte)dir,
            IsBoss = spec.IsBoss,
            Compact = compactBoss,
            Age = 0,
            MaxAge = duration
        };
        _corpseHead = (_corpseHead + 1) % MaxCorpses;

        // Spawn a bounded species-authentic scatter of plates/chitin/ribs/embers on kill.
        int debrisCount = spec.IsBoss ? (compactBoss ? 4 : 8) : (spec.HeavyArmor ? 4 : 3);
        if (BattleEffects.Reduced) debrisCount = Math.Max(1, debrisCount / 2);

        KineticsShardKind kind = spec.Species switch
        {
            KineticsSpecies.Marine => KineticsShardKind.ArmorPlate,
            KineticsSpecies.Tyranid => KineticsShardKind.ChitinScale,
            KineticsSpecies.Necron => KineticsShardKind.NecroRib,
            KineticsSpecies.DaemonPlague => KineticsShardKind.SporeChunk,
            KineticsSpecies.DaemonSecrets => KineticsShardKind.MirrorShard,
            _ => KineticsShardKind.WarpEmber
        };

        var pal = spec.Palette;
        for (int i = 0; i < debrisCount; i++)
        {
            float spreadX = (i - debrisCount * 0.5f) * 1.1f + dir * 1.6f;
            float vy = -Main.rand.NextFloat(2.2f, spec.IsBoss ? 6.2f : 4.6f);
            byte w = (byte)(spec.IsBoss ? (i % 2 == 0 ? 8 : 6) : (i % 2 == 0 ? 6 : 4));
            byte h = (byte)(i % 3 == 0 ? 4 : 2);
            SpawnShard(
                npc.Center + Main.rand.NextVector2Circular(spec.BodyWidth * 0.35f, spec.BodyHeight * 0.3f),
                new Vector2(spreadX + Main.rand.NextFloat(-1.2f, 1.2f), vy),
                kind,
                w,
                h,
                pal.Ink,
                i % 2 == 0 ? pal.Mid : pal.Trim,
                pal.Highlight,
                pal.Accent,
                spec.IsBoss ? 48 : 34);
        }

        // Special Tzeentch Pink Horror twin split visual pulse right where the two Blue Horrors emerge.
        if (spec.Unit == KineticsUnit.TzeentchPinkHorror)
        {
            SpawnPulse(KineticsPulseKind.ArmorCrack, npc.Center, new Vector2(-1.4f, -0.5f), MathHelper.Pi,
                16f, 4f, -1, pal.Trim, pal.AccentHot, 18);
            SpawnPulse(KineticsPulseKind.ArmorCrack, npc.Center, new Vector2(1.4f, -0.5f), 0f,
                16f, 4f, 1, pal.Trim, pal.AccentHot, 18);
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) { ClearAll(); return; }
        if (Main.gamePaused) return;

        for (int i = 0; i < MaxShards; i++)
        {
            ref var s = ref _shards[i];
            if (!s.Active) continue;
            if (++s.Age >= s.MaxAge) { s.Active = false; continue; }

            if (s.Kind == KineticsShardKind.WarpEmber)
            {
                s.Vel.Y -= 0.08f;
                s.Vel.X *= 0.96f;
                s.Pos += s.Vel;
                s.Rot += s.Spin;
                continue;
            }

            float grav = s.Kind == KineticsShardKind.MirrorShard ? 0.16f : 0.28f;
            s.Vel.Y = Math.Min(9.5f, s.Vel.Y + grav);
            Vector2 next = s.Pos + s.Vel;

            if (Collision.SolidCollision(next - new Vector2(2f, 2f), 4, 4))
            {
                if (s.Bounces < 2)
                {
                    s.Bounces++;
                    if (Collision.SolidCollision(new Vector2(s.Pos.X, next.Y) - new Vector2(2f, 2f), 4, 4))
                        s.Vel.Y *= s.Kind == KineticsShardKind.BrassShell ? -0.52f : -0.38f;
                    else
                        s.Vel.X *= -0.45f;
                    s.Vel.X *= 0.74f;
                    s.Spin *= 0.65f;
                }
                else
                {
                    s.Vel *= 0.35f;
                    s.Spin = 0f;
                }
            }
            else
            {
                s.Pos = next;
                s.Rot += s.Spin;
            }
        }

        for (int i = 0; i < MaxPulses; i++)
        {
            ref var p = ref _pulses[i];
            if (!p.Active) continue;
            if (++p.Age >= p.MaxAge) { p.Active = false; continue; }
            p.Pos += p.Vel;
            p.Vel *= 0.90f;
        }

        for (int i = 0; i < MaxCorpses; i++)
        {
            ref var c = ref _corpses[i];
            if (!c.Active) continue;
            if (++c.Age >= c.MaxAge) { c.Active = false; continue; }

            if (c.Species is KineticsSpecies.Necron or KineticsSpecies.DaemonChange or KineticsSpecies.DaemonSecrets)
            {
                // Phase-out / warp unravel hovers gently in place rather than tumbling.
                c.Vel *= 0.86f;
                c.Pos += c.Vel * 0.25f;
            }
            else
            {
                // Physical fall onto ground tiles for Marines, Tyranids, Plague/Blood units.
                c.Vel.Y = Math.Min(7f, c.Vel.Y + 0.26f);
                Vector2 next = c.Pos + c.Vel;
                if (Collision.SolidCollision(next - new Vector2(6f, 4f), 12, 4))
                {
                    c.Vel.Y = 0f;
                    c.Vel.X *= 0.72f;
                }
                else
                {
                    c.Pos = next;
                    c.Vel.X *= 0.94f;
                }
            }
        }
    }

    private static void DrawWithNpcs(On_Main.orig_DrawNPCs orig, Main self, bool behindTiles)
    {
        var fx = Current;
        bool drawHere = !behindTiles && fx != null && !Main.gameMenu && !Main.dedServ;

        // Back layer: collapsing corpses, tread puffs, settled floor shells (never obscure live enemies).
        if (drawHere)
            fx.DrawBackLayer(Main.spriteBatch, Main.screenPosition);

        orig(self, behindTiles);

        // Front layer: crisp directional impact sparks, melee smears, airborne armor-break plates.
        if (drawHere)
            fx.DrawFrontLayer(Main.spriteBatch, Main.screenPosition);
    }

    private void DrawBackLayer(SpriteBatch sb, Vector2 screenPos)
    {
        for (int i = 0; i < MaxCorpses; i++)
        {
            ref readonly var c = ref _corpses[i];
            if (!c.Active || !InView(c.Pos)) continue;
            DrawCorpse(sb, screenPos, in c);
        }

        for (int i = 0; i < MaxPulses; i++)
        {
            ref readonly var p = ref _pulses[i];
            if (!p.Active || p.Kind != KineticsPulseKind.TreadPuff || !InView(p.Pos)) continue;
            float t = p.Age / (float)p.MaxAge;
            float alpha = MathF.Sin(Math.Clamp(t, 0f, 1f) * MathHelper.Pi) * 0.72f;
            Color light = SampleLight(p.Pos);
            float sz = MathHelper.Lerp(4f, p.Radius + 4f, t);
            KineticsDraw.Box(sb, screenPos, p.Pos, sz, sz * 0.65f, KineticsDraw.Lit(p.Outer, light, alpha));
            KineticsDraw.Box(sb, screenPos, p.Pos - new Vector2(0f, 2f), sz * 0.6f, 2f, KineticsDraw.Lit(p.Core, light, alpha * 0.75f));
        }

        // Settled floor shards/shells draw behind live NPCs so they stay grounded and clutter-free.
        for (int i = 0; i < MaxShards; i++)
        {
            ref readonly var s = ref _shards[i];
            if (!s.Active || s.Bounces < 2 || !InView(s.Pos)) continue;
            DrawShard(sb, screenPos, in s);
        }
    }

    private void DrawFrontLayer(SpriteBatch sb, Vector2 screenPos)
    {
        for (int i = 0; i < MaxShards; i++)
        {
            ref readonly var s = ref _shards[i];
            if (!s.Active || s.Bounces >= 2 || !InView(s.Pos)) continue;
            DrawShard(sb, screenPos, in s);
        }

        for (int i = 0; i < MaxPulses; i++)
        {
            ref readonly var p = ref _pulses[i];
            if (!p.Active || p.Kind == KineticsPulseKind.TreadPuff || !InView(p.Pos)) continue;
            DrawPulse(sb, screenPos, in p);
        }
    }

    private static void DrawShard(SpriteBatch sb, Vector2 screenPos, in KineticsShard s)
    {
        float t = s.Age / (float)s.MaxAge;
        float alpha = Math.Clamp((1f - t) * 2.4f, 0f, 1f);
        Color light = SampleLight(s.Pos);
        float w = s.SizeW;
        float h = s.SizeH;

        if (s.Kind == KineticsShardKind.WarpEmber)
        {
            float shrink = Math.Max(2f, w * (1f - t * 0.6f));
            KineticsDraw.Box(sb, screenPos, s.Pos, shrink + 2f, shrink + 2f, s.Ink * (alpha * 0.75f));
            KineticsDraw.Box(sb, screenPos, s.Pos, shrink, shrink, KineticsDraw.Emissive(s.Hot, alpha));
            return;
        }

        if (s.Kind == KineticsShardKind.BrassShell)
        {
            float heat = Math.Clamp(1f - t * 2.5f, 0f, 1f);
            Color body = Color.Lerp(KineticsDraw.Lit(s.Body, light, alpha), KineticsDraw.Emissive(s.Hot, alpha), heat * 0.55f);
            KineticsDraw.Box(sb, screenPos, s.Pos, w + 2f, h + 2f, KineticsDraw.Lit(s.Ink, light, alpha), s.Rot);
            KineticsDraw.Box(sb, screenPos, s.Pos, w, h, body, s.Rot);
            return;
        }

        // Armor plate, chitin scale, necrodermis rib, spore chunk, or mirror shard
        float edgeGlow = Math.Clamp(1f - t * 2.8f, 0f, 1f) * BattleEffects.Flash;
        KineticsDraw.Box(sb, screenPos, s.Pos, w + 2f, h + 2f, KineticsDraw.Lit(s.Ink, light, alpha), s.Rot);
        KineticsDraw.Box(sb, screenPos, s.Pos, w, h, KineticsDraw.Lit(s.Body, light, alpha), s.Rot);
        if (w >= 4f)
        {
            Color rim = edgeGlow > 0.1f && s.Kind is KineticsShardKind.NecroRib or KineticsShardKind.MirrorShard
                ? KineticsDraw.Emissive(s.Hot, alpha * edgeGlow)
                : KineticsDraw.Lit(s.Highlight, light, alpha);
            KineticsDraw.Box(sb, screenPos, s.Pos + new Vector2(0f, -1f).RotatedBy(s.Rot), Math.Max(2f, w - 2f), 2f, rim, s.Rot);
        }
    }

    private static void DrawPulse(SpriteBatch sb, Vector2 screenPos, in KineticsPulse p)
    {
        float t = p.Age / (float)p.MaxAge;
        float fade = 1f - t;

        switch (p.Kind)
        {
            case KineticsPulseKind.HitSpark:
            {
                float len = MathHelper.Lerp(p.Radius * 0.55f, p.Radius * 1.15f, t);
                Vector2 dir = p.Angle.ToRotationVector2();
                Vector2 perp = new(-dir.Y, dir.X);
                KineticsDraw.PixelSegment(sb, screenPos, p.Pos - dir * (len * 0.45f), p.Pos + dir * len,
                    p.Thickness + 2f, KineticsDraw.Emissive(p.Outer, fade * 0.9f));
                KineticsDraw.PixelSegment(sb, screenPos, p.Pos - dir * (len * 0.25f), p.Pos + dir * (len * 0.85f),
                    2f, KineticsDraw.Emissive(p.Core, fade));
                // Compact cross-bar spark
                KineticsDraw.PixelSegment(sb, screenPos, p.Pos - perp * (len * 0.32f), p.Pos + perp * (len * 0.32f),
                    2f, KineticsDraw.Emissive(p.Core, fade * 0.85f));
                break;
            }
            case KineticsPulseKind.ArmorCrack:
            {
                float r = MathHelper.Lerp(p.Radius * 0.35f, p.Radius, 1f - MathF.Pow(1f - t, 2f));
                KineticsDraw.GlintCross(sb, screenPos, p.Pos, r * 0.55f, p.Outer, p.Core, fade);
                for (int k = -1; k <= 1; k += 2)
                {
                    float a = p.Angle + k * 0.58f;
                    Vector2 tip = p.Pos + a.ToRotationVector2() * r;
                    KineticsDraw.PixelSegment(sb, screenPos, p.Pos + a.ToRotationVector2() * (r * 0.35f), tip,
                        2f, KineticsDraw.Emissive(p.Outer, fade * 0.9f));
                }
                break;
            }
            case KineticsPulseKind.MeleeSmear:
            {
                float span = 1.25f;
                float a0 = p.Angle - span * 0.5f * p.Facing;
                float a1 = p.Angle + span * 0.5f * p.Facing;
                KineticsDraw.CrescentSmear(sb, screenPos, p.Pos, p.Radius, a0, a1,
                    p.Thickness, p.Outer, p.Core, steps: BattleEffects.Reduced ? 4 : 6, opacity: fade * 0.9f);
                break;
            }
            case KineticsPulseKind.MuzzlePip:
            {
                Vector2 dir = p.Angle.ToRotationVector2();
                float len = MathHelper.Lerp(p.Radius, 4f, t);
                KineticsDraw.PixelSegment(sb, screenPos, p.Pos, p.Pos + dir * len, p.Thickness + 2f,
                    KineticsDraw.Emissive(p.Outer, fade * 0.9f));
                KineticsDraw.Box(sb, screenPos, p.Pos + dir * 2f, p.Thickness, p.Thickness,
                    KineticsDraw.Emissive(p.Core, fade));
                break;
            }
            case KineticsPulseKind.ReanimateGrid:
            {
                // Stepped emerald scan bars compressing vertically during Necron reanimation.
                int bars = BattleEffects.Reduced ? 3 : 5;
                for (int b = 0; b < bars; b++)
                {
                    float yOff = (b - (bars - 1) * 0.5f) * (p.Radius * 0.45f) * (1f - t * 0.45f);
                    float w = MathHelper.Lerp(p.Radius, 4f, MathF.Abs(b - (bars - 1) * 0.5f) / Math.Max(1f, bars * 0.5f)) * fade;
                    KineticsDraw.Box(sb, screenPos, p.Pos + new Vector2(0f, yOff), w, 2f,
                        KineticsDraw.Emissive(b == bars / 2 ? p.Core : p.Outer, fade * 0.92f));
                }
                break;
            }
        }
    }

    private static void DrawCorpse(SpriteBatch sb, Vector2 screenPos, in KineticsCorpse c)
    {
        float t = c.Age / (float)c.MaxAge;
        float alpha = Math.Clamp((1f - t) * 2.0f, 0f, 1f);
        Color light = SampleLight(new Vector2(c.Pos.X, c.Pos.Y - 12f));
        float sc = c.Scale;
        var pal = c.Palette;

        switch (c.Species)
        {
            case KineticsSpecies.Marine:
            {
                // Armored collapse: torso tips backward onto ground, visor dies, backpack vents dark smoke.
                float fall = Math.Min(1f, t * 2.6f);
                float ease = 1f - MathF.Pow(1f - fall, 2f);
                float tilt = c.HitDir * ease * 1.48f;
                Vector2 torso = c.Pos + new Vector2(c.HitDir * ease * 10f * sc, -MathHelper.Lerp(c.Height * 0.5f, 7f, ease) * sc);

                KineticsDraw.Cluster(sb, screenPos, torso, c.Width * 0.68f, c.Height * 0.44f, in pal, light, c.Facing, sc, alpha, rotation: tilt);
                // Detached shoulder pauldron tipping forward
                Vector2 pauldron = torso + new Vector2(-c.HitDir * 8f * sc, -6f * sc).RotatedBy(tilt);
                KineticsDraw.Cluster(sb, screenPos, pauldron, 12f, 8f, in pal, light, c.Facing, sc, alpha, useTrim: true, rotation: tilt * 0.85f);

                // Dying visor slit / backpack vent flicker in early frames
                if (t < 0.45f)
                {
                    float ventFade = 1f - t / 0.45f;
                    Vector2 head = torso + new Vector2(0f, -c.Height * 0.28f * sc).RotatedBy(tilt);
                    KineticsDraw.Box(sb, screenPos, head, 4f * sc, 2f * sc, KineticsDraw.Emissive(pal.Accent, ventFade));
                    Vector2 puff = torso + new Vector2(-c.HitDir * 4f * sc, -(6f + t * 26f) * sc);
                    KineticsDraw.Box(sb, screenPos, puff, 8f * sc, 6f * sc, KineticsDraw.Lit(pal.Ink, light, ventFade * 0.55f));
                }
                break;
            }

            case KineticsSpecies.Necron:
            {
                // Tomb recall phase-out: rigid horizontal 2px emerald scan-bars compress upward & vanish.
                int bars = c.IsBoss ? (BattleEffects.Reduced ? 6 : 10) : (BattleEffects.Reduced ? 4 : 6);
                float compress = MathF.Pow(t, 1.35f);
                float centerY = c.Pos.Y - c.Height * (0.48f + compress * 0.22f) * sc;
                float spanH = c.Height * (1f - compress * 0.82f) * sc;

                for (int b = 0; b < bars; b++)
                {
                    float frac = b / (float)Math.Max(1, bars - 1) - 0.5f;
                    float y = centerY + frac * spanH;
                    float jitterX = ((b + c.Age / 3) % 3 - 1) * 2f * (1f - t);
                    float w = c.Width * (0.55f + 0.35f * (1f - MathF.Abs(frac) * 1.5f)) * (1f - compress * 0.65f) * sc;
                    Color barCol = b % 2 == 0
                        ? KineticsDraw.Emissive(pal.Accent, alpha * 0.92f)
                        : KineticsDraw.Lit(pal.Highlight, light, alpha * 0.85f);
                    KineticsDraw.Box(sb, screenPos, new Vector2(c.Pos.X + jitterX, y), w + 2f, 4f, KineticsDraw.Lit(pal.Ink, light, alpha * 0.6f));
                    KineticsDraw.Box(sb, screenPos, new Vector2(c.Pos.X + jitterX, y), w, 2f, barCol);
                }

                if (t > 0.65f)
                {
                    float sparkFade = 1f - (t - 0.65f) / 0.35f;
                    KineticsDraw.GlintCross(sb, screenPos, new Vector2(c.Pos.X, centerY),
                        (c.IsBoss ? 16f : 8f) * sparkFade, pal.Accent, pal.AccentHot, sparkFade, sc);
                }
                break;
            }

            case KineticsSpecies.Tyranid:
            {
                // Chitin buckling & inward curl + shrinking grounded bio-ichor pool.
                float curl = Math.Min(1f, t * 2.2f);
                Vector2 core = c.Pos + new Vector2(0f, -MathHelper.Lerp(c.Height * 0.36f, 6f, curl) * sc);
                float poolW = c.Width * MathHelper.Lerp(0.45f, 0.95f, Math.Min(1f, t * 2f)) * (1f - Math.Max(0f, t - 0.5f) * 1.4f) * sc;
                if (poolW >= 4f)
                    KineticsDraw.Box(sb, screenPos, c.Pos - new Vector2(0f, 2f), poolW, 4f * sc,
                        KineticsDraw.Lit(pal.Ichor, light, alpha * 0.8f));

                // Buckled dorsal shell + curling limbs
                KineticsDraw.Cluster(sb, screenPos, core, c.Width * 0.62f, MathHelper.Lerp(c.Height * 0.42f, 10f, curl),
                    in pal, light, c.Facing, sc, alpha, rotation: c.HitDir * curl * 0.45f);
                // Curling bone-scythe
                Vector2 bladeRoot = core + new Vector2(c.Facing * c.Width * 0.22f * sc, -2f * sc);
                Vector2 bladeTip = bladeRoot + new Vector2(c.Facing * 10f * sc, (4f + curl * 6f) * sc);
                KineticsDraw.OutlinedLimb(sb, screenPos, bladeRoot, bladeTip, 4f,
                    KineticsDraw.Lit(pal.Ink, light, alpha), KineticsDraw.Lit(pal.Trim, light, alpha),
                    KineticsDraw.Lit(pal.Highlight, light, alpha), sc);
                break;
            }

            case KineticsSpecies.DaemonPlague:
            {
                // Pustule deflate & sinking bile-sac collapse + rising toxic puffs.
                float deflate = Math.Min(1f, t * 2.1f);
                float w = c.Width * MathHelper.Lerp(0.75f, 1.05f, deflate) * (1f - t * 0.35f);
                float h = MathHelper.Lerp(c.Height * 0.56f, 6f, deflate);
                Vector2 mound = c.Pos - new Vector2(0f, h * 0.5f * sc);
                KineticsDraw.Cluster(sb, screenPos, mound, w, h, in pal, light, c.Facing, sc, alpha);
                if (t < 0.7f)
                {
                    int bubbles = c.IsBoss ? 3 : 2;
                    for (int b = 0; b < bubbles; b++)
                    {
                        float rise = (t * 28f + b * 9f) * sc;
                        float bx = (b - (bubbles - 1) * 0.5f) * 12f * sc;
                        KineticsDraw.Box(sb, screenPos, c.Pos + new Vector2(bx, -rise), 6f * sc, 6f * sc,
                            KineticsDraw.Emissive(pal.Accent, (1f - t / 0.7f) * 0.72f));
                    }
                }
                break;
            }

            case KineticsSpecies.DaemonSecrets:
            case KineticsSpecies.DaemonChange:
            {
                // Warp prism / silk unravel: silhouette cleaves into two diverging halves & dissolves upward.
                float split = MathF.Pow(t, 0.85f) * (c.IsBoss && !c.Compact ? 28f : 14f) * sc;
                float rise = t * 14f * sc;
                float h = c.Height * (0.6f * (1f - t * 0.65f));
                Vector2 center = c.Pos - new Vector2(0f, c.Height * 0.45f * sc + rise);

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 p = center + new Vector2(side * split, side * t * 4f * sc);
                    KineticsDraw.Cluster(sb, screenPos, p, c.Width * 0.32f * (1f - t * 0.5f), Math.Max(4f, h),
                        in pal, light, c.Facing, sc, alpha * 0.88f, useTrim: side > 0, rotation: side * t * 0.45f);
                }

                // Bright central seam flash during early banishment
                if (t < 0.48f)
                {
                    float seam = 1f - t / 0.48f;
                    KineticsDraw.PixelSegment(sb, screenPos, center - new Vector2(0f, h * 0.55f * sc),
                        center + new Vector2(0f, h * 0.55f * sc), c.IsBoss ? 4f : 2f,
                        KineticsDraw.Emissive(pal.AccentHot, seam));
                }
                break;
            }

            default: // DaemonBlood (Bloodletter / Bloodthirster)
            {
                // Warp-fire banishment: vertical ember fissure splits dark silhouette while ash rises.
                float rise = t * (c.IsBoss && !c.Compact ? 22f : 12f) * sc;
                Vector2 center = c.Pos - new Vector2(0f, c.Height * 0.48f * sc + rise * 0.35f);
                float w = c.Width * 0.58f * (1f - t * 0.55f);
                float h = c.Height * 0.52f * (1f - t * 0.45f);
                KineticsDraw.Cluster(sb, screenPos, center, Math.Max(4f, w), Math.Max(4f, h),
                    in pal, light, c.Facing, sc, alpha * 0.85f, rotation: c.HitDir * t * 0.28f);

                // Glowing furnace crack down center
                KineticsDraw.PixelSegment(sb, screenPos,
                    center - new Vector2(0f, h * 0.45f * sc),
                    center + new Vector2(0f, h * 0.45f * sc),
                    c.IsBoss ? 4f : 2f,
                    KineticsDraw.Emissive(t < 0.4f ? pal.AccentHot : pal.Accent, alpha));

                // Boss crown / axe-head drop accent (compact when arena cutscene active)
                if (c.IsBoss && !c.Compact && t < 0.85f)
                {
                    Vector2 crown = c.Pos + new Vector2(c.HitDir * t * 18f * sc, -Math.Max(4f, (1f - t * 1.4f) * 44f) * sc);
                    KineticsDraw.Cluster(sb, screenPos, crown, 16f, 6f, in pal, light, c.Facing, sc, alpha, useTrim: true, rotation: c.HitDir * t * 1.2f);
                }
                break;
            }
        }
    }
}
