using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum OutridersUnitKind : byte
{
    ScrapRunner = 0,
    ScrapSkirmisher = 1,
    ScrapTruck = 2,
    AzureDrone = 3,
    AzureMarksman = 4,
    AzureSuit = 5,
    ServoSkitter = 6,
    CoilWalker = 7,
    SiegeAutomaton = 8
}

public enum OutridersItemIconKind : byte
{
    ScrapAlloy = 0,
    RigCore = 1,
    AzureOptic = 2,
    JetHarnessCore = 3,
    CogPlate = 4,
    ArtilleryCore = 5,
    ScrapRigKey = 6,
    JetSuitBeacon = 7,
    ArtilleryBeacon = 8
}

/// <summary>
/// Client-only 2x2 logical-pixel renderer for all Outriders units, machines, set pieces,
/// item icons, and articulated death animations.
/// Strictly adheres to bold dark silhouettes, 3-value clusters, limited faction palettes + hot accent,
/// and never calls SpriteBatch.Begin/End.
/// </summary>
internal static class OutridersArt
{
    // Shared deep ink outline
    internal static readonly Color Ink = new(18, 16, 24);
    internal static readonly Color SmokeDark = new(44, 42, 52);
    internal static readonly Color SmokeLight = new(96, 94, 108);

    // Faction 0: Orc Scrap Horde (Rust Iron + Olive Hide + Ochre Warpaint + Hot Exhaust Flame)
    internal static readonly Color ScrapRustDark = new(66, 40, 32);
    internal static readonly Color ScrapRustMid = new(118, 68, 44);
    internal static readonly Color ScrapRustHi = new(168, 108, 66);
    internal static readonly Color ScrapIronDark = new(54, 58, 64);
    internal static readonly Color ScrapIronMid = new(96, 102, 112);
    internal static readonly Color ScrapHideDark = new(56, 86, 40);
    internal static readonly Color ScrapHideMid = new(92, 134, 58);
    internal static readonly Color ScrapOchre = new(218, 162, 46);
    internal static readonly Color ScrapHot = new(255, 114, 34);
    internal static readonly Color ScrapCore = new(255, 228, 118);

    // Faction 1: Azure Tactical Cadre (Slate Ceramic + Cobalt Azure + Clean White + Hot Cyan/Amber Optics)
    internal static readonly Color AzureSlate = new(38, 48, 66);
    internal static readonly Color AzureDark = new(46, 84, 138);
    internal static readonly Color AzureMid = new(78, 136, 198);
    internal static readonly Color AzureHi = new(146, 202, 238);
    internal static readonly Color AzureTrim = new(226, 236, 246);
    internal static readonly Color AzureHot = new(68, 244, 255);
    internal static readonly Color AzureAmber = new(255, 196, 64);

    // Faction 2: Machine Legion & Siege Forge (Forged Brass + Cold Iron + Crimson Mantle + Hot Plasma Amber)
    internal static readonly Color ForgeBrassDark = new(82, 56, 34);
    internal static readonly Color ForgeBrassMid = new(148, 108, 54);
    internal static readonly Color ForgeBrassHi = new(212, 168, 88);
    internal static readonly Color ForgeIronDark = new(52, 56, 68);
    internal static readonly Color ForgeIronMid = new(96, 104, 120);
    internal static readonly Color ForgeIronHi = new(156, 166, 184);
    internal static readonly Color ForgeCrimson = new(152, 38, 46);
    internal static readonly Color ForgeHot = new(255, 166, 46);
    internal static readonly Color ForgeCore = new(255, 238, 162);

    // Capped client-side articulated death animation pool
    private struct DeathAnim
    {
        public bool Active;
        public OutridersUnitKind Kind;
        public Vector2 Pos;
        public Vector2 Vel;
        public int Facing;
        public int Tick;
        public int MaxTicks;
        public bool Heavy;
        public int Seed;
    }

    private const int MaxDeathAnims = 28;
    private static readonly DeathAnim[] _deaths = new DeathAnim[MaxDeathAnims];
    private static int _deathCursor;

    internal static void ClearDeaths()
    {
        Array.Clear(_deaths);
        _deathCursor = 0;
    }

    internal static void SpawnDeath(OutridersUnitKind kind, Vector2 center, Vector2 velocity, int facing, bool heavy = false)
    {
        if (Main.dedServ) return;
        int idx = _deathCursor;
        _deathCursor = (_deathCursor + 1) % MaxDeathAnims;
        int max = kind switch
        {
            OutridersUnitKind.ScrapTruck or OutridersUnitKind.SiegeAutomaton => 44,
            OutridersUnitKind.AzureSuit => 38,
            _ => 28
        };
        _deaths[idx] = new DeathAnim
        {
            Active = true,
            Kind = kind,
            Pos = center,
            Vel = new Vector2(Math.Clamp(velocity.X, -6f, 6f), Math.Clamp(velocity.Y, -6f, 3f)),
            Facing = facing >= 0 ? 1 : -1,
            Tick = 0,
            MaxTicks = max,
            Heavy = heavy,
            Seed = (int)(Main.GameUpdateCount + idx * 37)
        };
    }

