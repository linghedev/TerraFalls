using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Hooks ONLY our Epitaph-spawned KeeperOfSecrets or NecronOverlord (strictly matched by
/// BattleOrigin.Wave == Mark and BossIndex). Normal field encounters stay completely untouched.
/// </summary>
public sealed class EpitaphBossHook : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => entity.ModNPC is KeeperOfSecrets or NecronOverlord;

    public override bool PreAI(NPC npc)
    {
        var sys = EpitaphSystem.Instance;
        if (!sys.IsOurBoss(npc)) return true;

        var s = sys.Scene;
        if (s.Away != 0)
        {
            npc.velocity = Vector2.Zero;
            npc.dontTakeDamage = true;
            npc.timeLeft = 750;
            return false;
        }

        // Stage 2 Collapse & Stage 3 Escalation brief theatrical hold
        if (sys.StageTransitionLockTicks > 0)
        {
            Vector2 apex = s.Center - Vector2.UnitY * 185f;
            npc.Center = BossTerrain.Reachable(npc, Vector2.Lerp(npc.Center, apex, 0.08f));
            npc.velocity *= 0.80f;
            npc.dontTakeDamage = true;
            npc.timeLeft = 750;
            return false;
        }

        // Counterplay Breach stagger window: vulnerable and held still
        if (s.BreachTick > 0)
        {
            npc.dontTakeDamage = false;
            npc.velocity *= 0.80f;
            npc.timeLeft = 750;
            return false;
        }

        return true;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        var sys = EpitaphSystem.Instance;
        if (!sys.IsOurBoss(npc)) return;

        var s = sys.Scene;
        if (s.BreachTick > 0)
            modifiers.FinalDamage *= 1.70f;
        else if (s.UltState == EpitaphUltState.Active)
            modifiers.FinalDamage *= 0.78f;

        // Soft stage-gate floor so extreme dogpile burst DPS still plays Stage 2 collapse & Stage 3 escalation
        if (s.Stage == 1)
        {
            int floor = (int)(npc.lifeMax * (s.IsTomb ? 0.60f : 0.63f));
            modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
            {
                if (npc.life - info.Damage < floor)
                    info.Damage = Math.Max(1, npc.life - floor);
            };
        }
        else if (s.Stage == 2)
        {
            int floor = (int)(npc.lifeMax * (s.IsTomb ? 0.26f : 0.28f));
            modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
            {
                if (npc.life - info.Damage < floor)
                    info.Damage = Math.Max(1, npc.life - floor);
            };
        }
    }

    public override void OnKill(NPC npc)
    {
        var sys = EpitaphSystem.Instance;
        if (sys.IsOurBoss(npc))
            sys.OnBossSlain(npc);
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || npc.IsABestiaryIconDummy) return;
        var sys = EpitaphSystem.Instance;
        if (!sys.IsOurBoss(npc)) return;

        var s = sys.Scene;
        if (s.BreachTick > 0)
        {
            float frac = s.BreachTick / (float)EpitaphScene.BreachDuration;
            Color ringCol = s.IsTomb ? EpitaphSystem.TombGold : EpitaphSystem.SonicGold;
            BattleEffects.Ring(npc.Center, 74f, ringCol, 4f, 32, -MathHelper.PiOver2, MathHelper.TwoPi * frac);
            BattleEffects.Sight(npc.Center, 48f, Color.White * 0.9f, s.Age * 0.05f);
            return;
        }

        if (sys.StageTransitionLockTicks > 0)
        {
            float r = 46f + (60 - sys.StageTransitionLockTicks) * 2.2f;
            BattleEffects.Ring(npc.Center, r, sys.Accent * 0.85f, 3f, 28);
        }
    }
}

