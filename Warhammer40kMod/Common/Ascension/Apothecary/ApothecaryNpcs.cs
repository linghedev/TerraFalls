using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Floating Warp Echo apparition during Psychic Awakening Event.
/// ai[0] = AwakeningSerial, ai[1] = cast timer.
/// </summary>
public sealed class ApothecaryWarpEcho : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 40;
        NPC.damage = 28;
        NPC.defense = 10;
        NPC.lifeMax = 160;
        NPC.knockBackResist = 0.5f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit36;
        NPC.DeathSound = SoundID.NPCDeath39;
        NPC.value = 0f;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (Main.netMode != NetmodeID.MultiplayerClient && (!sys.AwakeningActive || (int)NPC.ai[0] != sys.AwakeningSerial))
        {
            NPC.active = false;
            return;
        }
        if (NPC.timeLeft < 60)
            NPC.timeLeft = 60;

        NPC.TargetClosest(true);
        Player target = Main.player[NPC.target];
        if (target is { active: true, dead: false })
        {
            Vector2 desired = target.Center + new Vector2(target.Center.X > NPC.Center.X ? -150f : 150f, -60f);
            Vector2 diff = desired - NPC.Center;
            float dist = diff.Length();
            if (dist > 16f)
            {
                Vector2 dir = diff / dist;
                NPC.velocity = Vector2.Lerp(NPC.velocity, dir * 3.4f, 0.06f);
            }
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

            NPC.ai[1]++;
            if (NPC.ai[1] >= 125f && Vector2.DistanceSquared(NPC.Center, target.Center) < 620f * 620f)
            {
                NPC.ai[1] = 0f;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    Vector2 vel = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction) * 7.8f;
                    Projectile.NewProjectile(
                        NPC.GetSource_FromAI(),
                        NPC.Center,
                        vel,
                        ModContent.ProjectileType<ApothecaryWarpBolt>(),
                        18,
                        1f,
                        Main.myPlayer,
                        0f,
                        0f,
                        NPC.ai[0]);
                }
                if (!Main.dedServ)
                    BattleEffects.Play("Warp", NPC.Center, 0.42f, 0.28f, 2);
            }
        }
        else
        {
            NPC.velocity *= 0.94f;
        }

        if (!Main.dedServ && Main.GameUpdateCount % (BattleEffects.Reduced ? 10 : 5) == 0)
            Lighting.AddLight(NPC.Center, 0.45f, 0.18f, 0.72f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            ModContent.GetInstance<ApothecarySystem>().OnRitualNpcKilled(NPC, isConduit: false, isWarden: false);
        if (!Main.dedServ)
            BattleEffects.Burst(NPC.Center, ApothecaryCatalog.PsyTint, 10, 4.5f);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        float bob = MathF.Sin((Main.GameUpdateCount + NPC.whoAmI * 13) * 0.1f) * 3f;
        Vector2 c = NPC.Center + new Vector2(0f, bob);
        Color ink = ApothecaryCatalog.InkDark;
        Color cloakDark = new(44, 24, 68);
        Color cloakMid = new(82, 46, 128);
        Color hot = NPC.ai[1] > 95f ? ApothecaryCatalog.GoldHot : ApothecaryCatalog.PsyTint;

        // Bold 2x2 pixel-snapped hooded apparition silhouette
        ApothecaryDrawUtil.OutlinedBox(c + new Vector2(0f, 8f), 18, 20, cloakDark, ink);
        ApothecaryDrawUtil.OutlinedBox(c - new Vector2(0f, 8f), 22, 16, cloakMid, ink);
        // Inner third-eye glow (telegraphs shot when bright gold)
        ApothecaryDrawUtil.PixelRect(c + new Vector2(NPC.direction * 4f, -8f), 6, 6, hot);
        ApothecaryDrawUtil.PixelRect(c + new Vector2(NPC.direction * 4f, -8f), 2, 2, Color.White);
        // Trailing spectral hem pips
        ApothecaryDrawUtil.PixelRect(c + new Vector2(-6f, 20f), 4, 6, cloakMid);
        ApothecaryDrawUtil.PixelRect(c + new Vector2(6f, 22f), 4, 6, cloakDark);
        return false;
    }
}

