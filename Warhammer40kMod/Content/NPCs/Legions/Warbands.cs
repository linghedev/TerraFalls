using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Legions;

public sealed class Nurgling : LegionUnit
{
    protected override Payload Round => Payload.Acid;
    protected override float Speed => 2.14f;
    protected override int StandOff => 0;
    protected override int Warning => 22;
    protected override int Range => 205;
    protected override int Cooldown => 42;
    public override void SetDefaults() => Body(27, 29, 83, 19, 5, .6f);
    public override float SpawnChance(NPCSpawnInfo info) => Natural(info) &&
        (info.Player.ZoneRain || info.Player.ZoneGraveyard || info.Player.ZoneJungle) ? .045f : 0;
    protected override void Fire(Player target) => Dash(4.4f, 5.34f);
    protected override void AfterFire(Player target) => NPC.velocity.X *= .986f;
    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo) => target.AddBuff(BuffID.Poisoned, 180);
    public override void ModifyNPCLoot(NPCLoot loot) => Drop<WarpEssence>(loot, 1, 1, 3);
}

public abstract class Warband : LegionUnit
{
    protected abstract int Part { get; }
    protected abstract bool Habitat(Player p);

    public override float SpawnChance(NPCSpawnInfo info)
    {
        if (!Natural(info) || !NPC.downedBoss2 || NPC.CountNPCS(Type) >= 2) return 0;
        if (Habitat(info.Player)) return .049f;
        return !Main.dayTime && info.Player.ZoneOverworldHeight ? .009f : 0;
    }

    public override void ModifyNPCLoot(NPCLoot loot)
    {
        Drop<CeramiteScrap>(loot, 2, 4);
        Drop<WarpEssence>(loot, 1, 2);
        loot.Add(Terraria.GameContent.ItemDropRules.ItemDropRule.Common(Part, 1, 1, 2));
    }
}

public sealed class Berserker : Warband
{
    private bool Rage => NPC.life < NPC.lifeMax * .45f;
    protected override int Part => ModContent.ItemType<RageCog>();
    protected override Payload Round => Payload.Blood;
    protected override float Speed => Rage ? 4.05f : 2.76f;
    protected override int StandOff => 0;
    protected override int Range => 296;
    protected override int Warning => Rage ? 26 : 37;
    protected override int Cooldown => Rage ? 38 : 72;
    protected override int Duration => 23;
    public override void SetDefaults() => Body(39, 50, 355, 46, 18, .15f, true);
    protected override bool Habitat(Player p) => p.ZoneCrimson || p.ZoneCorrupt || Main.bloodMoon;

    protected override void Fire(Player target) => Dash(Rage ? 12 : 9, 4.5f);
    protected override void AfterFire(Player target)
    {
        NPC.velocity.X *= .994f;
        if (NPC.collideX) NPC.velocity.X = 0;
        BattleEffects.Sparks(NPC.Center, DustID.Torch, 2, 2);
    }

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (Attacking) modifiers.SourceDamage *= 1.32f;
    }
    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo) => target.AddBuff(BuffID.Bleeding, 220);
    public override void DrawEffects(ref Color drawColor)
    {
        if (Rage) drawColor = Color.Lerp(drawColor, Color.OrangeRed, .29f);
    }
}

public sealed class PlagueMarine : Warband
{
    protected override int Part => ModContent.ItemType<BlightCell>();
    protected override Payload Round => Payload.Acid;
    protected override float Speed => 1.65f;
    protected override int Cooldown => 126;
    protected override int Warning => 52;
    protected override int Range => 460;
    protected override int StandOff => 254;
    public override void SetDefaults()
    {
        Body(42, 51, 447, 37, 24, .09f, true);
        NPC.buffImmune[BuffID.Poisoned] = NPC.buffImmune[BuffID.Venom] = true;
    }
    protected override bool Habitat(Player p) => p.ZoneJungle || p.ZoneRain;

    protected override float Lock(Player target)
    {
        Vector2 delta = target.Bottom - Muzzle;
        delta.Y -= .5f * .19f * MathF.Pow(Math.Clamp(delta.Length()/7f,12,57),2);
        return delta.ToRotation();
    }

    protected override void Fire(Player target)
    {
        BattleEffects.Play("Spit", NPC.Center);
        Shoot(Round, Aim * 8f, 19, 3, .135f, gravity:.19f);
    }

    public override void PostDraw(SpriteBatch batch, Vector2 screenPos, Color color)
    {
        if (!Alert || NPC.IsABestiaryIconDummy) return;
        Vector2 p = Muzzle, v = Aim * 8f;
        for (int i = 0; i < 54; i++)
        {
            v.Y += .19f;
            Vector2 next = p + v;
            if (Collision.SolidCollision(next, 3, 3)) break;
            if (i%3 == 0) BattleEffects.Line(p, next, Signal * .75f, 2);
            p = next;
        }
        BattleEffects.Sight(p, 11, Signal, Timer * .038f);
    }
}

public sealed class RubricMarine : Warband
{
    protected override int Part => ModContent.ItemType<RunePlate>();
    protected override Payload Round => Payload.Rune;
    protected override float Speed => 2.03f;
    protected override int Cooldown => 112;
    protected override int StandOff => 285;
    protected override int Duration => 42;
    public override void SetDefaults() => Body(38, 54, 319, 33, 17, .18f, true);
    protected override bool Habitat(Player p) => p.ZoneDesert || p.ZoneSnow;

    protected override void Fire(Player target)
    {
        BattleEffects.Play("Warp", Muzzle, .51f);
        Shoot(Round, Aim * 6.8f, 18, 3, .19f, curve:.004f);
    }

    protected override void AfterFire(Player target)
    {
        base.AfterFire(target);
        if (Timer < 19) return;
        if (Timer == 19) BattleEffects.Play("Blink", NPC.Center, .44f);
        BattleEffects.Sparks(NPC.Center, DustID.BlueTorch, 3, 3);
        if (Timer != 34 || !Authority) return;
        Vector2 offset = new(NPC.direction * 230, 0);
        Vector2 p = target.Bottom + offset - new Vector2(NPC.width/2f,NPC.height);
        for (int i=0; i<10; i++,p.Y-=16)
        {
            if (!WorldGen.InWorld((int)(p.X/16),(int)(p.Y/16),20) ||
                Collision.SolidCollision(p,NPC.width,NPC.height) ||
                !Collision.CanHitLine(p,NPC.width,NPC.height,target.position,target.width,target.height)) continue;
            NPC.position = p;
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
            break;
        }
    }
}

public sealed class NoiseMarine : Warband
{
    protected override int Part => ModContent.ItemType<Resonator>();
    protected override Payload Round => Payload.Echo;
    protected override float Speed => 2.37f;
    protected override int StandOff => 244;
    protected override int Warning => 47;
    protected override int Duration => 36;
    protected override int Cooldown => 123;
    public override void SetDefaults() => Body(40, 47, 346, 34, 15, .19f, true);
    protected override bool Habitat(Player p) => !Main.dayTime && (p.ZoneHallow || p.ZoneForest);

    protected override void Fire(Player target)
    {
        BattleEffects.Play("Sonic", Muzzle, .45f);
        Shoot(Round, Aim * 6.5f, 16);
        NPC.velocity.X = -NPC.direction * 1.8f;
    }

    protected override void AfterFire(Player target)
    {
        base.AfterFire(target);
        if (Timer == 14 || Timer == 28) Fire(target);
    }
}
