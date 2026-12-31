using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Small airborne Azure Tactical Disc-Drone. Orbits allied Azure Jet Suits to maintain a visible
/// Ranged Linkage (Markerlink) tether that boosts the Suit's weapon precision and speed, or flanks
/// targets in crisp geometric arcs.
/// NPC.ai[3]: linked AzureSuit index + 1 (0 = independent flanking drone).
/// </summary>
public sealed class OutridersAzureDrone : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.AzureDrone;
    protected override Color AccentColor => OutridersArt.AzureHot;
    protected override int SparkDust => DustID.Electric;
    protected override bool Mechanical => true;
    protected override bool Airborne => true;

    public override void SetDefaults()
    {
        ConfigureBody(width: 28, height: 22, life: 195, damage: 26, defense: 12, kbResist: 0.45f, slots: 0.65f);
        NPC.noTileCollide = true;
    }

    internal NPC LinkedSuit
    {
        get
        {
            int idx = (int)NPC.ai[3] - 1;
            if ((uint)idx >= Main.maxNPCs) return null;
            NPC n = Main.npc[idx];
            return n.active && n.type == ModContent.NPCType<OutridersAzureSuit>() && n.life > 0 ? n : null;
        }
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity *= 0.94f;
            return;
        }

        StateTimer++;
        int dir = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.direction = NPC.spriteDirection = dir;

        // Acquire nearest Azure Suit to link with if unlinked
        NPC suit = LinkedSuit;
        if (Authority && suit == null && StateTimer % 30 == 0)
        {
            int suitType = ModContent.NPCType<OutridersAzureSuit>();
            float best = 650f * 650f;
            int found = -1;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.type != suitType || n.life <= 0) continue;
                float d = n.DistanceSQ(NPC.Center);
                if (d < best) { best = d; found = n.whoAmI; }
            }
            if (found >= 0)
            {
                NPC.ai[3] = found + 1;
                NPC.netUpdate = true;
                suit = Main.npc[found];
            }
        }

        int slot = NPC.GetGlobalNPC<OutridersNpcTag>().FormationSlot;
        float orbitAngle = Main.GameUpdateCount * 0.045f + slot * 2.1f;

        if (State == 1) // Markerlink lock / flanking dash telegraph
        {
            NPC.velocity *= 0.86f;
            if (StateTimer >= 26)
            {
                Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * dir);
                FireShot(NPC.Center, aim * 12.6f, shotKind: 2, damage: 22, count: 1);
                // Crisp vector flank slide
                Vector2 perp = new(-aim.Y, aim.X);
                NPC.velocity = perp * ((slot & 1) == 0 ? 7.5f : -7.5f);
                if (!Main.dedServ) BattleEffects.Play("Las", NPC.Center, 0.36f, 0.25f, 3);
                SetState(2);
            }
        }
        else if (State == 2) // Dash recovery
        {
            NPC.velocity *= 0.93f;
            if (StateTimer >= 20) SetState(0);
        }
        else // Geometric formation orbit around Suit or target
        {
            Vector2 anchor = suit != null
                ? suit.Center + new Vector2(MathF.Cos(orbitAngle) * 76f, MathF.Sin(orbitAngle) * 44f - 28f)
                : target.Center + new Vector2(MathF.Cos(orbitAngle) * 230f, -120f + MathF.Sin(orbitAngle * 1.4f) * 42f);

            Vector2 toAnchor = anchor - NPC.Center;
            float maxSpeed = IsDamaged ? 7.4f : 6.2f;
            Vector2 desired = toAnchor.Length() > 16f ? toAnchor.SafeNormalize(Vector2.Zero) * maxSpeed : Vector2.Zero;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desired, 0.1f);

            if (Authority && StateTimer >= (IsDamaged ? 66 : 92) && NPC.Distance(target.Center) < 620f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersAzureOptic>(), 3, 1, 2));
    }
}

/// <summary>
/// Medium Azure Marksman Hover-Trooper. Maintains clean long-range standoff, jet-skips away
/// if crowded, and fires disciplined 3-round pulse-carbine bursts.
/// </summary>
public sealed class OutridersAzureMarksman : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.AzureMarksman;
    protected override Color AccentColor => OutridersArt.AzureHot;
    protected override int SparkDust => DustID.Electric;
    protected override bool Mechanical => false;

    public override void SetDefaults()
    {
        ConfigureBody(width: 30, height: 46, life: 320, damage: 32, defense: 14, kbResist: 0.5f, slots: 0.9f);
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

        if (State == 1) // Aim pulse volley
        {
            NPC.velocity.X *= 0.8f;
            if (StateTimer >= 28)
            {
                SetState(2);
            }
        }
        else if (State == 2) // 3-round disciplined pulse burst
        {
            NPC.velocity.X *= 0.86f;
            if (Authority && (StateTimer == 1 || StateTimer == 8 || StateTimer == 15))
            {
                Vector2 muzzle = NPC.Center + new Vector2(dir * 20f, -4f);
                Vector2 aim = (target.Center - muzzle).SafeNormalize(Vector2.UnitX * dir);
                FireShot(muzzle, aim * 13.8f, shotKind: 2, damage: 24, count: 1);
                if (!Main.dedServ) BattleEffects.Play("Las", muzzle, 0.42f, 0.14f, 3);
            }
            if (StateTimer >= 22) SetState(0);
        }
        else // Long-range standoff + jet-skip evade
        {
            float absDx = MathF.Abs(dx);
            if (absDx < 185f && NPC.velocity.Y == 0f)
            {
                // Crisp jet-skip backwards
                NPC.velocity = new Vector2(-dir * 6.8f, -5.8f);
                if (!Main.dedServ) BattleEffects.Play("Boost", NPC.Center, 0.34f, 0.3f, 2);
            }
            else
            {
                float wish = absDx < 260f ? -dir * 3.1f : absDx > 430f ? dir * 3.9f : 0f;
                GroundStep(wish, 0.13f, target, jumpSpeed: 8.4f);
            }

            bool visible = Collision.CanHitLine(NPC.Center, 2, 2, target.position, target.width, target.height);
            if (Authority && StateTimer >= (IsDamaged ? 64 : 88) && absDx < 660f && visible)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersAzureOptic>(), 2, 1, 2));
    }
}