/// <summary>
/// Interactive Perils Conduit spawned during Psychic Awakening Perils Surges.
/// Destroying it before its charge finishes triggers Sanctioning Backlash (+15% progress, party heal/mana).
/// ai[0] = AwakeningSerial, ai[1] = charge ticks (detonates at ChargeMax = 420 ticks / 7s).
/// </summary>
public sealed class ApothecaryWarpConduit : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";
    public const int ChargeMax = 420;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 34;
        NPC.height = 48;
        NPC.damage = 18;
        NPC.defense = 6;
        NPC.lifeMax = 240;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = 0f;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (Main.netMode != NetmodeID.MultiplayerClient && (!sys.AwakeningActive || (int)NPC.ai[0] != sys.AwakeningSerial))
        {
            NPC.active = false;
            return;
        }
        if (NPC.timeLeft < 60)
            NPC.timeLeft = 60;

        NPC.velocity = Vector2.Zero;
        NPC.ai[1]++;
        if (Main.netMode != NetmodeID.MultiplayerClient && NPC.ai[1] >= ChargeMax)
        {
            sys.OnConduitDetonated(NPC.Center);
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            return;
        }

        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, 0.86f, 0.24f, 0.56f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            ModContent.GetInstance<ApothecarySystem>().OnRitualNpcKilled(NPC, isConduit: true, isWarden: false);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", NPC.Center, 0.72f, 0.2f, 2);
            BattleEffects.Burst(NPC.Center, ApothecaryCatalog.GoldHot, 16, 5.8f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        float charge = MathHelper.Clamp(NPC.ai[1] / ChargeMax, 0f, 1f);
        float time = (Main.GameUpdateCount % 100000) * 0.08f;
        Vector2 c = NPC.Center + new Vector2(0f, MathF.Sin(time) * 3f);

        Color ink = ApothecaryCatalog.InkDark;
        Color body = Color.Lerp(new Color(148, 44, 134), new Color(242, 68, 76), charge);
        Color core = Color.Lerp(ApothecaryCatalog.PsyTint, Color.White, charge);

        // Tether beam back to central Astral Obelisk so player immediately sees what it's corrupting
        if (sys.AwakeningActive)
            BattleEffects.Line(c, sys.AwakeningAnchor - Vector2.UnitY * 72f, body * (0.45f + 0.4f * charge), 2f + charge * 2f);

        // Contracting charge telegraph ring
        float ringR = MathHelper.Lerp(56f, 22f, charge);
        BattleEffects.Ring(c, ringR + 2f, ink * 0.8f, 4f, 16);
        BattleEffects.Ring(c, ringR, body * 0.9f, 2f, 16);

        // Fractured obelisk crystal silhouette
        ApothecaryDrawUtil.OutlinedBox(c, 16, 36, body, ink);
        ApothecaryDrawUtil.OutlinedBox(c, 26, 12, new Color(56, 38, 78), ink);
        ApothecaryDrawUtil.PixelRect(c, 6, 20, core);
        return false;
    }
}

