using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Small fast Machine Legion Brass Servo-Skitter. Scurries in synchronized pairs toward
/// the Artillery Assembly Rig (in Event 2) or flanks players with arc-prod leaps.
/// </summary>
public sealed class OutridersServoSkitter : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.ServoSkitter;
    protected override Color AccentColor => OutridersArt.ForgeHot;
    protected override int SparkDust => DustID.Electric;
    protected override bool Mechanical => true;

    public override void SetDefaults()
    {
        ConfigureBody(width: 26, height: 22, life: 190, damage: 28, defense: 12, kbResist: 0.4f, slots: 0.65f);
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        var sys = OutridersSystem.Instance;
        bool focusRig = sys.Active && sys.EventId == 2 && !sys.Ending && (target == null || NPC.DistanceSQ(sys.ArenaCenter) < NPC.DistanceSQ(target.Center) * 1.4f);

        if (target == null && !focusRig)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.9f;
            return;
        }

        StateTimer++;
        Vector2 goal = focusRig ? sys.ArenaCenter : target.Center;
        int dir = goal.X >= NPC.Center.X ? 1 : -1;

        if (State == 1) // Arc-prod lunge telegraph
        {
            NPC.velocity.X *= 0.78f;
            NPC.direction = NPC.spriteDirection = dir;
            if (StateTimer >= 20)
            {
                NPC.velocity = new Vector2(dir * 8.8f, -4.6f);
                if (!Main.dedServ) BattleEffects.Play("Servo", NPC.Center, 0.38f, 0.28f, 2);
                SetState(2);
            }
        }
        else if (State == 2) // Active prod lunge
        {
            if (Authority && focusRig && NPC.DistanceSQ(sys.ArenaCenter) < 92f * 92f)
                sys.DamageRig(4, NPC.Center);
            if (StateTimer >= 22) SetState(0);
        }
        else // Synchronized skitter advance
        {
            NPC.direction = NPC.spriteDirection = dir;
            float speed = IsDamaged ? 3.8f : 5.2f; // Damaged skitter limps slightly slower
            GroundStep(dir * speed, 0.16f, target, jumpSpeed: 7.8f);

            if (Authority && focusRig && NPC.DistanceSQ(sys.ArenaCenter) < 88f * 88f && StateTimer % 36 == 0)
                sys.DamageRig(3, NPC.Center);

            if (Authority && StateTimer >= 64 && NPC.Distance(goal) < 190f && NPC.velocity.Y == 0f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersCogPlate>(), 3, 1, 2));
    }
}

/// <summary>
/// Medium Machine Legion Coil-Walker. Marches in disciplined firing ranks and discharges
/// high-voltage voltaic pike-bolts; damaged walkers vent red steam and fire twin bursts.
/// </summary>
public sealed class OutridersCoilWalker : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.CoilWalker;
    protected override Color AccentColor => OutridersArt.ForgeHot;
    protected override int SparkDust => DustID.Electric;
    protected override bool Mechanical => true;

    public override void SetDefaults()
    {
        ConfigureBody(width: 32, height: 48, life: 380, damage: 36, defense: 18, kbResist: 0.72f, slots: 1.0f);
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.9f;
            return;
        }

        StateTimer++;
        float dx = target.Center.X - NPC.Center.X;
        int dir = dx >= 0f ? 1 : -1;
        NPC.direction = NPC.spriteDirection = dir;

        if (State == 1) // Charge voltaic pike coil
        {
            NPC.velocity.X *= 0.78f;
            if (StateTimer >= 32)
            {
                Vector2 muzzle = NPC.Center + new Vector2(dir * 24f, -4f);
                Vector2 aim = (target.Center - muzzle).SafeNormalize(Vector2.UnitX * dir);
                FireShot(muzzle, aim * 12.8f, shotKind: 5, damage: 25, count: IsDamaged ? 2 : 1, spread: 0.1f);
                if (!Main.dedServ) BattleEffects.Play("Gauss", muzzle, 0.44f, -0.1f, 3);
                SetState(2);
            }
        }
        else if (State == 2) // Discharge recovery
        {
            NPC.velocity.X *= 0.85f;
            if (StateTimer >= 16) SetState(0);
        }
        else // Disciplined rank march
        {
            float absDx = MathF.Abs(dx);
            float wish = absDx < 190f ? -dir * 1.8f : absDx > 320f ? dir * 2.8f : 0f;
            GroundStep(wish, 0.11f, target, jumpSpeed: 7.2f);

            bool visible = Collision.CanHitLine(NPC.Center, 2, 2, target.position, target.width, target.height);
            if (Authority && StateTimer >= (IsDamaged ? 72 : 96) && absDx < 560f && visible && NPC.velocity.Y == 0f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersCogPlate>(), 2, 1, 2));
    }
}

