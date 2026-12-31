using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Tags Watch-owned enemy NPCs (including split horrors) with the encounter's unique Wave mark.
/// Guarantees clean kill credit, champion visual distinction, and zero-remnant teardown without
/// interfering with natural monsters, Crusade, or ChapterWorld.
/// </summary>
public sealed class WatchGlobalNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.ModNPC?.Mod == Mod;

    internal ushort WatchMark;
    internal byte Slot;
    internal bool IsChampion;
    internal bool Cleaning;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } && parent.TryGetGlobalNPC<WatchGlobalNpc>(out var pTag) && pTag.WatchMark != 0)
        {
            WatchMark = pTag.WatchMark;
            Slot = 0;
        }
    }

    public override bool PreKill(NPC npc)
    {
        if (Cleaning)
            return false;
        return true;
    }

    public override void OnKill(NPC npc)
    {
        if (WatchMark == 0 || Cleaning) return;
        ModContent.GetInstance<WatchSystem>()?.OnEnemyKilled(npc, this);
    }

    public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        bits.WriteBit(WatchMark != 0);
        bits.WriteBit(IsChampion);
        if (WatchMark != 0)
            writer.Write(WatchMark);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        bool tagged = bits.ReadBit();
        IsChampion = bits.ReadBit();
        WatchMark = tagged ? reader.ReadUInt16() : (ushort)0;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || npc.IsABestiaryIconDummy || !IsChampion || WatchMark == 0)
            return;

        // Crisp 2x2 pixel champion breach reticle so the final officer reads instantly at low effects.
        float pulse = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.11f);
        Color ring = new Color(214, 126, 255) * (0.78f * pulse);
        BattleEffects.Ring(npc.Center, Math.Max(npc.width, npc.height) * 0.62f + 10f, ring, 2f, 16);
        BattleEffects.Sight(npc.Center, Math.Max(npc.width, npc.height) * 0.56f + 6f, new Color(255, 206, 108) * 0.85f, Main.GameUpdateCount * 0.03f);
    }
}

/// <summary>
/// Tags Watch-owned hostile projectiles so cancellation/withdrawal cleanly retires every active shot
/// across server and clients with zero lingering detonations.
/// </summary>
public sealed class WatchGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.ModProjectile?.Mod == Mod;

    internal ushort WatchMark;
    internal bool Canceled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } && parent.TryGetGlobalNPC<WatchGlobalNpc>(out var nTag) && nTag.WatchMark != 0)
        {
            WatchMark = nTag.WatchMark;
        }
        else if (source is EntitySource_Parent { Entity: Projectile pProj } && pProj.TryGetGlobalProjectile<WatchGlobalProjectile>(out var pTag) && pTag.WatchMark != 0)
        {
            WatchMark = pTag.WatchMark;
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer)
    {
        bool tagged = Main.netMode == NetmodeID.Server && WatchMark != 0;
        bits.WriteBit(tagged);
        if (tagged)
            writer.Write(WatchMark);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader)
    {
        bool tagged = bits.ReadBit();
        ushort mark = tagged ? reader.ReadUInt16() : (ushort)0;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            WatchMark = mark;
    }

    public override bool PreKill(Projectile projectile, int timeLeft) => !Canceled;
}

/// <summary>
/// Targetable Warp-Shock Bomb dropped into the Gothic city during Watch Bomb-Shock waves.
/// Players can intercept and destroy it before its countdown ends for a counter-shock backlash,
/// or take cover inside the Lamp-Warden / Watch-Sergeant Shelter Zone before detonation.
/// Never damages any real-world tiles.
/// </summary>
public sealed class WatchShockBomb : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    // ai[0]: target landing Y (world px); ai[1]: fuse ticks remaining; ai[2]: fuse max ticks
    internal float TargetFloorY => NPC.ai[0];
    internal int FuseLeft => (int)NPC.ai[1];
    internal int FuseMax => Math.Max(1, (int)NPC.ai[2]);

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 52;
        NPC.damage = 0;
        NPC.defense = 10;
        NPC.lifeMax = 520;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.trapImmune = true;
        NPC.dontCountMe = true;
        NPC.value = 0f;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        WatchSystem sys = ModContent.GetInstance<WatchSystem>();
        if (sys == null || !sys.Active || sys.Scene.Ending)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.GetGlobalNPC<WatchGlobalNpc>().Cleaning = true;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        NPC.timeLeft = 300;
        NPC.localAI[0]++;

        float hoverY = TargetFloorY > 0f ? TargetFloorY - 46f : NPC.Center.Y;
        if (NPC.Center.Y < hoverY - 4f)
        {
            float dist = hoverY - NPC.Center.Y;
            NPC.velocity = new Vector2(0f, Math.Clamp(dist * 0.10f, 3.2f, 11f));
        }
        else
        {
            float bob = MathF.Sin(NPC.localAI[0] * 0.14f) * 0.45f;
            NPC.Center = new Vector2(NPC.Center.X, MathHelper.Lerp(NPC.Center.Y, hoverY, 0.25f) + bob);
            NPC.velocity = Vector2.Zero;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (NPC.ai[1] > 0f)
                NPC.ai[1]--;

            if (NPC.ai[1] <= 0f)
            {
                // Fuse expired without interception: detonate non-destructive shockwave!
                Vector2 detonateAt = new(NPC.Center.X, TargetFloorY > 0f ? TargetFloorY - 18f : NPC.Center.Y);
                sys.OnBombDetonated(detonateAt, NPC);
                NPC.GetGlobalNPC<WatchGlobalNpc>().Cleaning = true;
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }

            if ((int)NPC.localAI[0] % 15 == 0)
                NPC.netUpdate = true;
        }

        if (!Main.dedServ)
        {
            float urgency = 1f - Math.Clamp(FuseLeft / (float)FuseMax, 0f, 1f);
            float flash = BattleEffects.Flash;
            Lighting.AddLight(NPC.Center, (0.65f + 0.55f * urgency) * flash, 0.28f * flash, (0.85f - 0.35f * urgency) * flash);

            int chimeInterval = urgency > 0.72f ? 20 : urgency > 0.4f ? 36 : 54;
            if ((int)NPC.localAI[0] % chimeInterval == 1)
                BattleEffects.Play(urgency > 0.72f ? "Lock" : "Blink", NPC.Center, 0.44f, 0.15f + urgency * 0.35f, 2);

            if (!BattleEffects.Reduced && (int)NPC.localAI[0] % 8 == 0)
                BattleEffects.Sparks(NPC.Center, DustID.PurpleTorch, 1, 2.2f, 0.9f);
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        WatchGlobalNpc tag = NPC.GetGlobalNPC<WatchGlobalNpc>();
        if (tag.Cleaning) return;
        ModContent.GetInstance<WatchSystem>()?.OnBombIntercepted(NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        WatchArt.DrawShockBomb(spriteBatch, NPC);
        return false;
    }
}