    internal static void UpdateDeaths()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxDeathAnims; i++)
        {
            if (!_deaths[i].Active) continue;
            _deaths[i].Tick++;
            if (_deaths[i].Tick >= _deaths[i].MaxTicks)
            {
                _deaths[i].Active = false;
                continue;
            }
            if (_deaths[i].Tick == _deaths[i].MaxTicks / 2)
            {
                Color accent = _deaths[i].Kind switch
                {
                    OutridersUnitKind.ScrapRunner or OutridersUnitKind.ScrapSkirmisher or OutridersUnitKind.ScrapTruck => ScrapHot,
                    OutridersUnitKind.AzureDrone or OutridersUnitKind.AzureMarksman or OutridersUnitKind.AzureSuit => AzureHot,
                    _ => ForgeHot
                };
                if (_deaths[i].Kind is OutridersUnitKind.ScrapTruck or OutridersUnitKind.AzureSuit or OutridersUnitKind.SiegeAutomaton)
                {
                    BattleEffects.Burst(_deaths[i].Pos, accent, BattleEffects.Reduced ? 6 : 12, 5.2f);
                    BattleEffects.Kick(_deaths[i].Pos, 3.2f, 700f);
                }
            }
        }
    }

    internal static void DrawDeaths(SpriteBatch sb, Vector2 screenPos)
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxDeathAnims; i++)
        {
            ref var d = ref _deaths[i];
            if (!d.Active) continue;
            if (Main.LocalPlayer.DistanceSQ(d.Pos) > 1800f * 1800f) continue;

            float t = d.Tick / (float)d.MaxTicks;
            float fade = 1f - MathF.Pow(t, 1.7f);
            float flash = BattleEffects.Flash;
            int f = d.Facing;
            Vector2 p = d.Pos + new Vector2(d.Vel.X * d.Tick * 0.14f, 0f);

            switch (d.Kind)
            {
                case OutridersUnitKind.ScrapTruck:
                {
                    float split = t * 28f;
                    float turretY = -16f - MathF.Sin(Math.Min(1f, t * 1.25f) * MathHelper.Pi) * 58f + t * 14f;
                    float turretX = -f * t * 34f;
                    float scale = d.Heavy ? 1.18f : 1f;
                    // Front half nose-diving
                    Box(sb, screenPos, p + new Vector2(f * (14f + split * 0.5f), t * 6f), 32f * scale, 20f * scale, f * t * 0.42f, Ink * fade);
                    Box(sb, screenPos, p + new Vector2(f * (14f + split * 0.5f), t * 6f), 28f * scale, 16f * scale, f * t * 0.42f, ScrapRustMid * fade);
                    // Rear half tipping back
                    Box(sb, screenPos, p + new Vector2(-f * (16f + split * 0.6f), t * 4f), 30f * scale, 18f * scale, -f * t * 0.35f, Ink * fade);
                    Box(sb, screenPos, p + new Vector2(-f * (16f + split * 0.6f), t * 4f), 26f * scale, 14f * scale, -f * t * 0.35f, ScrapRustDark * fade);
                    // Flying roof turret spinning off
                    Vector2 turPos = p + new Vector2(turretX, turretY);
                    Box(sb, screenPos, turPos, 18f, 12f, t * 5.2f * f, Ink * fade);
                    Box(sb, screenPos, turPos, 14f, 8f, t * 5.2f * f, ScrapIronMid * fade);
                    // Detached spinning wheel
                    Vector2 wheelPos = p + new Vector2(f * (22f + t * 54f), 10f - MathF.Abs(MathF.Sin(t * 7f)) * 18f);
                    Box(sb, screenPos, wheelPos, 14f, 14f, t * 9f, Ink * fade);
                    Box(sb, screenPos, wheelPos, 8f, 8f, t * 9f, ScrapOchre * fade);
                    // Engine fireball core
                    if (t < 0.65f)
                    {
                        float r = 12f + t * 56f;
                        Ring(sb, screenPos, p - Vector2.UnitY * 6f, r, ScrapHot * (fade * flash), 4f, 12);
                        Box(sb, screenPos, p - Vector2.UnitY * (8f + t * 22f), 22f * (1f - t), 22f * (1f - t), 0f, ScrapCore * (fade * flash));
                    }
                    break;
                }
                case OutridersUnitKind.AzureDrone:
                {
                    // Spin-out spiral + clean cyan EMP pop
                    float angle = t * 10f * f;
                    Vector2 drift = new(MathF.Cos(angle) * (6f + t * 18f), t * 26f);
                    Vector2 dp = p + drift;
                    if (t < 0.55f)
                    {
                        Box(sb, screenPos, dp, 20f, 10f, angle * 0.4f, Ink * fade);
                        Box(sb, screenPos, dp, 16f, 6f, angle * 0.4f, AzureMid * fade);
                        Box(sb, screenPos, dp, 6f, 6f, 0f, AzureHot * (fade * flash));
                    }
                    else
                    {
                        float et = (t - 0.55f) / 0.45f;
                        Ring(sb, screenPos, dp, 8f + et * 30f, AzureHot * ((1f - et) * flash), 2f, 10);
                        for (int k = 0; k < 4; k++)
                        {
                            float a = k * MathHelper.PiOver2 + 0.4f;
                            Vector2 shard = dp + a.ToRotationVector2() * (6f + et * 26f);
                            Box(sb, screenPos, shard, 6f, 4f, a, AzureTrim * (1f - et));
                        }
                    }
                    break;
                }
                case OutridersUnitKind.AzureSuit:
                {
                    // Vertical thruster flare then armored plates parting cleanly
                    float lift = t < 0.4f ? -t * 48f : -19f + (t - 0.4f) * 38f;
                    Vector2 sp = p + new Vector2(0f, lift);
                    float sep = MathF.Max(0f, t - 0.35f) * 44f;
                    Box(sb, screenPos, sp + new Vector2(-sep, -6f), 18f, 24f, -t * 1.4f, Ink * fade);
                    Box(sb, screenPos, sp + new Vector2(-sep, -6f), 14f, 20f, -t * 1.4f, AzureMid * fade);
                    Box(sb, screenPos, sp + new Vector2(sep, -4f), 18f, 24f, t * 1.4f, Ink * fade);
                    Box(sb, screenPos, sp + new Vector2(sep, -4f), 14f, 20f, t * 1.4f, AzureHi * fade);
                    Ring(sb, screenPos, sp, 10f + t * 54f, AzureHot * (fade * flash), 4f, 14);
                    if (t < 0.5f)
                        Box(sb, screenPos, sp, 12f, 36f * (1f - t), 0f, AzureAmber * (fade * flash));
                    break;
                }
                case OutridersUnitKind.SiegeAutomaton:
                {
                    // Twin amber reactor overload -> brass plates & rising smoke column
                    float scale = d.Heavy ? 1.2f : 1f;
                    float spread = t * 38f * scale;
                    Box(sb, screenPos, p + new Vector2(-spread * 0.7f, -4f - t * 18f), 22f * scale, 20f * scale, -t * 2.2f, Ink * fade);
                    Box(sb, screenPos, p + new Vector2(-spread * 0.7f, -4f - t * 18f), 18f * scale, 16f * scale, -t * 2.2f, ForgeBrassMid * fade);
                    Box(sb, screenPos, p + new Vector2(spread * 0.7f, -8f - t * 12f), 20f * scale, 18f * scale, t * 2.5f, Ink * fade);
                    Box(sb, screenPos, p + new Vector2(spread * 0.7f, -8f - t * 12f), 16f * scale, 14f * scale, t * 2.5f, ForgeIronMid * fade);
                    // Rising smoke plume
                    Box(sb, screenPos, p - Vector2.UnitY * (14f + t * 44f), 24f * (0.6f + t * 0.6f), 16f, 0f, SmokeDark * (fade * 0.85f));
                    Ring(sb, screenPos, p - Vector2.UnitY * 6f, 12f + t * 62f, ForgeHot * (fade * flash), 4f, 14);
                    if (t < 0.45f)
                        Box(sb, screenPos, p - Vector2.UnitY * 8f, 26f * (1f - t), 26f * (1f - t), MathHelper.PiOver4, ForgeCore * (fade * flash));
                    break;
                }
                default:
                {
                    // Infantry / small walker tumble & burst
                    Color body = d.Kind switch
                    {
                        OutridersUnitKind.ScrapRunner or OutridersUnitKind.ScrapSkirmisher => ScrapHideMid,
                        OutridersUnitKind.AzureMarksman => AzureMid,
                        _ => ForgeBrassMid
                    };
                    Color hot = d.Kind switch
                    {
                        OutridersUnitKind.ScrapRunner or OutridersUnitKind.ScrapSkirmisher => ScrapHot,
                        OutridersUnitKind.AzureMarksman => AzureHot,
                        _ => ForgeHot
                    };
                    float arcY = -MathF.Sin(t * MathHelper.Pi) * 16f + t * 14f;
                    Vector2 bp = p + new Vector2(-f * t * 22f, arcY);
                    Box(sb, screenPos, bp, 18f, 12f, -f * (0.4f + t * 2.1f), Ink * fade);
                    Box(sb, screenPos, bp, 14f, 8f, -f * (0.4f + t * 2.1f), body * fade);
                    Box(sb, screenPos, bp + new Vector2(f * (8f + t * 16f), -6f - t * 14f), 8f, 4f, t * 5f, hot * (fade * flash));
                    if (t < 0.5f)
                        Ring(sb, screenPos, p, 6f + t * 26f, hot * (fade * flash * 0.85f), 2f, 8);
                    break;
                }
            }
        }
    }

    // =========================================================================
    // Low-Level 2x2 Pixel Primitives (Zero Allocations, Zero Begin/End)
    // =========================================================================

    internal static Vector2 Snap2(Vector2 v) =>
        new(MathF.Round(v.X * 0.5f) * 2f, MathF.Round(v.Y * 0.5f) * 2f);

    internal static float Snap2(float v) => MathF.Round(v * 0.5f) * 2f;

    internal static void Box(SpriteBatch sb, Vector2 screenPos, Vector2 worldCenter, float w, float h, float rot, Color col)
    {
        if (Main.dedServ || col.A == 0 || w <= 0f || h <= 0f) return;
        Vector2 pos = Snap2(worldCenter) - screenPos;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            pos,
            new Rectangle(0, 0, 1, 1),
            col,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, Snap2(w)), MathF.Max(2f, Snap2(h))),
            SpriteEffects.None,
            0f);
    }

    internal static void OutlinedBox(SpriteBatch sb, Vector2 screenPos, Vector2 worldCenter, float w, float h, float rot, Color fill, Color outline)
    {
        Box(sb, screenPos, worldCenter, w + 4f, h + 4f, rot, outline);
        Box(sb, screenPos, worldCenter, w, h, rot, fill);
    }

    internal static void Line(SpriteBatch sb, Vector2 screenPos, Vector2 from, Vector2 to, Color col, float thickness)
    {
        if (Main.dedServ || col.A == 0 || thickness <= 0f) return;
        Vector2 a = Snap2(from);
        Vector2 b = Snap2(to);
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len < 0.5f) return;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            a - screenPos,
            new Rectangle(0, 0, 1, 1),
            col,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, MathF.Max(2f, Snap2(thickness))),
            SpriteEffects.None,
            0f);
    }

    internal static void Ring(SpriteBatch sb, Vector2 screenPos, Vector2 center, float radius, Color col, float thickness = 2f, int edges = 12)
    {
        if (Main.dedServ || radius <= 2f || col.A == 0) return;
        Vector2 prev = center + new Vector2(radius, 0f);
        for (int i = 1; i <= edges; i++)
        {
            float a = MathHelper.TwoPi * i / edges;
            Vector2 next = center + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius);
            Line(sb, screenPos, prev, next, col, thickness);
            prev = next;
        }
    }

    internal static void UiBox(SpriteBatch sb, Vector2 screenCenter, float w, float h, float rot, Color col)
    {
        if (Main.dedServ || col.A == 0 || w <= 0f || h <= 0f) return;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            new Vector2(MathF.Round(screenCenter.X), MathF.Round(screenCenter.Y)),
            new Rectangle(0, 0, 1, 1),
            col,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, Snap2(w)), MathF.Max(2f, Snap2(h))),
            SpriteEffects.None,
            0f);
    }

    internal static void LayerBox(ref PlayerDrawSet d, Vector2 screenCenter, float w, float h, float rot, Color col)
    {
        if (col.A == 0 || w <= 0f || h <= 0f) return;
        d.DrawDataCache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            new Vector2(Snap2(screenCenter.X), Snap2(screenCenter.Y)),
            new Rectangle(0, 0, 1, 1),
            col,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, Snap2(w)), MathF.Max(2f, Snap2(h))),
            SpriteEffects.None,
            0));
    }

    private static Color Lit(Color baseCol, Color lightColor, float emissive = 0.25f)
    {
        Color lit = new(
            (byte)(baseCol.R * lightColor.R / 255),
            (byte)(baseCol.G * lightColor.G / 255),
            (byte)(baseCol.B * lightColor.B / 255),
            baseCol.A);
        return Color.Lerp(lit, baseCol, emissive);
    }

    // =========================================================================
    // Enemy Unit Renderers (All 9 Units: Idle/March, Rush, Hurt, Damaged)
    // =========================================================================

    internal static void DrawEnemy(
        SpriteBatch sb,
        Vector2 screenPos,
        NPC npc,
        OutridersUnitKind kind,
        Color lightColor,
        int state,
        int stateTimer,
        int hurtTicks,
        bool damaged,
        bool heavyVariant,
        float walkPhase)
    {
        if (Main.dedServ) return;

        int f = npc.spriteDirection >= 0 ? 1 : -1;
        bool hurt = hurtTicks > 0;
        bool telegraph = state == 1;
        bool rushing = state == 2;
        float flash = BattleEffects.Flash;
        float hurtKick = hurt ? -f * (hurtTicks * 0.7f) : 0f;
        float hurtTilt = hurt ? -f * 0.14f : 0f;
        Color tint = hurt ? Color.Lerp(lightColor, Color.White, 0.75f * flash) : lightColor;
        Vector2 c = npc.Center + new Vector2(hurtKick, 0f);
        Vector2 feet = npc.Bottom + new Vector2(hurtKick, 0f);

        switch (kind)
        {
            case OutridersUnitKind.ScrapRunner:
                DrawScrapRunner(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.ScrapSkirmisher:
                DrawScrapSkirmisher(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.ScrapTruck:
                DrawScrapTruck(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, heavyVariant, walkPhase, stateTimer, hurtTilt, flash);
                break;
            case OutridersUnitKind.AzureDrone:
                DrawAzureDrone(sb, screenPos, c, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.AzureMarksman:
                DrawAzureMarksman(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.AzureSuit:
                DrawAzureSuit(sb, screenPos, c, f, tint, telegraph, rushing, damaged, walkPhase, stateTimer, hurtTilt, flash);
                break;
            case OutridersUnitKind.ServoSkitter:
                DrawServoSkitter(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.CoilWalker:
                DrawCoilWalker(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, walkPhase, hurtTilt, flash);
                break;
            case OutridersUnitKind.SiegeAutomaton:
                DrawSiegeAutomaton(sb, screenPos, feet, f, tint, telegraph, rushing, damaged, heavyVariant, walkPhase, stateTimer, hurtTilt, flash);
                break;
        }
    }

    private static void DrawScrapRunner(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float stride = MathF.Sin(walk * 0.35f);
        float lean = rushing ? f * 0.28f : telegraph ? -f * 0.14f : f * 0.10f;
        float rot = lean + hurtTilt;
        float bob = MathF.Abs(stride) * 3f;
        Vector2 body = feet + new Vector2(0f, -18f - bob);

        // Legs
        OutlinedBox(sb, screenPos, feet + new Vector2(-4f + stride * 6f, -6f), 6f, 10f, 0f, Lit(ScrapRustDark, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(4f - stride * 6f, -6f), 6f, 10f, 0f, Lit(ScrapIronDark, light), Ink);

        // Hunched torso + ochre scrap chestplate
        OutlinedBox(sb, screenPos, body, 18f, 16f, rot, Lit(ScrapHideMid, light), Ink);
        Box(sb, screenPos, body + new Vector2(f * 2f, -2f), 12f, 8f, rot, Lit(damaged ? ScrapRustDark : ScrapOchre, light));

        // Shoulder pauldron (blown off when damaged)
        if (!damaged)
            OutlinedBox(sb, screenPos, body + new Vector2(-f * 7f, -7f), 10f, 8f, rot, Lit(ScrapRustHi, light), Ink);
        else if ((Main.GameUpdateCount / 8) % 2 == 0)
            Box(sb, screenPos, body + new Vector2(-f * 6f, -12f), 6f, 6f, 0f, SmokeDark * 0.8f);

        // Jaw/Helm head with glowing red-orange eye
        Vector2 head = body + new Vector2(f * 6f, -9f);
        OutlinedBox(sb, screenPos, head, 12f, 10f, rot, Lit(ScrapHideDark, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 3f, -1f), 4f, 2f, 0f, ScrapHot * flash);

        // Heavy scrap cleaver raised on telegraph, thrust forward on rush
        float bladeRot = telegraph ? -f * 1.15f : rushing ? f * 0.15f : f * 0.45f;
        Vector2 hand = body + new Vector2(f * (rushing ? 14f : 9f), telegraph ? -10f : -2f);
        OutlinedBox(sb, screenPos, hand, 18f, 6f, bladeRot, Lit(ScrapIronMid, light), Ink);
        Box(sb, screenPos, hand + new Vector2(f * 4f, 0f), 10f, 2f, bladeRot, rushing ? ScrapCore : ScrapOchre);

        if (telegraph)
            Ring(sb, screenPos, head, 14f, ScrapHot * (0.85f * flash), 2f, 8);
    }

    private static void DrawScrapSkirmisher(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float stride = MathF.Sin(walk * 0.25f);
        float rot = hurtTilt + (rushing ? -f * 0.08f : 0f);
        Vector2 body = feet + new Vector2(0f, -24f - MathF.Abs(stride) * 2f);

        // Heavy boots
        OutlinedBox(sb, screenPos, feet + new Vector2(-6f + stride * 5f, -7f), 8f, 12f, 0f, Lit(ScrapIronDark, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(6f - stride * 5f, -7f), 8f, 12f, 0f, Lit(ScrapRustDark, light), Ink);

        // Back ammo drum
        OutlinedBox(sb, screenPos, body + new Vector2(-f * 11f, -4f), 10f, 16f, rot, Lit(ScrapRustMid, light), Ink);
        if (!damaged)
            Box(sb, screenPos, body + new Vector2(-f * 11f, -8f), 6f, 4f, 0f, Lit(ScrapOchre, light));

        // Broad armored torso
        OutlinedBox(sb, screenPos, body, 22f, 20f, rot, Lit(ScrapRustDark, light), Ink);
        Box(sb, screenPos, body + new Vector2(f * 2f, -3f), 14f, 10f, rot, Lit(ScrapRustHi, light));

        // Iron bucket visor helm
        Vector2 head = body + new Vector2(f * 3f, -13f);
        OutlinedBox(sb, screenPos, head, 14f, 12f, rot, Lit(ScrapIronMid, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 3f, 0f), 6f, 2f, 0f, ScrapHot * flash);

        // Underslung heavy scrap flak-gun
        Vector2 gun = body + new Vector2(f * 16f, 1f);
        OutlinedBox(sb, screenPos, gun, 24f, 8f, rot, Lit(ScrapIronDark, light), Ink);
        Box(sb, screenPos, gun + new Vector2(f * 6f, -2f), 10f, 2f, rot, Lit(ScrapOchre, light));

        if (telegraph)
            Box(sb, screenPos, gun + new Vector2(f * 14f, 0f), 8f, 8f, MathHelper.PiOver4, ScrapCore * flash);
        if (damaged && (Main.GameUpdateCount / 6) % 2 == 0)
            Box(sb, screenPos, body + new Vector2(-f * 10f, -15f), 8f, 6f, 0f, ScrapHot * 0.8f);
    }

    private static void DrawScrapTruck(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, bool heavy, float walk, int stateTimer, float hurtTilt, float flash)
    {
        float s = heavy ? 1.18f : 1f;
        float rumble = MathF.Sin(Main.GameUpdateCount * (rushing ? 1.1f : 0.45f)) * (rushing ? 2f : 1f);
        float rot = hurtTilt + (rushing ? -f * 0.04f : 0f);
        Vector2 hull = feet + new Vector2(0f, -24f * s + rumble);

        // Exhaust stacks at rear
        Vector2 stack = hull + new Vector2(-f * 28f * s, -16f * s);
        OutlinedBox(sb, screenPos, stack, 6f * s, 20f * s, 0f, Lit(ScrapIronDark, light), Ink);
        if (rushing || telegraph)
        {
            float flameH = (rushing ? 22f : 12f) + (Main.GameUpdateCount % 4) * 3f;
            Box(sb, screenPos, stack + new Vector2(-f * 2f, -12f * s - flameH * 0.4f), 8f, flameH, -f * 0.25f, ScrapHot * flash);
            Box(sb, screenPos, stack + new Vector2(-f * 2f, -12f * s - flameH * 0.25f), 4f, flameH * 0.5f, -f * 0.25f, ScrapCore * flash);
        }

        // Main riveted chassis bed
        OutlinedBox(sb, screenPos, hull, 74f * s, 22f * s, rot, Lit(ScrapRustDark, light), Ink);
        Box(sb, screenPos, hull + new Vector2(0f, -3f * s), 68f * s, 10f * s, rot, Lit(ScrapRustMid, light));
        // Ochre warpaint stripes
        Box(sb, screenPos, hull + new Vector2(f * 12f * s, -2f * s), 18f * s, 6f * s, rot, Lit(ScrapOchre, light));
        if (heavy)
            Box(sb, screenPos, hull + new Vector2(-f * 14f * s, -2f * s), 14f * s, 6f * s, rot, Lit(ScrapHot, light, 0.5f));

        // Armored cab
        Vector2 cab = hull + new Vector2(f * 10f * s, -16f * s);
        OutlinedBox(sb, screenPos, cab, 28f * s, 18f * s, rot, Lit(ScrapRustHi, light), Ink);
        Box(sb, screenPos, cab + new Vector2(f * 8f * s, -1f * s), 10f * s, 6f * s, 0f, Ink);
        Box(sb, screenPos, cab + new Vector2(f * 9f * s, -1f * s), 6f * s, 2f * s, 0f, (telegraph || rushing ? ScrapCore : ScrapHot) * flash);

        // Top swivel flak turret on rear deck
        Vector2 turret = hull + new Vector2(-f * 14f * s, -18f * s);
        OutlinedBox(sb, screenPos, turret, 20f * s, 12f * s, 0f, Lit(ScrapIronMid, light), Ink);
        OutlinedBox(sb, screenPos, turret + new Vector2(f * 14f * s, -2f * s), 20f * s, 6f * s, 0f, Lit(ScrapIronDark, light), Ink);

        // Front spiked ram-plow
        Vector2 plow = hull + new Vector2(f * 42f * s, 4f * s);
        OutlinedBox(sb, screenPos, plow, 14f * s, 20f * s, f * 0.25f, Lit(ScrapIronMid, light), Ink);
        Box(sb, screenPos, plow + new Vector2(f * 6f * s, -4f * s), 8f * s, 4f * s, 0f, rushing ? ScrapCore : ScrapOchre);
        Box(sb, screenPos, plow + new Vector2(f * 7f * s, 4f * s), 8f * s, 4f * s, 0f, rushing ? ScrapCore : ScrapOchre);

        // Damaged visual tells: cracked hood, blazing engine core & wobbling front wheel
        if (damaged)
        {
            Box(sb, screenPos, hull + new Vector2(f * 20f * s, -8f * s), 12f * s, 8f * s, 0f, Ink);
            Box(sb, screenPos, hull + new Vector2(f * 20f * s, -8f * s), 8f * s, 4f * s, 0f, ScrapHot * flash);
            if ((Main.GameUpdateCount / 5) % 2 == 0)
                Box(sb, screenPos, cab + new Vector2(f * 10f * s, -16f * s), 10f, 10f, 0f, SmokeDark * 0.85f);
        }

        // Twin heavy spoked wheels
        float wheelSpin = walk * 0.4f;
        float wobble = damaged ? MathF.Sin(Main.GameUpdateCount * 0.8f) * 2f : 0f;
        DrawWheel(sb, screenPos, feet + new Vector2(-f * 22f * s, -10f * s), 18f * s, wheelSpin, light);
        DrawWheel(sb, screenPos, feet + new Vector2(f * 22f * s, -10f * s + wobble), 18f * s, wheelSpin, light);

        // Telegraph ram-lane cue
        if (telegraph)
        {
            float charge = Math.Clamp(stateTimer / 44f, 0f, 1f);
            Line(sb, screenPos, feet + new Vector2(f * 44f * s, -10f), feet + new Vector2(f * (90f + charge * 90f), -10f), ScrapHot * (0.65f * flash), 4f);
            Ring(sb, screenPos, plow, 18f - charge * 8f, ScrapCore * flash, 2f, 10);
        }
    }

    private static void DrawWheel(SpriteBatch sb, Vector2 screenPos, Vector2 center, float size, float spin, Color light)
    {
        OutlinedBox(sb, screenPos, center, size, size, 0f, Lit(ScrapIronDark, light), Ink);
        Box(sb, screenPos, center, size * 0.56f, size * 0.56f, spin, Lit(ScrapRustMid, light));
        Box(sb, screenPos, center, size * 0.25f, size * 0.25f, 0f, Lit(ScrapOchre, light));
    }

    private static void DrawAzureDrone(
        SpriteBatch sb, Vector2 screenPos, Vector2 c, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float bob = MathF.Sin(walk * 0.16f) * 3f;
        float tilt = (rushing ? f * 0.26f : f * 0.08f) + hurtTilt + (damaged ? MathF.Sin(Main.GameUpdateCount * 0.6f) * 0.12f : 0f);
        Vector2 p = c + new Vector2(0f, bob);

        // Twin ventral thruster glow
        Box(sb, screenPos, p + new Vector2(-6f, 7f), 4f, rushing ? 10f : 6f, 0f, AzureHot * (0.8f * flash));
        Box(sb, screenPos, p + new Vector2(6f, 7f), 4f, rushing ? 10f : 6f, 0f, AzureHot * (0.8f * flash));

        // Clean ceramic saucer dome (3-tier shading)
        OutlinedBox(sb, screenPos, p, 26f, 10f, tilt, Lit(AzureDark, light), Ink);
        Box(sb, screenPos, p + new Vector2(0f, -2f), 20f, 6f, tilt, Lit(AzureMid, light));
        Box(sb, screenPos, p + new Vector2(f * 2f, -4f), 12f, 2f, tilt, Lit(AzureTrim, light));

        // Dorsal sensor antenna
        Line(sb, screenPos, p + new Vector2(-f * 6f, -5f), p + new Vector2(-f * 10f, -15f), Lit(AzureTrim, light), 2f);
        Box(sb, screenPos, p + new Vector2(-f * 10f, -15f), 4f, 4f, 0f, (telegraph ? AzureAmber : AzureHot) * flash);

        // Central optical lens + underslung carbine pod
        Box(sb, screenPos, p + new Vector2(f * 6f, 0f), 6f, 4f, tilt, Ink);
        Box(sb, screenPos, p + new Vector2(f * 6f, 0f), 4f, 2f, tilt, (telegraph ? AzureAmber : AzureHot) * flash);
        OutlinedBox(sb, screenPos, p + new Vector2(f * 4f, 6f), 10f, 4f, tilt, Lit(AzureSlate, light), Ink);

        if (damaged && (Main.GameUpdateCount / 6) % 2 == 0)
            Box(sb, screenPos, p + new Vector2(-f * 4f, -6f), 6f, 4f, 0f, AzureAmber * flash);
        if (telegraph)
            Ring(sb, screenPos, p, 16f, AzureHot * (0.75f * flash), 2f, 10);
    }

    private static void DrawAzureMarksman(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float stride = MathF.Sin(walk * 0.28f);
        float rot = hurtTilt + (rushing ? f * 0.14f : 0f);
        Vector2 body = feet + new Vector2(0f, -23f - MathF.Abs(stride) * 2f);

        // Agile ceramic greaves
        OutlinedBox(sb, screenPos, feet + new Vector2(-4f + stride * 6f, -7f), 6f, 12f, 0f, Lit(AzureSlate, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(4f - stride * 6f, -7f), 6f, 12f, 0f, Lit(AzureDark, light), Ink);

        // Compact jet-pack
        OutlinedBox(sb, screenPos, body + new Vector2(-f * 9f, -2f), 8f, 14f, rot, Lit(AzureSlate, light), Ink);
        if (rushing)
            Box(sb, screenPos, body + new Vector2(-f * 10f, 8f), 4f, 12f, 0f, AzureHot * flash);

        // Torso & angular shoulder shield plate
        OutlinedBox(sb, screenPos, body, 16f, 18f, rot, Lit(AzureMid, light), Ink);
        Box(sb, screenPos, body + new Vector2(f * 2f, -3f), 10f, 6f, rot, Lit(AzureTrim, light));
        if (!damaged)
            OutlinedBox(sb, screenPos, body + new Vector2(-f * 6f, -6f), 8f, 10f, rot, Lit(AzureHi, light), Ink);

        // Smooth slotted helmet + amber optic
        Vector2 head = body + new Vector2(f * 2f, -12f);
        OutlinedBox(sb, screenPos, head, 12f, 10f, rot, Lit(AzureTrim, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 3f, 0f), 4f, 2f, 0f, (telegraph ? AzureHot : AzureAmber) * flash);

        // Long-barrel pulse carbine
        Vector2 rifle = body + new Vector2(f * 15f, -1f);
        OutlinedBox(sb, screenPos, rifle, 24f, 6f, rot, Lit(AzureSlate, light), Ink);
        Box(sb, screenPos, rifle + new Vector2(f * 4f, -1f), 14f, 2f, rot, AzureHot * (telegraph ? flash : 0.55f));
    }

    private static void DrawAzureSuit(
        SpriteBatch sb, Vector2 screenPos, Vector2 c, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, int stateTimer, float hurtTilt, float flash)
    {
        float hover = MathF.Sin(walk * 0.14f) * 4f;
        float lean = (rushing ? f * 0.22f : f * 0.05f) + hurtTilt;
        Vector2 p = c + new Vector2(0f, hover);

        // Twin dorsal vector jet-vanes + thruster flames
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 vane = p + new Vector2(-f * 16f + s * 4f, -16f);
            OutlinedBox(sb, screenPos, vane, 12f, 24f, -f * 0.22f + lean, Lit(AzureDark, light), Ink);
            Box(sb, screenPos, vane + new Vector2(0f, -6f), 6f, 6f, 0f, Lit(AzureTrim, light));
            float flameH = (rushing ? 28f : 14f) + (Main.GameUpdateCount % 3) * 3f;
            Box(sb, screenPos, vane + new Vector2(-f * 2f, 12f + flameH * 0.4f), 6f, flameH, 0f, AzureHot * (0.85f * flash));
            Box(sb, screenPos, vane + new Vector2(-f * 2f, 10f + flameH * 0.25f), 2f, flameH * 0.5f, 0f, Color.White * flash);
        }

        // Articulated mecha legs tucked in flight
        OutlinedBox(sb, screenPos, p + new Vector2(-f * 6f, 20f), 10f, 18f, f * 0.22f, Lit(AzureSlate, light), Ink);
        OutlinedBox(sb, screenPos, p + new Vector2(f * 8f, 18f), 10f, 18f, f * 0.12f, Lit(AzureDark, light), Ink);

        // Armored battlesuit chest block (3-value ceramic cobalt + white trim)
        OutlinedBox(sb, screenPos, p, 30f, 28f, lean, Lit(AzureDark, light), Ink);
        Box(sb, screenPos, p + new Vector2(f * 2f, -4f), 24f, 14f, lean, Lit(AzureMid, light));
        Box(sb, screenPos, p + new Vector2(f * 4f, -8f), 16f, 4f, lean, Lit(AzureTrim, light));
        // Central chest gyro core
        Box(sb, screenPos, p + new Vector2(f * 4f, 0f), 6f, 6f, 0f, (damaged ? AzureAmber : AzureHot) * flash);

        // Shoulder micro-missile pod
        Vector2 pod = p + new Vector2(-f * 6f, -20f);
        OutlinedBox(sb, screenPos, pod, 16f, 12f, lean, Lit(AzureSlate, light), Ink);
        Box(sb, screenPos, pod + new Vector2(f * 4f, -2f), 4f, 2f, 0f, AzureAmber * flash);
        Box(sb, screenPos, pod + new Vector2(f * 4f, 2f), 4f, 2f, 0f, AzureAmber * flash);

        // Sensor head block with glowing vertical visor
        Vector2 head = p + new Vector2(f * 6f, -18f);
        OutlinedBox(sb, screenPos, head, 12f, 12f, lean, Lit(AzureTrim, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 4f, 0f), 4f, 6f, 0f, (telegraph ? AzureHot : AzureAmber) * flash);

        // Forearm twin rail-lance cannon
        Vector2 arm = p + new Vector2(f * 22f, 2f);
        OutlinedBox(sb, screenPos, arm, 30f, 10f, lean, Lit(AzureSlate, light), Ink);
        Box(sb, screenPos, arm + new Vector2(f * 6f, -3f), 18f, 2f, lean, Lit(AzureHi, light));
        Box(sb, screenPos, arm + new Vector2(f * 8f, 0f), 16f, 2f, lean, AzureHot * (telegraph || rushing ? flash : 0.65f));

        if (damaged && (Main.GameUpdateCount / 5) % 2 == 0)
            Box(sb, screenPos, p + new Vector2(-f * 14f, -26f), 10f, 8f, 0f, SmokeLight * 0.8f);

        if (telegraph)
        {
            float t = Math.Clamp(stateTimer / 38f, 0f, 1f);
            Ring(sb, screenPos, arm + new Vector2(f * 16f, 0f), 18f - t * 10f, AzureHot * flash, 2f, 12);
        }
    }

    private static void DrawServoSkitter(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float scurry = MathF.Sin(walk * 0.55f);
        Vector2 body = feet + new Vector2(0f, -10f - MathF.Abs(scurry) * 2f);

        // 4 brass articulated spider legs (1 missing when damaged)
        int legCount = damaged ? 3 : 4;
        for (int i = 0; i < legCount; i++)
        {
            float sx = (i - 1.5f) * 8f;
            float lift = (i % 2 == 0 ? scurry : -scurry) * 3f;
            Vector2 knee = body + new Vector2(sx * 0.8f, -2f + lift);
            Vector2 toe = feet + new Vector2(sx * 1.2f, -2f);
            Line(sb, screenPos, body, knee, Ink, 4f);
            Line(sb, screenPos, body, knee, Lit(ForgeBrassMid, light), 2f);
            Line(sb, screenPos, knee, toe, Ink, 4f);
            Line(sb, screenPos, knee, toe, Lit(ForgeIronMid, light), 2f);
        }

        // Brass carapace dome + crimson stripe + hot amber optic
        OutlinedBox(sb, screenPos, body, 18f, 12f, hurtTilt, Lit(ForgeBrassDark, light), Ink);
        Box(sb, screenPos, body + new Vector2(0f, -2f), 12f, 4f, hurtTilt, Lit(ForgeBrassHi, light));
        Box(sb, screenPos, body + new Vector2(f * 6f, 0f), 4f, 4f, 0f, (telegraph || rushing ? ForgeCore : ForgeHot) * flash);

        // Front arc-prod pincer
        Line(sb, screenPos, body + new Vector2(f * 8f, 0f), body + new Vector2(f * 16f, -4f), rushing ? ForgeCore : Lit(ForgeIronHi, light), 2f);
        if (telegraph)
            Ring(sb, screenPos, body + new Vector2(f * 14f, -2f), 8f, ForgeHot * flash, 2f, 8);
    }

    private static void DrawCoilWalker(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, float walk, float hurtTilt, float flash)
    {
        float stride = MathF.Sin(walk * 0.26f);
        float rot = hurtTilt;
        Vector2 body = feet + new Vector2(0f, -24f - MathF.Abs(stride) * 2f);

        // Piston legs
        OutlinedBox(sb, screenPos, feet + new Vector2(-5f + stride * 5f, -7f), 6f, 12f, 0f, Lit(ForgeIronDark, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(5f - stride * 5f, -7f), 6f, 12f, 0f, Lit(ForgeBrassDark, light), Ink);

        // Crimson mantle + brass breastplate
        OutlinedBox(sb, screenPos, body + new Vector2(-f * 4f, 2f), 14f, 20f, rot, Lit(ForgeCrimson, light), Ink);
        OutlinedBox(sb, screenPos, body + new Vector2(f * 2f, -2f), 16f, 16f, rot, Lit(ForgeBrassMid, light), Ink);
        Box(sb, screenPos, body + new Vector2(f * 4f, -4f), 8f, 6f, rot, Lit(ForgeBrassHi, light));

        // Hooded bronze optic helm
        Vector2 head = body + new Vector2(f * 2f, -13f);
        OutlinedBox(sb, screenPos, head, 12f, 12f, rot, Lit(ForgeCrimson, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 4f, 0f), 4f, 4f, 0f, (telegraph ? ForgeCore : ForgeHot) * flash);

        // Dorsal power coil
        Vector2 coil = body + new Vector2(-f * 9f, -10f);
        OutlinedBox(sb, screenPos, coil, 8f, 16f, rot, Lit(ForgeIronMid, light), Ink);
        Box(sb, screenPos, coil + new Vector2(0f, -4f), 4f, 4f, 0f, ForgeHot * flash);

        // Long voltaic arc-rifle
        Vector2 gun = body + new Vector2(f * 16f, -2f);
        OutlinedBox(sb, screenPos, gun, 26f, 6f, rot, Lit(ForgeIronDark, light), Ink);
        Box(sb, screenPos, gun + new Vector2(f * 8f, 0f), 10f, 2f, rot, (telegraph || rushing ? ForgeCore : ForgeHot) * flash);

        if (damaged && (Main.GameUpdateCount / 5) % 2 == 0)
            Box(sb, screenPos, coil + new Vector2(0f, -10f), 6f, 6f, 0f, SmokeLight * 0.8f);
    }

    private static void DrawSiegeAutomaton(
        SpriteBatch sb, Vector2 screenPos, Vector2 feet, int f, Color light,
        bool telegraph, bool rushing, bool damaged, bool heavy, float walk, int stateTimer, float hurtTilt, float flash)
    {
        float s = heavy ? 1.2f : 1f;
        float stride = MathF.Sin(walk * 0.18f);
        float bob = MathF.Abs(stride) * 2.5f;
        float rot = hurtTilt + (rushing ? f * 0.08f : 0f);
        Vector2 torso = feet + new Vector2(0f, -38f * s - bob);

        // Heavy armored treads / quad-walker legs
        OutlinedBox(sb, screenPos, feet + new Vector2(-14f * s + stride * 6f, -12f * s), 14f * s, 22f * s, 0f, Lit(ForgeIronDark, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(14f * s - stride * 6f, -12f * s), 14f * s, 22f * s, 0f, Lit(ForgeBrassDark, light), Ink);
        OutlinedBox(sb, screenPos, feet + new Vector2(0f, -6f * s), 44f * s, 10f * s, 0f, Lit(ForgeIronMid, light), Ink);

        // Massive riveted brass & crimson hull
        OutlinedBox(sb, screenPos, torso, 44f * s, 34f * s, rot, Lit(ForgeBrassDark, light), Ink);
        Box(sb, screenPos, torso + new Vector2(0f, -4f * s), 36f * s, 18f * s, rot, Lit(ForgeBrassMid, light));
        Box(sb, screenPos, torso + new Vector2(f * 4f * s, -10f * s), 24f * s, 6f * s, rot, Lit(ForgeBrassHi, light));
        Box(sb, screenPos, torso + new Vector2(-f * 12f * s, 2f * s), 12f * s, 18f * s, rot, Lit(ForgeCrimson, light));

        // Exposed amber furnace core (glows intensely when damaged!)
        float coreSize = damaged ? 14f * s : 8f * s;
        Box(sb, screenPos, torso + new Vector2(f * 6f * s, 2f * s), coreSize + 4f, coreSize + 4f, 0f, Ink);
        Box(sb, screenPos, torso + new Vector2(f * 6f * s, 2f * s), coreSize, coreSize, 0f, (damaged ? ForgeCore : ForgeHot) * flash);

        // Shoulder siege mortar launcher
        Vector2 mortar = torso + new Vector2(-f * 10f * s, -22f * s);
        OutlinedBox(sb, screenPos, mortar, 22f * s, 14f * s, -f * 0.45f, Lit(ForgeIronMid, light), Ink);
        Box(sb, screenPos, mortar + new Vector2(f * 8f * s, -6f * s), 6f * s, 6f * s, 0f, (telegraph ? ForgeCore : ForgeHot) * flash);

        // Domed automaton visor head
        Vector2 head = torso + new Vector2(f * 8f * s, -18f * s);
        OutlinedBox(sb, screenPos, head, 16f * s, 12f * s, rot, Lit(ForgeIronHi, light), Ink);
        Box(sb, screenPos, head + new Vector2(f * 4f * s, 0f), 6f * s, 4f * s, 0f, ForgeCore * flash);

        // Heavy forward siege claw-cannon
        Vector2 arm = torso + new Vector2(f * 26f * s, 4f * s);
        OutlinedBox(sb, screenPos, arm, 26f * s, 14f * s, rot, Lit(ForgeIronDark, light), Ink);
        Box(sb, screenPos, arm + new Vector2(f * 10f * s, -4f * s), 10f * s, 4f * s, 0f, rushing ? ForgeCore : Lit(ForgeBrassHi, light));
        Box(sb, screenPos, arm + new Vector2(f * 10f * s, 4f * s), 10f * s, 4f * s, 0f, rushing ? ForgeCore : Lit(ForgeBrassHi, light));

        if (damaged && (Main.GameUpdateCount / 4) % 2 == 0)
            Box(sb, screenPos, torso + new Vector2(-f * 4f * s, -28f * s), 12f, 10f, 0f, SmokeDark * 0.85f);

        if (telegraph)
        {
            float charge = Math.Clamp(stateTimer / 44f, 0f, 1f);
            Ring(sb, screenPos, mortar, 20f - charge * 10f, ForgeHot * flash, 2f, 12);
            Ring(sb, screenPos, arm + new Vector2(f * 12f * s, 0f), 14f * charge + 4f, ForgeCore * flash, 2f, 10);
        }
    }

    // =========================================================================
    // Artillery Assembly Site (Event 2 Interactive Set Piece — 0..100%)
    // =========================================================================

    internal static void DrawArtilleryAssemblySite(
        SpriteBatch sb, Vector2 screenPos, Vector2 ground, int assemblyPct, int integrityPct,
        int fireVisualTicks, bool weldingActive, float aimAngle)
    {
        if (Main.dedServ) return;
        float flash = BattleEffects.Flash;
        int stage = assemblyPct >= 67 ? 2 : assemblyPct >= 34 ? 1 : 0;
        Color light = Color.Lerp(Lighting.GetColor(ground.ToTileCoordinates()), Color.White, 0.45f);

        // Assembly zone ground brackets (non-destructive visual markers)
        Color zoneCol = weldingActive ? new Color(116, 244, 152) : ForgeHot;
        Line(sb, screenPos, ground + new Vector2(-130f, -2f), ground + new Vector2(-110f, -2f), zoneCol * 0.78f, 4f);
        Line(sb, screenPos, ground + new Vector2(110f, -2f), ground + new Vector2(130f, -2f), zoneCol * 0.78f, 4f);
        Line(sb, screenPos, ground + new Vector2(-130f, -2f), ground + new Vector2(-130f, -18f), zoneCol * 0.65f, 2f);
        Line(sb, screenPos, ground + new Vector2(130f, -2f), ground + new Vector2(130f, -18f), zoneCol * 0.65f, 2f);

        // Stage 0+: Heavy Steel Pad & Stabilizer Legs
        OutlinedBox(sb, screenPos, ground + new Vector2(0f, -6f), 84f, 10f, 0f, Lit(ForgeIronDark, light), Ink);
        OutlinedBox(sb, screenPos, ground + new Vector2(-38f, -8f), 16f, 14f, -0.25f, Lit(ForgeBrassDark, light), Ink);
        OutlinedBox(sb, screenPos, ground + new Vector2(38f, -8f), 16f, 14f, 0.25f, Lit(ForgeBrassDark, light), Ink);
        Box(sb, screenPos, ground + new Vector2(0f, -8f), 64f, 4f, 0f, Lit(ForgeBrassMid, light));

        // Stage 1+: Turret Ring, Breech Housing & Amber Capacitor Coils
        if (stage >= 1)
        {
            OutlinedBox(sb, screenPos, ground + new Vector2(0f, -24f), 46f, 24f, 0f, Lit(ForgeBrassMid, light), Ink);
            Box(sb, screenPos, ground + new Vector2(0f, -26f), 34f, 12f, 0f, Lit(ForgeIronMid, light));
            Box(sb, screenPos, ground + new Vector2(-14f, -24f), 8f, 12f, 0f, ForgeHot * (0.85f * flash));
            Box(sb, screenPos, ground + new Vector2(14f, -24f), 8f, 12f, 0f, ForgeHot * (0.85f * flash));
        }
        else
        {
            // Blueprint hologram wireframe for Stage 1
            float pulse = 0.32f + 0.18f * MathF.Sin(Main.GameUpdateCount * 0.12f);
            Box(sb, screenPos, ground + new Vector2(0f, -24f), 44f, 20f, 0f, ForgeHot * (pulse * flash));
        }

        // Stage 2: Full Twin-Rail Siege Artillery Barrel
        Vector2 pivot = ground + new Vector2(0f, -34f);
        if (stage >= 2)
        {
            float recoil = fireVisualTicks > 0 ? fireVisualTicks * 1.1f : 0f;
            Vector2 dir = aimAngle.ToRotationVector2();
            Vector2 bCenter = pivot + dir * (30f - recoil);
            OutlinedBox(sb, screenPos, bCenter, 60f, 14f, aimAngle, Lit(ForgeIronDark, light), Ink);
            Box(sb, screenPos, bCenter + new Vector2(-dir.Y, dir.X) * 3f, 52f, 4f, aimAngle, Lit(ForgeBrassHi, light));
            Box(sb, screenPos, bCenter, 44f, 2f, aimAngle, (assemblyPct >= 100 || fireVisualTicks > 0 ? ForgeCore : ForgeHot) * flash);

            if (fireVisualTicks > 8)
            {
                Vector2 muzzle = pivot + dir * (62f - recoil);
                Ring(sb, screenPos, muzzle, (16 - fireVisualTicks) * 4f + 8f, ForgeCore * flash, 4f, 12);
                Box(sb, screenPos, muzzle, 18f, 18f, aimAngle, ForgeHot * flash);
            }
        }
        else if (stage == 1)
        {
            float pulse = 0.28f + 0.16f * MathF.Sin(Main.GameUpdateCount * 0.15f);
            Line(sb, screenPos, pivot, pivot + new Vector2(36f, -34f), ForgeHot * (pulse * flash), 8f);
        }

        // Active welding spark flare
        if (weldingActive && (Main.GameUpdateCount / 3) % 2 == 0)
        {
            float wx = MathF.Sin(Main.GameUpdateCount * 0.7f) * 24f;
            Vector2 weldPos = ground + new Vector2(wx, -16f - stage * 10f);
            Box(sb, screenPos, weldPos, 8f, 8f, MathHelper.PiOver4, ForgeCore * flash);
            Ring(sb, screenPos, weldPos, 10f, zoneCol * (0.7f * flash), 2f, 8);
        }

        // Compact world-space bars above Rig (Assembly + Integrity)
        Vector2 barAnchor = ground + new Vector2(0f, -74f);
        WorldBar(sb, screenPos, barAnchor, assemblyPct / 100f, ForgeHot, 36f);
        WorldBar(sb, screenPos, barAnchor + new Vector2(0f, 10f), integrityPct / 100f, integrityPct < 35 ? new Color(238, 72, 54) : new Color(116, 244, 152), 36f);
    }

    internal static void DrawOrdnanceCell(SpriteBatch sb, Vector2 screenPos, Vector2 worldPos, int seed)
    {
        if (Main.dedServ) return;
        float bob = MathF.Sin(Main.GameUpdateCount * 0.12f + seed) * 4f;
        Vector2 p = worldPos + new Vector2(0f, -14f + bob);
        float flash = BattleEffects.Flash;
        Ring(sb, screenPos, p, 12f + MathF.Sin(Main.GameUpdateCount * 0.15f + seed) * 2f, ForgeHot * (0.6f * flash), 2f, 8);
        OutlinedBox(sb, screenPos, p, 12f, 16f, 0f, ForgeBrassMid, Ink);
        Box(sb, screenPos, p, 6f, 8f, 0f, ForgeCore * flash);
    }

    internal static void WorldBar(SpriteBatch sb, Vector2 screenPos, Vector2 center, float ratio, Color fill, float halfW)
    {
        float clamped = Math.Clamp(ratio, 0f, 1f);
        Box(sb, screenPos, center, halfW * 2f + 4f, 8f, 0f, Ink);
        Box(sb, screenPos, center, halfW * 2f, 4f, 0f, new Color(26, 28, 36));
        float fw = halfW * 2f * clamped;
        if (fw >= 2f)
            Box(sb, screenPos, center + new Vector2(-halfW + fw * 0.5f, 0f), fw, 4f, 0f, fill);
    }

    // =========================================================================
    // Deployable Friendly Siege Artillery Battery (Machine #3)
    // =========================================================================

    internal static void DrawAllyArtillery(SpriteBatch sb, Vector2 screenPos, Vector2 bottom, float aimAngle, int recoilTicks, int lifeRatioTicks, Color light)
    {
        if (Main.dedServ) return;
        float flash = BattleEffects.Flash;
        Vector2 pivot = bottom + new Vector2(0f, -26f);
        Vector2 dir = aimAngle.ToRotationVector2();
        float recoil = recoilTicks * 0.9f;

        // Heavy stabilized chassis
        OutlinedBox(sb, screenPos, bottom + new Vector2(0f, -5f), 54f, 10f, 0f, Lit(ForgeIronDark, light), Ink);
        OutlinedBox(sb, screenPos, bottom + new Vector2(-26f, -6f), 12f, 10f, -0.3f, Lit(ForgeBrassDark, light), Ink);
        OutlinedBox(sb, screenPos, bottom + new Vector2(26f, -6f), 12f, 10f, 0.3f, Lit(ForgeBrassDark, light), Ink);

        // Breech turret block
        OutlinedBox(sb, screenPos, bottom + new Vector2(0f, -18f), 32f, 18f, 0f, Lit(ForgeBrassMid, light), Ink);
        Box(sb, screenPos, bottom + new Vector2(0f, -18f), 20f, 8f, 0f, Lit(ForgeIronMid, light));
        Box(sb, screenPos, bottom + new Vector2(0f, -18f), 6f, 6f, 0f, ForgeHot * flash);

        // Elevating twin-rail barrel
        Vector2 barrel = pivot + dir * (22f - recoil);
        OutlinedBox(sb, screenPos, barrel, 42f, 10f, aimAngle, Lit(ForgeIronDark, light), Ink);
        Box(sb, screenPos, barrel + new Vector2(-dir.Y, dir.X) * 2f, 34f, 2f, aimAngle, Lit(ForgeBrassHi, light));
        Box(sb, screenPos, barrel, 28f, 2f, aimAngle, (recoilTicks > 0 ? ForgeCore : ForgeHot) * flash);

        if (recoilTicks > 5)
        {
            Vector2 muzzle = pivot + dir * (44f - recoil);
            Ring(sb, screenPos, muzzle, (12 - recoilTicks) * 3f + 6f, ForgeCore * flash, 2f, 10);
        }
    }

    // =========================================================================
    // Player Rideable Machines (PlayerDrawLayer — Zero Begin/End)
    // =========================================================================

    internal static void DrawPlayerScrapRigBack(ref PlayerDrawSet d, Vector2 footScreen, int f, Color light, int turboTicks)
    {
        // Rear roll-cage & exhaust stack behind the seated player
        Vector2 cabBack = footScreen + new Vector2(-f * 14f, -34f);
        LayerBox(ref d, cabBack, 18f, 26f, 0f, Ink);
        LayerBox(ref d, cabBack, 14f, 22f, 0f, Lit(ScrapRustDark, light));

        Vector2 stack = footScreen + new Vector2(-f * 26f, -40f);
        LayerBox(ref d, stack, 8f, 22f, 0f, Ink);
        LayerBox(ref d, stack, 4f, 18f, 0f, Lit(ScrapIronDark, light));

        if (turboTicks > 0)
        {
            float fh = 16f + (Main.GameUpdateCount % 4) * 4f;
            LayerBox(ref d, stack + new Vector2(-f * 2f, -14f - fh * 0.4f), 8f, fh, -f * 0.2f, ScrapHot * BattleEffects.Flash);
            LayerBox(ref d, stack + new Vector2(-f * 2f, -14f - fh * 0.25f), 4f, fh * 0.5f, -f * 0.2f, ScrapCore * BattleEffects.Flash);
        }
    }

    internal static void DrawPlayerScrapRigFront(ref PlayerDrawSet d, Vector2 footScreen, int f, Color light, float wheelSpin, int turboTicks, int recoilTicks, float squash)
    {
        float ySquash = squash * 2f;
        Vector2 hull = footScreen + new Vector2(0f, -18f + ySquash);

        // Armored chassis body
        LayerBox(ref d, hull, 68f, 20f, 0f, Ink);
        LayerBox(ref d, hull, 64f, 16f, 0f, Lit(ScrapRustMid, light));
        LayerBox(ref d, hull + new Vector2(f * 10f, -2f), 20f, 6f, 0f, Lit(ScrapOchre, light));

        // Front hood + spiked ram-plow
        Vector2 hood = footScreen + new Vector2(f * 24f, -24f + ySquash);
        LayerBox(ref d, hood, 22f, 14f, 0f, Ink);
        LayerBox(ref d, hood, 18f, 10f, 0f, Lit(ScrapRustHi, light));

        Vector2 plow = footScreen + new Vector2(f * 38f, -14f + ySquash);
        LayerBox(ref d, plow, 14f, 20f, f * 0.22f, Ink);
        LayerBox(ref d, plow, 10f, 16f, f * 0.22f, Lit(ScrapIronMid, light));
        Color spikeCol = turboTicks > 0 ? ScrapCore : ScrapOchre;
        LayerBox(ref d, plow + new Vector2(f * 6f, -4f), 8f, 4f, 0f, spikeCol);
        LayerBox(ref d, plow + new Vector2(f * 6f, 4f), 8f, 4f, 0f, spikeCol);

        // Roof twin-flak gun mount
        Vector2 gun = footScreen + new Vector2(f * (8f - recoilTicks * 0.8f), -46f + ySquash);
        LayerBox(ref d, gun, 24f, 10f, 0f, Ink);
        LayerBox(ref d, gun, 20f, 6f, 0f, Lit(ScrapIronMid, light));
        LayerBox(ref d, gun + new Vector2(f * 6f, 0f), 8f, 2f, 0f, recoilTicks > 0 ? ScrapCore : ScrapHot);

        // Twin heavy spoked wheels
        Vector2 rearW = footScreen + new Vector2(-f * 20f, -8f);
        Vector2 frontW = footScreen + new Vector2(f * 20f, -8f);
        LayerBox(ref d, rearW, 18f, 18f, 0f, Ink);
        LayerBox(ref d, rearW, 14f, 14f, 0f, Lit(ScrapIronDark, light));
        LayerBox(ref d, rearW, 8f, 8f, wheelSpin, Lit(ScrapOchre, light));
        LayerBox(ref d, frontW, 18f, 18f, 0f, Ink);
        LayerBox(ref d, frontW, 14f, 14f, 0f, Lit(ScrapIronDark, light));
        LayerBox(ref d, frontW, 8f, 8f, wheelSpin, Lit(ScrapOchre, light));
    }

    internal static void DrawPlayerJetSuit(ref PlayerDrawSet d, Vector2 centerScreen, int f, Color light, bool jetting, int dashTicks, int recoilTicks, float tilt)
    {
        float flash = BattleEffects.Flash;
        // Twin dorsal vector jet-vanes
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 vane = centerScreen + new Vector2(-f * 14f + s * 3f, -10f);
            LayerBox(ref d, vane, 12f, 24f, -f * 0.24f + tilt, Ink);
            LayerBox(ref d, vane, 8f, 20f, -f * 0.24f + tilt, Lit(AzureDark, light));
            LayerBox(ref d, vane + new Vector2(0f, -6f), 6f, 4f, 0f, Lit(AzureTrim, light));
            if (jetting || dashTicks > 0)
            {
                float fh = (dashTicks > 0 ? 28f : 16f) + (Main.GameUpdateCount % 3) * 4f;
                LayerBox(ref d, vane + new Vector2(-f * 2f, 12f + fh * 0.4f), 6f, fh, 0f, AzureHot * (0.9f * flash));
                LayerBox(ref d, vane + new Vector2(-f * 2f, 10f + fh * 0.25f), 2f, fh * 0.5f, 0f, Color.White * flash);
            }
        }

        // Articulated armored suit legs
        LayerBox(ref d, centerScreen + new Vector2(-f * 5f, 18f), 12f, 18f, tilt + f * 0.14f, Ink);
        LayerBox(ref d, centerScreen + new Vector2(-f * 5f, 18f), 8f, 14f, tilt + f * 0.14f, Lit(AzureSlate, light));
        LayerBox(ref d, centerScreen + new Vector2(f * 6f, 18f), 12f, 18f, tilt + f * 0.08f, Ink);
        LayerBox(ref d, centerScreen + new Vector2(f * 6f, 18f), 8f, 14f, tilt + f * 0.08f, Lit(AzureMid, light));

        // Ceramic cobalt torso + white chest chevron + cyan reactor core
        LayerBox(ref d, centerScreen, 26f, 26f, tilt, Ink);
        LayerBox(ref d, centerScreen, 22f, 22f, tilt, Lit(AzureMid, light));
        LayerBox(ref d, centerScreen + new Vector2(f * 3f, -6f), 14f, 4f, tilt, Lit(AzureTrim, light));
        LayerBox(ref d, centerScreen + new Vector2(f * 4f, 0f), 6f, 6f, 0f, (dashTicks > 0 ? AzureAmber : AzureHot) * flash);

        // Angular battlesuit helmet & visor
        Vector2 head = centerScreen + new Vector2(f * 4f, -18f);
        LayerBox(ref d, head, 14f, 14f, tilt, Ink);
        LayerBox(ref d, head, 10f, 10f, tilt, Lit(AzureTrim, light));
        LayerBox(ref d, head + new Vector2(f * 3f, 0f), 4f, 6f, 0f, AzureHot * flash);

        // Forearm twin rail-lance
        Vector2 gun = centerScreen + new Vector2(f * (18f - recoilTicks * 0.9f), 2f);
        LayerBox(ref d, gun, 26f, 10f, tilt, Ink);
        LayerBox(ref d, gun, 22f, 6f, tilt, Lit(AzureSlate, light));
        LayerBox(ref d, gun + new Vector2(f * 5f, 0f), 14f, 2f, tilt, (recoilTicks > 0 ? Color.White : AzureHot) * flash);
    }

    // =========================================================================
    // Custom 2x2 Pixel Item Icons (Inventory & World Drop)
    // =========================================================================

    internal static void DrawItemIcon(SpriteBatch sb, OutridersItemIconKind kind, Vector2 center, Color tint, float rot, float scale)
    {
        if (Main.dedServ) return;
        float s = MathF.Max(0.55f, scale);
        Color Mul(Color c) => new(
            (byte)(c.R * tint.R / 255),
            (byte)(c.G * tint.G / 255),
            (byte)(c.B * tint.B / 255),
            (byte)(c.A * tint.A / 255));

        switch (kind)
        {
            case OutridersItemIconKind.ScrapAlloy:
                UiBox(sb, center, 22f * s, 18f * s, rot + 0.1f, Mul(Ink));
                UiBox(sb, center, 18f * s, 14f * s, rot + 0.1f, Mul(ScrapRustMid));
                UiBox(sb, center + new Vector2(-3f, -2f) * s, 10f * s, 4f * s, rot + 0.1f, Mul(ScrapOchre));
                UiBox(sb, center + new Vector2(5f, 3f) * s, 4f * s, 4f * s, rot, Mul(ScrapIronMid));
                break;

            case OutridersItemIconKind.RigCore:
                UiBox(sb, center, 22f * s, 22f * s, rot, Mul(Ink));
                UiBox(sb, center, 18f * s, 18f * s, rot, Mul(ScrapIronDark));
                UiBox(sb, center, 12f * s, 12f * s, rot + MathHelper.PiOver4, Mul(ScrapRustHi));
                UiBox(sb, center, 6f * s, 6f * s, rot, Mul(ScrapHot));
                break;

            case OutridersItemIconKind.AzureOptic:
                UiBox(sb, center, 20f * s, 20f * s, rot + MathHelper.PiOver4, Mul(Ink));
                UiBox(sb, center, 16f * s, 16f * s, rot + MathHelper.PiOver4, Mul(AzureMid));
                UiBox(sb, center, 10f * s, 10f * s, rot, Mul(AzureTrim));
                UiBox(sb, center, 4f * s, 4f * s, rot, Mul(AzureHot));
                break;

            case OutridersItemIconKind.JetHarnessCore:
                UiBox(sb, center, 24f * s, 18f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(-6f, 0f) * s, 8f * s, 16f * s, rot, Mul(AzureDark));
                UiBox(sb, center + new Vector2(6f, 0f) * s, 8f * s, 16f * s, rot, Mul(AzureDark));
                UiBox(sb, center, 12f * s, 10f * s, rot, Mul(AzureTrim));
                UiBox(sb, center, 6f * s, 6f * s, rot, Mul(AzureHot));
                break;

            case OutridersItemIconKind.CogPlate:
                UiBox(sb, center, 22f * s, 22f * s, rot, Mul(Ink));
                UiBox(sb, center, 18f * s, 18f * s, rot, Mul(ForgeBrassMid));
                UiBox(sb, center, 12f * s, 12f * s, rot + MathHelper.PiOver4, Mul(ForgeBrassHi));
                UiBox(sb, center, 6f * s, 6f * s, rot, Mul(ForgeCrimson));
                break;

            case OutridersItemIconKind.ArtilleryCore:
                UiBox(sb, center, 24f * s, 18f * s, rot, Mul(Ink));
                UiBox(sb, center, 20f * s, 14f * s, rot, Mul(ForgeIronDark));
                UiBox(sb, center, 14f * s, 8f * s, rot, Mul(ForgeBrassHi));
                UiBox(sb, center, 6f * s, 6f * s, rot, Mul(ForgeHot));
                break;

            case OutridersItemIconKind.ScrapRigKey:
                // Iconic miniature Scrap Ram-Truck silhouette
                UiBox(sb, center + new Vector2(0f, 1f) * s, 28f * s, 14f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(0f, 1f) * s, 24f * s, 10f * s, rot, Mul(ScrapRustMid));
                UiBox(sb, center + new Vector2(3f, -5f) * s, 12f * s, 8f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(3f, -5f) * s, 8f * s, 4f * s, rot, Mul(ScrapOchre));
                UiBox(sb, center + new Vector2(12f, 2f) * s, 6f * s, 10f * s, rot, Mul(ScrapHot));
                UiBox(sb, center + new Vector2(-8f, 7f) * s, 8f * s, 8f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(8f, 7f) * s, 8f * s, 8f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(-8f, 7f) * s, 4f * s, 4f * s, rot, Mul(ScrapOchre));
                UiBox(sb, center + new Vector2(8f, 7f) * s, 4f * s, 4f * s, rot, Mul(ScrapOchre));
                break;

            case OutridersItemIconKind.JetSuitBeacon:
                // Iconic miniature Azure Jet Combat Suit + Drone icon
                UiBox(sb, center + new Vector2(-7f, -2f) * s, 8f * s, 18f * s, rot - 0.15f, Mul(Ink));
                UiBox(sb, center + new Vector2(-7f, -2f) * s, 4f * s, 14f * s, rot - 0.15f, Mul(AzureDark));
                UiBox(sb, center, 16f * s, 18f * s, rot, Mul(Ink));
                UiBox(sb, center, 12f * s, 14f * s, rot, Mul(AzureMid));
                UiBox(sb, center + new Vector2(2f, -4f) * s, 8f * s, 4f * s, rot, Mul(AzureTrim));
                UiBox(sb, center + new Vector2(2f, 1f) * s, 4f * s, 4f * s, rot, Mul(AzureHot));
                UiBox(sb, center + new Vector2(10f, -8f) * s, 10f * s, 6f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(10f, -8f) * s, 6f * s, 2f * s, rot, Mul(AzureHot));
                break;

            case OutridersItemIconKind.ArtilleryBeacon:
                // Iconic miniature Siege Artillery Battery icon
                UiBox(sb, center + new Vector2(0f, 7f) * s, 26f * s, 8f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(0f, 7f) * s, 22f * s, 4f * s, rot, Mul(ForgeIronMid));
                UiBox(sb, center + new Vector2(-2f, 1f) * s, 16f * s, 10f * s, rot, Mul(Ink));
                UiBox(sb, center + new Vector2(-2f, 1f) * s, 12f * s, 6f * s, rot, Mul(ForgeBrassMid));
                UiBox(sb, center + new Vector2(6f, -6f) * s, 20f * s, 8f * s, rot - 0.55f, Mul(Ink));
                UiBox(sb, center + new Vector2(6f, -6f) * s, 16f * s, 4f * s, rot - 0.55f, Mul(ForgeBrassHi));
                UiBox(sb, center + new Vector2(12f, -10f) * s, 4f * s, 4f * s, rot, Mul(ForgeHot));
                break;
        }
    }
}
