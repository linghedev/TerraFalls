using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Golden-Sign Deflectable Strike (Cleaver Wave, Sky Furnace Core, or Sky-Sword Resonant Disc).
/// Can be deflected naturally by melee/weapon swings, friendly attacks, Power Armor X-Parry,
/// or Action 1 Iron Clash Focus. Rebounds authoritatively on server/SP into the BrassAvatar!
/// ai[0]: visual kind (0=Cleaver, 1=Furnace Core, 2=Sky-Sword Disc)
/// ai[1]: boss NPC index
/// ai[2]: 0 = hostile deflectable, 1 = deflected!
/// </summary>
public sealed class BrassDeflectableProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private int Style => (int)Projectile.ai[0];
    private int BossIndex => (int)Projectile.ai[1];
    private bool Deflected => Projectile.ai[2] >= 1f;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 38;
        Projectile.height = 38;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 210;
    }

    public override bool? CanDamage() => !Deflected ? null : false;

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation += Deflected ? 0.45f : 0.28f;

        if (!Deflected)
        {
            // Slightly gentler speed in Classic mode so parry timing is welcoming and crisp
            if (Projectile.localAI[0] == 1f && !Main.expertMode)
                Projectile.velocity *= 0.86f;

            // Server/SP authoritative deflection check (melee swing or blade, X-Parry, or Action 1 Focus)
            if (Authority && Projectile.localAI[0] >= 5f)
            {
                if (TryServerDeflect(out Player deflector))
                    ExecuteDeflect(deflector);
            }
        }
        else
        {
            Projectile.hostile = false;
            NPC boss = (uint)BossIndex < Main.maxNPCs && Main.npc[BossIndex] is { active: true } b
                && b.type == ModContent.NPCType<BrassAvatar>()
                ? b : BrassExpedition.Instance.Boss;

            if (boss != null)
            {
                Vector2 toBoss = boss.Center - Projectile.Center;
                float dist = toBoss.Length();
                if (dist <= 64f)
                {
                    if (Authority && !boss.dontTakeDamage)
                    {
                        int backlash = Style == 2
                            ? Math.Max(520, boss.lifeMax / 32)
                            : Math.Max(420, boss.lifeMax / 38);
                        var hit = boss.CalculateHitInfo(backlash, Math.Sign(Projectile.velocity.X), crit: true, knockBack: 0f);
                        boss.StrikeNPC(hit, noPlayerInteraction: true);
                        if (Main.netMode == NetmodeID.Server)
                            NetMessage.SendStrikeNPC(boss, hit);

                        if (Style == 2)
                            BrassExpedition.Instance.NotifySkySwordCracked(boss.Center);
                        else
                            BrassExpedition.Instance.NotifyClashDeflected(null, boss.Center, bonusGunlineCharge: 35, staggerBoss: true);
                    }
                    Projectile.Kill();
                    return;
                }

                Vector2 desired = (toBoss / MathF.Max(1f, dist)) * 28f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.32f);
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Color light = Deflected ? BrassPalette.AllyCyan : BrassPalette.ParryGold;
            Lighting.AddLight(Projectile.Center, light.ToVector3() * (0.75f * flash));
        }
    }

    private bool TryServerDeflect(out Player deflector)
    {
        deflector = null;
        float parryRadius = Main.expertMode ? 88f : 102f;
        float swingRadius = Main.expertMode ? 96f : 110f;

        // 1. Check active players swinging a weapon or holding Parry / Action 1 Clash Focus
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost) continue;
            float dSq = p.Center.DistanceSQ(Projectile.Center);
            var bp = p.GetModPlayer<BrassPlayer>();

            if (bp.IsAnyParryActive && dSq <= parryRadius * parryRadius)
            {
                deflector = p;
                return true;
            }

            if (bp.IsMeleeSwing && dSq <= swingRadius * swingRadius)
            {
                // Generous melee/attack clash arc in front of or around the swinging player
                deflector = p;
                return true;
            }
        }

        // 2. Intercept with a nearby held blade or other melee projectile.
        // A stationary minion or a stream of bullets cannot parry unattended.
        int tAnvil = ModContent.ProjectileType<BrassAnvilCleaveProj>();
        foreach (Projectile other in Main.ActiveProjectiles)
        {
            if (!other.friendly || other.hostile || other.damage <= 0 || other.whoAmI == Projectile.whoAmI)
                continue;
            if (other.type == tAnvil || other.owner < 0 || other.owner >= Main.maxPlayers) continue;
            if (!other.DamageType.CountsAsClass(DamageClass.Melee) || other.minion || other.sentry) continue;
            if (other.Center.DistanceSQ(Projectile.Center) > 48f * 48f) continue;

            Player owner = Main.player[other.owner];
            if (owner is { active: true, dead: false } && owner.DistanceSQ(Projectile.Center) <= 360f * 360f)
            {
                deflector = owner;
                return true;
            }
        }

        return false;
    }

    private void ExecuteDeflect(Player deflector)
    {
        Projectile.ai[2] = 1f;
        Projectile.hostile = false;
        Projectile.timeLeft = 95;

        NPC boss = BrassExpedition.Instance.Boss;
        Vector2 reboundDir = boss != null
            ? (boss.Center - Projectile.Center).SafeNormalize(-Projectile.velocity.SafeNormalize(Vector2.UnitX))
            : -Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.velocity = reboundDir * 24f;
        Projectile.netUpdate = true;

        BrassExpedition.Instance.NotifyClashDeflected(deflector, Projectile.Center, bonusGunlineCharge: 0, staggerBoss: false);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        Vector2 c = Projectile.Center;
        float t = Projectile.localAI[0];
        float pulse = 0.7f + 0.3f * MathF.Sin(t * 0.38f);

        Color rim = Deflected ? BrassPalette.AllyCyan : BrassPalette.ParryGold;
        Color mid = Deflected ? BrassPalette.ParryCore : BrassPalette.BrassLight;

        // Motion trail
        for (int i = Projectile.oldPos.Length - 1; i >= 1; i -= 2)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            float a = (1f - i / (float)Projectile.oldPos.Length) * 0.42f * BattleEffects.Flash;
            BrassDraw.RectWorld(sb, Projectile.oldPos[i] + Projectile.Size * 0.5f, 18f, 18f, rim * a, Projectile.rotation);
        }

        if (Style == 0)
        {
            // Spinning Golden-Sign Brass Cleaver Blade
            BrassDraw.RingWorld(sb, c, 24f, 6f, BrassPalette.Ink * 0.92f, 12, Projectile.rotation, MathHelper.Pi * 1.35f);
            BrassDraw.RingWorld(sb, c, 24f, 4f, rim, 12, Projectile.rotation, MathHelper.Pi * 1.35f);
            BrassDraw.BoxOutlinedWorld(sb, c, 32f, 12f, BrassPalette.IronDark, mid, Projectile.rotation);
        }
        else
        {
            // Resonant Golden Furnace Core / Shock-Disc
            BrassDraw.RingWorld(sb, c, 20f, 6f, BrassPalette.Ink * 0.92f, 12, Projectile.rotation);
            BrassDraw.RingWorld(sb, c, 20f, 4f, rim, 12, Projectile.rotation);
            BrassDraw.RectWorld(sb, c, 14f, 14f, mid, Projectile.rotation + MathHelper.PiOver4);
        }

        // Unmistakable high-contrast Parry Glint cross-star while deflectable!
        if (!Deflected)
            BrassDraw.DrawParryGlint(sb, c, 22f, pulse, t * 0.08f);
        else
            BrassDraw.RingWorld(sb, c, 28f, 2f, BrassPalette.ParryCore, 12, -t * 0.12f);

        return false;
    }
}

