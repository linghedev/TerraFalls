using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Runtime set-bonus controller for all 34 Regalia armor sets.
/// Provides coherent flight/mobility suit boosts, conditional doctrine passives,
/// combat hit/kill/hurt procs, and capped visual feedback.
/// </summary>
public sealed class RegaliaPlayer : ModPlayer
{
    public int ActiveFaction { get; internal set; } = -1;

    private int _killHealCooldown;
    private int _mirageCooldown;
    private int _faithAegisCooldown;
    private int _retaliateCooldown;

    private int _bloodSurgeTicks;
    private int _wordZealTicks;
    private int _shadowVeilTicks;
    private int _waaaghFrenzyTicks;
    private int _goldenSurgeTicks;
    private int _chaosDebuffCycle;

    public bool HasActiveRegalia => (uint)ActiveFaction < RegaliaCatalog.FactionCount;

    public override void TransformDrawData(ref Terraria.DataStructures.PlayerDrawSet drawInfo)
        => RegaliaPlates.RemoveBacking(in drawInfo);

    public override void ResetEffects()
    {
        ActiveFaction = -1;
    }

    public override void UpdateDead()
    {
        _bloodSurgeTicks = 0;
        _wordZealTicks = 0;
        _shadowVeilTicks = 0;
        _waaaghFrenzyTicks = 0;
        _goldenSurgeTicks = 0;
    }

    public override void PostUpdateEquips()
    {
        if (!HasActiveRegalia)
            return;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);

        // Coherent suit flight & mobility boost via existing vanilla armor/wing fields.
        if (spec.WingTimeBonus > 0)
        {
            if (Player.wingTimeMax > 0)
                Player.wingTimeMax += spec.WingTimeBonus;
            if (Player.rocketTimeMax > 0 && spec.WingTimeBonus >= 45)
                Player.rocketTimeMax += spec.WingTimeBonus / 10;
        }

        if (spec.WingTimeBonus >= 70)
        {
            Player.runAcceleration *= 1.18f;
            Player.maxRunSpeed += 0.65f;
        }
        else if (spec.WingTimeBonus >= 45)
        {
            Player.runAcceleration *= 1.08f;
        }

        if (spec.Trait == RegaliaSetTrait.SalamandersFlame)
            Player.lavaImmune = true;