/// <summary>
/// Expanding non-destructive Warp-Shock Wave spawned when a WatchShockBomb detonates.
/// Players standing inside the active golden Shelter Zone completely deflect the blast.
/// </summary>
public sealed class WatchShockWave : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private const int Duration = 26;
    private float Age => Projectile.localAI[0];
    private float Progress => Math.Clamp(Age / Duration, 0f, 1f);
    private float Radius => MathHelper.Lerp(26f, WatchStage.BombBlastRadius, 1f - MathF.Pow(1f - Progress, 2f));

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 760;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Duration;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool CanHitPlayer(Player target)
    {
        if (target == null || !target.active || target.dead || target.ghost)
            return false;
        WatchSystem sys = ModContent.GetInstance<WatchSystem>();
        if (sys == null || !sys.Active)
            return false;
        // Standing inside the Sanctuary Shelter Dome / Aegis Shield Wall completely blocks bomb shock!
        if (sys.IsPointSheltered(target.Center))
            return false;
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = new(
            Math.Clamp(Projectile.Center.X, targetHitbox.Left, targetHitbox.Right),
            Math.Clamp(Projectile.Center.Y, targetHitbox.Top, targetHitbox.Bottom));
        float dist = Vector2.Distance(Projectile.Center, closest);
        // Annular shock front: readable ring sweep rather than persistent linger box.
        return dist <= Radius + 14f && dist >= Math.Max(0f, Radius - 56f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (!Main.dedServ && Age == 1f)
        {
            BattleEffects.Kick(Projectile.Center, 7f, 1500f);
            BattleEffects.Play("Strike", Projectile.Center, 0.84f, -0.22f, 2);
            EngineEffects.SpawnShockwave(Projectile.Center, 24f, WatchStage.BombBlastRadius,
                new Color(188, 76, 246), new Color(255, 196, 98), 24, grounded: false);
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Slow, 110);
        target.AddBuff(BuffID.ShadowFlame, 90);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = 1f - Progress;
        float r = Radius;
        Color outer = new Color(186, 78, 244) * (0.85f * fade);
        Color inner = new Color(255, 206, 112) * (0.92f * fade);
        BattleEffects.Ring(Projectile.Center, r, outer, 6f * fade + 2f, 28);
        BattleEffects.Ring(Projectile.Center, Math.Max(8f, r - 10f), inner, 2f, 24);
        return false;
    }
}

/// <summary>
/// Clean non-destructive breach bolt fired by the Final-Push Breach Champion or rift fissures.
/// </summary>
public sealed class WatchRiftBolt : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/ChaosBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 145;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.45f * flash, 0.18f * flash, 0.65f * flash);
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.ShadowFlame, 90);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, new Color(196, 108, 255), 6, 3f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 p = Projectile.Center;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color edge = new(192, 86, 252);
        Color core = new(255, 224, 152);
        BattleEffects.Trail(Projectile, edge, 5f);
        BattleEffects.Beam(p - dir * 8f, p + dir * 8f, edge, 6f, 0.92f);
        BattleEffects.Line(p - dir * 5f, p + dir * 5f, core, 2f);
        return false;
    }
}

/// <summary>
/// Tactical resolve buff granted by fighting beside the Watch-Sergeant, inside the Lamp-Warden's
/// Lantern Halo, or scoring a Bomb Intercept / Shelter Counter during the Watch companion arc.
/// </summary>
public sealed class WatchResolve : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 8;
        player.GetDamage(DamageClass.Generic) += 0.10f;
        player.moveSpeed += 0.15f;
        player.lifeRegen += 2;
    }
}