/// <summary>
/// Colossal Falling Forge Chain.
/// Phase 0 (Telegraph 42t): Vertical warning rail &amp; top hanging links.
/// Phase 1 (Slam 12t): Massive interlocking iron-brass chain plunges straight down (damaging column).
/// Phase 2 (Anchored 150t, Phase II+): Remains taut as a breakable tension chain (+18% Gunline charge when smashed!).
/// </summary>
public sealed class BrassChainProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private const int TelegraphTicks = 44;
    private const int SlamTicks = 12;
    private const int AnchoredTicks = 160;
    private const float ChainHeight = 640f;

    private float GroundY => Projectile.ai[0];
    private bool AnchorsAfterSlam => Projectile.ai[1] >= 1f;
    private int Age => (int)Projectile.localAI[0];
    private int DamageTaken => (int)Projectile.localAI[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TelegraphTicks + SlamTicks + AnchoredTicks + 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        // Only deals player contact damage during the crisp 12-tick vertical slam!
        return Age >= TelegraphTicks && Age < TelegraphTicks + SlamTicks ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < TelegraphTicks || Age >= TelegraphTicks + SlamTicks) return false;
        Vector2 top = new(Projectile.Center.X, GroundY - ChainHeight);
        Vector2 bot = new(Projectile.Center.X, GroundY + 12f);
        return Targeting.Hits(targetHitbox, top, bot, 34f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = Age;

        if (age == TelegraphTicks)
        {
            if (!Main.dedServ)
            {
                BattleEffects.Play("Landing", new Vector2(Projectile.Center.X, GroundY), 0.78f, -0.18f, 3);
                BattleEffects.Kick(new Vector2(Projectile.Center.X, GroundY), 4.5f, 1100f);
                EngineEffects.SpawnDebris(new Vector2(Projectile.Center.X, GroundY), 8, 3f, 7f, BrassPalette.IronMid, BrassPalette.BrassLight, -4f);
            }
        }

        if (age >= TelegraphTicks + SlamTicks)
        {
            if (!AnchorsAfterSlam)
            {
                if (age >= TelegraphTicks + SlamTicks + 14)
                    Projectile.Kill();
                return;
            }

            // Anchored tension chain: players can smash it with attacks to shatter it early (+18% Gunline charge!)
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                bool hitThisTick = false;
                Vector2 anchorMid = new(Projectile.Center.X, GroundY - 72f);
                foreach (Player p in Main.ActivePlayers)
                {
                    if (p.dead || p.ghost || p.itemAnimation <= 0 || p.HeldItem.damage <= 0) continue;
                    if (MathF.Abs(p.Center.X - Projectile.Center.X) <= 78f && MathF.Abs(p.Center.Y - anchorMid.Y) <= 130f)
                    {
                        hitThisTick = true;
                        break;
                    }
                }
                if (!hitThisTick)
                {
                    foreach (Projectile fp in Main.ActiveProjectiles)
                    {
                        if (!fp.friendly || fp.hostile || fp.damage <= 0) continue;
                        if (MathF.Abs(fp.Center.X - Projectile.Center.X) <= 36f && fp.Center.Y <= GroundY && fp.Center.Y >= GroundY - 220f)
                        {
                            hitThisTick = true;
                            break;
                        }
                    }
                }

                if (hitThisTick)
                {
                    Projectile.localAI[1]++;
                    if (DamageTaken >= 8)
                    {
                        BrassExpedition.Instance.NotifyChainShattered(anchorMid);
                        Projectile.Kill();
                        return;
                    }
                }
            }

            if (age >= TelegraphTicks + SlamTicks + AnchoredTicks)
                Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        float x = Projectile.Center.X;
        Vector2 top = new(x, GroundY - ChainHeight);
        Vector2 bot = new(x, GroundY);
        int age = Age;

        if (age < TelegraphTicks)
        {
            float frac = age / (float)TelegraphTicks;
            Color warn = Color.Lerp(BrassPalette.BloodBright, BrassPalette.SlagOrange, frac);
            BrassDraw.LineWorld(sb, top, bot, 32f, warn * (0.10f + 0.14f * frac));
            BrassDraw.LineWorld(sb, top, bot, 2f, warn * 0.90f);
            BrassDraw.LineWorld(sb, new Vector2(x - 24f, GroundY), new Vector2(x + 24f, GroundY), 4f, BrassPalette.ParryGold * (0.65f + 0.35f * frac));
            // Hanging preview links descending from top
            Vector2 dropTip = Vector2.Lerp(top, top + new Vector2(0f, 110f), frac);
            BrassDraw.DrawChainSegmentWorld(sb, top, dropTip, BrassPalette.IronMid, BrassPalette.BrassMid, 0.85f);
            return false;
        }

        float slamFrac = MathHelper.Clamp((age - TelegraphTicks) / 5f, 0.2f, 1f);
        Vector2 end = Vector2.Lerp(top, bot, slamFrac);
        float fade = age > TelegraphTicks + SlamTicks + AnchoredTicks - 20
            ? MathHelper.Clamp((TelegraphTicks + SlamTicks + AnchoredTicks - age) / 20f, 0f, 1f)
            : 1f;

        BrassDraw.DrawChainSegmentWorld(sb, top, end, BrassPalette.IronMid, BrassPalette.BrassLight, fade);

        // Ground anchor spike
        if (slamFrac >= 0.95f)
        {
            BrassDraw.BoxOutlinedWorld(sb, bot - new Vector2(0f, 12f), 26f, 24f, BrassPalette.IronDark * fade, BrassPalette.BrassLight * fade);
            if (AnchorsAfterSlam && age >= TelegraphTicks + SlamTicks)
                BrassDraw.RingWorld(sb, bot - new Vector2(0f, 48f), 22f, 2f, BrassPalette.ParryGold * (0.70f * fade), 10, age * 0.05f);
        }
        return false;
    }
}