        ApplyDoctrineStatPassives(spec);
        ApplyTransientBuffs();
    }

    private void ApplyDoctrineStatPassives(RegaliaSpec spec)
    {
        float hpRatio = Player.statLifeMax2 > 0 ? Player.statLife / (float)Player.statLifeMax2 : 1f;
        float speed = Player.velocity.Length();
        bool grounded = MathF.Abs(Player.velocity.Y) < 0.08f;
        bool airborne = !grounded && !Player.mount.Active;

        switch (spec.Trait)
        {
            case RegaliaSetTrait.DarkAngelsPlasma:
                // Faster plasma heat venting on WarhammerPlayer
                var wp = Player.GetModPlayer<WarhammerPlayer>();
                if (wp.PlasmaHeat > 0f && !wp.PlasmaOverheated)
                    wp.PlasmaHeat = MathF.Max(0f, wp.PlasmaHeat - 0.24f);
                break;

            case RegaliaSetTrait.WhiteScarsVelocity:
                // Velocity scales melee/ranged damage up to +18%
                float speedScale = MathHelper.Clamp((speed - 3f) / 10f, 0f, 1f);
                if (speedScale > 0.05f)
                {
                    float bonus = 0.18f * speedScale;
                    Player.GetDamage(DamageClass.Melee) += bonus;
                    Player.GetDamage(DamageClass.Ranged) += bonus;
                }
                break;

            case RegaliaSetTrait.ImperialFistsBastion:
                if (grounded)
                {
                    Player.statDefense += 10;
                    Player.GetDamage(DamageClass.Generic) += 0.16f;
                }
                break;

            case RegaliaSetTrait.BloodAngelsAerial:
                if (airborne)
                {
                    Player.GetDamage(DamageClass.Melee) += 0.22f;
                    Player.GetCritChance(DamageClass.Melee) += 8f;
                }
                break;

            case RegaliaSetTrait.IronHandsBionic:
                if (hpRatio >= 0.50f)
                {
                    Player.GetDamage(DamageClass.Generic) += 0.15f;
                    Player.GetArmorPenetration(DamageClass.Generic) += 16;
                }
                break;

            case RegaliaSetTrait.EmperorsChildrenPerfection:
                if (hpRatio >= 0.85f)
                {
                    Player.GetDamage(DamageClass.Magic) += 0.20f;
                    Player.GetDamage(DamageClass.Melee) += 0.20f;
                    Player.GetCritChance(DamageClass.Generic) += 10f;
                }
                break;

            case RegaliaSetTrait.NightLordsTerror:
                if (!Main.dayTime || Player.ZoneDirtLayerHeight || Player.ZoneRockLayerHeight || Player.ZoneUnderworldHeight)
                {
                    Player.GetDamage(DamageClass.Generic) += 0.18f;
                    Player.GetCritChance(DamageClass.Generic) += 12f;
                }
                break;

            case RegaliaSetTrait.WorldEatersBloodlust:
                float missing = MathHelper.Clamp(1f - hpRatio, 0f, 0.75f) / 0.75f;
                Player.GetDamage(DamageClass.Melee) += 0.24f * missing;
                break;

            case RegaliaSetTrait.ThousandSonsArcana:
                Player.manaRegenBonus += 18;
                Player.manaRegenDelayBonus += 1.5f;
                break;

            case RegaliaSetTrait.BlackTemplarsCrusade:
                if (Player.HeldItem is { IsAir: false } held && held.CountsAsClass(DamageClass.Melee))
                    Player.statDefense += 10;
                break;

            case RegaliaSetTrait.ImperialGuardVolley:
                if (grounded && MathF.Abs(Player.velocity.X) < 1.2f)
                {
                    Player.statDefense += 8;
                    Player.GetAttackSpeed(DamageClass.Ranged) += 0.10f;
                }
                break;

            case RegaliaSetTrait.NecronLivingMetal:
                if (hpRatio < 0.50f)
                    Player.lifeRegen += 14; // +7 HP/s Living Metal surge
                break;
        }
    }

    private void ApplyTransientBuffs()
    {
        if (_bloodSurgeTicks > 0)
            Player.lifeRegen += 10;

        if (_wordZealTicks > 0)
        {
            Player.GetCritChance(DamageClass.Generic) += 12f;
            Player.moveSpeed += 0.15f;
        }

        if (_shadowVeilTicks > 0)
        {
            Player.moveSpeed += 0.18f;
            Player.aggro -= 300;
        }

        if (_waaaghFrenzyTicks > 0)
        {
            Player.GetDamage(DamageClass.Melee) += 0.15f;
            Player.GetDamage(DamageClass.Ranged) += 0.15f;
            Player.moveSpeed += 0.16f;
        }

        if (_goldenSurgeTicks > 0)
        {
            Player.GetAttackSpeed(DamageClass.Melee) += 0.14f;
            Player.moveSpeed += 0.12f;
        }
    }

    public override void PostUpdate()
    {
        if (_killHealCooldown > 0) _killHealCooldown--;
        if (_mirageCooldown > 0) _mirageCooldown--;
        if (_faithAegisCooldown > 0) _faithAegisCooldown--;
        if (_retaliateCooldown > 0) _retaliateCooldown--;

        if (_bloodSurgeTicks > 0) _bloodSurgeTicks--;
        if (_wordZealTicks > 0) _wordZealTicks--;
        if (_shadowVeilTicks > 0) _shadowVeilTicks--;
        if (_waaaghFrenzyTicks > 0) _waaaghFrenzyTicks--;
        if (_goldenSurgeTicks > 0) _goldenSurgeTicks--;

        if (!HasActiveRegalia || Main.dedServ || Player.dead || Player.invis || BattleEffects.Reduced)
            return;

        // Subtle, heavily capped ambient motif dust for select thematic sets (1 dust every 22 ticks).
        if (Main.GameUpdateCount % 22 != 0)
            return;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);
        switch (spec.Trait)
        {
            case RegaliaSetTrait.SalamandersFlame:
                SpawnSubtleDust(DustID.Torch, new Color(255, 140, 48), 0.75f, new Vector2(0f, -0.8f));
                break;
            case RegaliaSetTrait.DeathGuardBlight:
                SpawnSubtleDust(DustID.CursedTorch, new Color(142, 232, 86), 0.7f, new Vector2(0f, -0.5f));
                break;
            case RegaliaSetTrait.ThousandSonsArcana:
                SpawnSubtleDust(DustID.IceTorch, new Color(94, 244, 255), 0.7f, new Vector2(0f, -0.6f));
                break;
            case RegaliaSetTrait.NecronLivingMetal:
                SpawnSubtleDust(DustID.TerraBlade, new Color(56, 255, 122), 0.65f, new Vector2(0f, -0.5f));
                break;
            case RegaliaSetTrait.SistersFaithAegis:
                SpawnSubtleDust(DustID.GoldFlame, new Color(255, 178, 72), 0.7f, new Vector2(0f, -0.7f));
                break;
        }
    }

    private void SpawnSubtleDust(int dustType, Color color, float scale, Vector2 velocity)
    {
        Vector2 pos = Player.Center + new Vector2(Main.rand.NextFloat(-12f, 12f), Main.rand.NextFloat(-16f, 10f));
        var d = Dust.NewDustPerfect(pos, dustType, velocity, 120, color, scale);
        d.noGravity = true;
    }

    public override bool CanConsumeAmmo(Item weapon, Item ammo)
    {
        if (HasActiveRegalia)
        {
            RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);
            if (spec.Trait is RegaliaSetTrait.ImperialGuardVolley or RegaliaSetTrait.OrkWaaaghFrenzy)
            {
                if (Main.rand.NextFloat() < 0.15f)
                    return false;
            }
        }
        return base.CanConsumeAmmo(weapon, ammo);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!HasActiveRegalia || target == null)
            return;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);
        switch (spec.Trait)
        {
            case RegaliaSetTrait.SalamandersFlame:
                if (IsBurning(target))
                    modifiers.SourceDamage += 0.18f;
                break;

            case RegaliaSetTrait.RavenGuardShadow:
                modifiers.CritDamage += 0.15f;
                break;

            case RegaliaSetTrait.IronWarriorsSiege:
                if (target.boss || target.defense >= 14)
                    modifiers.SourceDamage += 0.16f;
                break;

            case RegaliaSetTrait.NightLordsTerror:
                if (HasAnyCombatDebuff(target))
                    modifiers.SourceDamage += 0.18f;
                break;

            case RegaliaSetTrait.DeathGuardBlight:
                if (target.HasBuff(BuffID.Poisoned) || target.HasBuff(BuffID.Venom) || target.HasBuff(BuffID.Ichor))
                    modifiers.SourceDamage += 0.15f;
                break;

            case RegaliaSetTrait.SonsOfHorusSpeartip:
                if (target.boss || target.lifeMax >= 300)
                    modifiers.SourceDamage += 0.18f;
                break;

            case RegaliaSetTrait.AlphaLegionMirage:
                if (Vector2.DistanceSquared(Player.Center, target.Center) >= 288f * 288f) // 18 tiles
                    modifiers.SourceDamage += 0.20f;
                break;

            case RegaliaSetTrait.GreyKnightsSanctic:
                if (DoctrineTargetFilter.IsChaosDaemonOrBoss(target))
                    modifiers.SourceDamage += 0.20f;
                break;

            case RegaliaSetTrait.DeathwatchXenosBane:
                if (DoctrineTargetFilter.IsXenosOrBoss(target))
                    modifiers.SourceDamage += 0.20f;
                break;

            case RegaliaSetTrait.BloodRavensReliquary:
                if (HasAnyCombatDebuff(target))
                    modifiers.SourceDamage += 0.14f;
                break;

            case RegaliaSetTrait.CarcharodonsApex:
                if (target.lifeMax > 0 && target.life <= target.lifeMax / 2)
                    modifiers.SourceDamage += 0.22f;
                break;

            case RegaliaSetTrait.SistersFaithAegis:
                if (IsBurning(target))
                    modifiers.SourceDamage += 0.16f;
                break;

            case RegaliaSetTrait.TauLongRangeLock:
                if (Vector2.DistanceSquared(Player.Center, target.Center) >= 256f * 256f) // 16 tiles
                    modifiers.SourceDamage += 0.18f;
                break;
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        => HandleHitEffects(target, hit, isMelee: item.CountsAsClass(DamageClass.Melee), isRanged: item.CountsAsClass(DamageClass.Ranged));

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        => HandleHitEffects(target, hit, isMelee: proj.CountsAsClass(DamageClass.Melee), isRanged: proj.CountsAsClass(DamageClass.Ranged));

    private void HandleHitEffects(NPC target, NPC.HitInfo hit, bool isMelee, bool isRanged)
    {
        if (!HasActiveRegalia || target == null || !DoctrineTargetFilter.CanAffectNpc(target, Player, allowDead: true))
            return;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);
        bool killed = target.life <= 0;

        switch (spec.Trait)
        {
            case RegaliaSetTrait.DarkAngelsPlasma:
                if (isRanged && hit.Crit)
                {
                    var wp = Player.GetModPlayer<WarhammerPlayer>();
                    wp.PlasmaHeat = MathF.Max(0f, wp.PlasmaHeat - 10f);
                }
                break;

            case RegaliaSetTrait.SpaceWolvesFrostHunt:
                if (isMelee)
                    target.AddBuff(BuffID.Frostburn2, 240);
                if (killed && Vector2.DistanceSquared(Player.Center, target.Center) <= 220f * 220f)
                    TryKillHeal(6);
                break;

            case RegaliaSetTrait.BloodAngelsAerial:
                if (killed && isMelee)
                    _bloodSurgeTicks = 180;
                break;

            case RegaliaSetTrait.SalamandersFlame:
                target.AddBuff(BuffID.OnFire3, 240);
                break;

            case RegaliaSetTrait.RavenGuardShadow:
                if (killed && hit.Crit)
                    _shadowVeilTicks = 180;
                break;

            case RegaliaSetTrait.EmperorsChildrenPerfection:
                if (hit.Crit && !target.boss)
                    target.AddBuff(BuffID.Confused, 120);
                break;

            case RegaliaSetTrait.IronWarriorsSiege:
                target.AddBuff(BuffID.Ichor, 240);
                break;

            case RegaliaSetTrait.NightLordsTerror:
                target.AddBuff(BuffID.ShadowFlame, 180);
                break;

            case RegaliaSetTrait.WorldEatersBloodlust:
                if (isMelee)
                    target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180);
                if (killed && isMelee)
                    TryKillHeal(6);
                break;

            case RegaliaSetTrait.DeathGuardBlight:
                target.AddBuff(BuffID.Venom, 240);
                break;

            case RegaliaSetTrait.WordBearersLitany:
                target.AddBuff(BuffID.ShadowFlame, 210);
                if (killed)
                    _wordZealTicks = 240;
                break;

            case RegaliaSetTrait.BlackLegionDespoiler:
                target.AddBuff(BuffID.CursedInferno, 240);
                break;

            case RegaliaSetTrait.CarcharodonsApex:
                if (isMelee)
                    target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 240);
                break;

            case RegaliaSetTrait.CustodesGoldenSurge:
                if (isMelee && hit.Crit)
                {
                    _goldenSurgeTicks = 150;
                    if (!Main.dedServ && !BattleEffects.Reduced)
                        BattleEffects.Sparks(target.Center, DustID.GoldFlame, 5, 3.2f, 1.1f);
                }
                break;

            case RegaliaSetTrait.SistersFaithAegis:
                target.AddBuff(BuffID.OnFire3, 210);
                break;

            case RegaliaSetTrait.TitanShatterEngine:
                target.AddBuff(BuffID.Ichor, 300);
                break;

            case RegaliaSetTrait.ChaosRuinousSiphon:
                int cycle = _chaosDebuffCycle++ % 3;
                target.AddBuff(cycle == 0 ? BuffID.ShadowFlame : cycle == 1 ? BuffID.CursedInferno : BuffID.Ichor, 210);
                if (killed)
                {
                    TryKillHeal(4);
                    Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + 15);
                }
                break;

            case RegaliaSetTrait.TyranidBioSwarm:
                target.AddBuff(BuffID.Venom, 240);
                if (hit.Crit && !Main.dedServ && !BattleEffects.Reduced)
                    BattleEffects.Sparks(target.Center, DustID.CursedTorch, 5, 2.8f, 1.0f);
                break;

            case RegaliaSetTrait.NecronLivingMetal:
                target.AddBuff(BuffID.Ichor, 240);
                break;
        }
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (!HasActiveRegalia || info.PvP || info.Damage < 1)
            return false;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);
        if (spec.Trait == RegaliaSetTrait.AlphaLegionMirage && _mirageCooldown == 0 && Main.rand.NextFloat() < 0.10f)
        {
            _mirageCooldown = 180;
            Player.SetImmuneTimeForAllTypes(36);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Blink", Player.Center, 0.55f, 0.18f);
                BattleEffects.Sparks(Player.Center, DustID.IceTorch, 8, 3.4f, 1.15f);
            }
            return true;
        }

        return false;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!HasActiveRegalia || info.PvP || info.Damage < 1)
            return;

        RegaliaSpec spec = RegaliaCatalog.Get(ActiveFaction);

        switch (spec.Trait)
        {
            case RegaliaSetTrait.OrkWaaaghFrenzy:
                _waaaghFrenzyTicks = 240;
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Roar", Player.Center, 0.42f, -0.15f, 2);
                    BattleEffects.Sparks(Player.Center, DustID.Torch, 6, 3.0f, 1.1f);
                }
                break;

            case RegaliaSetTrait.SistersFaithAegis:
                if (_faithAegisCooldown == 0 && Player.statLife < Player.statLifeMax2 * 0.40f)
                {
                    _faithAegisCooldown = 1200; // 20s cooldown
                    int heal = Math.Clamp(Player.statLifeMax2 / 6, 35, 90);
                    Player.Heal(heal);
                    Player.SetImmuneTimeForAllTypes(45);
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Honours", Player.Center, 0.6f, 0.15f);
                        BattleEffects.Sparks(Player.Center, DustID.GoldFlame, 12, 4.2f, 1.25f);
                    }
                }
                break;

            case RegaliaSetTrait.MechanicusArcRetaliate:
                if (_retaliateCooldown == 0 && Player.whoAmI == Main.myPlayer)
                {
                    _retaliateCooldown = 90;
                    TriggerCloseRetaliation(180f, 48, BuffID.Electrified, DustID.Electric);
                }
                break;

            case RegaliaSetTrait.SalamandersFlame:
                if (_retaliateCooldown == 0 && Player.whoAmI == Main.myPlayer)
                {
                    _retaliateCooldown = 105;
                    TriggerCloseRetaliation(165f, 42, BuffID.OnFire3, DustID.Torch);
                }
                break;

            case RegaliaSetTrait.ImperialFistsBastion:
                if (_retaliateCooldown == 0 && Player.whoAmI == Main.myPlayer)
                {
                    _retaliateCooldown = 60;
                    int reflect = Math.Clamp((int)(info.Damage * 0.45f) + 20, 20, 90);
                    TriggerCloseRetaliation(130f, reflect, -1, DustID.GoldFlame);
                }
                break;
        }
    }

    private void TriggerCloseRetaliation(float radius, int damage, int buffId, int dustId)
    {
        float rSq = radius * radius;
        int hits = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (hits >= 4)
                break;
            if (!DoctrineTargetFilter.CanAffectNpc(npc, Player))
                continue;
            if (Vector2.DistanceSquared(Player.Center, npc.Center) > rSq)
                continue;

            int dir = npc.Center.X >= Player.Center.X ? 1 : -1;
            Player.ApplyDamageToNPC(npc, damage, 4f, dir, crit: false);
            if (buffId > 0)
                npc.AddBuff(buffId, 180);
            hits++;
        }

        if (hits > 0 && !Main.dedServ)
            BattleEffects.Sparks(Player.Center, dustId, 10, 4.0f, 1.15f);
    }

    private void TryKillHeal(int amount)
    {
        if (_killHealCooldown > 0 || Player.whoAmI != Main.myPlayer)
            return;
        _killHealCooldown = 35;
        Player.Heal(amount);
    }

    private static bool IsBurning(NPC npc)
        => npc.HasBuff(BuffID.OnFire) || npc.HasBuff(BuffID.OnFire3)
        || npc.HasBuff(BuffID.CursedInferno) || npc.HasBuff(BuffID.ShadowFlame)
        || npc.HasBuff(BuffID.Oiled);

    private static bool HasAnyCombatDebuff(NPC npc)
        => IsBurning(npc)
        || npc.HasBuff(BuffID.Poisoned) || npc.HasBuff(BuffID.Venom)
        || npc.HasBuff(BuffID.Ichor) || npc.HasBuff(BuffID.Frostburn)
        || npc.HasBuff(BuffID.Frostburn2) || npc.HasBuff(BuffID.Confused)
        || npc.HasBuff(BuffID.Electrified)
        || npc.HasBuff(ModContent.BuffType<ChainsawBleed>());
}
