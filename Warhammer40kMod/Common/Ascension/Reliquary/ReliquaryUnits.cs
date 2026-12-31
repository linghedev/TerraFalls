using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Tags temporary enemies spawned by Reliquary exploration adventures.
/// Keeps them strictly isolated from Crusade/Chapter BattleOrigin and prevents infinite loot farming.
/// </summary>
public sealed class ReliquaryUnit : GlobalNPC
{
    public override bool InstancePerEntity => true;

    internal ushort RunSerial;
    internal byte SiteId;
    internal sbyte LinkNode = -1;

    public override bool PreKill(NPC npc)
    {
        if (RunSerial == 0) return true;
        ReliquarySystem.Instance?.OnGuardianKilled(npc, this);
        // Adventure guardians are encounter obstacles, not an infinite loot/coin farm.
        return false;
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(RunSerial != 0);
        if (RunSerial == 0) return;
        binaryWriter.Write(RunSerial);
        binaryWriter.Write(SiteId);
        binaryWriter.Write(LinkNode);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        bool tagged = bitReader.ReadBit();
        if (!tagged)
        {
            RunSerial = 0;
            SiteId = 0;
            LinkNode = -1;
            return;
        }
        RunSerial = binaryReader.ReadUInt16();
        SiteId = binaryReader.ReadByte();
        LinkNode = binaryReader.ReadSByte();
    }

    internal static void ClearRun(ushort serial)
    {
        if (serial == 0) return;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.TryGetGlobalNPC<ReliquaryUnit>(out var unit) && unit.RunSerial == serial)
                {
                    n.life = 0;
                    n.active = false;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
                }
            }
        }

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.TryGetGlobalProjectile<ReliquaryShot>(out var shot) && shot.RunSerial == serial)
            {
                shot.Canceled = true;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
                p.Kill();
            }
        }
    }
}

/// <summary>
/// Tags hostile projectiles launched by Reliquary adventure guardians so teardown leaves zero remnants.
/// </summary>
public sealed class ReliquaryShot : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal ushort RunSerial;
    internal bool Canceled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } &&
            parent.TryGetGlobalNPC<ReliquaryUnit>(out var unit) && unit.RunSerial != 0)
        {
            RunSerial = unit.RunSerial;
        }
        else if (source is EntitySource_Parent { Entity: Projectile parentProj } &&
            parentProj.TryGetGlobalProjectile<ReliquaryShot>(out var parentShot) && parentShot.RunSerial != 0)
        {
            RunSerial = parentShot.RunSerial;
        }
    }

    public override bool PreKill(Projectile projectile, int timeLeft) => !Canceled;
}

/// <summary>
/// Per-player state for Reliquary landmark interactions and the five functional exploration rewards.
/// </summary>
public sealed class ReliquaryPlayer : ModPlayer
{
    // Adventure runtime state (transient, reset on unload/enter/death)
    internal int InteractCooldown;
    internal int GateCooldown;
    internal int PhaseGraceTicks;
    internal int FlameTicks;
    internal int MeleeHitCooldown;
    internal int BellCooldown;

    // Equipped functional exploration reward flags
    internal bool HasSacredCenser;
    internal bool HasDynamoCoil;
    internal bool HasBioGland;

    // Reward mechanics state
    internal float StaticCharge;
    internal int ArcCooldown;
    internal int BioPulseTimer;
    internal int BioSporeBurstCooldown;
    internal Vector2 FoldAnchorPos;
    internal int FoldAnchorTicks;

    public override void ResetEffects()
    {
        HasSacredCenser = false;
        HasDynamoCoil = false;
        HasBioGland = false;
    }

    public override void OnEnterWorld()
    {
        ResetRuntimeState();
    }

    public override void UpdateDead()
    {
        FlameTicks = 0;
        PhaseGraceTicks = 0;
        GateCooldown = 0;
        FoldAnchorTicks = 0;
        FoldAnchorPos = Vector2.Zero;
        StaticCharge = 0f;
    }

    internal void ResetRuntimeState()
    {
        InteractCooldown = 0;
        GateCooldown = 0;
        PhaseGraceTicks = 0;
        FlameTicks = 0;
        MeleeHitCooldown = 0;
        BellCooldown = 0;
        StaticCharge = 0f;
        ArcCooldown = 0;
        BioPulseTimer = 0;
        BioSporeBurstCooldown = 0;
        FoldAnchorPos = Vector2.Zero;
        FoldAnchorTicks = 0;
    }