/// <summary>
/// Targetable Choir Bell Crystal hovering above the active Sonic Temple Counter-Pad.
/// Invulnerable while charging; flashes gold-cyan during the counter window so any weapon hit
/// immediately rings the harmonic counter (in addition to positional pad counterplay).
/// ai[0] = encounter Mark, ai[1] = pad index (0..2).
/// </summary>
public sealed class EpitaphChoirNode : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 48;
        NPC.lifeMax = 1;
        NPC.defense = 0;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.aiStyle = -1;
        NPC.npcSlots = 0.1f;
        NPC.value = 0f;
        NPC.HitSound = SoundID.Item27;
        NPC.DeathSound = SoundID.Item29;
        NPC.BossBar = Main.BigBossProgressBar.NeverValid;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = EpitaphSystem.Instance;
        var s = sys.Scene;
        if (!sys.Active || !s.IsSonic || s.Phase != EpitaphPhase.Duel
            || s.Mark != (ushort)NPC.ai[0] || s.UltState != EpitaphUltState.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) BattleOrigin.Remove(NPC);
            return;
        }

        NPC.timeLeft = 120;
        NPC.velocity = Vector2.Zero;
        NPC.localAI[0]++;

        bool inWindow = s.UltTick >= EpitaphSystem.SonicWindowStart;
        NPC.dontTakeDamage = !inWindow;

        if (!Main.dedServ)
        {
            Vector3 rgb = inWindow ? new Vector3(0.45f, 0.92f, 0.95f) : new Vector3(0.85f, 0.30f, 0.65f);
            Lighting.AddLight(NPC.Center, rgb * (0.65f * BattleEffects.Flash));
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Player actor = (uint)NPC.lastInteraction < Main.maxPlayers ? Main.player[NPC.lastInteraction] : null;
        EpitaphSystem.Instance.RegisterSonicBeatHit(NPC.Center, actor);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        BattleEffects.Play("Ready", NPC.Center, 0.72f, 0.18f);
        BattleEffects.Burst(NPC.Center, new Color(120, 248, 255), 18, 6.5f);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || NPC.IsABestiaryIconDummy) return false;

        var s = EpitaphSystem.Instance.Scene;
        bool inWindow = s.UltTick >= EpitaphSystem.SonicWindowStart;
        float progress = Math.Clamp(s.UltTick / (float)EpitaphSystem.SonicBeatTicks, 0f, 1f);
        float bob = MathF.Sin(NPC.localAI[0] * 0.14f) * 3f;
        Vector2 p = ArsenalFx.Snap2(NPC.Center + new Vector2(0f, bob));

        Color ink = new(16, 10, 24);
        Color body = inWindow ? new Color(110, 244, 255) : new Color(236, 98, 192);
        Color rim = inWindow ? new Color(252, 224, 124) : new Color(164, 60, 148);
        Color core = inWindow ? Color.White : new Color(255, 194, 236);

        // Shrinking rhythm timing ring around the Choir Bell
        float outerR = MathHelper.Lerp(62f, 22f, progress);
        BattleEffects.Ring(p, 22f, new Color(248, 218, 114) * (inWindow ? 1f : 0.62f), inWindow ? 4f : 2f, 20);
        BattleEffects.Ring(p, outerR, body * 0.90f, 3f, 24);

        // Crisp 2x2 pixel gilded bell-crystal silhouette
        ArsenalFx.PixelRect(p, 20f, 28f, 0f, ink);
        ArsenalFx.PixelRect(p, 14f, 22f, 0f, rim);
        ArsenalFx.PixelRect(p, 10f, 16f, 0f, body);
        ArsenalFx.PixelRect(p, 4f, 10f, 0f, core);
        // Side acoustic tuning prongs
        ArsenalFx.PixelRect(p + new Vector2(-14f, -4f), 6f, 16f, 0f, ink);
        ArsenalFx.PixelRect(p + new Vector2(-14f, -4f), 2f, 12f, 0f, rim);
        ArsenalFx.PixelRect(p + new Vector2(14f, -4f), 6f, 16f, 0f, ink);
        ArsenalFx.PixelRect(p + new Vector2(14f, -4f), 2f, 12f, 0f, rim);

        return false;
    }
}