/// <summary>
/// Phase III/IV Giant Sword from the Towering Sky Engine.
/// Telegraphs a wide vertical impact corridor for 110 ticks, plunges straight out of the Murdered Sun,
/// and embeds into the battlefield while emitting two Golden-Sign Resonant Shock-Discs (deflectable!).
/// </summary>
public sealed class BrassSkySwordProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private const int TelegraphTicks = 110;
    private const int CleaveEndTick = 128;
    private const int TotalTicks = 290;
    private const float SwordHalfWidth = 52f;
    private const float SwordHeight = 760f;

    private float GroundY => Projectile.ai[0];
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 104;
        Projectile.height = 104;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks + 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age >= TelegraphTicks && Age <= CleaveEndTick ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < TelegraphTicks || Age > CleaveEndTick) return false;
        Rectangle bladeRect = new((int)(Projectile.Center.X - SwordHalfWidth), (int)(GroundY - SwordHeight),
            (int)(SwordHalfWidth * 2f), (int)SwordHeight + 24);
        return targetHitbox.Intersects(bladeRect);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = Age;

        if (age == 1 && !Main.dedServ)
            BattleEffects.Play("Overload", new Vector2(Projectile.Center.X, GroundY - 220f), 0.85f, -0.32f, 2);

        if (age == TelegraphTicks)
        {
            Vector2 impact = new(Projectile.Center.X, GroundY);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Strike", impact, 1f, -0.28f, 2);
                BattleEffects.Play("Hammer", impact, 0.95f, -0.35f, 2);
                BattleEffects.Kick(impact, 9.5f, 2000f);
                EngineEffects.SpawnShockwave(impact, 24f, 280f, BrassPalette.BloodBright, BrassPalette.ParryGold, 26, grounded: true);
                EngineEffects.SpawnDebris(impact, 22, 5f, 12f, BrassPalette.IronMid, BrassPalette.SlagOrange, -7f);
            }

            // Emit 2 Golden-Sign Resonant Shock-Discs left & right — deflecting either cracks the Sky Engine!
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int discDmg = Main.expertMode ? 38 : 30;
                int bossIdx = BrassExpedition.Instance.State.BossIndex;
                for (int side = -1; side <= 1; side += 2)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        impact + new Vector2(side * 66f, -38f),
                        new Vector2(side * 9.8f, 0f),
                        ModContent.ProjectileType<BrassDeflectableProj>(),
                        discDmg,
                        0f,
                        Main.myPlayer,
                        2f, // Style 2 = Resonant Sky-Sword Shock-Disc
                        bossIdx
                    );
                }
            }
        }

        if (age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        float x = Projectile.Center.X;
        int age = Age;
        float flash = BattleEffects.Flash;

        if (age < TelegraphTicks)
        {
            float frac = age / (float)TelegraphTicks;
            Color railCol = Color.Lerp(BrassPalette.BloodBright, BrassPalette.ParryGold, frac * 0.65f);
            Vector2 top = new(x, GroundY - SwordHeight);
            Vector2 bot = new(x, GroundY);

            // Wide impact corridor wash
            BrassDraw.LineWorld(sb, top, bot, SwordHalfWidth * 2f, railCol * (0.09f + 0.14f * frac));
            // Crisp left & right boundary rails (readable even with ReduceFlashes & ShowBattleSky off!)
            for (int side = -1; side <= 1; side += 2)
            {
                float rx = x + side * SwordHalfWidth;
                BrassDraw.LineWorld(sb, new Vector2(rx, GroundY - SwordHeight), new Vector2(rx, GroundY), 4f, BrassPalette.Ink * 0.85f);
                BrassDraw.LineWorld(sb, new Vector2(rx, GroundY - SwordHeight), new Vector2(rx, GroundY), 2f, railCol * 0.95f);
            }
            // Ground impact brackets & converging warning cross
            BrassDraw.LineWorld(sb, new Vector2(x - SwordHalfWidth - 12f, GroundY), new Vector2(x + SwordHalfWidth + 12f, GroundY), 6f, BrassPalette.Ink);
            BrassDraw.LineWorld(sb, new Vector2(x - SwordHalfWidth - 10f, GroundY), new Vector2(x + SwordHalfWidth + 10f, GroundY), 4f, BrassPalette.ParryGold);
            BrassDraw.RingWorld(sb, new Vector2(x, GroundY - 40f), 84f - frac * 54f, 3f, railCol, 20);
            return false;
        }

        // Giant Colossal Greatsword plunging down and standing embedded in the battlefield!
        float plungeT = MathHelper.Clamp((age - TelegraphTicks) / 7f, 0f, 1f);
        float fade = age > TotalTicks - 34 ? MathHelper.Clamp((TotalTicks - age) / 34f, 0f, 1f) : 1f;
        float tipY = MathHelper.Lerp(GroundY - 620f, GroundY + 18f, plungeT);
        float guardY = tipY - 520f;

        // Blade shadow silhouette
        BrassDraw.RectWorld(sb, new Vector2(x, (tipY + guardY) * 0.5f), 84f, 520f, BrassPalette.Ink * (0.94f * fade));
        // Heavy dark-iron fuller & burnished brass cutting edges
        BrassDraw.RectWorld(sb, new Vector2(x, (tipY + guardY) * 0.5f), 70f, 508f, BrassPalette.IronDark * fade);
        for (int side = -1; side <= 1; side += 2)
            BrassDraw.RectWorld(sb, new Vector2(x + side * 28f, (tipY + guardY) * 0.5f), 14f, 504f, BrassPalette.BrassMid * fade);
        // White-hot molten fuller channel down center of blade
        Color coreCol = age <= CleaveEndTick ? BrassPalette.ParryCore : BrassPalette.SlagOrange;
        BrassDraw.RectWorld(sb, new Vector2(x, (tipY + guardY) * 0.5f), 16f, 490f, coreCol * (fade * flash));
        // Pointed greatsword tip
        BrassDraw.RectWorld(sb, new Vector2(x, tipY - 12f), 50f, 24f, BrassPalette.IronMid * fade);
        BrassDraw.RectWorld(sb, new Vector2(x, tipY + 4f), 22f, 20f, coreCol * fade);

        // Colossal Brass Crossguard & Hilt towering high above
        BrassDraw.BoxOutlinedWorld(sb, new Vector2(x, guardY), 196f, 30f, BrassPalette.BrassDark * fade, BrassPalette.BrassLight * fade);
        BrassDraw.BoxOutlinedWorld(sb, new Vector2(x, guardY - 76f), 28f, 128f, BrassPalette.IronDark * fade, BrassPalette.BrassMid * fade);
        BrassDraw.BoxOutlinedWorld(sb, new Vector2(x, guardY - 148f), 46f, 40f, BrassPalette.BrassDark * fade, BrassPalette.ParryGold * fade);

        return false;
    }
}