    public override void PostUpdateEquips()
    {
        if (InteractCooldown > 0) InteractCooldown--;
        if (GateCooldown > 0) GateCooldown--;
        if (MeleeHitCooldown > 0) MeleeHitCooldown--;
        if (BellCooldown > 0) BellCooldown--;
        if (ArcCooldown > 0) ArcCooldown--;
        if (BioSporeBurstCooldown > 0) BioSporeBurstCooldown--;

        if (PhaseGraceTicks > 0)
        {
            PhaseGraceTicks--;
            Player.moveSpeed += 0.14f;
        }

        if (FlameTicks > 0)
        {
            FlameTicks--;
            if (!Main.dedServ)
            {
                float flash = BattleEffects.Flash;
                Lighting.AddLight(Player.Center, 0.95f * flash, 0.66f * flash, 0.24f * flash);
            }
        }

        if (FoldAnchorTicks > 0)
        {
            FoldAnchorTicks--;
            if (FoldAnchorTicks <= 0 || Player.DistanceSQ(FoldAnchorPos) > 1250f * 1250f)
            {
                FoldAnchorTicks = 0;
                FoldAnchorPos = Vector2.Zero;
            }
            else if (!Main.dedServ)
            {
                Lighting.AddLight(FoldAnchorPos - Vector2.UnitY * 22f, 0.20f, 0.72f, 0.48f);
            }
        }

        // Reward 1: Cathedral Sanctified Flame Censer (accessory)
        if (HasSacredCenser)
        {
            if (!Main.dedServ)
            {
                float f = BattleEffects.Flash;
                Lighting.AddLight(Player.Center, 0.78f * f, 0.58f * f, 0.24f * f);
            }

            if (Player.statLife > Player.statLifeMax2 / 2)
            {
                Player.endurance += 0.06f;
                Player.lifeRegen += 3;
            }

            bool hasBurn = Player.HasBuff(BuffID.OnFire) || Player.HasBuff(BuffID.OnFire3) ||
                Player.HasBuff(BuffID.CursedInferno) || Player.HasBuff(BuffID.ShadowFlame);
            bool lowHp = Player.statLife > 0 && Player.statLife <= (int)(Player.statLifeMax2 * 0.45f);
            if ((lowHp || hasBurn) && !Player.HasBuff(ModContent.BuffType<ReliquaryCenserCooldownBuff>()))
            {
                TriggerSacredPurge();
            }
        }

        // Reward 2: Works Voltaic Grid Coil (accessory)
        if (HasDynamoCoil)
        {
            float speed = Player.velocity.Length();
            if (speed > 1.8f && StaticCharge < 100f)
                StaticCharge = MathF.Min(100f, StaticCharge + speed * 0.22f);

            if (!Main.dedServ && StaticCharge >= 100f && Main.GameUpdateCount % (BattleEffects.Reduced ? 22 : 12) == 0)
            {
                BattleEffects.Sparks(Player.Center, DustID.Electric, 1, 2.2f, 0.9f);
            }
        }
        else if (StaticCharge > 0f)
        {
            StaticCharge = MathF.Max(0f, StaticCharge - 1.5f);
        }

        // Reward 3: Hive Synaptic Pheromone Gland (accessory)
        if (HasBioGland)
        {
            BioPulseTimer++;
            if (BioPulseTimer >= 540) // every 9 seconds
            {
                BioPulseTimer = 0;
                ApplyBioMarkNearest();
            }
        }
        else
        {
            BioPulseTimer = 0;
        }
    }

    private void TriggerSacredPurge()
    {
        Player.AddBuff(ModContent.BuffType<ReliquaryCenserCooldownBuff>(), 24 * 60);
        Player.ClearBuff(BuffID.OnFire);
        Player.ClearBuff(BuffID.OnFire3);
        Player.ClearBuff(BuffID.CursedInferno);
        Player.ClearBuff(BuffID.ShadowFlame);

        if (Player.whoAmI == Main.myPlayer)
        {
            int heal = Math.Min(28, Math.Max(0, Player.statLifeMax2 - Player.statLife));
            if (heal > 0)
            {
                Player.statLife += heal;
                Player.HealEffect(heal, true);
            }

            int dmg = Main.hardMode ? 68 : 34;
            Projectile.NewProjectile(
                Player.GetSource_Accessory(new Item(ModContent.ItemType<ReliquarySacredCenser>())),
                Player.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ReliquaryPulseProj>(),
                dmg,
                5f,
                Player.whoAmI,
                1f, // mode 1 = Sacred Flame Purge
                190f
            );
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", Player.Center, 0.62f, 0.14f, 2);
            BattleEffects.Burst(Player.Center, ReliquaryData.SiteAccent(1), 16, 5.2f);
        }
    }

