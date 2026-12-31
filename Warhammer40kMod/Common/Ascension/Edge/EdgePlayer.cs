using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed class EdgePlayer : ModPlayer
{
    // Combo rhythm
    public EdgeWeaponId LastWeaponId;
    public int ComboStep;
    public int ComboWindow;

    // Weapon-level guard / parry / bulwark state
    public EdgeGuardKind GuardKind;
    public int GuardTicks;
    public int GuardMaxTicks;
    public int GuardFacing = 1;
    public int GuardCooldown;
    public int GuardWhiffTicks;

    // Signature weapon states
    public int KineticChargeTicks;     // SealWeapon35: instant full kinetic smash after blocking
    public int RiposteTicks;           // SealWeapon36: post-parry riposte lunge
    public int PikeMomentum;           // SealWeapon37: 0..3 sweetspot momentum empowering plunge
    public int PikeMomentumTicks;
    public int HookLatchTicks;         // SealWeapon38: post-hook execution cleave window
    public int HookLatchNpc = -1;
    public int AirHoverUsed;           // SealWeapon39: cap 3 micro-hovers per jump
    public int AegisSuperchargeTicks;  // SealWeapon40: supercharged counter-charge after absorbing hit
    public float FlailHeat;            // SealWeapon42: 0..100 furnace heat
    public int FlailHeatHold;
    public int IaiChimeTicks;          // SealWeapon43: crisp timing chime window
    public int SolarCounterTicks;      // SealWeapon44: empowered solar anvil after guard
    public int VoidVerdictTicks;       // SealWeapon45: empowered sovereign execution after mirror counter

    // Tile-safe movement impulse & plunge fall protection
    public int StepTicks;
    public Vector2 StepVelocity;
    public bool StepFallThrough;
    public int PlungeGraceTicks;
    public int PhaseAfterimageTicks;
    public Vector2 PhaseAfterimagePos;

    // Cooldowns for deliberate alt actions
    public int AltCooldown;
    public int HookCooldown;

    public bool IsGuarding => GuardKind != EdgeGuardKind.None && GuardTicks > 0;
    public bool HasKineticReady => KineticChargeTicks > 0;
    public bool HasRiposteReady => RiposteTicks > 0;
    public bool HasHookExecution => HookLatchTicks > 0;
    public bool HasAegisSupercharge => AegisSuperchargeTicks > 0;
    public bool HasSolarCounter => SolarCounterTicks > 0;
    public bool HasVoidVerdict => VoidVerdictTicks > 0;

    public EdgeWeaponId HeldEdgeId =>
        Player.HeldItem?.ModItem is EdgeWeaponBase w ? w.WeaponId : EdgeWeaponId.None;

    public int NextComboStep(EdgeWeaponId id, int cycleLength, int windowTicks = 56)
    {
        if (LastWeaponId != id || ComboWindow <= 0)
        {
            LastWeaponId = id;
            ComboStep = 0;
        }
        int step = ComboStep % Math.Max(1, cycleLength);
        ComboStep = (step + 1) % Math.Max(1, cycleLength);
        ComboWindow = windowTicks;
        return step;
    }

    public void StartGuard(EdgeGuardKind kind, int durationTicks, int facing)
    {
        GuardKind = kind;
        GuardTicks = durationTicks;
        GuardMaxTicks = durationTicks;
        GuardFacing = facing < 0 ? -1 : 1;
        GuardWhiffTicks = 0;
    }

    public void ClearGuard(int cooldownTicks, int whiffTicks = 0)
    {
        GuardKind = EdgeGuardKind.None;
        GuardTicks = 0;
        GuardMaxTicks = 0;
        GuardCooldown = Math.Max(GuardCooldown, cooldownTicks);
        GuardWhiffTicks = Math.Max(GuardWhiffTicks, whiffTicks);
    }

    public void BeginStep(Vector2 velocity, int ticks, bool fallThrough = false, int fallGrace = 36)
    {
        StepVelocity = velocity;
        StepTicks = ticks;
        StepFallThrough = fallThrough;
        PlungeGraceTicks = Math.Max(PlungeGraceTicks, fallGrace);
        Player.fallStart = (int)(Player.position.Y / 16f);
    }

    public void AddPikeMomentum(int amount = 1)
    {
        PikeMomentum = Math.Min(3, PikeMomentum + amount);
        PikeMomentumTicks = 240;
    }

    public void AddFlailHeat(float amount, int holdTicks = 45)
    {
        FlailHeat = Math.Clamp(FlailHeat + amount, 0f, 100f);
        FlailHeatHold = Math.Max(FlailHeatHold, holdTicks);
    }

    public override void ResetEffects()
    {
        if (PlungeGraceTicks > 0)
            Player.noFallDmg = true;

        if (GuardKind is EdgeGuardKind.AegisBulwark or EdgeGuardKind.SolarGuard or EdgeGuardKind.BreacherBrace && GuardTicks > 0)
            Player.noKnockback = true;

        if (GuardWhiffTicks > 0)
            Player.moveSpeed = Math.Max(0.55f, Player.moveSpeed - 0.14f);

        if (RiposteTicks > 0 && HeldEdgeId == EdgeWeaponId.SabreBuckler)
            Player.GetAttackSpeed(DamageClass.Melee) += 0.20f;
    }

    public override void PreUpdateMovement()
    {
        if (!Player.active || Player.dead || Player.ghost)
        {
            StepTicks = 0;
            return;
        }

        if (StepTicks > 0)
        {
            StepTicks--;
            if (Player.mount.Active || Player.grappling[0] >= 0 || Player.CCed || Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            {
                StepTicks = 0;
                return;
            }

            if (Player.whoAmI == Main.myPlayer)
            {
                Vector2 safe = EdgeUtil.SafeVelocity(Player, StepVelocity, StepFallThrough);
                Player.velocity = safe;
                if (StepTicks > 1)
                    Player.gravity = 0f;
                else
                    Player.velocity *= 0.68f;
                Player.fallStart = (int)(Player.position.Y / 16f);
            }
        }
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        EdgeWeaponId held = HeldEdgeId;
        if (held == EdgeWeaponId.None || held != LastWeaponId)
        {
            if (ComboWindow > 0) ComboWindow--;
            if (ComboWindow == 0) ComboStep = 0;
        }
        else if (ComboWindow > 0)
        {
            ComboWindow--;
            if (ComboWindow == 0) ComboStep = 0;
        }

        if (EdgeUtil.IsGrounded(Player))
            AirHoverUsed = 0;

        if (GuardTicks > 0)
        {
            GuardTicks--;
            if (GuardTicks == 0 && GuardKind != EdgeGuardKind.None)
            {
                // Precision parries incur brief recovery if nothing was parried
                int whiff = GuardKind is EdgeGuardKind.BucklerParry or EdgeGuardKind.TempestIai or EdgeGuardKind.VoidMirror ? 14 : 0;
                int cd = GuardKind switch
                {
                    EdgeGuardKind.BucklerParry => 54,
                    EdgeGuardKind.TempestIai => 48,
                    EdgeGuardKind.VoidMirror => 64,
                    _ => 24
                };
                ClearGuard(cd, whiff);
            }
        }

        if (GuardCooldown > 0) GuardCooldown--;
        if (GuardWhiffTicks > 0) GuardWhiffTicks--;
        if (AltCooldown > 0) AltCooldown--;
        if (HookCooldown > 0) HookCooldown--;
        if (PlungeGraceTicks > 0) PlungeGraceTicks--;
        if (PhaseAfterimageTicks > 0) PhaseAfterimageTicks--;

        if (KineticChargeTicks > 0) KineticChargeTicks--;
        if (RiposteTicks > 0) RiposteTicks--;
        if (PikeMomentumTicks > 0)
        {
            PikeMomentumTicks--;
            if (PikeMomentumTicks == 0) PikeMomentum = 0;
        }
        if (HookLatchTicks > 0)
        {
            HookLatchTicks--;
            if (HookLatchTicks == 0) HookLatchNpc = -1;
        }
        if (AegisSuperchargeTicks > 0) AegisSuperchargeTicks--;
        if (IaiChimeTicks > 0) IaiChimeTicks--;
        if (SolarCounterTicks > 0) SolarCounterTicks--;
        if (VoidVerdictTicks > 0) VoidVerdictTicks--;

        if (FlailHeatHold > 0)
            FlailHeatHold--;
        else if (FlailHeat > 0f)
            FlailHeat = MathF.Max(0f, FlailHeat - (held == EdgeWeaponId.FurnaceFlail ? 0.55f : 1.4f));
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (!IsGuarding || Player.dead || Player.CCed || info.PvP || !info.Dodgeable || info.Damage < 1)
            return false;
        if (!CounterplayPlayer.IsEnemyCombatAttack(info.DamageSource))
            return false;

        int facing = GuardFacing;
        Vector2 counterPos = Player.MountedCenter + new Vector2(facing * 56f, 0f);
        Entity causer = null;
        if (info.DamageSource.TryGetCausingEntity(out causer) && causer != null)
        {
            float dx = causer.Center.X - Player.Center.X;
            if (MathF.Abs(dx) > 4f) facing = dx >= 0f ? 1 : -1;
            counterPos = causer.Center;
        }

        if (GuardKind == EdgeGuardKind.BucklerParry)
        {
            ClearGuard(cooldownTicks: 38, whiffTicks: 0);
            RiposteTicks = 150;
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(24);
            Player.ChangeDir(facing);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Shield", Player.Center, 0.78f, 0.24f, 2);
                BattleEffects.Play("Lock", Player.Center, 0.58f, 0.35f, 2);
                BattleEffects.Kick(Player.Center, 3.2f);
                ArsenalFx.DirectionalSparks(Player.Center + Vector2.UnitX * (facing * 18f), Vector2.UnitX * facing, DustID.Electric, 12, 5.2f, 0.7f, 1.15f);
            }

            int baseDmg = EdgeUtil.MeleeDamage(Player, 36);
            EdgeUtil.SpawnImpact(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter + Vector2.UnitX * (facing * 24f),
                Vector2.UnitX * facing, (int)(baseDmg * 0.55f), 7f, Player.whoAmI, EdgeImpactStyle.RiposteCross, 1.0f);
            return true;
        }

        if (GuardKind == EdgeGuardKind.TempestIai)
        {
            ClearGuard(cooldownTicks: 42, whiffTicks: 0);
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(26);
            Player.ChangeDir(facing);

            Vector2 dir = (counterPos - Player.MountedCenter).SafeNormalize(Vector2.UnitX * facing);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Split", Player.Center, 0.78f, 0.14f, 2);
                BattleEffects.Play("Shield", Player.Center, 0.62f, 0.28f, 2);
                BattleEffects.Kick(Player.Center, 4.2f);
            }

            if (Player.whoAmI == Main.myPlayer)
            {
                int baseDmg = EdgeUtil.MeleeDamage(Player, 118);
                Projectile.NewProjectile(
                    Player.GetSource_ItemUse(Player.HeldItem),
                    Player.MountedCenter,
                    dir * 16f,
                    ModContent.ProjectileType<EdgeTempestBoltProj>(),
                    (int)(baseDmg * 1.85f),
                    7.5f,
                    Player.whoAmI,
                    2f, // Counter-empowered Zero-Delay Storm Sever
                    1f
                );
            }
            return true;
        }

        if (GuardKind == EdgeGuardKind.VoidMirror)
        {
            ClearGuard(cooldownTicks: 48, whiffTicks: 0);
            VoidVerdictTicks = 180;
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(28);
            Player.ChangeDir(facing);

            // Tile-safe phase step toward/past attacker
            PhaseAfterimagePos = Player.Center;
            PhaseAfterimageTicks = 14;
            Vector2 dir = (counterPos - Player.MountedCenter).SafeNormalize(Vector2.UnitX * facing);
            BeginStep(dir * 13.5f, 6, fallThrough: false, fallGrace: 30);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Rift", Player.Center, 0.76f, 0.18f, 2);
                BattleEffects.Play("Blink", Player.Center, 0.65f, 0.12f, 2);
                BattleEffects.Kick(Player.Center, 4.5f);
            }

            int baseDmg = EdgeUtil.MeleeDamage(Player, 168);
            EdgeUtil.SpawnImpact(Player.GetSource_ItemUse(Player.HeldItem), counterPos, dir,
                (int)(baseDmg * 1.90f), 8f, Player.whoAmI, EdgeImpactStyle.VoidVerdict, 1.35f, extra: 1f);
            return true;
        }

        return false;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!IsGuarding || Player.dead || Player.CCed || modifiers.PvP)
            return;
        if (!CounterplayPlayer.IsEnemyCombatAttack(modifiers.DamageSource))
            return;

        Vector2 attackerPos = Player.MountedCenter + Vector2.UnitX * (GuardFacing * 68f);
        if (modifiers.DamageSource.TryGetCausingEntity(out Entity causer) && causer != null)
            attackerPos = causer.Center;

        if (GuardKind == EdgeGuardKind.BreacherBrace)
        {
            modifiers.FinalDamage *= 0.45f;
            modifiers.Knockback *= 0.20f;
            KineticChargeTicks = 210;
            ClearGuard(cooldownTicks: 24);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Hammer", Player.Center, 0.66f, 0.18f, 2);
                BattleEffects.Play("Shield", Player.Center, 0.64f, -0.14f, 2);
                BattleEffects.Kick(Player.Center, 3.4f);
            }

            int baseDmg = EdgeUtil.MeleeDamage(Player, 32);
            EdgeUtil.SpawnImpact(Player.GetSource_ItemUse(Player.HeldItem),
                Player.MountedCenter + Vector2.UnitX * (GuardFacing * 28f),
                Vector2.UnitX * GuardFacing,
                (int)(baseDmg * 0.75f), 9f, Player.whoAmI, EdgeImpactStyle.BreacherCrater, 0.9f);
        }
        else if (GuardKind == EdgeGuardKind.AegisBulwark)
        {
            modifiers.FinalDamage *= 0.35f;
            modifiers.Knockback *= 0f;
            AegisSuperchargeTicks = 210;

            if (!Main.dedServ)
            {
                BattleEffects.Play("Shield", Player.Center, 0.80f, -0.06f, 2);
                BattleEffects.Play("Honours", Player.Center, 0.48f, 0.22f, 2);
                BattleEffects.Kick(Player.Center, 3.0f);
                ArsenalFx.DirectionalSparks(Player.MountedCenter + Vector2.UnitX * (GuardFacing * 20f),
                    Vector2.UnitX * GuardFacing, DustID.GoldFlame, 10, 4.8f, 0.8f, 1.1f);
            }

            int baseDmg = EdgeUtil.MeleeDamage(Player, 78);
            EdgeUtil.SpawnImpact(Player.GetSource_ItemUse(Player.HeldItem),
                Player.MountedCenter + Vector2.UnitX * (GuardFacing * 36f),
                Vector2.UnitX * GuardFacing,
                (int)(baseDmg * 0.65f), 8f, Player.whoAmI, EdgeImpactStyle.AegisCone, 0.95f);
        }
        else if (GuardKind == EdgeGuardKind.SolarGuard)
        {
            modifiers.FinalDamage *= 0.40f;
            modifiers.Knockback *= 0.15f;
            SolarCounterTicks = 180;
            ClearGuard(cooldownTicks: 30);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Hammer", attackerPos, 0.74f, -0.10f, 2);
                BattleEffects.Play("Overload", attackerPos, 0.56f, 0.10f, 2);
                BattleEffects.Kick(attackerPos, 4.4f);
            }

            Vector2 geyserPos = EdgeUtil.FindGroundPoint(attackerPos, 110);
            int baseDmg = EdgeUtil.MeleeDamage(Player, 136);
            EdgeUtil.SpawnImpact(Player.GetSource_ItemUse(Player.HeldItem),
                geyserPos,
                -Vector2.UnitY,
                (int)(baseDmg * 1.55f), 9.5f, Player.whoAmI, EdgeImpactStyle.SolarGeyser, 1.3f);
        }
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        LastWeaponId = EdgeWeaponId.None;
        ComboStep = 0;
        ComboWindow = 0;
        GuardKind = EdgeGuardKind.None;
        GuardTicks = 0;
        GuardMaxTicks = 0;
        GuardCooldown = 0;
        GuardWhiffTicks = 0;
        KineticChargeTicks = 0;
        RiposteTicks = 0;
        PikeMomentum = 0;
        PikeMomentumTicks = 0;
        HookLatchTicks = 0;
        HookLatchNpc = -1;
        AirHoverUsed = 0;
        AegisSuperchargeTicks = 0;
        FlailHeat = 0f;
        FlailHeatHold = 0;
        IaiChimeTicks = 0;
        SolarCounterTicks = 0;
        VoidVerdictTicks = 0;
        StepTicks = 0;
        PlungeGraceTicks = 0;
        PhaseAfterimageTicks = 0;
        AltCooldown = 0;
        HookCooldown = 0;
    }
}