/// <summary>
/// Fast hostile slag bolts, Phase III sky-bellows embers, and Anvil Drop low jumping ground shockwaves.
/// ai[0]: 0 = slag bolt, 1 = sky ember, 2 = leaping ground shockwave
/// </summary>
public sealed class BrassSlagProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private int Kind => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 170;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Kind == 2)
        {
            Projectile.width = 24;
            Projectile.height = 38;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 95);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.72f * BattleEffects.Flash, 0.24f * BattleEffects.Flash, 0.10f * BattleEffects.Flash);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        Vector2 c = Projectile.Center;
        float flash = BattleEffects.Flash;

        if (Kind == 2)
        {
            // Ground-skimming fiery anvil shockwave fin (clearly jumpable!)
            BrassDraw.BoxOutlinedWorld(sb, c, 24f, 42f, BrassPalette.BloodMid, BrassPalette.SlagOrange);
            BrassDraw.RectWorld(sb, c - new Vector2(0f, 10f), 10f, 22f, BrassPalette.ParryGold * flash);
            return false;
        }

        // Trailing crimson-brass slag lance
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        BrassDraw.LineWorld(sb, c - dir * 20f, c + dir * 10f, 10f, BrassPalette.Ink * 0.9f);
        BrassDraw.LineWorld(sb, c - dir * 18f, c + dir * 8f, 6f, Kind == 1 ? BrassPalette.SlagOrange : BrassPalette.BloodBright);
        BrassDraw.LineWorld(sb, c - dir * 8f, c + dir * 8f, 2f, BrassPalette.ParryGold * flash);
        return false;
    }
}

