using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class ConvoyArtSystem : ModSystem
{
    private const int MaxFxTracers = 48;
    private const int MaxFxBlasts = 28;
    private const int MaxFxPings = 12;

    private struct VisualShot
    {
        public bool Active;
        public ConvoyShellKind Kind;
        public Vector2 Start, Dest, Pos, PrevPos;
        public float ArcHeight;
        public int Age, MaxAge;
    }

    private struct VisualBlast
    {
        public bool Active;
        public ConvoyShellKind Kind;
        public Vector2 Pos;
        public float Radius;
        public int Age, MaxAge;
    }

    private struct VisualPing
    {
        public bool Active;
        public Vector2 Pos;
        public Color Color;
        public int Age, MaxAge;
        public float MaxRadius;
    }

    private static readonly VisualShot[] _shots = new VisualShot[MaxFxTracers];
    private static readonly VisualBlast[] _blasts = new VisualBlast[MaxFxBlasts];
    private static readonly VisualPing[] _pings = new VisualPing[MaxFxPings];

    // Unified 2x2 pixel-art palette (3-value clusters + bold ink + hot accent)
    private static readonly Color Ink = new(22, 15, 36);
    private static readonly Color GuardDark = new(40, 52, 48);
    private static readonly Color GuardMid = new(68, 86, 76);
    private static readonly Color GuardLight = new(116, 138, 124);

    private static readonly Color ArmorDeep = new(44, 48, 60);
    private static readonly Color ArmorMid = new(82, 92, 108);
    private static readonly Color ArmorRim = new(138, 150, 168);

    private static readonly Color TreadDark = new(28, 28, 36);
    private static readonly Color TreadCleat = new(74, 78, 92);

    private static readonly Color GoldDark = new(158, 98, 38);
    private static readonly Color GoldMid = new(218, 154, 56);
    private static readonly Color GoldBright = new(252, 212, 104);

    private static readonly Color FlashHot = new(255, 126, 68);
    private static readonly Color FlashCore = new(255, 240, 194);
    private static readonly Color LasCrimson = new(255, 86, 74);
    private static readonly Color CyanGlow = new(88, 224, 255);
    private static readonly Color BannerRed = new(196, 44, 54);
    private static readonly Color HiveChitin = new(96, 38, 124);
    private static readonly Color HiveBio = new(238, 72, 148);
    private static readonly Color SmokeDark = new(34, 30, 42);
    private static readonly Color SmokeWarm = new(92, 68, 58);

    internal static void ClearPools()
    {
        Array.Clear(_shots);
        Array.Clear(_blasts);
        Array.Clear(_pings);
    }

    public override void OnWorldUnload() => ClearPools();

    internal static void OnFireEvent(ConvoyShellKind kind, Vector2 start, Vector2 dest, int flightTicks, byte sourceUnit)
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (Main.LocalPlayer.DistanceSQ(start) > 2400f * 2400f && Main.LocalPlayer.DistanceSQ(dest) > 2400f * 2400f)
            return;

        for (int i = 0; i < MaxFxTracers; i++)
        {
            if (_shots[i].Active) continue;
            bool isArc = kind is ConvoyShellKind.TankCannon or ConvoyShellKind.Earthshaker
                or ConvoyShellKind.FragGrenade or ConvoyShellKind.OverclockShell;
            float arc = kind switch
            {
                ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell => 150f,
                ConvoyShellKind.FragGrenade => 58f,
                ConvoyShellKind.TankCannon => 24f,
                _ => 0f
            };
            if (isArc && !Collision.CanHitLine(start, 2, 2, Vector2.Lerp(start, dest, 0.5f) - Vector2.UnitY * (arc * 0.65f), 2, 2))
                arc = MathF.Min(arc, 34f);

            _shots[i] = new VisualShot
            {
                Active = true,
                Kind = kind,
                Start = start,
                Dest = dest,
                Pos = start,
                PrevPos = start,
                ArcHeight = arc,
                Age = 0,
                MaxAge = Math.Max(6, flightTicks)
            };
            break;
        }

        string sound = kind switch
        {
            ConvoyShellKind.LasBolt => "Las",
            ConvoyShellKind.HeavyBolter => "Bolt",
            ConvoyShellKind.TankCannon => "Strike",
            ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell => "Missile",
            _ => "Burst"
        };
        float vol = kind switch
        {
            ConvoyShellKind.LasBolt => 0.34f,
            ConvoyShellKind.HeavyBolter => 0.42f,
            ConvoyShellKind.TankCannon => 0.68f,
            ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell => 0.78f,
            _ => 0.50f
        };
        float pitch = kind == ConvoyShellKind.Earthshaker ? -0.35f : kind == ConvoyShellKind.TankCannon ? -0.22f : 0f;
        BattleEffects.Play(sound, start, vol, pitch, limit: 3);

        if (kind is ConvoyShellKind.TankCannon or ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell)
        {
            BattleEffects.Kick(start, kind == ConvoyShellKind.TankCannon ? 3.2f : 4.8f, 1100f);
            EngineEffects.SpawnSmoke(start, BattleEffects.Reduced ? 2 : 5, 12f, 1.4f, SmokeDark, SmokeWarm, 10f, 34);
        }
    }

    internal static void OnImpactEvent(ConvoyShellKind kind, Vector2 pos, float radius)
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (Main.LocalPlayer.DistanceSQ(pos) > 2400f * 2400f) return;

        for (int i = 0; i < MaxFxBlasts; i++)
        {
            if (_blasts[i].Active) continue;
            _blasts[i] = new VisualBlast
            {
                Active = true,
                Kind = kind,
                Pos = pos,
                Radius = Math.Clamp(radius, 28f, 150f),
                Age = 0,
                MaxAge = kind is ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell ? 26 : 18
            };
            break;
        }

        bool heavy = kind is ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell;
        BattleEffects.Play(heavy ? "Burst" : "Strike", pos, heavy ? 0.80f : 0.56f, heavy ? -0.28f : -0.10f, limit: 3);
        BattleEffects.Kick(pos, heavy ? 6.2f : 3.0f, 1300f);
        BattleEffects.Sparks(pos, heavy ? DustID.Torch : DustID.Smoke, heavy ? 14 : 7, heavy ? 6.5f : 3.5f, 1.25f);
        Color outer = kind == ConvoyShellKind.OverclockShell ? new Color(255, 96, 54) : GoldMid;
        EngineEffects.SpawnShockwave(pos, 12f, radius * 0.92f, outer, FlashCore, heavy ? 22 : 14, grounded: true);
        EngineEffects.SpawnDebris(pos, BattleEffects.Reduced ? 4 : (heavy ? 12 : 6), 2.5f, heavy ? 7.5f : 5.0f, SmokeDark, FlashHot, -4.5f);
        if (heavy)
            EngineEffects.SpawnScorch(pos, radius * 0.45f, FlashHot, 180);
    }

    internal static void OnOrderCueEvent(byte cueId, Vector2 pos)
    {
        if (Main.dedServ || Main.gameMenu) return;

        Color c = cueId switch
        {
            0 => GoldBright,
            1 => CyanGlow,
            2 => FlashHot,
            3 => new Color(138, 240, 174),
            10 => new Color(255, 118, 64),
            30 => GoldBright,
            31 => Color.IndianRed,
            _ => GoldMid
        };

        for (int i = 0; i < MaxFxPings; i++)
        {
            if (_pings[i].Active) continue;
            _pings[i] = new VisualPing
            {
                Active = true,
                Pos = pos,
                Color = c,
                Age = 0,
                MaxAge = cueId == 10 ? 48 : 32,
                MaxRadius = cueId == 10 ? 126f : 84f
            };
            break;
        }

        string sound = cueId switch
        {
            10 => "Lock",
            30 => "Honours",
            31 => "Defeat",
            3 => "Supply",
            _ => "Ready"
        };
        BattleEffects.Play(sound, pos, 0.62f, 0f, limit: 2);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;

        for (int i = 0; i < MaxFxTracers; i++)
        {
            ref var s = ref _shots[i];
            if (!s.Active) continue;
            s.PrevPos = s.Pos;
            s.Age++;
            float t = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            Vector2 lin = Vector2.Lerp(s.Start, s.Dest, t);
            s.Pos = new Vector2(lin.X, lin.Y - 4f * t * (1f - t) * s.ArcHeight);
            if (s.Age >= s.MaxAge) s.Active = false;
        }

        for (int i = 0; i < MaxFxBlasts; i++)
        {
            if (!_blasts[i].Active) continue;
            if (++_blasts[i].Age >= _blasts[i].MaxAge) _blasts[i].Active = false;
        }

        for (int i = 0; i < MaxFxPings; i++)
        {
            if (!_pings[i].Active) continue;
            if (++_pings[i].Age >= _pings[i].MaxAge) _pings[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.gameMenu || TextureAssets.MagicPixel?.Value == null)
            return;

        var sys = ConvoySystem.Current;
        bool hasColumn = sys != null && sys.HasActiveColumn
            && Main.LocalPlayer.DistanceSQ(sys.GetColumnCenter()) < 2600f * 2600f;

        bool hasFx = false;
        for (int i = 0; i < MaxFxTracers && !hasFx; i++) if (_shots[i].Active) hasFx = true;
        for (int i = 0; i < MaxFxBlasts && !hasFx; i++) if (_blasts[i].Active) hasFx = true;
        for (int i = 0; i < MaxFxPings && !hasFx; i++) if (_pings[i].Active) hasFx = true;
        if (!hasColumn && !hasFx) return;

        var sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            bool reduced = BattleEffects.Reduced;
            float flash = BattleEffects.Flash;

            if (hasColumn)
            {
                if (sys.Mode == ConvoyMode.Operation)
                    DrawVirtualRouteAndNodes(sb, sys, reduced, flash);

                // Draw vehicles first (background lane), then infantry in front for clean layering
                for (int i = 0; i < sys.UnitCount; i++)
                {
                    ref readonly var u = ref sys.Units[i];
                    if (u.Active && u.IsVehicle)
                        DrawUnit(sb, in u, sys, reduced, flash);
                }
                for (int i = 0; i < sys.UnitCount; i++)
                {
                    ref readonly var u = ref sys.Units[i];
                    if (u.Active && u.IsInfantry)
                        DrawUnit(sb, in u, sys, reduced, flash);
                }

                DrawAuspexSpotReticle(sb, sys, flash);
                if (sys.EruptionWarnTick > 0)
                    DrawEruptionTelegraph(sb, sys.EruptionWarnPos, sys.EruptionWarnTick, flash);
            }

            DrawShotsAndReticles(sb, reduced, flash);
            DrawBlasts(sb, reduced, flash);
            DrawPings(sb, flash);
        }
        finally
        {
            sb.End();
        }
    }

    // =========================================================================
    // Virtual Route Chevrons & Stage III Hive Bio-Spore Pylons
    // =========================================================================

    private static void DrawVirtualRouteAndNodes(SpriteBatch sb, ConvoySystem sys, bool reduced, float flash)
    {
        float time = Main.GameUpdateCount * 0.08f;
        for (int i = 0; i < sys.WaypointCount; i++)
        {
            ref readonly var wp = ref sys.Waypoints[i];
            float sx = wp.Pos.X - Main.screenPosition.X;
            if (sx < -220f || sx > Main.screenWidth + 220f) continue;

            float gx = Snap2(wp.Pos.X);
            float gy = Snap2(wp.Pos.Y);

            if (wp.HasNode && wp.NodeHp > 0)
            {
                DrawHiveBioNode(sb, gx, gy, wp.NodeHp, wp.NodeMaxHp, i == sys.CurrentWaypoint, time, flash);
                continue;
            }

            // Imperial Waypoint Beacon / Route Banner
            bool activeWp = i == sys.CurrentWaypoint;
            Color accent = wp.Reached ? new Color(138, 238, 172) : activeWp ? GoldBright : ArmorRim;
            RectWorld(sb, gx - 4f, gy - 36f, 8f, 36f, Ink * 0.88f);
            RectWorld(sb, gx - 2f, gy - 34f, 4f, 34f, ArmorMid);
            RectWorld(sb, gx + 2f, gy - 34f, 14f, 10f, Ink * 0.9f);
            RectWorld(sb, gx + 2f, gy - 32f, 12f, 6f, accent * (activeWp ? (0.80f + 0.20f * MathF.Sin(time * 2f)) : 0.72f));

            if (activeWp && !reduced)
            {
                float bob = MathF.Sin(time * 1.8f) * 4f;
                BoxWorld(sb, gx, gy - 46f + bob, 10f, 4f, accent * (0.85f * flash));
                BoxWorld(sb, gx, gy - 42f + bob, 6f, 4f, FlashCore * (0.85f * flash));
            }
        }

        // Off-screen directional tell for the active Stage III Hive Bio-Node so players never lose the objective in adjacent chambers.
        Vector2 activeNode = sys.ActiveBioNodePosition;
        if (sys.ActiveStage == 2 && activeNode != Vector2.Zero)
        {
            Vector2 nodeScreen = activeNode - Vector2.UnitY * 28f - Main.screenPosition;
            if (nodeScreen.X < 32f || nodeScreen.X > Main.screenWidth - 32f)
            {
                int side = nodeScreen.X < 32f ? -1 : 1;
                float edgeX = Main.screenPosition.X + (side < 0 ? 44f : Main.screenWidth - 44f);
                float edgeY = Main.screenPosition.Y + Math.Clamp(nodeScreen.Y, 120f, MathF.Max(120f, Main.screenHeight - 90f));
                float pulse = 0.65f + 0.35f * MathF.Sin(time * 2.4f);
                float bob = side * MathF.Sin(time * 2.4f) * 4f;
                BoxWorld(sb, edgeX + bob, edgeY, 18f, 18f, Ink * 0.9f);
                BoxWorld(sb, edgeX + bob, edgeY, 12f, 12f, HiveBio * (pulse * flash));
                BoxWorld(sb, edgeX + bob + side * 12f, edgeY, 8f, 8f, Ink * 0.9f);
                BoxWorld(sb, edgeX + bob + side * 12f, edgeY, 4f, 4f, GoldBright * (pulse * flash));
            }
        }
    }

    private static void DrawHiveBioNode(
        SpriteBatch sb, float gx, float gy, int hp, int maxHp, bool isCurrent, float time, float flash)
    {
        float pulse = 0.55f + 0.45f * MathF.Sin(time * 1.9f);
        // Stepped organic chitin spire (2x2 pixel clusters)
        SlopedPlinth(sb, gx, gy + 2f, 52f, 34f, 16f, Ink, HiveChitin, new Color(138, 62, 168), 0.95f);
        SlopedPlinth(sb, gx, gy - 14f, 34f, 20f, 26f, Ink, HiveChitin, new Color(152, 74, 186), 0.95f);
        SlopedPlinth(sb, gx, gy - 40f, 20f, 8f, 18f, Ink, new Color(132, 46, 134), HiveBio, 0.95f);

        // Pulsing bioluminescent core
        BoxWorld(sb, gx, gy - 26f, 12f, 14f, Ink);
        BoxWorld(sb, gx, gy - 26f, 8f, 10f, HiveBio * (0.78f + 0.22f * pulse));
        BoxWorld(sb, gx, gy - 26f, 4f, 6f, FlashCore * (pulse * flash));

        // Readable HP bar above the Bio-Node
        float frac = Math.Clamp(hp / (float)Math.Max(1, maxHp), 0f, 1f);
        DrawWorldBar(sb, gx, gy - 68f, 52f, 6f, frac, isCurrent ? HiveBio : ArmorRim);
        if (isCurrent)
            BattleEffects.Sight(new Vector2(gx, gy - 28f), 28f + pulse * 4f, GoldBright * 0.72f, time * 0.6f);
    }

    // =========================================================================
    // Unit Silhouette Renderers (Infantry, Battle Tank, Supply Rig, Artillery)
    // =========================================================================

    private static void DrawUnit(SpriteBatch sb, in ConvoyUnit u, ConvoySystem sys, bool reduced, float flash)
    {
        float sx = u.Pos.X - Main.screenPosition.X;
        if (sx < -160f || sx > Main.screenWidth + 160f) return;

        float gx = Snap2(u.Pos.X);
        float gy = Snap2(u.Pos.Y);
        Color light = SampleTint(u.Pos - Vector2.UnitY * 20f, u.HurtTick > 0);

        if (!u.Alive)
        {
            DrawDisabledWreck(sb, gx, gy, u.IsVehicle, light, reduced);
            return;
        }

        // Grav-hover / Jump-pack assist thruster plumes when traversing rooms, ledges, or gaps
        if (u.HoverTick > 0)
            DrawHoverJets(sb, gx, gy, u.IsVehicle, flash);

        switch (u.Kind)
        {
            case ConvoyUnitKind.BattleTank:
                DrawBattleTank(sb, in u, gx, gy, light, reduced, flash);
                break;
            case ConvoyUnitKind.SupplyRig:
                DrawSupplyRig(sb, in u, sys.RigShield, gx, gy, light, reduced, flash);
                break;
            case ConvoyUnitKind.Artillery:
                DrawArtillery(sb, in u, gx, gy, light, reduced, flash);
                break;
            default:
                DrawInfantry(sb, in u, gx, gy, light, reduced, flash);
                break;
        }

        // Compact world HP bar for damaged vehicles or Supply Rig
        if (u.Kind == ConvoyUnitKind.SupplyRig || (u.IsVehicle && u.Hp < u.MaxHp) || (u.IsInfantry && u.Hp < u.MaxHp * 0.7f))
        {
            float barY = u.Kind switch
            {
                ConvoyUnitKind.SupplyRig => gy - 58f,
                ConvoyUnitKind.BattleTank or ConvoyUnitKind.Artillery => gy - 54f,
                _ => gy - 38f
            };
            float barW = u.Kind == ConvoyUnitKind.SupplyRig ? 56f : u.IsVehicle ? 44f : 24f;
            float frac = Math.Clamp(u.Hp / (float)Math.Max(1, u.MaxHp), 0f, 1f);
            Color fill = frac < 0.35f ? LasCrimson : u.Kind == ConvoyUnitKind.SupplyRig ? GoldBright : new Color(138, 236, 174);
            DrawWorldBar(sb, gx, barY, barW, 5f, frac, fill);
        }
    }

    private static void DrawBattleTank(
        SpriteBatch sb, in ConvoyUnit u, float gx, float gy, Color light, bool reduced, float flash)
    {
        int face = u.Facing >= 0 ? 1 : -1;
        Color aDeep = Tint(ArmorDeep, light);
        Color aMid = Tint(ArmorMid, light);
        Color aRim = Tint(ArmorRim, light);
        Color gDark = Tint(GoldDark, light);
        Color gBright = Tint(GoldBright, light);
        Color hullCoat = Tint(GuardMid, light);

        // 1. Armored Track Sponsons & Animated Rolling Treads (74px wide)
        RectWorld(sb, gx - 38f, gy - 16f, 76f, 16f, Ink);
        RectWorld(sb, gx - 36f, gy - 14f, 72f, 12f, TreadDark);
        // Rolling tread cleats animated by u.TreadPhase
        int cleatOff = ((int)MathF.Floor(u.TreadPhase)) & 7;
        for (int tx = -34 + (cleatOff & 6); tx <= 32; tx += 8)
        {
            RectWorld(sb, gx + tx, gy - 14f, 4f, 2f, TreadCleat);
            RectWorld(sb, gx + tx, gy - 4f, 4f, 2f, TreadCleat);
        }
        // Armored roadwheels
        for (int w = -26; w <= 26; w += 13)
        {
            RectWorld(sb, gx + w - 4f, gy - 12f, 8f, 8f, aDeep);
            RectWorld(sb, gx + w - 2f, gy - 10f, 4f, 4f, aRim);
        }
        // Upper track mudguard skirt
        RectWorld(sb, gx - 36f, gy - 18f, 72f, 4f, aMid);
        RectWorld(sb, gx - 34f, gy - 18f, 68f, 2f, aRim);

        // 2. Sloped Heavy Armored Glacis Hull
        SlopedPlinth(sb, gx, gy - 16f, 68f, 52f, 14f, aDeep, hullCoat, aRim, 1f);
        // Imperial Gold side trim stripe & Aquila emblem
        RectWorld(sb, gx - 18f, gy - 24f, 36f, 4f, gDark);
        RectWorld(sb, gx - 12f, gy - 24f, 24f, 2f, gBright);
        // Hull-mounted heavy bolter sponson on front glacis
        float hullX = gx + face * 26f;
        RectWorld(sb, hullX - 4f, gy - 24f, 10f, 6f, Ink);
        RectWorld(sb, hullX - 2f, gy - 22f, 6f, 2f, aRim);

        // 3. Rotating Sloped Armored Turret & Recoiling Main Battle Cannon
        Vector2 pivot = new(gx, gy - 34f);
        Vector2 dir = u.AimAngle.ToRotationVector2();
        float recoil = u.RecoilTick > 0 ? MathF.Min(7f, u.RecoilTick * 0.7f) : 0f;

        SlopedPlinth(sb, gx - face * 2f, gy - 28f, 38f, 24f, 14f, aDeep, aMid, aRim, 1f);
        // Commander cupola hatch & glowing amber optic slit
        RectWorld(sb, gx - face * 8f - 6f, gy - 44f, 12f, 4f, Ink);
        RectWorld(sb, gx - face * 8f - 4f, gy - 42f, 8f, 2f, gBright);
        BoxWorld(sb, gx + face * 8f, gy - 34f, 4f, 2f, FlashHot * flash);

        // Main Battle Cannon barrel + perforated muzzle brake
        Vector2 breech = pivot + dir * (4f - recoil);
        Vector2 muzzle = breech + dir * 28f;
        SteppedBar(sb, breech, muzzle, 8f, Ink, 6);
        SteppedBar(sb, breech, muzzle, 4f, aMid, 6);
        SteppedBar(sb, breech, muzzle, 2f, aRim, 6);
        // Chunky muzzle brake
        BoxWorld(sb, muzzle.X, muzzle.Y, 8f, 8f, Ink);
        BoxWorld(sb, muzzle.X, muzzle.Y, 4f, 4f, gBright);

        if (u.RecoilTick >= 8 && !reduced)
            EngineEffects.MuzzleFlash(muzzle, dir, FlashHot, FlashCore, 22f, 7f, (u.RecoilTick - 7) / 6f);
    }

    private static void DrawSupplyRig(
        SpriteBatch sb, in ConvoyUnit u, int shield, float gx, float gy, Color light, bool reduced, float flash)
    {
        int face = u.Facing >= 0 ? 1 : -1;
        Color aDeep = Tint(ArmorDeep, light);
        Color aMid = Tint(ArmorMid, light);
        Color aRim = Tint(ArmorRim, light);
        Color gDark = Tint(GoldDark, light);
        Color gBright = Tint(GoldBright, light);

        // 1. Extended Heavy Halftrack / Crawler Treads (88px wide)
        RectWorld(sb, gx - 44f, gy - 14f, 88f, 14f, Ink);
        RectWorld(sb, gx - 42f, gy - 12f, 84f, 10f, TreadDark);
        int cleat = ((int)MathF.Floor(u.TreadPhase)) & 7;
        for (int tx = -40 + (cleat & 6); tx <= 38; tx += 8)
        {
            RectWorld(sb, gx + tx, gy - 12f, 4f, 2f, TreadCleat);
            RectWorld(sb, gx + tx, gy - 4f, 4f, 2f, TreadCleat);
        }
        for (int w = -32; w <= 32; w += 16)
            RectWorld(sb, gx + w - 3f, gy - 10f, 6f, 6f, aMid);

        // 2. Armored Chassis Bed
        RectWorld(sb, gx - 42f, gy - 22f, 84f, 10f, Ink);
        RectWorld(sb, gx - 40f, gy - 20f, 80f, 6f, aDeep);
        RectWorld(sb, gx - 40f, gy - 20f, 80f, 2f, gMidLit(light));

        // 3. Forward Armored Cab
        float cabX = gx + face * 20f;
        SlopedPlinth(sb, cabX, gy - 20f, 34f, 24f, 18f, aDeep, aMid, aRim, 1f);
        BoxWorld(sb, cabX + face * 8f, gy - 30f, 6f, 4f, CyanGlow * (0.85f * flash));

        // 4. Rear Stacked Imperial Munition Crates & Glowing Plasma Fuel Cells
        float cargoX = gx - face * 16f;
        RectWorld(sb, cargoX - 20f, gy - 36f, 40f, 16f, Ink);
        RectWorld(sb, cargoX - 18f, gy - 34f, 16f, 12f, Tint(GuardMid, light));
        RectWorld(sb, cargoX - 16f, gy - 30f, 12f, 2f, gBright);
        // Glowing plasma fuel canister
        float pulse = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.10f);
        RectWorld(sb, cargoX + 2f, gy - 34f, 16f, 12f, aDeep);
        RectWorld(sb, cargoX + 4f, gy - 32f, 12f, 8f, Color.Lerp(GoldMid, CyanGlow, 0.55f) * (pulse * flash));
        RectWorld(sb, cargoX + 6f, gy - 30f, 8f, 4f, FlashCore * (pulse * flash));

        // 5. Roof Twin Pintle Stubber
        Vector2 pivot = new(cabX, gy - 40f);
        Vector2 dir = u.AimAngle.ToRotationVector2();
        Vector2 muzzle = pivot + dir * 18f;
        SteppedBar(sb, pivot, muzzle, 4f, Ink, 4);
        SteppedBar(sb, pivot, muzzle, 2f, aRim, 4);
        if (u.RecoilTick >= 4 && !reduced)
            BoxWorld(sb, muzzle.X, muzzle.Y, 6f, 6f, FlashCore * flash);

        // 6. Pulsing Aegis Shield Dome when fortified
        if (shield > 0)
        {
            float sa = (0.30f + 0.16f * pulse) * flash;
            BattleEffects.Ring(new Vector2(gx, gy - 22f), 50f, CyanGlow * sa, 2f, 20, MathHelper.Pi, MathHelper.Pi);
        }
    }

    private static void DrawArtillery(
        SpriteBatch sb, in ConvoyUnit u, float gx, float gy, Color light, bool reduced, float flash)
    {
        int face = u.Facing >= 0 ? 1 : -1;
        Color aDeep = Tint(ArmorDeep, light);
        Color aMid = Tint(ArmorMid, light);
        Color aRim = Tint(ArmorRim, light);
        Color gBright = Tint(GoldBright, light);

        // 1. Rear Deployed Hydraulic Recoil Spades (anchored into ground when firing!)
        if (u.Deployed)
        {
            Vector2 spadeTop = new(gx - face * 28f, gy - 14f);
            Vector2 spadeFoot = new(gx - face * 42f, gy + 2f);
            SteppedBar(sb, spadeTop, spadeFoot, 8f, Ink, 4);
            SteppedBar(sb, spadeTop, spadeFoot, 4f, aMid, 4);
            RectWorld(sb, spadeFoot.X - 6f, gy - 4f, 12f, 6f, Ink);
            RectWorld(sb, spadeFoot.X - 4f, gy - 2f, 8f, 2f, gBright);
        }

        // 2. Heavy Artillery Track Carriage (66px wide)
        RectWorld(sb, gx - 34f, gy - 14f, 68f, 14f, Ink);
        RectWorld(sb, gx - 32f, gy - 12f, 64f, 10f, TreadDark);
        int cleat = ((int)MathF.Floor(u.TreadPhase)) & 7;
        for (int tx = -30 + (cleat & 6); tx <= 28; tx += 8)
            RectWorld(sb, gx + tx, gy - 12f, 4f, 2f, TreadCleat);
        for (int w = -22; w <= 22; w += 11)
            RectWorld(sb, gx + w - 3f, gy - 10f, 6f, 6f, aDeep);

        // 3. Open Armored Gun Shield & Breech Platform
        SlopedPlinth(sb, gx, gy - 14f, 60f, 46f, 10f, aDeep, Tint(GuardMid, light), aRim, 1f);
        float shieldX = gx + face * 10f;
        RectWorld(sb, shieldX - 6f, gy - 40f, 12f, 22f, Ink);
        RectWorld(sb, shieldX - 4f, gy - 38f, 8f, 18f, aMid);
        RectWorld(sb, shieldX - 4f, gy - 38f, 8f, 2f, gBright);

        // 4. Elevating Long Earthshaker Cannon Barrel with Heavy Recoil Kickback
        Vector2 pivot = new(gx - face * 4f, gy - 30f);
        Vector2 dir = u.AimAngle.ToRotationVector2();
        float recoil = u.RecoilTick > 0 ? MathF.Min(11f, u.RecoilTick * 0.72f) : 0f;
        Vector2 breech = pivot - dir * (6f + recoil);
        Vector2 muzzle = pivot + dir * (38f - recoil);

        SteppedBar(sb, breech, muzzle, 10f, Ink, 8);
        SteppedBar(sb, breech, muzzle, 6f, aDeep, 8);
        SteppedBar(sb, breech, muzzle, 2f, aRim, 8);
        // Breech block & muzzle collar
        BoxWorld(sb, breech.X, breech.Y, 10f, 10f, Ink);
        BoxWorld(sb, breech.X, breech.Y, 6f, 6f, gBright);
        BoxWorld(sb, muzzle.X, muzzle.Y, 8f, 8f, Ink);
        BoxWorld(sb, muzzle.X, muzzle.Y, 4f, 4f, FlashHot);

        if (u.RecoilTick >= 12 && !reduced)
        {
            EngineEffects.MuzzleFlash(muzzle, dir, FlashHot, FlashCore, 30f, 10f, (u.RecoilTick - 11) / 7f);
            BattleEffects.Ring(muzzle + dir * 6f, 10f + (18 - u.RecoilTick) * 2f, FlashCore * 0.65f, 2f, 12);
        }
    }

    private static void DrawInfantry(
        SpriteBatch sb, in ConvoyUnit u, float gx, float gy, Color light, bool reduced, float flash)
    {
        int face = u.Facing >= 0 ? 1 : -1;
        bool moving = MathF.Abs(u.Pos.X - u.PrevPos.X) > 0.25f;
        bool kneeling = !moving && u.TargetNpc >= 0 && u.Kind == ConvoyUnitKind.Rifleman;
        float bob = moving ? -MathF.Abs(MathF.Sin(u.WalkPhase)) * 3f : 0f;
        float stride = moving ? MathF.Sin(u.WalkPhase) * 4f : 0f;

        Color coatDark = Tint(GuardDark, light);
        Color coatMid = Tint(GuardMid, light);
        Color coatLight = Tint(GuardLight, light);
        Color ironMid = Tint(ArmorMid, light);
        Color ironRim = Tint(ArmorRim, light);
        Color gold = Tint(GoldBright, light);

        float bodyDrop = kneeling ? 4f : 0f;
        float footY = gy + bob;

        // Legs / Boots (2px ink outline)
        RectWorld(sb, gx - 6f - stride * 0.5f, footY - 10f + bodyDrop, 6f, 10f - bodyDrop, Ink);
        RectWorld(sb, gx + stride * 0.5f, footY - 10f + bodyDrop, 6f, 10f - bodyDrop, Ink);
        RectWorld(sb, gx - 4f - stride * 0.5f, footY - 8f + bodyDrop, 4f, 6f - bodyDrop * 0.5f, coatDark);
        RectWorld(sb, gx + 2f + stride * 0.5f, footY - 8f + bodyDrop, 4f, 6f - bodyDrop * 0.5f, coatMid);

        // Backpack / Vox-Pack
        float packX = gx - face * 8f;
        RectWorld(sb, packX - 4f, footY - 24f + bodyDrop, 8f, 12f, Ink);
        RectWorld(sb, packX - 2f, footY - 22f + bodyDrop, 4f, 8f, ironMid);
        if (u.Kind == ConvoyUnitKind.Sergeant)
        {
            // Tall officer vox-antenna + crimson command pennant
            RectWorld(sb, packX - 2f, footY - 40f + bodyDrop, 4f, 18f, Ink);
            RectWorld(sb, packX, footY - 38f + bodyDrop, 2f, 16f, ironRim);
            RectWorld(sb, packX - face * 10f, footY - 38f + bodyDrop, 10f, 8f, Tint(BannerRed, light));
            RectWorld(sb, packX - face * 8f, footY - 36f + bodyDrop, 6f, 2f, gold);
        }

        // Flak Cuirass & Pauldrons
        RectWorld(sb, gx - 6f, footY - 24f + bodyDrop, 12f, 14f, Ink);
        RectWorld(sb, gx - 4f, footY - 22f + bodyDrop, 8f, 10f, u.Kind == ConvoyUnitKind.HeavyGunner ? ironMid : coatMid);
        RectWorld(sb, gx - 4f, footY - 22f + bodyDrop, 8f, 4f, coatLight);
        RectWorld(sb, gx - 2f, footY - 18f + bodyDrop, 4f, 2f, gold);

        // Flared Flak Helmet & Glowing Visor
        RectWorld(sb, gx - 6f, footY - 32f + bodyDrop, 12f, 8f, Ink);
        RectWorld(sb, gx - 4f, footY - 30f + bodyDrop, 8f, 4f, coatMid);
        RectWorld(sb, gx - 4f, footY - 30f + bodyDrop, 4f, 2f, coatLight);
        if (u.Kind == ConvoyUnitKind.Sergeant)
            RectWorld(sb, gx - 2f, footY - 34f + bodyDrop, 6f, 4f, Tint(BannerRed, light));
        RectWorld(sb, gx + (face > 0 ? 2f : -4f), footY - 28f + bodyDrop, 4f, 2f,
            u.Kind == ConvoyUnitKind.Sergeant ? gold : CyanGlow);

        // Aimed Weapon (Lasgun / Bolter / Heavy Bolter)
        Vector2 shoulder = new(gx + face * 2f, footY - 18f + bodyDrop);
        Vector2 dir = u.AimAngle.ToRotationVector2();
        float recoil = u.RecoilTick > 0 ? 3f : 0f;
        float len = u.Kind == ConvoyUnitKind.HeavyGunner ? 22f : 16f;
        Vector2 stock = shoulder - dir * (2f + recoil);
        Vector2 muzzle = shoulder + dir * (len - recoil);
        float thick = u.Kind == ConvoyUnitKind.HeavyGunner ? 6f : 4f;

        SteppedBar(sb, stock, muzzle, thick + 2f, Ink, 4);
        SteppedBar(sb, stock, muzzle, thick - 2f, ironRim, 4);
        if (u.Kind == ConvoyUnitKind.HeavyGunner)
            BoxWorld(sb, shoulder.X + dir.X * 6f, shoulder.Y + dir.Y * 6f + 4f, 6f, 6f, gold);

        if (u.RecoilTick >= 4 && !reduced)
        {
            Color fCol = u.Kind == ConvoyUnitKind.Rifleman ? LasCrimson : FlashHot;
            BoxWorld(sb, muzzle.X + dir.X * 4f, muzzle.Y + dir.Y * 4f, 8f, 6f, fCol * flash);
            BoxWorld(sb, muzzle.X + dir.X * 4f, muzzle.Y + dir.Y * 4f, 4f, 4f, FlashCore * flash);
        }
    }

    private static void DrawHoverJets(SpriteBatch sb, float gx, float gy, bool isVehicle, float flash)
    {
        float flicker = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.55f);
        if (isVehicle)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float jx = gx + side * 22f;
                BoxWorld(sb, jx, gy + 4f, 10f, 6f, CyanGlow * (0.72f * flicker * flash));
                BoxWorld(sb, jx, gy + 8f, 6f, 6f, FlashCore * (0.68f * flicker * flash));
            }
        }
        else
        {
            BoxWorld(sb, gx, gy + 2f, 8f, 6f, CyanGlow * (0.76f * flicker * flash));
            BoxWorld(sb, gx, gy + 6f, 4f, 6f, FlashCore * (0.72f * flicker * flash));
        }
    }

    private static void DrawDisabledWreck(SpriteBatch sb, float gx, float gy, bool isVehicle, Color light, bool reduced)
    {
        float w = isVehicle ? 52f : 18f;
        float h = isVehicle ? 16f : 8f;
        SlopedPlinth(sb, gx, gy + 2f, w, w * 0.7f, h, Ink, Tint(SmokeDark, light), Tint(ArmorDeep, light), 0.86f);
        if (!reduced && (Main.GameUpdateCount % 18 == 0))
            EngineEffects.SpawnSmoke(new Vector2(gx, gy - h), 1, 6f, 1.1f, SmokeDark, SmokeWarm, 8f, 28);
    }

    // =========================================================================
    // Battlefield Reticles, Shells, Explosions & Order Pings
    // =========================================================================

    private static void DrawAuspexSpotReticle(SpriteBatch sb, ConvoySystem sys, float flash)
    {
        int id = sys.SpottedNpc;
        if ((uint)id >= Main.maxNPCs) return;
        NPC n = Main.npc[id];
        if (!n.active || n.life <= 0) return;

        float t = Main.GameUpdateCount * 0.06f;
        BattleEffects.Sight(n.Center, MathF.Max(22f, n.width * 0.6f), FlashHot * (0.85f * flash), t);
    }

    private static void DrawEruptionTelegraph(SpriteBatch sb, Vector2 pos, int tick, float flash)
    {
        float frac = 1f - Math.Clamp(tick / 54f, 0f, 1f);
        BattleEffects.Line(pos - new Vector2(54f, 2f), pos + new Vector2(54f, -2f), HiveBio * (0.85f * flash), 4f);
        BattleEffects.Sight(pos - Vector2.UnitY * 14f, 44f - frac * 24f, GoldBright * flash, frac * 3f);
    }

    private static void DrawShotsAndReticles(SpriteBatch sb, bool reduced, float flash)
    {
        for (int i = 0; i < MaxFxTracers; i++)
        {
            ref readonly var s = ref _shots[i];
            if (!s.Active) continue;

            if (s.Kind == ConvoyShellKind.LasBolt)
            {
                float alpha = 1f - s.Age / (float)s.MaxAge;
                EngineEffects.PixelBeam(s.Start, s.Dest, LasCrimson, FlashCore, 3f, alpha * flash);
                continue;
            }
            if (s.Kind == ConvoyShellKind.HeavyBolter)
            {
                float alpha = 1f - s.Age / (float)s.MaxAge;
                Vector2 head = Vector2.Lerp(s.Start, s.Dest, Math.Min(1f, (s.Age + 2f) / s.MaxAge));
                Vector2 tail = Vector2.Lerp(s.Start, s.Dest, Math.Max(0f, (s.Age - 2f) / s.MaxAge));
                EngineEffects.PixelBeam(tail, head, GoldBright, FlashCore, 4f, alpha * flash);
                continue;
            }

            // Ballistic artillery / tank / grenade shell + glowing trail
            Color trail = s.Kind == ConvoyShellKind.OverclockShell ? FlashHot : GoldBright;
            EngineEffects.PixelBeam(s.PrevPos, s.Pos, trail, FlashCore, s.Kind >= ConvoyShellKind.Earthshaker ? 5f : 3.5f, 0.9f * flash);
            BoxWorld(sb, s.Pos.X, s.Pos.Y, 8f, 8f, Ink);
            BoxWorld(sb, s.Pos.X, s.Pos.Y, 4f, 4f, FlashCore);

            // Ground incoming target warning reticle for heavy Earthshaker artillery shells
            if (s.Kind is ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell)
            {
                float prog = s.Age / (float)s.MaxAge;
                float r = MathHelper.Lerp(54f, 18f, prog);
                Color warn = Color.Lerp(GoldBright, FlashHot, prog) * (0.75f * flash);
                EngineEffects.GroundEllipse(s.Dest, r, r * 0.28f, warn, 2f, 16);
                if (!reduced)
                    BattleEffects.Sight(s.Dest - Vector2.UnitY * 6f, r * 0.55f, warn, prog * 2.5f);
            }
        }
    }

    private static void DrawBlasts(SpriteBatch sb, bool reduced, float flash)
    {
        for (int i = 0; i < MaxFxBlasts; i++)
        {
            ref readonly var b = ref _blasts[i];
            if (!b.Active) continue;

            float t = b.Age / (float)b.MaxAge;
            float inv = 1f - t;
            float r = b.Radius * (0.28f + 0.72f * MathF.Sin(Math.Clamp(t * 1.4f, 0f, 1f) * MathHelper.PiOver2));
            float sz = SnapEven(MathF.Max(8f, r * 0.75f * inv));

            if (sz >= 8f)
            {
                // Chunky 2x2 pixel explosion cluster (ink rim -> fiery shell -> white-gold core)
                BoxWorld(sb, b.Pos.X, b.Pos.Y, sz + 8f, sz + 8f, Ink * (inv * 0.85f));
                Color mid = b.Kind == ConvoyShellKind.OverclockShell ? LasCrimson : FlashHot;
                BoxWorld(sb, b.Pos.X, b.Pos.Y, sz, sz, mid * (inv * 0.92f * flash));
                if (t < 0.55f)
                    BoxWorld(sb, b.Pos.X, b.Pos.Y, sz * 0.52f, sz * 0.52f, FlashCore * ((1f - t * 1.6f) * flash));

                if (!reduced)
                {
                    float puffR = r * 0.55f;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = MathHelper.PiOver4 + k * MathHelper.PiOver2 + t * 0.4f;
                        Vector2 p = b.Pos + a.ToRotationVector2() * puffR;
                        float ps = SnapEven(MathF.Max(6f, sz * 0.48f));
                        BoxWorld(sb, p.X, p.Y, ps + 4f, ps + 4f, Ink * (inv * 0.65f));
                        BoxWorld(sb, p.X, p.Y, ps, ps, Color.Lerp(SmokeWarm, mid, inv) * (inv * 0.80f));
                    }
                }
            }
        }
    }

    private static void DrawPings(SpriteBatch sb, float flash)
    {
        for (int i = 0; i < MaxFxPings; i++)
        {
            ref readonly var p = ref _pings[i];
            if (!p.Active) continue;
            float t = p.Age / (float)p.MaxAge;
            float r = MathHelper.Lerp(16f, p.MaxRadius, 1f - MathF.Pow(1f - t, 2f));
            float alpha = (1f - t) * flash;
            BattleEffects.Ring(p.Pos, r, p.Color * alpha, 3f, 22);
            BattleEffects.Sight(p.Pos, r * 0.52f, p.Color * (alpha * 0.85f), t * 2f);
        }
    }

    // =========================================================================
    // 2x2 Pixel Geometry Primitives
    // =========================================================================

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;
    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static Color SampleTint(Vector2 worldPos, bool hurtFlash)
    {
        Point tile = worldPos.ToTileCoordinates();
        Color lit = Lighting.GetColor(tile.X, tile.Y);
        Color lifted = Color.Lerp(lit, Color.White, 0.48f);
        return hurtFlash ? Color.Lerp(lifted, new Color(255, 110, 96), 0.55f) : lifted;
    }

    private static Color Tint(Color baseCol, Color light) => new(
        (byte)(baseCol.R * light.R / 255),
        (byte)(baseCol.G * light.G / 255),
        (byte)(baseCol.B * light.B / 255),
        baseCol.A);

    private static Color gMidLit(Color light) => Tint(GoldMid, light);

    private static void RectWorld(SpriteBatch sb, float wx, float wy, float w, float h, Color color)
    {
        if (w < 1f || h < 1f || color.A == 0) return;
        int x = (int)(Snap2(wx) - Main.screenPosition.X);
        int y = (int)(Snap2(wy) - Main.screenPosition.Y);
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, (int)SnapEven(w), (int)SnapEven(h)), color);
    }

    private static void BoxWorld(SpriteBatch sb, float cx, float cy, float w, float h, Color color)
    {
        RectWorld(sb, cx - w * 0.5f, cy - h * 0.5f, w, h, color);
    }

    private static void SlopedPlinth(
        SpriteBatch sb, float cx, float baseY, float bottomW, float topW, float height,
        Color dark, Color mid, Color rim, float alpha)
    {
        int steps = Math.Max(2, (int)(height / 4f));
        float stepH = SnapEven(height / steps);
        for (int i = 0; i < steps; i++)
        {
            float t = steps == 1 ? 1f : i / (float)(steps - 1);
            float w = SnapEven(MathHelper.Lerp(bottomW, topW, t));
            float y = baseY - (i + 1) * stepH;
            RectWorld(sb, cx - w * 0.5f - 2f, y - 2f, w + 4f, stepH + 4f, Ink * alpha);
            Color fill = i == 0 ? dark : mid;
            RectWorld(sb, cx - w * 0.5f, y, w, stepH, fill * alpha);
            if (i == steps - 1)
                RectWorld(sb, cx - w * 0.5f, y, w, 2f, rim * alpha);
        }
    }

    private static void SteppedBar(SpriteBatch sb, Vector2 a, Vector2 b, float thickness, Color color, int steps)
    {
        int count = Math.Max(2, steps);
        for (int i = 0; i <= count; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (float)count);
            BoxWorld(sb, p.X, p.Y, thickness, thickness, color);
        }
    }

    private static void DrawWorldBar(SpriteBatch sb, float cx, float y, float w, float h, float ratio, Color fill)
    {
        RectWorld(sb, cx - w * 0.5f - 2f, y - 2f, w + 4f, h + 4f, Ink * 0.92f);
        RectWorld(sb, cx - w * 0.5f, y, w, h, new Color(16, 18, 28, 220));
        float fw = w * Math.Clamp(ratio, 0f, 1f);
        if (fw >= 2f)
            RectWorld(sb, cx - w * 0.5f, y, fw, h, fill);
    }
}