/// <summary>
/// Targetable Spatial Phase Gate Pylon opened during the Necropolis Tomb ultimate.
/// Channels reanimation energy into NecronOverlord until destroyed by weapons or overloaded
/// by standing near its glyph ring.
/// ai[0] = encounter Mark, ai[1] = slot index (0..1).
/// </summary>
public sealed class EpitaphTombGate : ModNPC
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Pylon";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 72;
        NPC.lifeMax = 400;
        NPC.defense = 10;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.aiStyle = -1;
        NPC.npcSlots = 0.25f;
        NPC.value = 0f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.BossBar = Main.BigBossProgressBar.NeverValid;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = EpitaphSystem.Instance;
        var s = sys.Scene;
        if (!sys.Active || !s.IsTomb || s.Phase != EpitaphPhase.Duel
            || s.Mark != (ushort)NPC.ai[0] || s.UltState != EpitaphUltState.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) BattleOrigin.Remove(NPC);
            return;
        }

        NPC.timeLeft = 120;
        NPC.velocity = Vector2.Zero;
        NPC.localAI[0]++;

        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, new Vector3(0.24f, 0.86f, 0.32f) * (0.75f * BattleEffects.Flash));
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Player actor = (uint)NPC.lastInteraction < Main.maxPlayers ? Main.player[NPC.lastInteraction] : null;
        EpitaphSystem.Instance.OnTombGateDestroyed(NPC.Center, actor);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ || NPC.life > 0) return;
        BattleEffects.Play("Overload", NPC.Center, 0.72f, 0.14f);
        BattleEffects.Burst(NPC.Center, EpitaphSystem.TombEmerald, 22, 7.5f);
        EngineEffects.SpawnShockwave(NPC.Center, 10f, 92f, EpitaphSystem.TombEmerald, EpitaphSystem.TombGold, 18, false);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || NPC.IsABestiaryIconDummy) return false;

        var sys = EpitaphSystem.Instance;
        var s = sys.Scene;
        float frac = Math.Clamp(s.UltTick / (float)EpitaphSystem.TombChannelTicks, 0f, 1f);
        float age = NPC.localAI[0];
        Vector2 p = ArsenalFx.Snap2(NPC.Center + new Vector2(0f, MathF.Sin(age * 0.08f + NPC.ai[1]) * 3f));

        Color ink = new(10, 14, 18);
        Color basaltDark = new(26, 38, 44);
        Color basaltMid = new(52, 74, 82);
        Color gauss = EpitaphSystem.TombEmerald;
        Color core = new(218, 255, 198);

        // Energy tether feeding directly to NecronOverlord
        if (sys.Boss is { } boss)
        {
            BattleEffects.Line(p, boss.Center, gauss * 0.42f, 3f);
            float pulse = (age % 36f) / 36f;
            Vector2 packet = Vector2.Lerp(p, boss.Center, pulse);
            ArsenalFx.PixelRect(packet, 8f, 8f, MathHelper.PiOver4, core);
        }

        // Proximity overload circle & channel completion arc
        BattleEffects.Ring(p, EpitaphSystem.TombOverloadRadius, EpitaphSystem.TombGold * 0.42f, 2f, 24);
        BattleEffects.Ring(p, 44f, Color.Lerp(gauss, Color.OrangeRed, frac), 4f, 28,
            -MathHelper.PiOver2, MathHelper.TwoPi * frac);

        // 2x2 pixel-stepped obsidian portal gate silhouette
        ArsenalFx.PixelRect(p, 44f, 68f, 0f, ink);
        ArsenalFx.PixelRect(p, 38f, 62f, 0f, basaltDark);
        ArsenalFx.PixelRect(p + new Vector2(-14f, 0f), 8f, 58f, 0f, basaltMid);
        ArsenalFx.PixelRect(p + new Vector2(14f, 0f), 8f, 58f, 0f, basaltMid);
        // Inner shimmering emerald spatial aperture
        ArsenalFx.PixelRect(p, 20f, 48f, 0f, new Color(18, 86, 48));
        ArsenalFx.PixelRect(p, 12f, 42f, 0f, gauss * (0.78f + 0.22f * MathF.Sin(age * 0.22f)));
        ArsenalFx.PixelRect(p, 4f, 34f, 0f, core * BattleEffects.Flash);
        // Top capstone
        ArsenalFx.PixelRect(p - Vector2.UnitY * 34f, 28f, 10f, 0f, ink);
        ArsenalFx.PixelRect(p - Vector2.UnitY * 34f, 22f, 6f, 0f, basaltMid);
        ArsenalFx.PixelRect(p - Vector2.UnitY * 34f, 6f, 4f, 0f, EpitaphSystem.TombGold);

        // Compact HP bar above gate
        float hp = Math.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
        ArsenalFx.PixelBar(p - Vector2.UnitY * 46f, hp, gauss, EpitaphSystem.TombGold, false, 20f);

        return false;
    }
}