/// <summary>
/// Phase IV Visible Allied Imperial Gunline Salvo &amp; Full Broadside rounds.
/// Strictly targets the BrassAvatar on server/SP; never harms players.
/// ai[0]: 0 = standard las-tracer, 1 = Full Broadside heavy lance/shell
/// ai[1]: target boss NPC index
/// </summary>
public sealed class BrassGunlineSalvoProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private bool IsBroadside => Projectile.ai[0] >= 1f;
    private int BossIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 90;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.localAI[0]++;
        NPC boss = (uint)BossIndex < Main.maxNPCs && Main.npc[BossIndex] is { active: true } b
            && b.type == ModContent.NPCType<BrassAvatar>()
            ? b : BrassExpedition.Instance.Boss;

        if (boss != null)
        {
            Vector2 toBoss = boss.Center - Projectile.Center;
            float dist = toBoss.Length();
            if (dist <= 56f)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient && !boss.dontTakeDamage)
                {
                    var hit = boss.CalculateHitInfo(Projectile.damage, Math.Sign(Projectile.velocity.X), IsBroadside, 0f);
                    boss.StrikeNPC(hit, noPlayerInteraction: true);
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendStrikeNPC(boss, hit);
                }
                if (!Main.dedServ)
                {
                    BattleEffects.Burst(Projectile.Center, IsBroadside ? BrassPalette.AllyCyan : BrassPalette.ParryGold,
                        IsBroadside ? 14 : 7, IsBroadside ? 6.5f : 4f);
                }
                Projectile.Kill();
                return;
            }
            float spd = IsBroadside ? 26f : 23f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toBoss / MathF.Max(1f, dist)) * spd, 0.25f);
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.35f * BattleEffects.Flash, 0.78f * BattleEffects.Flash, 0.96f * BattleEffects.Flash);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        Vector2 c = Projectile.Center;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = IsBroadside ? 48f : 32f;
        float thick = IsBroadside ? 10f : 6f;
        float flash = BattleEffects.Flash;

        BrassDraw.LineWorld(sb, c - dir * len, c + dir * 10f, thick + 4f, BrassPalette.Ink * 0.85f);
        BrassDraw.LineWorld(sb, c - dir * len, c + dir * 10f, thick, IsBroadside ? BrassPalette.AllyCyan : BrassPalette.ParryGold);
        BrassDraw.LineWorld(sb, c - dir * (len * 0.75f), c + dir * 10f, MathF.Max(2f, thick * 0.4f), BrassPalette.ParryCore * flash);
        return false;
    }
}

