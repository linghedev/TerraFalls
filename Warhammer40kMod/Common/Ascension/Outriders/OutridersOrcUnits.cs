using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Small fast Orc Scrap Raider. Forms wedge packs around Scrap Trucks and performs
/// telegraphed cleaver-rush leaps. Damaged (<50% HP) berserks with faster rush cadence.
/// </summary>
public sealed class OutridersScrapRunner : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.ScrapRunner;
    protected override Color AccentColor => OutridersArt.ScrapHot;
    protected override int SparkDust => DustID.Torch;
    protected override bool Mechanical => false;

    public override void SetDefaults()
    {
        ConfigureBody(width: 28, height: 36, life: 220, damage: 34, defense: 10, kbResist: 0.45f, slots: 0.7f);
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.92f;
            return;
        }

        StateTimer++;
        int dirToPlayer = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (State == 1) // Rush telegraph
        {
            NPC.velocity.X *= 0.78f;
            NPC.direction = NPC.spriteDirection = dirToPlayer;
            if (StateTimer >= (IsDamaged ? 18 : 24))
            {
                NPC.velocity = new Vector2(dirToPlayer * (IsDamaged ? 10.6f : 9.2f), -5.4f);
                if (!Main.dedServ) BattleEffects.Play("Rush", NPC.Center, 0.42f, 0.12f, 2);
                SetState(2);
            }
        }
        else if (State == 2) // Active cleaver rush
        {
            NPC.direction = NPC.spriteDirection = NPC.velocity.X >= 0f ? 1 : -1;
            if (StateTimer >= 26)
                SetState(0);
        }
        else // Formation wedge advance
        {
            NPC.direction = NPC.spriteDirection = dirToPlayer;
            int slot = NPC.GetGlobalNPC<OutridersNpcTag>().FormationSlot;
            float speed = (IsDamaged ? 5.6f : 4.7f) + (slot % 3) * 0.25f;
            // Slight stagger around ally truck if one is nearby
            float wish = dirToPlayer * speed;
            GroundStep(wish, 0.14f, target, jumpSpeed: 8.2f);

            float dist = NPC.Distance(target.Center);
            if (Authority && StateTimer >= (IsDamaged ? 52 : 76) && dist < 240f && NPC.velocity.Y == 0f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersScrapAlloy>(), 3, 1, 2));
    }
}

/// <summary>
/// Medium Orc Scrap Flak-Skirmisher. Holds mid-range behind trucks and lobs arcing
/// scrap-flak bursts and incendiary canisters.
/// </summary>
public sealed class OutridersScrapSkirmisher : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.ScrapSkirmisher;
    protected override Color AccentColor => OutridersArt.ScrapOchre;
    protected override int SparkDust => DustID.Torch;
    protected override bool Mechanical => false;

    public override void SetDefaults()
    {
        ConfigureBody(width: 34, height: 46, life: 360, damage: 38, defense: 14, kbResist: 0.6f, slots: 1.0f);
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

        if (State == 1) // Brace & telegraph flak burst
        {
            NPC.velocity.X *= 0.8f;
            if (StateTimer >= 30)
            {
                Vector2 muzzle = NPC.Center + new Vector2(dir * 22f, -4f);
                Vector2 aim = (target.Center - muzzle).SafeNormalize(Vector2.UnitX * dir);
                if (IsDamaged)
                {
                    // Lob arcing incendiary scrap canisters when damaged
                    FireShot(muzzle, aim * 9.8f + new Vector2(0f, -3.2f), shotKind: 1, damage: 24, count: 2, spread: 0.22f);
                }
                else
                {
                    FireShot(muzzle, aim * 11.2f, shotKind: 0, damage: 22, count: 3, spread: 0.14f);
                }
                if (!Main.dedServ) BattleEffects.Play("Burst", muzzle, 0.48f, -0.15f, 3);
                SetState(2);
            }
        }
        else if (State == 2) // Recoil recovery
        {
            NPC.velocity.X *= 0.85f;
            if (StateTimer >= 16) SetState(0);
        }
        else // Maintain firing standoff rank
        {
            float absDx = MathF.Abs(dx);
            float wish = absDx < 170f ? -dir * 2.4f : absDx > 300f ? dir * 3.4f : 0f;
            GroundStep(wish, 0.12f, target, jumpSpeed: 7.4f);

            bool visible = Collision.CanHitLine(NPC.Center, 2, 2, target.position, target.width, target.height);
            if (Authority && StateTimer >= (IsDamaged ? 74 : 96) && absDx < 520f && visible && NPC.velocity.Y == 0f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersScrapAlloy>(), 2, 1, 2));
    }
}

