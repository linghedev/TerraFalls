using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Legions;

public sealed class Termagant : LegionUnit
{
    protected override Payload Round => Payload.Spine;
    protected override float Speed => 2.25f;
    protected override int Cooldown => Linked ? 54 : 102;
    private bool Linked => NPC.GetGlobalNPC<Synapse>().Active;
    public override void SetDefaults() => Body(37, 32, 128, 22, 8, .57f);
    protected override Vector2 Muzzle => NPC.Center + new Vector2(20 * NPC.direction, 5);

    public override float SpawnChance(NPCSpawnInfo info) => Natural(info) && (info.Player.ZoneJungle ||
        NPC.downedBoss1 && !Main.dayTime && info.Player.ZoneOverworldHeight) ? .052f : 0;

    protected override void Fire(Player target)
    {
        BattleEffects.Play("Spit", NPC.Center, .49f);
        Shoot(Round, Aim * 7.1f, 13, Linked ? 3 : 1, .18f);
    }

    public override void ModifyNPCLoot(NPCLoot loot) => Drop<TyranidChitin>(loot, 1, 3);
}

public sealed class TyranidWarrior : LegionUnit
{
    protected override Payload Round => Payload.Scythe;
    protected override float Speed => 2.5f;
    protected override int StandOff => 0;
    protected override int Range => 295;
    protected override int Duration => 21;
    protected override int Warning => 33;
    public override void SetDefaults() => Body(37, 58, 385, 42, 17, .16f);

    public override float SpawnChance(NPCSpawnInfo info) =>
        Natural(info) && NPC.downedBoss2 && info.Player.ZoneJungle && !NPC.AnyNPCs(Type) ? .066f : 0;

    protected override void Fire(Player target)
    {
        Dash(8.6f, 5.9f);
        Shoot(Round, Aim * 6.4f, 16, 2, .34f);
    }

    protected override void AfterFire(Player target) => NPC.velocity.X *= .992f;

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        => target.AddBuff(BuffID.Bleeding, 195);

    public override void ModifyNPCLoot(NPCLoot loot)
    {
        Drop<TyranidChitin>(loot, 3, 5);
        Drop<CeramiteScrap>(loot, 1, 2, 3);
    }

    public override void PostDraw(SpriteBatch batch, Vector2 screenPos, Color color)
    {
        base.PostDraw(batch, screenPos, color);
        if (NPC.IsABestiaryIconDummy) return;
        var head = NPC.Top - Vector2.UnitY * 4;
        float t = Main.GameUpdateCount * .046f;
        BattleEffects.Ring(head, 6, Color.Cyan, 2, 4, t);
        BattleEffects.Ring(head, 8 + 6 * (.5f+.5f*MathF.Sin(t)), Color.DeepSkyBlue * .7f, 1.5f, 12);
    }
}

// Only gaunts in range of a living synapse unit benefit. Severing the last
// link interrupts pursuit and substantially weakens scattered gaunts.
public sealed class Synapse : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => entity.ModNPC is Termagant or TyranidHormagaunt;

    private int _leader = -1, _stagger;
    internal bool Active => _leader >= 0;

    public override void PostAI(NPC npc)
    {
        if ((Main.GameUpdateCount + (ulong)npc.whoAmI) % 10 == 0 || Active && !Main.npc[_leader].active)
        {
            int last = _leader;
            _leader = -1;
            float best = 428 * 428;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.ModNPC is not TyranidWarrior) continue;
                var link = n.GetGlobalNPC<BattleOrigin>();
                var swarm = npc.GetGlobalNPC<BattleOrigin>();
                if (link.Test != swarm.Test || link.Wave != swarm.Wave || link.Trial != swarm.Trial) continue;
                float d = n.DistanceSQ(npc.Center);
                if (d > best) continue;
                best = d;
                _leader = n.whoAmI;
            }
            if (last != -1 && !Active)
            {
                _stagger = 75;
                BattleEffects.Burst(npc.Center, Color.CornflowerBlue);
            }
        }

        if (Active)
        {
            _stagger = 0;
            if (Math.Abs(npc.velocity.X) < 5.7f) npc.velocity.X *= 1.065f;
        }
        else if (_stagger > 0)
        {
            _stagger--;
            npc.velocity.X *= .67f;
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (Active) modifiers.FinalDamage *= .76f;
        else if (_stagger > 0) modifiers.FinalDamage *= 1.32f;
    }

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (Active) modifiers.SourceDamage *= 1.23f;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!Active || npc.IsABestiaryIconDummy || Main.npc[_leader].ModNPC is not TyranidWarrior) return;
        var leader = Main.npc[_leader];
        Vector2 a = npc.Top - Vector2.UnitY * 5;
        Vector2 b = leader.Top - Vector2.UnitY * 4;
        BattleEffects.Line(a, b, Color.Cyan * .33f, 1.6f);
        BattleEffects.Ring(a, 4, Color.Cyan, 2, 4);
        Vector2 pulse = Vector2.Lerp(b, a, (Main.GameUpdateCount%49)/49f);
        BattleEffects.Line(pulse-Vector2.UnitX*2,pulse+Vector2.UnitX*2,Color.White,3);
    }
}