/// <summary>
/// Victory reward accessory (BrassAnvilHeart) active combat projectile:
/// ai[0] = 0: Anvil Sundering Cross-Cleave (at 100 Crucible Heat on weapon hit)
/// ai[0] = 1: Crucible Shockwave Retaliation Ring (on parry/clash/hurt)
/// </summary>
public sealed class BrassAnvilCleaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private bool IsRing => Projectile.ai[0] >= 1f;
    private int Age => (int)Projectile.localAI[0];

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 18;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 24;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 6 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = IsRing ? 116f : 74f;
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return closest.DistanceSQ(Projectile.Center) <= r * r;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age == 1 && !Main.dedServ)
        {
            BattleEffects.Burst(Projectile.Center, BrassPalette.ParryGold, IsRing ? 16 : 10, 5.5f);
            Lighting.AddLight(Projectile.Center, 0.95f * BattleEffects.Flash, 0.72f * BattleEffects.Flash, 0.28f * BattleEffects.Flash);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var sb = Main.spriteBatch;
        float t = MathHelper.Clamp(Age / 18f, 0f, 1f);
        float fade = 1f - t;
        float flash = BattleEffects.Flash;
        Vector2 c = Projectile.Center;

        if (IsRing)
        {
            float r = MathHelper.Lerp(26f, 118f, 1f - MathF.Pow(1f - t, 2f));
            BrassDraw.RingWorld(sb, c, r, 8f, BrassPalette.Ink * (0.85f * fade), 20);
            BrassDraw.RingWorld(sb, c, r, 4f, BrassPalette.BrassLight * fade, 20);
            BrassDraw.RingWorld(sb, c, r - 4f, 2f, BrassPalette.ParryCore * (fade * flash), 20);
            return false;
        }

        // Molten Brass X-Cleave slash
        float span = MathHelper.Lerp(32f, 76f, MathF.Sqrt(t));
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 d = (MathHelper.PiOver4 * i).ToRotationVector2() * span;
            BrassDraw.LineWorld(sb, c - d, c + d, 12f * fade + 2f, BrassPalette.Ink * (0.85f * fade));
            BrassDraw.LineWorld(sb, c - d, c + d, 8f * fade + 2f, BrassPalette.SlagOrange * fade);
            BrassDraw.LineWorld(sb, c - d * 0.8f, c + d * 0.8f, 3f * fade + 1f, BrassPalette.ParryCore * (fade * flash));
        }
        return false;
    }
}