public sealed class EdgeDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned)
            return false;
        return p.HeldItem?.ModItem is EdgeWeaponBase;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not EdgeWeaponBase weapon)
            return;

        EdgePlayer ep = p.GetModPlayer<EdgePlayer>();
        EdgeWeaponId id = weapon.WeaponId;

        bool busy = EdgeUtil.HasOwnedProj(p, ModContent.ProjectileType<EdgeSwingProj>()) ||
                    EdgeUtil.HasOwnedProj(p, ModContent.ProjectileType<EdgeChargeProj>()) ||
                    EdgeUtil.HasOwnedProj(p, ModContent.ProjectileType<EdgeGuardProj>()) ||
                    EdgeUtil.HasOwnedProj(p, ModContent.ProjectileType<EdgePlungeProj>()) ||
                    (id == EdgeWeaponId.FurnaceFlail && EdgeUtil.HasOwnedProj(p, ModContent.ProjectileType<EdgeFlailProj>()));

        // Phase afterimage echo silhouette (SealWeapon41 / SealWeapon45)
        if (ep.PhaseAfterimageTicks > 0)
        {
            float a = (ep.PhaseAfterimageTicks / 14f) * 0.65f;
            Color ghost = id == EdgeWeaponId.PhaseScythe ? EdgeArt.AccentEmerald : EdgeArt.AccentVoid;
            AddBox(drawInfo.DrawDataCache, ep.PhaseAfterimagePos, 18f, 34f, EdgeArt.InkDark * (a * 0.7f));
            AddBox(drawInfo.DrawDataCache, ep.PhaseAfterimagePos, 12f, 28f, ghost * a);
        }

        // Idle signature silhouette in hand when not actively animating a held projectile
        if (!busy)
        {
            Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
            float restAngle = id switch
            {
                EdgeWeaponId.TrenchDirk => p.direction >= 0 ? 0.35f : MathHelper.Pi - 0.35f,
                EdgeWeaponId.BreacherMaul or EdgeWeaponId.SunAnvil => p.direction >= 0 ? -0.92f : MathHelper.Pi + 0.92f,
                EdgeWeaponId.PikeHalberd or EdgeWeaponId.TempestNaginata or EdgeWeaponId.AegisLance => p.direction >= 0 ? -0.45f : MathHelper.Pi + 0.45f,
                _ => p.direction >= 0 ? -0.62f : MathHelper.Pi + 0.62f
            };
            if (p.gravDir < 0f) restAngle = -restAngle;

            Color lit = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
            bool empowered = (id == EdgeWeaponId.BreacherMaul && ep.HasKineticReady) ||
                             (id == EdgeWeaponId.SabreBuckler && ep.HasRiposteReady) ||
                             (id == EdgeWeaponId.PikeHalberd && ep.PikeMomentum >= 2) ||
                             (id == EdgeWeaponId.HookCleaver && ep.HasHookExecution) ||
                             (id == EdgeWeaponId.AegisLance && ep.HasAegisSupercharge) ||
                             (id == EdgeWeaponId.SunAnvil && ep.HasSolarCounter) ||
                             (id == EdgeWeaponId.VoidExecutioner && ep.HasVoidVerdict);

            EdgeArt.AppendWeaponToDrawCache(drawInfo.DrawDataCache, id, hand, restAngle, p.direction, lit, 1f, empowered);
        }

        // Local-only compact status pips/bars above head for deliberate readiness cues
        if (p.whoAmI == Main.myPlayer)
        {
            Vector2 cuePos = p.MountedCenter - Vector2.UnitY * (p.gravDir * 36f);
            if (id == EdgeWeaponId.PikeHalberd && ep.PikeMomentum > 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector2 pip = cuePos + new Vector2((i - 1) * 10f, 0f);
                    AddBox(drawInfo.DrawDataCache, pip, 8f, 8f, EdgeArt.InkDark);
                    AddBox(drawInfo.DrawDataCache, pip, 4f, 4f, i < ep.PikeMomentum ? EdgeArt.AccentCrimson : new Color(50, 44, 52));
                }
            }
            else if (id == EdgeWeaponId.FurnaceFlail && ep.FlailHeat >= 8f)
            {
                DrawCacheBar(drawInfo.DrawDataCache, cuePos, ep.FlailHeat / 100f, EdgeArt.AccentMagma, new Color(255, 246, 178), ep.FlailHeat >= 80f);
            }
            else if ((id == EdgeWeaponId.BreacherMaul && ep.HasKineticReady) ||
                     (id == EdgeWeaponId.SabreBuckler && ep.HasRiposteReady) ||
                     (id == EdgeWeaponId.HookCleaver && ep.HasHookExecution) ||
                     (id == EdgeWeaponId.AegisLance && ep.HasAegisSupercharge) ||
                     (id == EdgeWeaponId.SunAnvil && ep.HasSolarCounter) ||
                     (id == EdgeWeaponId.VoidExecutioner && ep.HasVoidVerdict))
            {
                Color accent = EdgeArt.WeaponAccent(id);
                float pulse = 0.72f + 0.28f * MathF.Sin(Main.GameUpdateCount * 0.25f);
                AddBox(drawInfo.DrawDataCache, cuePos, 14f, 6f, EdgeArt.InkDark);
                AddBox(drawInfo.DrawDataCache, cuePos, 6f, 14f, EdgeArt.InkDark);
                AddBox(drawInfo.DrawDataCache, cuePos, 10f, 2f, accent * pulse);
                AddBox(drawInfo.DrawDataCache, cuePos, 2f, 10f, accent * pulse);
            }
        }
    }

    private static void AddBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(w * 0.5f) * 2f), MathF.Max(2f, MathF.Round(h * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }

    private static void DrawCacheBar(List<DrawData> cache, Vector2 center, float ratio, Color fill, Color full, bool isFull)
    {
        float halfW = 16f;
        AddBox(cache, center, halfW * 2f + 4f, 8f, EdgeArt.InkDark);
        AddBox(cache, center, halfW * 2f, 4f, new Color(34, 30, 38));
        float w = MathF.Round(halfW * 2f * Math.Clamp(ratio, 0f, 1f) * 0.5f) * 2f;
        if (w >= 2f)
        {
            Vector2 fillCenter = new(center.X - halfW + w * 0.5f, center.Y);
            AddBox(cache, fillCenter, w, 4f, isFull ? full : fill);
        }
    }
}