/// <summary>
/// Hostile Sonic Temple resonance crescent wave. Self-cleans if the arena ends or changes mark.
/// ai[0] = encounter Mark, ai[1] = arena Stage.
/// </summary>
public sealed class EpitaphResonanceWave : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 150;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void AI()
    {
        var sys = EpitaphSystem.Instance;
        if (!sys.Active || sys.Scene.Mark != (ushort)Projectile.ai[0] || sys.Scene.Phase != EpitaphPhase.Duel)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Projectile.localAI[0] < 36f)
            Projectile.velocity *= 1.012f;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.88f, 0.34f, 0.72f) * (0.55f * BattleEffects.Flash));
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
        => target.AddBuff(BuffID.Slow, 75);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float angle = Projectile.rotation;
        Vector2 dir = angle.ToRotationVector2();
        float span = 18f + Math.Min(22f, Projectile.localAI[0] * 0.35f);
        Vector2 pivot = Projectile.Center - dir * (span * 0.55f);
        Color ink = new(18, 10, 26);
        Color mid = EpitaphSystem.SonicMagenta;
        Color core = new(255, 224, 246);

        BattleEffects.Ring(pivot, span, ink, 8f, 12, angle - 0.85f, 1.70f);
        BattleEffects.Ring(pivot, span, mid, 4f, 12, angle - 0.85f, 1.70f);
        BattleEffects.Ring(pivot, span + 3f, core * BattleEffects.Flash, 2f, 12, angle - 0.65f, 1.30f);
        return false;
    }
}

/// <summary>
/// Hostile Necropolis Tomb dimensional gauss lance fired from open Spatial Gates.
/// ai[0] = encounter Mark, ai[1] = arena Stage.
/// </summary>
public sealed class EpitaphGateBeam : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 140;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void AI()
    {
        var sys = EpitaphSystem.Instance;
        if (!sys.Active || sys.Scene.Mark != (ushort)Projectile.ai[0] || sys.Scene.Phase != EpitaphPhase.Duel)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.88f, 0.34f) * (0.52f * BattleEffects.Flash));
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
        => target.AddBuff(BuffID.BrokenArmor, 90);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 p = Projectile.Center;
        Color ink = new(10, 14, 18);
        Color mid = EpitaphSystem.TombEmerald;
        Color core = new(226, 255, 206);

        ArsenalFx.PixelLine(p - dir * 18f, p + dir * 14f, ink, 10f);
        ArsenalFx.PixelLine(p - dir * 16f, p + dir * 12f, mid, 6f);
        ArsenalFx.PixelLine(p - dir * 12f, p + dir * 10f, core * BattleEffects.Flash, 2f);
        return false;
    }
}