/// <summary>
/// Big armored Orc Scrap Battle-Truck. Leads infantry packs, blows war-horn to telegraph a
/// blazing turbo ram-rush across the lane, fires its roof swivel flak-turret, and deploys backup runners.
/// </summary>
public sealed class OutridersScrapTruck : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.ScrapTruck;
    protected override Color AccentColor => OutridersArt.ScrapHot;
    protected override int SparkDust => DustID.Torch;
    protected override bool Mechanical => true;

    private int _turretTimer;
    private int _deployTimer;

    public override void SetDefaults()
    {
        ConfigureBody(width: 86, height: 50, life: 1250, damage: 56, defense: 22, kbResist: 0.92f, slots: 2.2f);
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.92f;
            return;
        }

        StateTimer++;
        _turretTimer++;
        _deployTimer++;

        float dx = target.Center.X - NPC.Center.X;
        int dirToPlayer = dx >= 0f ? 1 : -1;

        if (State == 1) // Rev engine & telegraph turbo ram-rush
        {
            NPC.velocity.X *= 0.8f;
            NPC.direction = NPC.spriteDirection = (int)(NPC.ai[2] >= 0f ? 1 : -1);
            if (StateTimer == 1 && !Main.dedServ)
                BattleEffects.Play("Roar", NPC.Center, 0.56f, -0.35f, 2);
            if (StateTimer >= 44)
            {
                if (!Main.dedServ) BattleEffects.Play("Boost", NPC.Center, 0.62f, -0.25f, 2);
                SetState(2);
            }
        }
        else if (State == 2) // Blazing Turbo Ram-Charge
        {
            int chargeDir = NPC.ai[2] >= 0f ? 1 : -1;
            NPC.direction = NPC.spriteDirection = chargeDir;
            float topSpeed = IsHeavy ? 11.4f : 9.8f;
            if (IsDamaged) topSpeed += 1.2f;
            GroundStep(chargeDir * topSpeed, 0.2f, target, jumpSpeed: 6.5f);

            // Damaged truck leaves burning scrap canisters behind during ram!
            if (Authority && IsDamaged && StateTimer % 16 == 0)
                FireShot(NPC.Bottom + new Vector2(-chargeDir * 30f, -14f), new Vector2(-chargeDir * 2.2f, -4.4f), shotKind: 1, damage: 22, count: 1);

            if (!Main.dedServ && StateTimer % 4 == 0)
                BattleEffects.Sparks(NPC.Bottom + new Vector2(-chargeDir * 36f, -6f), DustID.Torch, 2, 2.2f, 1.15f);

            if (StateTimer >= 52 || (NPC.collideX && StateTimer > 12))
                SetState(0);
        }
        else // Armored convoy cruise + roof turret fire
        {
            NPC.direction = NPC.spriteDirection = dirToPlayer;
            float cruise = IsHeavy ? 3.8f : 3.2f;
            GroundStep(dirToPlayer * cruise, 0.08f, target, jumpSpeed: 6.8f);

            // Roof swivel turret engages mid/long range
            if (Authority && _turretTimer >= (IsDamaged ? 64 : 84) && NPC.Distance(target.Center) < 640f)
            {
                _turretTimer = 0;
                Vector2 turretPos = NPC.Top + new Vector2(-dirToPlayer * 10f, 4f);
                Vector2 aim = (target.Center - turretPos).SafeNormalize(Vector2.UnitX * dirToPlayer);
                FireShot(turretPos, aim * 11.8f, shotKind: 0, damage: IsHeavy ? 28 : 24, count: IsHeavy ? 3 : 2, spread: 0.13f);
                if (!Main.dedServ) BattleEffects.Play("Bolt", turretPos, 0.52f, -0.22f, 3);
            }

            // Deploy 1 escort Runner from rear deck if room in event cap
            if (Authority && _deployTimer >= 260 && OutridersSystem.Instance.CanSpawnSupportUnit())
            {
                _deployTimer = 0;
                OutridersSystem.Instance.SpawnSupportUnit(
                    ModContent.NPCType<OutridersScrapRunner>(),
                    NPC.Bottom + new Vector2(-dirToPlayer * 44f, -8f),
                    dirToPlayer);
            }

            // Initiate turbo ram charge when lined up on roughly same elevation
            if (Authority && StateTimer >= (IsDamaged ? 115 : 155) && MathF.Abs(dx) < 520f && MathF.Abs(target.Center.Y - NPC.Center.Y) < 160f)
            {
                NPC.ai[2] = dirToPlayer;
                SetState(1);
            }
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersScrapAlloy>(), 1, 2, 4));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersRigCore>(), 3, 1, 1));
    }
}