/// <summary>
/// Big towering Machine Legion Siege Automaton. Implacable brass-and-crimson tracked juggernaut
/// with shoulder siege mortar pod and thermal charge rush. Exposed glowing core when damaged (<50% HP).
/// </summary>
public sealed class OutridersSiegeAutomaton : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.SiegeAutomaton;
    protected override Color AccentColor => OutridersArt.ForgeCore;
    protected override int SparkDust => DustID.Torch;
    protected override bool Mechanical => true;

    private int _cycle;

    public override void SetDefaults()
    {
        ConfigureBody(width: 60, height: 74, life: 1450, damage: 58, defense: 26, kbResist: 0.96f, slots: 2.4f);
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        var sys = OutridersSystem.Instance;
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.9f;
            return;
        }

        StateTimer++;
        float dx = target.Center.X - NPC.Center.X;
        int dir = dx >= 0f ? 1 : -1;

        if (State == 1) // Telegraph Mortar Barrage OR Thermal Charge
        {
            NPC.velocity.X *= 0.78f;
            NPC.direction = NPC.spriteDirection = dir;
            if (StateTimer == 1 && !Main.dedServ)
                BattleEffects.Play("Overload", NPC.Center, 0.56f, -0.3f, 2);

            if (StateTimer >= 44)
            {
                if ((_cycle++ & 1) == 0)
                {
                    // Lob arcing siege mortar shells from shoulder pod
                    Vector2 pod = NPC.Top + new Vector2(-dir * 12f, 6f);
                    int shells = IsHeavy ? 3 : 2;
                    for (int i = 0; i < shells; i++)
                    {
                        Vector2 spot = target.Center + new Vector2((i - (shells - 1) * 0.5f) * 76f, 0f);
                        Vector2 v = OutridersSystem.SolveBallisticArc(pod, spot, gravity: 0.2f, flightTicks: 52 + i * 8);
                        FireShot(pod, v, shotKind: 6, damage: IsHeavy ? 34 : 28, count: 1);
                    }
                    if (!Main.dedServ) BattleEffects.Play("Burst", pod, 0.64f, -0.32f, 3);
                    NPC.ai[2] = 0f; // stationary barrage recovery
                }
                else
                {
                    // Thermal claw rush!
                    NPC.ai[2] = dir;
                    if (!Main.dedServ) BattleEffects.Play("Boost", NPC.Center, 0.6f, -0.22f, 2);
                }
                SetState(2);
            }
        }
        else if (State == 2) // Active thermal rush or barrage recoil
        {
            if (NPC.ai[2] != 0f)
            {
                int chargeDir = NPC.ai[2] > 0f ? 1 : -1;
                NPC.direction = NPC.spriteDirection = chargeDir;
                GroundStep(chargeDir * (IsDamaged ? 8.8f : 7.6f), 0.18f, target, jumpSpeed: 6.4f);
                if (StateTimer >= 44 || (NPC.collideX && StateTimer > 12))
                    SetState(0);
            }
            else
            {
                NPC.velocity.X *= 0.85f;
                if (StateTimer >= 22) SetState(0);
            }
        }
        else // Heavy implacable march
        {
            NPC.direction = NPC.spriteDirection = dir;
            GroundStep(dir * (IsHeavy ? 2.5f : 2.2f), 0.08f, target, jumpSpeed: 6.4f);

            // Heavy siege pressure if standing right on the Assembly Rig
            if (Authority && sys.Active && sys.EventId == 2 && !sys.Ending && NPC.DistanceSQ(sys.ArenaCenter) < 110f * 110f && StateTimer % 45 == 0)
                sys.DamageRig(8, NPC.Center);

            if (Authority && StateTimer >= (IsDamaged ? 96 : 132) && NPC.Distance(target.Center) < 680f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersCogPlate>(), 1, 2, 4));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersArtilleryCore>(), 3, 1, 1));
    }
}