public sealed class Scarab : LegionUnit
{
    protected override bool Airborne => true;
    protected override Payload Round => Payload.Gauss;
    protected override float Speed => 4.2f;
    protected override int StandOff => 0;
    protected override int Range => 260;
    protected override int Cooldown => 92;
    protected override int Warning => 26;
    protected override int Duration => 24;
    public override void SetDefaults() => Body(29, 22, 76, 24, 8, .56f, true);

    public override float SpawnChance(NPCSpawnInfo info) =>
        Natural(info) && (info.Player.ZoneUndergroundDesert || info.Player.ZoneRockLayerHeight && NPC.downedBoss1) ? .053f : 0;

    protected override void Approach(Player target, bool visible)
    {
        float wave = Main.GameUpdateCount * .063f + NPC.whoAmI;
        Vector2 spot = target.Center + new Vector2(MathF.Cos(wave)*113, -78 + 35*MathF.Sin(wave));
        Vector2 wanted = (spot-NPC.Center).SafeNormalize(Vector2.UnitY) * Speed;
        NPC.velocity = Vector2.Lerp(NPC.velocity, wanted, .077f);
        if (NPC.collideX) NPC.velocity.Y = -3.4f;
        if (NPC.collideY) NPC.velocity.X = NPC.direction * 3;
        if (Authority && Timer % 55 == 0)
        {
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.ModNPC is not (NecronWarrior or FlayedOne) || n.life >= n.lifeMax || n.DistanceSQ(NPC.Center) > 270*270) continue;
                int restore = Math.Min(n.lifeMax - n.life, 14);
                n.life += restore;
                n.HealEffect(restore);
                n.netUpdate = true;
                break;
            }
        }
    }

    protected override void Fire(Player target)
    {
        NPC.velocity = Aim * 8;
        BattleEffects.Play("Chitin", NPC.Center, .42f);
    }

    protected override void AfterFire(Player target) => NPC.velocity *= .994f;
    public override void ModifyNPCLoot(NPCLoot loot) => Drop<NecrodermisShard>(loot, 1, 1, 2);
}

public sealed class FlayedOne : LegionUnit
{
    protected override Payload Round => Payload.Blood;
    protected override float Speed => 2.8f;
    protected override int StandOff => 0;
    protected override int Range => 240;
    protected override int Duration => 21;
    protected override int Warning => 32;
    public override void SetDefaults() => Body(32, 48, 247, 38, 14, .36f, true);

    public override float SpawnChance(NPCSpawnInfo info) =>
        Natural(info) && NPC.downedBoss1 && (info.Player.ZoneRockLayerHeight || !Main.dayTime && info.Player.ZoneDesert) ? .05f : 0;
    protected override void Approach(Player target, bool visible)
    {
        base.Approach(target, visible);
        NPC.alpha = NPC.Distance(target.Center) > 155 ? 127 : 0;
    }

    protected override void Warn(Player target)
    {
        base.Warn(target);
        NPC.alpha = Math.Max(0, NPC.alpha - 8);
    }

    protected override void Fire(Player target) => Dash(10, 3.65f);
    protected override void AfterFire(Player target) => NPC.velocity.X *= .986f;
    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo) => target.AddBuff(BuffID.Bleeding, 260);
    public override void ModifyNPCLoot(NPCLoot loot) => Drop<NecrodermisShard>(loot, 2, 4);
}
