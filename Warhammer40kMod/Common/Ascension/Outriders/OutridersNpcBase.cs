using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed class OutridersNpcTag : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal ushort Serial;
    internal bool Extra;
    internal int FormationSlot;
    internal bool HeavyVariant;
    internal int MarkedTicks;

    public override void PostAI(NPC npc)
    {
        if (MarkedTicks > 0) MarkedTicks--;
    }

    public override void OnKill(NPC npc)
    {
        if (Serial != 0)
            OutridersSystem.Instance?.NotifyKill(npc, this);
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bool hasTag = Serial != 0;
        bitWriter.WriteBit(hasTag);
        bitWriter.WriteBit(HeavyVariant);
        if (!hasTag) return;
        binaryWriter.Write(Serial);
        binaryWriter.Write((byte)Math.Clamp(FormationSlot, 0, 255));
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        bool hasTag = bitReader.ReadBit();
        HeavyVariant = bitReader.ReadBit();
        if (!hasTag)
        {
            Serial = 0;
            return;
        }
        Serial = binaryReader.ReadUInt16();
        FormationSlot = binaryReader.ReadByte();
    }
}

/// <summary>
/// Shared base class for all 9 Outriders faction warfare enemies.
/// Provides synced combat states (Advance/Formation, Rush Telegraph, Rush/Attack, Hurt recoil,
/// Damaged <50% HP state, articulated Death animation), Town-NPC safety, and crisp 2x2 art rendering.
/// </summary>
public abstract class OutridersUnit : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    protected abstract OutridersUnitKind UnitKind { get; }
    protected abstract Color AccentColor { get; }
    protected abstract int SparkDust { get; }
    protected virtual bool Mechanical => true;
    protected virtual bool Airborne => false;

    protected bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected int State { get => (int)NPC.ai[0]; set => NPC.ai[0] = value; }
    protected int StateTimer { get => (int)NPC.ai[1]; set => NPC.ai[1] = value; }
    protected bool IsDamaged => NPC.life < NPC.lifeMax * 0.5f;
    protected bool IsHeavy => NPC.ai[3] > 0.5f || NPC.GetGlobalNPC<OutridersNpcTag>().HeavyVariant;

    protected int HurtTicks;
    protected float WalkPhase;
    private bool _announcedDamaged;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    protected void ConfigureBody(int width, int height, int life, int damage, int defense, float kbResist, float slots = 1f)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = life;
        NPC.damage = damage;
        NPC.defense = defense;
        NPC.knockBackResist = kbResist;
        NPC.aiStyle = -1;
        NPC.noGravity = Airborne;
        NPC.HitSound = Mechanical ? SoundID.NPCHit4 : SoundID.NPCHit1;
        NPC.DeathSound = Mechanical ? SoundID.NPCDeath14 : SoundID.NPCDeath1;
        NPC.value = Item.buyPrice(silver: Math.Max(4, life / 35));
        NPC.npcSlots = slots;
    }

    // Safe areas: Outriders faction units never attack friendly town NPCs.
    public override bool CanHitNPC(NPC target) => false;

    public override bool? CanFallThroughPlatforms() =>
        NPC.HasValidTarget && Main.player[NPC.target].Top.Y > NPC.Bottom.Y + 24f;

    protected void SetState(int nextState)
    {
        State = nextState;
        StateTimer = 0;
        if (Authority) NPC.netUpdate = true;
    }

    protected Player AcquireTarget()
    {
        NPC.TargetClosest(false);
        if (!NPC.HasValidTarget) return null;
        Player p = Main.player[NPC.target];
        return p is { active: true, dead: false, ghost: false } ? p : null;
    }

    protected void GroundStep(float targetVx, float accel, Player target, float jumpSpeed = 7.8f)
    {
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, targetVx, accel);
        if (NPC.velocity.Y == 0f)
        {
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
            if (NPC.collideX && MathF.Abs(targetVx) > 0.4f)
                NPC.velocity.Y = -jumpSpeed;
            else if (target != null && target.Bottom.Y < NPC.Top.Y - 28f && MathF.Abs(target.Center.X - NPC.Center.X) < 130f)
                NPC.velocity.Y = -jumpSpeed;
        }
    }

    protected void FireShot(Vector2 muzzle, Vector2 velocity, int shotKind, int damage, int count = 1, float spread = 0.12f)
    {
        if (!Authority) return;
        for (int i = 0; i < count; i++)
        {
            float offset = (i - (count - 1) * 0.5f) * spread;
            Vector2 v = velocity.RotatedBy(offset);
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                muzzle,
                v,
                ModContent.ProjectileType<OutridersEnemyShotProj>(),
                damage,
                1.5f,
                Main.myPlayer,
                ai0: shotKind);
        }
    }

    protected void TickCommonEffects()
    {
        if (HurtTicks > 0) HurtTicks--;
        WalkPhase += Airborne ? 0.85f : MathF.Abs(NPC.velocity.X) * 0.36f + 0.08f;

        if (IsDamaged && !Main.dedServ)
        {
            if (!_announcedDamaged)
            {
                _announcedDamaged = true;
                BattleEffects.Burst(NPC.Center, AccentColor, BattleEffects.Reduced ? 4 : 8, 3.8f);
                BattleEffects.Play(Mechanical ? "Overload" : "Chitin", NPC.Center, 0.36f, -0.15f, 2);
            }
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 18 : 10) == 0)
            {
                BattleEffects.Sparks(NPC.Center - Vector2.UnitY * (NPC.height * 0.25f), DustID.Smoke, 1, 1.4f, 0.95f, -Vector2.UnitY * 1.3f);
            }
        }
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        HurtTicks = 8;
        if (Main.dedServ) return;

        if (NPC.life <= 0)
        {
            OutridersArt.SpawnDeath(UnitKind, NPC.Center, NPC.velocity, NPC.spriteDirection, IsHeavy);
            BattleEffects.Burst(NPC.Center, AccentColor, BattleEffects.Reduced ? 6 : 12, 4.6f);
            BattleEffects.Sparks(NPC.Center, DustID.Smoke, BattleEffects.Reduced ? 3 : 7, 3.4f);
        }
        else
        {
            BattleEffects.Sparks(NPC.Center, SparkDust, BattleEffects.Reduced ? 2 : 4, 2.8f, 0.95f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        OutridersArt.DrawEnemy(
            spriteBatch,
            screenPos,
            NPC,
            UnitKind,
            drawColor,
            State,
            StateTimer,
            HurtTicks,
            IsDamaged,
            IsHeavy,
            WalkPhase);
        return false;
    }
}