    private void ApplyBioMarkNearest()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        NPC best = null;
        float bestSq = 380f * 380f;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly) continue;
            float dSq = n.Center.DistanceSQ(Player.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        if (best == null) return;

        best.AddBuff(BuffID.Oiled, 240);
        best.AddBuff(BuffID.Venom, 240);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Spit", best.Center, 0.35f, 0.22f, 2);
            BattleEffects.Burst(best.Center, ReliquaryData.SiteAccent(3), 10, 3.6f);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        HandleRewardOnHit(target, damageDone);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.type == ModContent.ProjectileType<ReliquaryArcProj>() ||
            proj.type == ModContent.ProjectileType<ReliquarySporeProj>())
            return;
        HandleRewardOnHit(target, damageDone);
    }

    private void HandleRewardOnHit(NPC target, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || target == null || target.friendly) return;

        // Voltaic Grid Coil: discharge chain arc at 100% static charge
        if (HasDynamoCoil && StaticCharge >= 100f && ArcCooldown <= 0)
        {
            StaticCharge = 0f;
            ArcCooldown = 180;
            int arcDmg = Math.Clamp((int)(damageDone * 0.65f), Main.hardMode ? 32 : 16, Main.hardMode ? 115 : 52);
            SpawnChainArc(target, arcDmg);
        }

        // Synaptic Pheromone Gland: small spore burst on kill
        if (HasBioGland && target.life <= 0 && BioSporeBurstCooldown <= 0)
        {
            BioSporeBurstCooldown = 45;
            int sporeDmg = Main.hardMode ? 48 : 22;
            Projectile.NewProjectile(
                Player.GetSource_Misc("ReliquaryBioGland"),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ReliquarySporeProj>(),
                sporeDmg,
                2.5f,
                Player.whoAmI
            );
        }
    }

    private void SpawnChainArc(NPC first, int damage)
    {
        Vector2 prev = Player.Center;
        int currentWho = first.whoAmI;
        int firstId = first.whoAmI;
        int secondId = -1;

        for (int hop = 0; hop < 3; hop++)
        {
            NPC target = Main.npc[currentWho];
            if (!target.active) break;

            Vector2 to = target.Center;
            Vector2 delta = to - prev;
            float len = MathF.Max(12f, delta.Length());
            Vector2 dir = delta / len;

            Projectile.NewProjectile(
                Player.GetSource_Misc("ReliquaryDynamoCoil"),
                prev,
                dir,
                ModContent.ProjectileType<ReliquaryArcProj>(),
                damage,
                2f,
                Player.whoAmI,
                len,
                hop
            );

            prev = to;
            if (hop == 1) secondId = currentWho;

            // Find next distinct enemy within 260px
            int nextWho = -1;
            float bestSq = 260f * 260f;
            foreach (NPC cand in Main.ActiveNPCs)
            {
                if (!cand.CanBeChasedBy() || cand.friendly) continue;
                if (cand.whoAmI == firstId || cand.whoAmI == secondId || cand.whoAmI == currentWho) continue;
                float dSq = cand.Center.DistanceSQ(prev);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    nextWho = cand.whoAmI;
                }
            }
            if (nextWho < 0) break;
            currentWho = nextWho;
            damage = Math.Max(8, (int)(damage * 0.82f));
        }

        if (!Main.dedServ)
            BattleEffects.Play("Gauss", first.Center, 0.55f, 0.24f, 2);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (PhaseGraceTicks > 0)
        {
            Player.SetImmuneTimeForAllTypes(36);
            PhaseGraceTicks = 0;
            if (!Main.dedServ)
            {
                BattleEffects.Play("Blink", Player.Center, 0.55f, 0.25f, 2);
                BattleEffects.Burst(Player.Center, ReliquaryData.SiteAccent(4), 12, 4.2f);
            }
            return true;
        }
        return false;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            ReliquarySystem.Instance?.OnPlayerHurt(Player, info.Damage);
        }
    }
}