/// <summary>
/// Big airborne Azure Jet Combat Suit. Commands orbiting linked Tactical Drones, executes
/// vector jet-dash sweeps, and fires high-velocity twin rail-lances & micro-missile salvos
/// empowered by active drone linkage.
/// </summary>
public sealed class OutridersAzureSuit : OutridersUnit
{
    protected override OutridersUnitKind UnitKind => OutridersUnitKind.AzureSuit;
    protected override Color AccentColor => OutridersArt.AzureHot;
    protected override int SparkDust => DustID.Electric;
    protected override bool Mechanical => true;
    protected override bool Airborne => true;

    private int _attackCycle;

    public override void SetDefaults()
    {
        ConfigureBody(width: 48, height: 62, life: 1320, damage: 46, defense: 24, kbResist: 0.85f, slots: 2.2f);
        NPC.noTileCollide = true;
    }

    internal int CountLinkedDrones()
    {
        int droneType = ModContent.NPCType<OutridersAzureDrone>();
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == droneType && n.life > 0 && (int)n.ai[3] == NPC.whoAmI + 1)
                count++;
        }
        return count;
    }

    public override void AI()
    {
        TickCommonEffects();
        Player target = AcquireTarget();
        if (target == null)
        {
            NPC.EncourageDespawn(60);
            NPC.velocity *= 0.93f;
            return;
        }

        StateTimer++;
        int dir = target.Center.X >= NPC.Center.X ? 1 : -1;
        int linked = CountLinkedDrones();

        if (State == 1) // Converging Rail-Lance / Missile Telegraph
        {
            NPC.direction = NPC.spriteDirection = dir;
            NPC.velocity *= 0.84f;
            int windup = linked > 0 ? 32 : 40;
            if (StateTimer >= windup)
            {
                Vector2 muzzle = NPC.Center + new Vector2(dir * 26f, 2f);
                Vector2 aim = (target.Center - muzzle).SafeNormalize(Vector2.UnitX * dir);
                if ((_attackCycle++ & 1) == 0)
                {
                    // Twin rail-lance burst (tighter & faster when linked to drones!)
                    float speed = linked > 0 ? 17.2f : 14.2f;
                    float spread = linked > 0 ? 0.05f : 0.12f;
                    FireShot(muzzle, aim * speed, shotKind: 3, damage: IsHeavy ? 32 : 27, count: 2, spread: spread);
                    if (!Main.dedServ) BattleEffects.Play("Gauss", muzzle, 0.58f, 0.16f, 3);
                }
                else
                {
                    // Shoulder micro-missile arc + crisp vector jet-dash
                    FireShot(NPC.Top + new Vector2(-dir * 6f, 6f), new Vector2(dir * 5.2f, -7.8f), shotKind: 4, damage: 24, count: linked > 0 ? 4 : 3, spread: 0.24f);
                    NPC.velocity = new Vector2(-dir * 8.6f, -3.5f);
                    if (!Main.dedServ) BattleEffects.Play("Missile", NPC.Center, 0.56f, 0.12f, 3);
                }
                SetState(2);
            }
        }
        else if (State == 2) // Vector jet-dash follow-through
        {
            NPC.velocity *= 0.92f;
            if (StateTimer >= 24) SetState(0);
        }
        else // Elevated tactical hover & flank repositioning
        {
            NPC.direction = NPC.spriteDirection = dir;
            float sideSign = (Main.GameUpdateCount / 180 + NPC.whoAmI) % 2 == 0 ? 1f : -1f;
            Vector2 hoverSpot = target.Center + new Vector2(sideSign * 310f, -135f + MathF.Sin(Main.GameUpdateCount * 0.05f) * 32f);
            Vector2 delta = hoverSpot - NPC.Center;
            float moveSpd = IsDamaged ? 7.6f : 6.2f;
            Vector2 wish = delta.Length() > 24f ? delta.SafeNormalize(Vector2.Zero) * moveSpd : Vector2.Zero;
            NPC.velocity = Vector2.Lerp(NPC.velocity, wish, 0.08f);

            // If unlinked & damaged, call 1 replacement drone if event cap permits
            if (Authority && linked == 0 && StateTimer == 60 && OutridersSystem.Instance.CanSpawnSupportUnit())
            {
                int dIdx = OutridersSystem.Instance.SpawnSupportUnit(
                    ModContent.NPCType<OutridersAzureDrone>(),
                    NPC.Center + new Vector2(-dir * 56f, -34f),
                    dir);
                if (dIdx >= 0)
                {
                    Main.npc[dIdx].ai[3] = NPC.whoAmI + 1;
                    Main.npc[dIdx].netUpdate = true;
                }
            }

            if (Authority && StateTimer >= (IsDamaged ? 78 : 104) && NPC.Distance(target.Center) < 760f)
                SetState(1);
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersAzureOptic>(), 1, 2, 4));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OutridersJetHarnessCore>(), 3, 1, 1));
    }
}