/// <summary>
/// Phase 3 Astral Warden mini-boss ("Shadow of the Veil").
/// Readable 3-bolt fan, pre-telegraphed blink reposition, and orbiting rune shields.
/// ai[0] = AwakeningSerial, ai[1] = cycle timer, ai[2] = blink X, ai[3] = blink Y.
/// </summary>
public sealed class ApothecaryAstralWarden : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 68;
        NPC.damage = 38;
        NPC.defense = 14;
        NPC.lifeMax = 1150;
        NPC.knockBackResist = 0.1f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = 0f;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (Main.netMode != NetmodeID.MultiplayerClient && (!sys.AwakeningActive || (int)NPC.ai[0] != sys.AwakeningSerial))
        {
            NPC.active = false;
            return;
        }
        if (NPC.timeLeft < 60)
            NPC.timeLeft = 60;

        NPC.TargetClosest(true);
        Player target = Main.player[NPC.target];
        if (target is not { active: true, dead: false })
        {
            NPC.velocity *= 0.92f;
            return;
        }

        NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.ai[1]++;

        // Smooth hover orbit above player while staying near ritual arena
        Vector2 hoverGoal = Vector2.Lerp(target.Center, sys.AwakeningAnchor, 0.35f) + new Vector2(MathF.Cos(Main.GameUpdateCount * 0.03f) * 210f, -110f);
        Vector2 delta = hoverGoal - NPC.Center;
        if (delta.LengthSquared() > 20f * 20f)
            NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) * 4.4f, 0.06f);

        // Attack 1 (tick 95): 3-bolt readable violet fan
        if ((int)NPC.ai[1] == 95 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Vector2 baseDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
            for (int k = -1; k <= 1; k++)
            {
                Vector2 vel = baseDir.RotatedBy(k * 0.24f) * 8.6f;
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    vel,
                    ModContent.ProjectileType<ApothecaryWarpBolt>(),
                    24,
                    1.5f,
                    Main.myPlayer,
                    0f,
                    0f,
                    NPC.ai[0]);
            }
            if (!Main.dedServ)
                BattleEffects.Play("Warp", NPC.Center, 0.65f, -0.08f, 2);
        }

        // Attack 2 (tick 170): telegraph Astral Shear on player's horizontal position
        if ((int)NPC.ai[1] == 170 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Vector2 shearCenter = ApothecarySystem.ClampToSafeWorld(new Vector2(target.Center.X, target.Bottom.Y - 180f));
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                shearCenter,
                Vector2.Zero,
                ModContent.ProjectileType<ApothecaryWarpShear>(),
                32,
                2f,
                Main.myPlayer,
                0f,
                0f,
                NPC.ai[0]);
        }

        // Attack 3 (ticks 220..265): pre-telegraphed blink to opposite flank
        if ((int)NPC.ai[1] == 220 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            float flank = target.Center.X >= sys.AwakeningAnchor.X ? -240f : 240f;
            Vector2 dest = ApothecarySystem.ClampToSafeWorld(sys.AwakeningAnchor + new Vector2(flank, -110f));
            NPC.ai[2] = dest.X;
            NPC.ai[3] = dest.Y;
            NPC.netUpdate = true;
        }
        if ((int)NPC.ai[1] == 265)
        {
            Vector2 dest = new(NPC.ai[2], NPC.ai[3]);
            if (dest != Vector2.Zero)
            {
                if (!Main.dedServ)
                {
                    BattleEffects.Burst(NPC.Center, ApothecaryCatalog.PsyTint, 12, 4.5f);
                    BattleEffects.Play("Blink", dest, 0.62f, -0.15f, 2);
                }
                NPC.Center = dest;
                NPC.velocity = Vector2.Zero;
            }
            NPC.ai[1] = 0f;
            NPC.ai[2] = 0f;
            NPC.ai[3] = 0f;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }

        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, 0.78f, 0.42f, 1.0f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            ModContent.GetInstance<ApothecarySystem>().OnRitualNpcKilled(NPC, isConduit: false, isWarden: true);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Victory", NPC.Center, 0.72f, 0.12f, 2);
            BattleEffects.Burst(NPC.Center, ApothecaryCatalog.GoldHot, 24, 7.2f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        float time = (Main.GameUpdateCount % 100000) * 0.06f;
        Vector2 c = NPC.Center + new Vector2(0f, MathF.Sin(time) * 4f);
        Color ink = ApothecaryCatalog.InkDark;
        Color plateDark = new(36, 26, 62);
        Color plateMid = new(78, 56, 134);
        Color trim = ApothecaryCatalog.GoldHot;
        Color core = NPC.ai[1] is >= 70f and < 98f ? Color.White : ApothecaryCatalog.PsyTint;

        // Pre-blink landing reticle telegraph
        if (NPC.ai[1] is >= 220f and < 265f && (NPC.ai[2] != 0f || NPC.ai[3] != 0f))
        {
            Vector2 dest = new(NPC.ai[2], NPC.ai[3]);
            BattleEffects.Sight(dest, 28f, ApothecaryCatalog.GoldHot * 0.85f, time);
            BattleEffects.Line(c, dest, ApothecaryCatalog.PsyTint * 0.35f, 2f);
        }

        // Tall armored Astral Sentinel silhouette (shoulders, torso, horned helm, floating lower robes)
        ApothecaryDrawUtil.OutlinedBox(c + new Vector2(0f, 16f), 26, 28, plateDark, ink);
        ApothecaryDrawUtil.OutlinedBox(c - new Vector2(0f, 4f), 36, 24, plateMid, ink);
        ApothecaryDrawUtil.OutlinedBox(c - new Vector2(18f, 10f), 12, 14, trim, ink);
        ApothecaryDrawUtil.OutlinedBox(c + new Vector2(18f, -10f), 12, 14, trim, ink);
        ApothecaryDrawUtil.OutlinedBox(c - new Vector2(0f, 24f), 18, 18, plateDark, ink);
        // Glowing visor eye
        ApothecaryDrawUtil.PixelRect(c + new Vector2(NPC.direction * 3f, -24f), 8, 4, core);
        // Chest warp core
        ApothecaryDrawUtil.PixelRect(c - new Vector2(0f, 4f), 8, 10, core);

        // 3 orbiting rune shields
        for (int i = 0; i < 3; i++)
        {
            float a = time * 1.2f + i * MathHelper.TwoPi / 3f;
            Vector2 orb = c + new Vector2(MathF.Cos(a) * 42f, MathF.Sin(a) * 18f);
            ApothecaryDrawUtil.OutlinedBox(orb, 8, 12, ApothecaryCatalog.PsyTint, ink);
            ApothecaryDrawUtil.PixelRect(orb, 4, 4, trim);
        }

        return false;
    }
}
