using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Interactive hatchery / brood incubator inside the Site(3) hive chamber.
/// Role (ai[0]): 0 = Phase 1 Chamber Hatchery, 1 = Boss-Tethered Node, 2 = Overcharged Siphon Node.
/// Incubation (ai[1]): 0..100%; reaching 100% hatches an actual brood wave and spikes Hive Infection.
/// Players can destroy it directly OR disrupt/cauterize it via Action 1.
/// </summary>
public sealed class BroodheartIncubator : ModNPC
{
    public const int RoleHatchery = 0;
    public const int RoleBossNode = 1;
    public const int RoleBossSiphon = 2;

    public override string Texture => "Warhammer40kMod/Assets/Field/SporeNest";

    internal int Role
    {
        get => (int)NPC.ai[0];
        set => NPC.ai[0] = value;
    }

    internal float Incubation
    {
        get => NPC.ai[1];
        set => NPC.ai[1] = Math.Clamp(value, 0f, 100f);
    }

    internal int SlotIndex => (int)NPC.ai[2];
    internal int BossIndex => (int)NPC.ai[3] - 1;
    internal bool IsSiphoned => Role == RoleBossSiphon;
    internal int CauterizeFlash;

    private Vector2 _anchor;
    private bool _anchored;
    private bool _backlashTriggered;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers value = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, value);
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 56;
        NPC.lifeMax = 1450;
        NPC.defense = 12;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 0.5f;
        NPC.value = 0f;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.buffImmune[BuffID.Confused] = true;
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(_anchor.X);
        writer.Write(_anchor.Y);
        writer.Write((byte)Math.Clamp(CauterizeFlash, 0, 255));
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        _anchor = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _anchored = _anchor != Vector2.Zero;
        CauterizeFlash = reader.ReadByte();
    }

    public override void AI()
    {
        var sys = BroodheartSystem.Instance;
        if (!sys.Active || sys.Ending)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                BattleOrigin.Remove(NPC);
            return;
        }

        if (!_anchored)
        {
            _anchor = NPC.Center;
            _anchored = true;
        }

        // Lock tightly to safe cavern anchor with tiny organic hover sway
        float bob = MathF.Sin(Main.GameUpdateCount * 0.06f + NPC.whoAmI * 1.4f) * 2.5f;
        NPC.Center = _anchor + new Vector2(0f, bob);
        NPC.velocity = Vector2.Zero;
        NPC.timeLeft = 600;
        if (CauterizeFlash > 0) CauterizeFlash--;

        // Boss-tethered nodes despawn cleanly if their Matriarch is gone or dying
        if (Role >= RoleBossNode)
        {
            NPC boss = GetBoss();
            if (boss == null || boss.ModNPC is not BroodheartMatriarch mat || mat.IsDying)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    BattleOrigin.Remove(NPC);
                return;
            }
        }

        // Authoritative incubation tick on server/SP
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            float baseRate = Role == RoleHatchery ? 0.115f : 0.088f; // ~14.5s hatchery, ~18.9s boss node
            if (sys.Escalated) baseRate *= 1.18f;
            if (sys.Infection >= 75) baseRate *= 1.42f;
            else if (sys.Infection >= 40) baseRate *= 1.18f;
            if (IsSiphoned) baseRate *= 1.35f;

            Incubation += baseRate;

            // Ripening incubators emit pressure into Hive Infection
            if (Main.GameUpdateCount % 60 == 0)
            {
                int pressure = IsSiphoned ? 3 : (Incubation >= 70f ? 2 : 1);
                sys.AddInfection(pressure);
            }

            // If ignored until 100%, hatch an actual brood wave & spike Infection!
            if (Incubation >= 100f)
            {
                Incubation = 18f;
                sys.HatchFromIncubator(NPC);
                NPC.netUpdate = true;
            }
            else if (Main.GameUpdateCount % 30 == 0)
            {
                NPC.netUpdate = true;
            }
        }

        if (!Main.dedServ)
        {
            float inc = Incubation * 0.01f;
            float flash = BattleEffects.Flash;
            Color glow = IsSiphoned ? BroodheartArt.CauterizeGold : Color.Lerp(BroodheartArt.SporeHot, BroodheartArt.AcidHot, inc);
            Lighting.AddLight(NPC.Center, glow.ToVector3() * ((0.42f + inc * 0.40f) * flash));

            // Capped bio-spore trickle when near hatching
            if (inc >= 0.72f && Main.GameUpdateCount % (BattleEffects.Reduced ? 22 : 12) == 0
                && Main.LocalPlayer.DistanceSQ(NPC.Center) < 1600f * 1600f)
            {
                BattleEffects.Sparks(NPC.Top, DustID.CursedTorch, 1, 1.5f, 0.9f, -Vector2.UnitY * 1.4f);
            }
        }
    }

    internal NPC GetBoss()
    {
        int idx = BossIndex;
        if ((uint)idx >= Main.maxNPCs) return null;
        NPC n = Main.npc[idx];
        return n.active && n.ModNPC is BroodheartMatriarch ? n : null;
    }

    /// <summary>
    /// Server/SP only: triggered by BroodheartMatriarch Attack 0 (Incubator Spore Barrage).
    /// Accelerates incubation and fires a readable 4-way acid-dart pulse.
    /// </summary>
    internal void ChannelBossPulse(int projectileDamage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !NPC.active) return;
        Incubation = Math.Min(96f, Incubation + 32f);
        float offset = (Main.GameUpdateCount % 2 == 0) ? 0f : MathHelper.PiOver4;
        for (int i = 0; i < 4; i++)
        {
            Vector2 vel = (offset + i * MathHelper.PiOver2).ToRotationVector2() * 6.8f;
            int id = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, vel,
                ModContent.ProjectileType<BroodheartLashProj>(), projectileDamage, 1f, Main.myPlayer, 1f);
            if ((uint)id < Main.maxProjectiles)
                BroodheartSystem.Instance.TagProjectile(Main.projectile[id]);
        }
        NPC.netUpdate = true;
    }

    /// <summary>
    /// Server/SP only: called by BroodheartSystem Action 1 (Thermal Cauterize Pulse).
    /// Deals authoritative thermal disruption, rolls back incubation, and triggers Synaptic Backlash if applicable.
    /// </summary>
    internal bool ApplyCauterize(int thermalDamage, float incubationRollback)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !NPC.active) return false;

        Incubation = Math.Max(0f, Incubation - incubationRollback);
        CauterizeFlash = 24;

        var hit = NPC.CalculateHitInfo(thermalDamage, 0, false, 0f);
        NPC.StrikeNPC(hit, noPlayerInteraction: true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(NPC, hit);

        bool backlash = false;
        if (IsSiphoned && !_backlashTriggered && (!NPC.active || NPC.life <= NPC.lifeMax * 0.55f))
        {
            _backlashTriggered = true;
            backlash = true;
            if (GetBoss()?.ModNPC is BroodheartMatriarch mat)
                mat.TriggerSynapticBacklash(NPC.Center);
            if (NPC.active)
            {
                BroodheartSystem.Instance.OnIncubatorPurged(NPC);
                BattleOrigin.Remove(NPC);
            }
        }

        if (NPC.active)
            NPC.netUpdate = true;

        return backlash;
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        if (IsSiphoned && !_backlashTriggered)
        {
            _backlashTriggered = true;
            if (GetBoss()?.ModNPC is BroodheartMatriarch mat)
                mat.TriggerSynapticBacklash(NPC.Center);
        }

        BroodheartSystem.Instance.OnIncubatorPurged(NPC);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        if (NPC.life > 0)
        {
            BattleEffects.Sparks(NPC.Center, DustID.CursedTorch, 3, 3.2f, 0.9f);
            return;
        }
        BattleEffects.Play("Burst", NPC.Center, 0.65f, -0.18f, 3);
        BattleEffects.Burst(NPC.Center, BroodheartArt.AcidHot, 18, 6.2f);
        EngineEffects.SpawnShockwave(NPC.Center, 10f, 82f, BroodheartArt.SporeHot, BroodheartArt.AcidHot, 18, false);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return false;
        Vector2? tether = null;
        if (Role >= RoleBossNode && GetBoss() is { } boss)
            tether = boss.Center;

        BroodheartArt.DrawIncubator(spriteBatch, screenPos, NPC, drawColor,
            Incubation * 0.01f, Role, IsSiphoned, CauterizeFlash, tether);
        return false;
    }
}
