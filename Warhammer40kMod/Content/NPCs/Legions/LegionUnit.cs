using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Legions;

// The server chooses when to commit, then every peer sees the same locked
// attack angle for the entire warning. No invisible per-client cooldowns.
public abstract class LegionUnit : ModNPC
{
    protected abstract Payload Round { get; }
    protected abstract float Speed { get; }
    protected virtual int Range => 530;
    protected virtual int StandOff => 210;
    protected virtual int Warning => 39;
    protected virtual int Duration => 14;
    protected virtual int Cooldown => 84;
    protected virtual bool NeedsSight => true;
    protected virtual bool Airborne => false;
    protected bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected bool Alert => NPC.ai[0] == 1;
    protected bool Attacking => NPC.ai[0] == 2;
    protected int Timer => (int)NPC.ai[1];
    protected Vector2 Aim => NPC.ai[2].ToRotationVector2();
    protected virtual Vector2 Muzzle => NPC.Center + new Vector2(NPC.direction * NPC.width * .48f, -2);
    protected Color Signal => HostileVolley.Tint(Round);

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 10;

    protected void Body(int width, int height, int hp, int damage, int defense, float resistance, bool metal = false)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = hp;
        NPC.damage = damage;
        NPC.defense = defense;
        NPC.knockBackResist = resistance;
        NPC.aiStyle = -1;
        NPC.noGravity = Airborne;
        NPC.HitSound = metal ? SoundID.NPCHit4 : SoundID.NPCHit31;
        NPC.DeathSound = metal ? SoundID.NPCDeath14 : SoundID.NPCDeath34;
        NPC.value = Item.buyPrice(silver: hp / 32);
        NPC.npcSlots = hp >= 300 ? 1.5f : .7f;
    }

    protected bool Natural(NPCSpawnInfo spawn) => !spawn.PlayerSafe && !spawn.Invasion &&
        !spawn.Player.ZoneTowerSolar && !spawn.Player.ZoneTowerStardust && !spawn.Player.ZoneTowerVortex &&
        !spawn.Player.ZoneTowerNebula && !spawn.Player.ZoneDungeon && !spawn.Player.ZoneUnderworldHeight;

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary." + Name));
    }

    private void ToPhase(int state)
    {
        NPC.ai[0] = state;
        NPC.ai[1] = 0;
        if (Authority) NPC.netUpdate = true;
    }

    protected virtual void Approach(Player target, bool visible)
    {
        float dx = target.Center.X - NPC.Center.X;
        float standoff = visible ? StandOff : 0;
        bool retreat = standoff > 0 && Math.Abs(dx) < standoff * .48f;
        float pursuit = retreat ? -.65f : Math.Abs(dx) < standoff ? 0 : 1;
        float wish = NPC.direction * pursuit * Speed;
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, wish, .11f);
        if (NPC.velocity.Y == 0)
        {
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
            if (NPC.collideX && Math.Abs(wish) > 0 || target.Bottom.Y < NPC.Top.Y && Math.Abs(dx) < 130)
                NPC.velocity.Y = -7.8f;
        }
    }

    public override bool? CanFallThroughPlatforms() =>
        NPC.HasValidTarget && Main.player[NPC.target].Top.Y > NPC.Bottom.Y + 24;

    protected virtual void Warn(Player target)
    {
        NPC.velocity.X *= .82f;
        if (Airborne) NPC.velocity.Y *= .78f;
        if (!Main.dedServ)
        {
            Lighting.AddLight(Muzzle, Signal.ToVector3() * (.2f + .48f * Timer / Warning));
            if (Timer % 6 == 0) BattleEffects.Sparks(Muzzle, DustID.TintableDustLighted, 2, 1);
        }
    }

    protected abstract void Fire(Player target);

    protected virtual void AfterFire(Player target) => NPC.velocity.X *= .87f;

    protected virtual float Lock(Player target) => (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction).ToRotation();

    public override void AI()
    {
        NPC.TargetClosest(false);
        if (!NPC.HasValidTarget)
        {
            NPC.EncourageDespawn(90);
            NPC.velocity.X *= .97f;
            if (Airborne) NPC.velocity.Y -= .12f;
            return;
        }

        Player player = Main.player[NPC.target];
        ++NPC.ai[1];
        if (Alert || Attacking)
        {
            NPC.direction = Aim.X < 0 ? -1 : 1;
            if (Alert)
            {
                Warn(player);
                if (Timer >= Warning)
                {
                    ToPhase(2);
                    Fire(player);
                }
            }
            else
            {
                AfterFire(player);
                if (Timer >= Duration) ToPhase(3);
            }
        }
        else
        {
            NPC.direction = player.Center.X >= NPC.Center.X ? 1 : -1;
            bool visible = Collision.CanHitLine(NPC.Center, 1, 1, player.position, player.width, player.height);
            Approach(player, visible);
            if (Authority && Timer >= (NPC.ai[0] == 0 ? 23 : Cooldown) && NPC.Distance(player.Center) < Range &&
                (!NeedsSight || visible) && (Airborne || NPC.velocity.Y == 0))
            {
                NPC.ai[2] = Lock(player);
                ToPhase(1);
            }
        }
        NPC.spriteDirection = NPC.direction;
    }

    public override void FindFrame(int height)
    {
        NPC.frameCounter += Airborne ? .28 : .065 + Math.Min(Math.Abs(NPC.velocity.X), 8) * .06;
        int f = Alert ? 7 : Attacking ? 8 : NPC.justHit ? 9 :
            Airborne || Math.Abs(NPC.velocity.X) > .45f ? 1 + (int)NPC.frameCounter % 6 : 0;
        NPC.frame.Y = height * f;
    }

    public override void PostDraw(SpriteBatch batch, Vector2 screenPos, Color color)
    {
        if (!Alert || NPC.IsABestiaryIconDummy) return;
        float t = Timer / (float)Warning;
        BattleEffects.Ring(Muzzle, MathHelper.Lerp(14, 4, t), Signal, 2, 11);
        if (StandOff > 0)
            BattleEffects.Line(Muzzle, Targeting.End(Muzzle, Aim, Math.Min(230, Range)), Signal * (.18f + t*.36f), 1.6f);
        else
            BattleEffects.Line(NPC.Bottom, NPC.Bottom + new Vector2(68 * NPC.direction * t, 0), Signal * .76f, 3);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life <= 0)
        {
            BattleEffects.Burst(NPC.Center, Signal, 12);
            BattleEffects.Sparks(NPC.Center, DustID.Smoke, 7, 4);
        }
    }

    protected static void Drop<T>(NPCLoot loot, int min = 1, int max = 2, int rarity = 1) where T : ModItem
        => loot.Add(ItemDropRule.Common(ModContent.ItemType<T>(), rarity, min, max));

    protected void Shoot(Payload kind, Vector2 velocity, int damage, int count = 1, float spread = .13f,
        float curve = 0, float gravity = 0)
    {
        var from = Collision.CanHitLine(NPC.Center,1,1,Muzzle,1,1) ? Muzzle : NPC.Center;
        HostileVolley.Fire(NPC, from, velocity, kind, damage, count, spread, curve, gravity);
    }

    protected void Dash(float velocity, float lift)
    {
        NPC.velocity = new Vector2(NPC.direction * velocity, -lift);
        BattleEffects.Play("Rush", NPC.Center, .44f);
        BattleEffects.Burst(NPC.Center, Signal, 9);
    }
}
