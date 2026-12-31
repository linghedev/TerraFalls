using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Hand-authored Primary (LMB) and Deliberate Alt (RMB) action dispatch for all 34 faction weapons.
/// Runs inside ModItem.Shoot (owner peer only); projectiles synchronize cleanly across SP & MP via ai[0..2].
/// </summary>
internal static class InsigniaActions
{
    internal static bool CanUseAlt(Player player, InsigniaSpec spec)
    {
        var st = player.GetModPlayer<InsigniaPlayer>();

        // Weapons with 0 primary mana but non-zero alt mana check mana cleanly before use
        if (spec.Mana <= 0 && spec.AltMana > 0 && !player.CheckMana(spec.AltMana, pay: false))
            return false;

        switch (spec.FactionId)
        {
            case 0: // Dark Angels Overcharge Annihilator
            case 3: // Imperial Fists Bastion Barrier
            case 7: // Salamanders Magma Eruption
            case 10: // Iron Warriors Rolling Barrage
            case 16: // Word Bearers Dark Litany
            case 18: // Black Templars Vow Banner
            case 19: // Grey Knights Purifying Aegis
            case 21: // Black Legion Rift Implosion
            case 24: // Imperial Guard Artillery Flare
            case 26: // Battle Sisters Miracle Pillar
            case 27: // Mechanists Servo-Coil Pylon
            case 28: // Titans Volcano Lance
            case 29: // Chaos Eightfold Star
            case 31: // Tomb Gauss Obelisk
                return st.AltCooldown <= 0;

            case 1: // White Scars Gale Rush
            case 4: // Blood Angels Angelic Descent
            case 8: // Raven Guard Shadowstep Blink
            case 11: // Night Lords Terror Ambush Vault
            case 12: // World Eaters Chain-Cyclone
            case 15: // Sons of Horus Speartip Decapitation
            case 17: // Alpha Legion Hydra Gambit
            case 23: // Carcharodons Abyssal Ambush
            case 32: // Orc Waaagh! Rokkit Charge
                return st.DashCooldown <= 0;

            case 2: // Space Wolves Frostfang Axe Throw (only 1 axe in flight at a time)
                return CountOwned(player, ModContent.ProjectileType<InsigniaBoltProj>(), 20) == 0;

            case 14: // Thousand Sons Aether Volley (needs at least 1 hovering khopesh blade)
                return CountOwned(player, ModContent.ProjectileType<InsigniaWingProj>(), 140) > 0;

            default:
                return true;
        }
    }

    internal static void ExecutePrimary(
        Player p, InsigniaSpec s, EntitySource_ItemUse_WithAmmo src,
        Vector2 pos, Vector2 vel, int dmg, float kb)
    {
        var st = p.GetModPlayer<InsigniaPlayer>();
        Vector2 dir = vel.SafeNormalize(Vector2.UnitX * p.direction);
        Vector2 muzzle = InsigniaTarget.SafeMuzzle(p, dir, 34f, 2f);
        int f = s.FactionId;

        int bladeType = ModContent.ProjectileType<InsigniaBladeProj>();
        int boltType = ModContent.ProjectileType<InsigniaBoltProj>();
        int beamType = ModContent.ProjectileType<InsigniaBeamProj>();
        int fieldType = ModContent.ProjectileType<InsigniaFieldProj>();
        int wingType = ModContent.ProjectileType<InsigniaWingProj>();

        switch (f)
        {
            case 0: // Dark Angels: Stabilized emerald plasma bolt (pierces 1, charges Capacitor)
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 0, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.7f, 5);
                PlayCast(s, muzzle, 0.52f);
                break;

            case 1: // White Scars: High-tempo twin curved sabre combo (+ storm arc wave after Gale Rush)
            {
                int step = st.NextCombo(3);
                int dur = ScaledMeleeDur(p, step == 2 ? 17f : 14f);
                float mult = step == 2 ? 1.24f : 1.0f;
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, mult), kb, p.whoAmI, 10 + step, dur, st.GaleBuffTicks > 0 ? 1f : 0f);
                if (st.GaleBuffTicks > 0)
                {
                    Spawn(src, muzzle, dir * 15f, boltType, Scale(dmg, 0.58f), kb * 0.6f, p.whoAmI, 10, 0f, 0f);
                }
                break;
            }

            case 2: // Space Wolves: Heavy frost-cleave (builds Hunt Howl stacks 0..3 on hit)
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 20f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 20 + step, dur, st.Stacks);
                break;
            }

            case 3: // Imperial Fists: Heavy bastion maul slam (spends Bastion charge for golden shock-cannon wave)
            {
                int step = st.NextCombo(2);
                int charge = st.ConsumeAllStacks();
                int dur = ScaledMeleeDur(p, 22f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1f + charge * 0.14f), kb * (1f + charge * 0.12f), p.whoAmI, 30 + step, dur, charge);
                if (charge > 0)
                {
                    Spawn(src, muzzle, dir * 14f, boltType, Scale(dmg, 0.62f + charge * 0.16f), kb * 1.15f, p.whoAmI, 30, charge, 0f);
                    BattleEffects.Play("Hammer", muzzle, 0.65f, 0.08f, 2);
                }
                break;
            }

            case 4: // Blood Angels: Graceful 3-hit aerial-friendly encarmine combo
            {
                int step = st.NextCombo(3);
                int dur = ScaledMeleeDur(p, step == 2 ? 19f : 15f);
                float mult = step == 2 ? 1.28f : 1.0f;
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, mult), kb, p.whoAmI, 40 + step, dur, st.RedThirstTicks > 0 ? 1f : 0f);
                break;
            }

            case 5: // Iron Hands: Precision bionic armor-shredding slug (marks Servo Focus + overclocks nearby turrets)
            {
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 50, 0f, 0f);
                OverclockNearbyFields(p, fieldType, 50, muzzle, 180f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.65f, 5);
                PlayCast(s, muzzle, 0.52f);
                break;
            }

            case 6: // Ultramarines: Disciplined twin bolt burst (stacks Tactical Lock 0..3)
            {
                for (int i = 0; i < 2; i++)
                {
                    float spread = (i == 0 ? -0.022f : 0.022f);
                    Vector2 shotVel = dir.RotatedBy(spread) * (s.ShootSpeed * (i == 1 ? 1.06f : 1f));
                    Spawn(src, muzzle + dir * (i * 8f), shotVel, boltType, Scale(dmg, 0.62f), kb * 0.7f, p.whoAmI, 60, i, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 0.75f, 5);
                PlayCast(s, muzzle, 0.50f);
                break;
            }

            case 7: // Salamanders: Molten forge anvil slam (splashes embers, shatters Magma Brand)
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 23f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 70 + step, dur, 0f);
                break;
            }

            case 8: // Raven Guard: Rapid alternating scissor-claw flurries (guaranteed crit after Shadowstep)
            {
                int step = st.NextCombo(2);
                bool backstab = st.ShadowBuffTicks > 0;
                if (backstab) st.ShadowBuffTicks = 0;
                int dur = ScaledMeleeDur(p, 11f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, backstab ? 1.48f : 1f), kb, p.whoAmI, 80 + step, dur, backstab ? 1f : 0f);
                break;
            }

            case 9: // Emperor's Children: Widening harmonic sonic ring (tags Sonic Echo)
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 90, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.65f, 5);
                PlayCast(s, muzzle, 0.52f);
                break;

            case 10: // Iron Warriors: Parabolic shrapnel siege shell (splits on impact; Brace buffs speed & dmg)
            {
                float braceMult = st.IsBraced ? 1.18f : 1f;
                Vector2 lob = dir * (s.ShootSpeed * (st.IsBraced ? 1.12f : 1f)) + new Vector2(0f, -1.6f * p.gravDir);
                Spawn(src, muzzle, lob, boltType, Scale(dmg, braceMult), kb * braceMult, p.whoAmI, 100, st.IsBraced ? 1f : 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 1.15f, 6);
                PlayCast(s, muzzle, 0.58f);
                BattleEffects.Kick(muzzle, 2.2f);
                break;
            }

            case 11: // Night Lords: Wide serrated chainglaive sweep (arcs lightning on Terror-marked foes)
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 17f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 110 + step, dur, 0f);
                break;
            }

            case 12: // World Eaters: Relentless dual chainaxe chop (builds Blood Frenzy 0..5)
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, MathF.Max(10f, 15f - st.Stacks * 0.9f));
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1f + st.Stacks * 0.05f), kb, p.whoAmI, 120 + step, dur, st.Stacks);
                break;
            }

            case 13: // Death Guard: Blight wave glob (super-infects when passing through Miasma Trench)
                Spawn(src, muzzle, dir * s.ShootSpeed + new Vector2(0f, -0.8f * p.gravDir), boltType, dmg, kb, p.whoAmI, 130, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.6f, 5);
                PlayCast(s, muzzle, 0.54f);
                break;

            case 14: // Thousand Sons: Homing kinetic star-shard + manifests up to 4 hovering phantom khopeshes
            {
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, Scale(dmg, 0.88f), kb, p.whoAmI, 140, 0f, 0f);
                int orbiting = CountOwned(p, wingType, 140);
                if (orbiting < 4)
                {
                    int idx = Spawn(src, p.MountedCenter, Vector2.Zero, wingType, Scale(dmg, 0.72f), kb * 0.8f, p.whoAmI, 140, 0f, orbiting);
                    if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                }
                st.RegisterFire(muzzle, dir, s.Accent, 0.55f, 5);
                PlayCast(s, muzzle, 0.50f);
                break;
            }

            case 15: // Sons of Horus: Brutal talon thrust & uppercut combo
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 15f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 150 + step, dur, st.VanguardBuffTicks > 0 ? 1f : 0f);
                break;
            }

            case 16: // Word Bearers: Twin spiraling dark-script sigil bolts (inflicts InsigniaHexBuff)
            {
                for (int side = -1; side <= 1; side += 2)
                    Spawn(src, muzzle, dir * s.ShootSpeed, boltType, Scale(dmg, 0.60f), kb * 0.7f, p.whoAmI, 160, side, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.65f, 5);
                PlayCast(s, muzzle, 0.52f);
                break;
            }

            case 17: // Alpha Legion: High-velocity suppressed precision sniper round (+ triggers active Holo-Decoys!)
            {
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 170, 0f, 0f);
                TriggerAlphaDecoys(p, src, fieldType, boltType, Main.MouseWorld, Scale(dmg, 0.44f), kb * 0.5f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.75f, 4);
                PlayCast(s, muzzle, 0.44f);
                break;
            }

            case 18: // Black Templars: Consecrated broadsword sweep (empowered twin cross-slash inside Vow Banner)
            {
                int step = st.NextCombo(2);
                bool inBanner = p.HasBuff(ModContent.BuffType<InsigniaVowBuff>());
                int dur = ScaledMeleeDur(p, 18f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, inBanner ? 1.12f : 1f), kb, p.whoAmI, 180 + step, dur, inBanner ? 1f : 0f);
                if (inBanner && step == 1)
                {
                    Spawn(src, muzzle, dir.RotatedBy(-0.10f) * 14f, boltType, Scale(dmg, 0.55f), kb * 0.6f, p.whoAmI, 180, 0f, 0f);
                    Spawn(src, muzzle, dir.RotatedBy(0.10f) * 14f, boltType, Scale(dmg, 0.55f), kb * 0.6f, p.whoAmI, 180, 0f, 0f);
                }
                else
                {
                    Spawn(src, muzzle, dir * 13.5f, boltType, Scale(dmg, 0.52f), kb * 0.6f, p.whoAmI, 180, 0f, 0f);
                }
                break;
            }

            case 19: // Grey Knights: Sweeping force-halberd cleave + silver-cyan psychic crescent
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 18f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 0.85f), kb, p.whoAmI, 190 + step, dur, 0f);
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, Scale(dmg, 0.82f), kb * 0.8f, p.whoAmI, 190, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.55f, 5);
                break;
            }

            case 20: // Deathwatch: Adaptive Special-Issue Ammunition (cycles 0..3 cleanly)
            {
                int mode = st.DeathwatchMode;
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 200 + mode, 0f, 0f);
                st.DeathwatchMode = (st.DeathwatchMode + 1) % 4;
                st.RegisterFire(muzzle, dir, s.Accent, 0.72f, 5);
                PlayCast(s, muzzle, 0.50f);
                break;
            }

            case 21: // Black Legion: Warp-rending greatsword cleave (spends Rift charge for Rift Wave)
            {
                int step = st.NextCombo(2);
                int riftCharge = st.ConsumeAllStacks();
                int dur = ScaledMeleeDur(p, 17f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1f + riftCharge * 0.10f), kb, p.whoAmI, 210 + step, dur, riftCharge);
                if (riftCharge > 0)
                    Spawn(src, muzzle, dir * 15f, boltType, Scale(dmg, 0.78f), kb * 0.85f, p.whoAmI, 210, riftCharge, 0f);
                break;
            }

            case 22: // Blood Ravens: Homing psychic scry bolt (applies Foreseen mark)
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 220, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.55f, 5);
                PlayCast(s, muzzle, 0.50f);
                break;

            case 23: // Carcharodons: Lunging serrated shark jaw-saw cleave
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 17f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 230 + step, dur, st.StealthTicks > 0 ? 1f : 0f);
                break;
            }

            case 24: // Imperial Guard: Heavy rhythmic autocannon fire
            {
                Vector2 jitterDir = dir.RotatedBy(Main.rand.NextFloat(-0.025f, 0.025f));
                Spawn(src, muzzle, jitterDir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 240, 0f, 0f);
                st.RegisterFire(muzzle, jitterDir, s.Accent, 0.95f, 5);
                GunEffects.Recoil(p, muzzle, jitterDir * 8f, s.PrimaryDust, 2.0f, shell: true);
                PlayCast(s, muzzle, 0.55f);
                break;
            }

            case 25: // Golden Guardians: Blindingly fast golden polearm precision flurry (Kata boosts wave!)
            {
                int step = st.NextCombo(3);
                bool kata = st.KataBuffTicks > 0;
                int dur = ScaledMeleeDur(p, step == 1 ? 12f : 14f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, kata ? 1.15f : 1f), kb, p.whoAmI, 250 + step, dur, kata ? 1f : 0f);
                if (kata && step == 2)
                    Spawn(src, muzzle, dir * 16.5f, boltType, Scale(dmg, 0.70f), kb * 0.8f, p.whoAmI, 251, 0f, 0f);
                break;
            }

            case 26: // Battle Sisters: Controllable stream of sanctified cleansing fire (charges Faith 0..4)
            {
                Vector2 flameVel = dir.RotatedBy(Main.rand.NextFloat(-0.09f, 0.09f)) * s.ShootSpeed;
                Spawn(src, muzzle, flameVel, boltType, dmg, kb, p.whoAmI, 260, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.35f, 4);
                PlayCast(s, muzzle, 0.36f);
                break;
            }

            case 27: // Mechanists: Galvanic hyper-velocity arc-slug (chains lightning & triggers Servo-Coil Pylon)
            {
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 270, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 0.72f, 5);
                PlayCast(s, muzzle, 0.54f);
                break;
            }

            case 28: // Titans: Sunfury superheated thermal shell (explosive armor-cracking blast)
            {
                Spawn(src, muzzle, dir * s.ShootSpeed, boltType, dmg, kb, p.whoAmI, 280, 0f, 0f);
                st.RegisterFire(muzzle, dir, s.Accent, 1.35f, 6);
                PlayCast(s, muzzle, 0.64f);
                BattleEffects.Kick(muzzle, 3.2f);
                break;
            }

            case 29: // Chaos: Four-Aspect Daemon-Reaver cleave (cycles Blood/Plague/Change/Excess)
            {
                int step = st.NextCombo(2);
                int aspect = st.ChaosAspect;
                st.ChaosAspect = (st.ChaosAspect + 1) % 4;
                int dur = ScaledMeleeDur(p, 17f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 290 + step, dur, aspect);
                Spawn(src, muzzle, dir * 13.5f, boltType, Scale(dmg, 0.45f), kb * 0.5f, p.whoAmI, 290 + aspect, 0f, 0f);
                break;
            }

            case 30: // Hive: Long bio-whip snap tagging Synapse Prey + acid barb spray
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 18f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 300 + step, dur, 0f);
                Spawn(src, muzzle, dir * 14f, boltType, Scale(dmg, 0.42f), kb * 0.4f, p.whoAmI, 300, 0f, 0f);
                break;
            }

            case 31: // Tomb: Hyperphase warscythe cleave (+ triggers cross-cutting Gauss Tether Beam if Obelisk active!)
            {
                int step = st.NextCombo(2);
                int dur = ScaledMeleeDur(p, 18f);
                Spawn(src, p.MountedCenter, dir, bladeType, dmg, kb, p.whoAmI, 310 + step, dur, 0f);
                TriggerNecronObelisk(p, src, fieldType, beamType, Scale(dmg, 0.72f), kb * 0.5f);
                break;
            }

            case 32: // Orc Scrap: Roaring high-spread scrap-slug & occasional bouncing scrap-nut!
            {
                int pellets = 2;
                for (int i = 0; i < pellets; i++)
                {
                    float spread = Main.rand.NextFloat(-0.15f, 0.15f);
                    Spawn(src, muzzle, dir.RotatedBy(spread) * (s.ShootSpeed * Main.rand.NextFloat(0.90f, 1.12f)),
                        boltType, Scale(dmg, 0.68f), kb * 0.75f, p.whoAmI, 320, 0f, 0f);
                }
                if (Main.rand.NextBool(3))
                {
                    Spawn(src, muzzle, dir.RotatedBy(Main.rand.NextFloat(-0.18f, 0.18f)) * (s.ShootSpeed * 0.85f),
                        boltType, Scale(dmg, 0.78f), kb, p.whoAmI, 321, 3f, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.05f, 5);
                PlayCast(s, muzzle, 0.54f);
                break;
            }

            case 33: // Blue Suits & Drones: Crisp twin azure pulse-bolts applying Markerlight
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector2 perp = new(-dir.Y, dir.X);
                    Vector2 offset = perp * ((i == 0 ? -1f : 1f) * 5f);
                    Spawn(src, muzzle + offset, dir * s.ShootSpeed, boltType, Scale(dmg, 0.58f), kb * 0.65f, p.whoAmI, 330, 0f, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 0.52f, 4);
                PlayCast(s, muzzle, 0.48f);
                break;
            }
        }
    }

    internal static void ExecuteAlt(
        Player p, InsigniaSpec s, EntitySource_ItemUse_WithAmmo src,
        Vector2 pos, Vector2 vel, int dmg, float kb)
    {
        var st = p.GetModPlayer<InsigniaPlayer>();
        Vector2 dir = vel.SafeNormalize(Vector2.UnitX * p.direction);
        Vector2 muzzle = InsigniaTarget.SafeMuzzle(p, dir, 34f, 2f);
        Vector2 cursor = Main.MouseWorld;
        int f = s.FactionId;

        if (s.Mana <= 0 && s.AltMana > 0)
            p.CheckMana(s.AltMana, pay: true);

        int bladeType = ModContent.ProjectileType<InsigniaBladeProj>();
        int boltType = ModContent.ProjectileType<InsigniaBoltProj>();
        int beamType = ModContent.ProjectileType<InsigniaBeamProj>();
        int fieldType = ModContent.ProjectileType<InsigniaFieldProj>();
        int wingType = ModContent.ProjectileType<InsigniaWingProj>();

        switch (f)
        {
            case 0: // Dark Angels: Overcharge Annihilator Plasma Lance + 2 delayed unstable plasma orbs
            {
                int caps = st.ConsumeAllStacks();
                st.AltCooldown = 135;
                Vector2 end = Targeting.End(muzzle, dir, 720f);
                float len = MathF.Max(24f, muzzle.Distance(end));
                Spawn(src, muzzle, dir, beamType, Scale(dmg, 1.42f + caps * 0.16f), kb * 1.4f, p.whoAmI, 0, len, caps);
                for (int i = 1; i <= 2; i++)
                {
                    Vector2 orbPos = Vector2.Lerp(muzzle, end, i * 0.36f);
                    Spawn(src, orbPos, Vector2.Zero, boltType, Scale(dmg, 0.72f + caps * 0.08f), kb, p.whoAmI, 1, 24f + i * 8f, caps);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.3f, 7);
                PlayAlt(s, muzzle, 0.65f);
                BattleEffects.Kick(muzzle, 3.2f);
                break;
            }

            case 1: // White Scars: Gale Rush dash + 3 trailing lightning pillars
            {
                st.DashCooldown = 120;
                st.GaleBuffTicks = 150;
                p.velocity = dir * 15.5f + new Vector2(0f, -2.5f * p.gravDir);
                p.fallStart = (int)(p.position.Y / 16f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1.18f), kb * 1.2f, p.whoAmI, 13, 16f, 1f);
                for (int i = 0; i < 3; i++)
                {
                    Vector2 pillarAt = p.Center + dir * (i * 68f);
                    Spawn(src, pillarAt, Vector2.Zero, fieldType, Scale(dmg, 0.62f), kb * 0.7f, p.whoAmI, 10, 68f, i * 5f);
                }
                PlayAlt(s, p.Center, 0.62f);
                BattleEffects.Kick(p.Center, 2.5f);
                break;
            }

            case 2: // Space Wolves: Hurl Frostfang Axe + release 1..3 bounding spectral frost-wolves!
            {
                int stacks = st.ConsumeAllStacks();
                int wolves = Math.Clamp(1 + stacks, 1, 3);
                Spawn(src, muzzle, dir * 18f, boltType, Scale(dmg, 1.08f), kb * 1.1f, p.whoAmI, 20, wolves, 0f);
                for (int i = 0; i < wolves; i++)
                {
                    float ang = (i - (wolves - 1) * 0.5f) * 0.22f;
                    Vector2 wolfVel = dir.RotatedBy(ang) * 11.5f + new Vector2(0f, -3.5f);
                    Spawn(src, p.MountedCenter, wolfVel, wingType, Scale(dmg, 0.68f), kb * 0.65f, p.whoAmI, 20, 0f, i);
                }
                PlayAlt(s, muzzle, 0.62f);
                break;
            }

            case 3: // Imperial Fists: Raise directional golden Bastion Barrier (intercepts hostile projectiles)
            {
                st.AltCooldown = 165;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 30, 1);
                Vector2 wallPos = p.MountedCenter + dir * 56f;
                int idx = Spawn(src, wallPos, dir, fieldType, Scale(dmg, 0.55f), kb * 1.3f, p.whoAmI, 30, 210f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, wallPos, 0.62f);
                break;
            }

            case 4: // Blood Angels: Winged vault + meteor dive-slam toward cursor
            {
                st.DashCooldown = 135;
                st.RedThirstTicks = 180;
                Vector2 diveDir = (cursor - p.Center).SafeNormalize(dir);
                p.velocity = diveDir * 14.5f + new Vector2(0f, -4.5f * p.gravDir);
                p.fallStart = (int)(p.position.Y / 16f);
                Spawn(src, p.MountedCenter, diveDir, bladeType, Scale(dmg, 1.48f), kb * 1.45f, p.whoAmI, 43, 20f, 1f);
                PlayAlt(s, p.Center, 0.64f);
                BattleEffects.Kick(p.Center, 3.0f);
                break;
            }

            case 5: // Iron Hands: Deploy hovering Gorgon Servo-Turret (max 2, respects turret cap min 2)
            {
                int cap = Math.Clamp(Math.Max(2, p.maxTurrets), 2, 3);
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 50, cap);
                Vector2 spot = ClampSpot(p.Center, cursor, 320f);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.72f), kb * 0.5f, p.whoAmI, 50, 600f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.56f);
                break;
            }

            case 6: // Ultramarines: Triangulated 3-shell underbarrel tactical crossfire
            {
                Vector2 targetPt = ClampSpot(p.Center, cursor, 620f);
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 aim = (targetPt - muzzle).SafeNormalize(dir).RotatedBy(i * 0.18f);
                    Spawn(src, muzzle, aim * 15.5f, boltType, Scale(dmg, 0.78f), kb * 1.1f, p.whoAmI, 61, i, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.0f, 6);
                PlayAlt(s, muzzle, 0.56f);
                break;
            }

            case 7: // Salamanders: Erupt 4 cascading volcanic magma geysers forward along terrain
            {
                st.AltCooldown = 150;
                int face = dir.X < 0f ? -1 : 1;
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 0.90f), kb, p.whoAmI, 73, 18f, 0f);
                for (int i = 1; i <= 4; i++)
                {
                    Vector2 geyserPos = FindGroundBelow(p.Center + new Vector2(face * i * 78f, -48f), 260f);
                    Spawn(src, geyserPos, Vector2.Zero, fieldType, Scale(dmg, 0.76f), kb * 0.8f, p.whoAmI, 70, 95f, i * 6f);
                }
                PlayAlt(s, p.Center, 0.64f);
                BattleEffects.Kick(p.Center, 2.8f);
                break;
            }

            case 8: // Raven Guard: Shadowstep phase-blink leaving a violet claw-slash corridor
            {
                st.DashCooldown = 110;
                Vector2 oldCenter = p.Center;
                if (InsigniaTarget.TrySafeBlinkPoint(p, cursor, 260f, out Vector2 landing))
                {
                    p.Teleport(landing, TeleportationStyleID.RodOfDiscord);
                    p.velocity *= 0.25f;
                    p.fallStart = (int)(p.position.Y / 16f);
                }
                st.ShadowBuffTicks = 120;
                Vector2 corridorDir = (p.Center - oldCenter).SafeNormalize(dir);
                Spawn(src, Vector2.Lerp(oldCenter, p.Center, 0.5f), corridorDir, bladeType, Scale(dmg, 1.25f), kb, p.whoAmI, 83, 14f, 1f);
                PlayAlt(s, p.Center, 0.58f);
                break;
            }

            case 9: // Emperor's Children: 3-wave Cacophony Crescendo dissonant fan
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 fanVel = dir.RotatedBy(i * 0.16f) * (s.ShootSpeed * (1.05f + Math.Abs(i) * 0.06f));
                    Spawn(src, muzzle, fanVel, boltType, Scale(dmg, 0.76f), kb * 1.15f, p.whoAmI, 91, i + 1, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.0f, 6);
                PlayAlt(s, muzzle, 0.62f);
                break;
            }

            case 10: // Iron Warriors: Rolling 4-shell parabolic creeping artillery curtain
            {
                st.AltCooldown = 165;
                float braceMult = st.IsBraced ? 1.18f : 1f;
                for (int i = 0; i < 4; i++)
                {
                    float speed = 10.5f + i * 2.4f;
                    Vector2 arc = dir.RotatedBy(-0.14f * p.direction + i * 0.03f * p.direction) * speed + new Vector2(0f, -3.2f * p.gravDir);
                    Spawn(src, muzzle, arc, boltType, Scale(dmg, 0.72f * braceMult), kb * 1.1f, p.whoAmI, 102, i * 4f, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.3f, 7);
                PlayAlt(s, muzzle, 0.64f);
                BattleEffects.Kick(muzzle, 3.0f);
                break;
            }

            case 11: // Night Lords: Terror shriek cone (marks & weakens) + evasive vault
            {
                st.DashCooldown = 115;
                p.velocity = -dir * 10.5f + new Vector2(0f, -4.5f * p.gravDir);
                for (int i = -1; i <= 1; i++)
                    Spawn(src, muzzle, dir.RotatedBy(i * 0.22f) * 14f, boltType, Scale(dmg, 0.70f), kb * 1.1f, p.whoAmI, 110, 0f, 0f);
                PlayAlt(s, p.Center, 0.60f);
                break;
            }

            case 12: // World Eaters: Chain-Cyclone forward spinning saw-cleave dash spending Frenzy stacks
            {
                int frenzy = st.ConsumeAllStacks();
                st.DashCooldown = 115;
                p.velocity = dir * (12.5f + frenzy * 0.8f) + new Vector2(0f, -2f * p.gravDir);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1.25f + frenzy * 0.14f), kb * 1.3f, p.whoAmI, 123, 20f, frenzy);
                int arcs = 1 + frenzy / 2;
                for (int i = 0; i < arcs; i++)
                {
                    float spread = (i - (arcs - 1) * 0.5f) * 0.22f;
                    Spawn(src, muzzle, dir.RotatedBy(spread) * 14f, boltType, Scale(dmg, 0.55f), kb * 0.7f, p.whoAmI, 120, 0f, 0f);
                }
                PlayAlt(s, p.Center, 0.64f);
                BattleEffects.Kick(p.Center, 2.6f);
                break;
            }

            case 13: // Death Guard: Deploy lingering Miasma Trench cloud (max 2, buffs owner inside)
            {
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 130, 2);
                Vector2 spot = ClampSpot(p.Center, cursor, 360f);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.48f), 1.5f, p.whoAmI, 130, 420f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.56f);
                break;
            }

            case 14: // Thousand Sons: Launch all hovering Phantom Khopesh blades at cursor!
            {
                int launched = 0;
                foreach (Projectile pr in Main.ActiveProjectiles)
                {
                    if (pr.owner != p.whoAmI || pr.type != wingType || (int)pr.ai[0] != 140 || pr.ai[1] != 0f)
                        continue;
                    pr.ai[1] = 1f; // Launched!
                    Vector2 aim = (cursor - pr.Center).SafeNormalize(dir);
                    pr.velocity = aim * 20f;
                    pr.timeLeft = 95;
                    pr.netUpdate = true;
                    launched++;
                }
                if (launched >= 4)
                    BattleEffects.Play("Overload", p.Center, 0.55f, 0.22f, 2);
                PlayAlt(s, p.Center, 0.58f);
                break;
            }

            case 15: // Sons of Horus: Speartip Decapitation piercing vanguard lunge (+ execute vs <40% HP)
            {
                st.DashCooldown = 135;
                st.VanguardBuffTicks = 180;
                p.velocity = dir * 16.5f + new Vector2(0f, -2f * p.gravDir);
                p.fallStart = (int)(p.position.Y / 16f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1.55f), kb * 1.4f, p.whoAmI, 153, 18f, 1f);
                PlayAlt(s, p.Center, 0.66f);
                BattleEffects.Kick(p.Center, 3.0f);
                break;
            }

            case 16: // Word Bearers: Etch Dark Litany ritual circle at cursor (max 1, detonates Hexed foes)
            {
                st.AltCooldown = 180;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 160, 1);
                Vector2 spot = ClampSpot(p.Center, cursor, 460f);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.68f), kb * 0.8f, p.whoAmI, 160, 210f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.60f);
                break;
            }

            case 17: // Alpha Legion: Sidestep blink leaving a Holo-Sniper Decoy (max 2)
            {
                st.DashCooldown = 100;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 170, 2);
                Vector2 decoyPos = p.Center;
                int idx = Spawn(src, decoyPos, Vector2.Zero, fieldType, Scale(dmg, 0.44f), kb * 0.5f, p.whoAmI, 170, 330f, p.direction);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                p.velocity = -dir * 9.5f + new Vector2(0f, -3.5f * p.gravDir);
                PlayAlt(s, decoyPos, 0.54f);
                break;
            }

            case 18: // Black Templars: Plant Indomitable Crusade Banner at feet (max 1, 8s aura + smite pulses)
            {
                st.AltCooldown = 210;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 180, 1);
                Vector2 ground = FindGroundBelow(p.Center, 160f);
                int idx = Spawn(src, ground, Vector2.Zero, fieldType, Scale(dmg, 0.72f), kb, p.whoAmI, 180, 480f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, ground, 0.64f);
                BattleEffects.Kick(ground, 2.2f);
                break;
            }

            case 19: // Grey Knights: Purifying Aegis double concentric Sanctic Nova + debuff cleanse
            {
                st.AltCooldown = 195;
                CleanseCommonDebuffs(p);
                Spawn(src, p.Center, Vector2.Zero, boltType, Scale(dmg, 1.15f), kb * 1.45f, p.whoAmI, 191, 0f, 0f);
                Spawn(src, p.Center, Vector2.Zero, boltType, Scale(dmg, 0.90f), kb * 1.2f, p.whoAmI, 191, 10f, 1f);
                PlayAlt(s, p.Center, 0.65f);
                BattleEffects.Kick(p.Center, 2.8f);
                break;
            }

            case 20: // Deathwatch: Lock current ammo & fire high-precision 3-round Kill-Team salvo!
            {
                int lockedMode = st.DeathwatchMode;
                for (int i = 0; i < 3; i++)
                {
                    float spread = (i - 1) * 0.045f;
                    Vector2 v = dir.RotatedBy(spread) * (s.ShootSpeed * (1.06f + i * 0.04f));
                    Spawn(src, muzzle + dir * (i * 6f), v, boltType, Scale(dmg, 0.66f), kb * 0.8f, p.whoAmI, 200 + lockedMode, 1f, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 1.05f, 6);
                PlayAlt(s, muzzle, 0.58f);
                break;
            }

            case 21: // Black Legion: Open diagonal Warp Tear that pulls non-bosses then implodes!
            {
                st.AltCooldown = 165;
                Vector2 tearPos = ClampSpot(p.Center, cursor, 340f);
                Spawn(src, tearPos, dir, fieldType, Scale(dmg, 1.35f), kb * 1.4f, p.whoAmI, 210, 72f, 0f);
                st.AddStack(2, 3, 300);
                PlayAlt(s, tearPos, 0.66f);
                BattleEffects.Kick(tearPos, 2.8f);
                break;
            }

            case 22: // Blood Ravens: Call 3 staggered precision amber Relic Beams onto Foreseen target / cursor
            {
                Vector2 focus = ResolveForeseenOrCursor(p.Center, cursor, 660f);
                for (int i = 0; i < 3; i++)
                {
                    float offsetX = (i - 1) * 54f;
                    Vector2 sky = focus + new Vector2(offsetX * 1.4f, -440f);
                    Vector2 beamDir = (focus - sky).SafeNormalize(Vector2.UnitY);
                    Spawn(src, sky, beamDir, beamType, Scale(dmg, 0.72f), kb * 0.8f, p.whoAmI, 220, 560f, i * 6f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 0.85f, 6);
                PlayAlt(s, focus, 0.60f);
                break;
            }

            case 23: // Carcharodons: Abyssal Ambush void-mist lunge + snapping spectral shark-jaws execute!
            {
                st.DashCooldown = 125;
                st.StealthTicks = 70;
                p.velocity = dir * 15f + new Vector2(0f, -2f * p.gravDir);
                p.fallStart = (int)(p.position.Y / 16f);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1.45f), kb * 1.25f, p.whoAmI, 233, 18f, 1f);
                PlayAlt(s, p.Center, 0.62f);
                break;
            }

            case 24: // Imperial Guard: Fire green-gold Artillery Flare calling 3 Basilisk shells!
            {
                st.AltCooldown = 210;
                Vector2 spot = FindGroundBelow(ClampSpot(p.Center, cursor, 560f), 260f);
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 240, 1);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 1.55f), kb * 1.5f, p.whoAmI, 240, 120f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.62f);
                break;
            }

            case 25: // Golden Guardians: Instant master-crafted Auramite Bolter 3-round salvo + Aegis Kata
            {
                st.KataBuffTicks = 150;
                for (int i = 0; i < 3; i++)
                {
                    float spread = (i - 1) * 0.04f;
                    Spawn(src, muzzle + dir * (i * 5f), dir.RotatedBy(spread) * s.ShootSpeed,
                        boltType, Scale(dmg, 0.56f), kb * 0.6f, p.whoAmI, 250, 0f, 0f);
                }
                st.RegisterFire(muzzle, dir, s.Accent, 0.85f, 5);
                PlayAlt(s, muzzle, 0.58f);
                break;
            }

            case 26: // Battle Sisters: Act of Faith Miracle Flame Pillar + safe capped heal
            {
                st.AltCooldown = 180;
                int faith = st.ConsumeAllStacks();
                Vector2 spot = FindGroundBelow(ClampSpot(p.Center, cursor, 480f), 240f);
                Spawn(src, spot, -Vector2.UnitY, beamType, Scale(dmg, 1.45f + faith * 0.18f), kb * 1.2f, p.whoAmI, 260, 320f, faith);
                if (faith >= 3)
                    Spawn(src, spot, Vector2.Zero, boltType, Scale(dmg, 1.1f), kb, p.whoAmI, 261, 0f, 0f);
                if (st.HealCooldown <= 0 && p.statLife < p.statLifeMax2)
                {
                    st.HealCooldown = 360;
                    if (p.whoAmI == Main.myPlayer)
                        p.Heal(Math.Min(12 + faith * 2, p.statLifeMax2 - p.statLife));
                }
                PlayAlt(s, spot, 0.64f);
                break;
            }

            case 27: // Mechanists: Deploy floating Brass Servo-Coil Pylon (max 1, 7s)
            {
                st.AltCooldown = 150;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 270, 1);
                Vector2 spot = ClampSpot(p.Center, cursor, 400f);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.82f), kb * 0.7f, p.whoAmI, 270, 420f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.58f);
                break;
            }

            case 28: // Titans: Charged Volcano Lance (0.55s seismic warning laser -> colossal crimson-white beam!)
            {
                st.AltCooldown = 210;
                Vector2 end = Targeting.End(muzzle, dir, 900f);
                float len = MathF.Max(32f, muzzle.Distance(end));
                Spawn(src, muzzle, dir, beamType, Scale(dmg, 2.05f), kb * 1.6f, p.whoAmI, 280, len, 32f);
                st.RegisterFire(muzzle, dir, s.Accent, 1.45f, 8);
                PlayAlt(s, muzzle, 0.70f);
                BattleEffects.Kick(muzzle, 4.0f);
                break;
            }

            case 29: // Chaos: Eightfold Daemon Star shock-field erupting alternating 4-aspect bolts
            {
                st.AltCooldown = 180;
                Vector2 spot = ClampSpot(p.Center, cursor, 420f);
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 290, 1);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.78f), kb * 0.8f, p.whoAmI, 290, 132f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.64f);
                break;
            }

            case 30: // Hive: Launch 2 swift bio-seeker Ripper Spores (max 4 active)
            {
                for (int i = 0; i < 2; i++)
                {
                    InsigniaTarget.EnforceOwnedCap(p, wingType, 300, 4);
                    Vector2 launch = dir.RotatedBy((i == 0 ? -0.22f : 0.22f)) * 12f;
                    int idx = Spawn(src, muzzle, launch, wingType, Scale(dmg, 0.68f), kb * 0.5f, p.whoAmI, 300, 0f, i);
                    if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                }
                PlayAlt(s, muzzle, 0.56f);
                break;
            }

            case 31: // Tomb: Drop hovering emerald Gauss Tether Obelisk (max 1, 6s)
            {
                st.AltCooldown = 140;
                InsigniaTarget.EnforceOwnedCap(p, fieldType, 310, 1);
                Vector2 spot = ClampSpot(p.Center, cursor, 420f);
                int idx = Spawn(src, spot, Vector2.Zero, fieldType, Scale(dmg, 0.78f), kb * 0.6f, p.whoAmI, 310, 360f, 0f);
                if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                PlayAlt(s, spot, 0.60f);
                break;
            }

            case 32: // Orc Scrap: Waaagh! Rokkit Charge (boost lunge + giant choppa bayonet + wild scrap-rokkit!)
            {
                st.DashCooldown = 120;
                p.velocity = dir * 13.5f + new Vector2(0f, -2.5f * p.gravDir);
                Spawn(src, p.MountedCenter, dir, bladeType, Scale(dmg, 1.55f), kb * 1.45f, p.whoAmI, 323, 18f, 1f);
                Spawn(src, muzzle, dir * 13f, boltType, Scale(dmg, 1.35f), kb * 1.3f, p.whoAmI, 322, 0f, 0f);
                PlayAlt(s, p.Center, 0.66f);
                BattleEffects.Kick(p.Center, 3.0f);
                break;
            }

            case 33: // Blue Suits & Drones: Deploy orbiting Disc Drones (up to 2) OR fire Synchronized Rail-Beam!
            {
                int droneCount = CountOwned(p, wingType, 330);
                if (droneCount < 2)
                {
                    int idx = Spawn(src, p.MountedCenter + new Vector2(0f, -28f), Vector2.Zero,
                        wingType, Scale(dmg, 0.52f), kb * 0.4f, p.whoAmI, 330, 0f, droneCount);
                    if (idx >= 0) Main.projectile[idx].localAI[0] = ++st.Serial;
                    PlayAlt(s, p.Center, 0.54f);
                }
                else
                {
                    // Synchronized Rail-Beam from player AND both orbiting Disc Drones into Markerlight / cursor!
                    Vector2 focus = ResolveMarkerlightOrCursor(p.Center, cursor, 760f);
                    Vector2 pDir = (focus - muzzle).SafeNormalize(dir);
                    float pLen = MathF.Max(24f, muzzle.Distance(Targeting.End(muzzle, pDir, 800f)));
                    Spawn(src, muzzle, pDir, beamType, Scale(dmg, 1.15f), kb * 1.2f, p.whoAmI, 330, pLen, 0f);

                    foreach (Projectile dr in Main.ActiveProjectiles)
                    {
                        if (dr.owner != p.whoAmI || dr.type != wingType || (int)dr.ai[0] != 330)
                            continue;
                        Vector2 dDir = (focus - dr.Center).SafeNormalize(pDir);
                        float dLen = MathF.Max(24f, dr.Center.Distance(Targeting.End(dr.Center, dDir, 760f)));
                        Spawn(src, dr.Center, dDir, beamType, Scale(dmg, 0.55f), kb * 0.6f, p.whoAmI, 330, dLen, 3f);
                    }
                    st.RegisterFire(muzzle, pDir, s.Accent, 1.1f, 6);
                    PlayAlt(s, muzzle, 0.64f);
                    BattleEffects.Kick(muzzle, 2.6f);
                }
                break;
            }
        }
    }

    private static int Spawn(IEntitySource src, Vector2 pos, Vector2 vel, int type, int dmg, float kb, int owner, float ai0, float ai1, float ai2) =>
        Projectile.NewProjectile(src, pos, vel, type, Math.Max(1, dmg), kb, owner, ai0, ai1, ai2);

    private static int Scale(int dmg, float mult) => Math.Max(1, (int)MathF.Round(dmg * mult));

    private static int ScaledMeleeDur(Player p, float baseDur)
    {
        float speed = Math.Max(0.55f, p.GetTotalAttackSpeed(DamageClass.Melee));
        return Math.Clamp((int)MathF.Round(baseDur / speed), 9, 28);
    }

    private static void PlayCast(InsigniaSpec s, Vector2 at, float vol) =>
        BattleEffects.Play(s.CastSound, at, vol, s.Pitch, 3);

    private static void PlayAlt(InsigniaSpec s, Vector2 at, float vol) =>
        BattleEffects.Play(s.AltSound, at, vol, s.Pitch, 3);

    private static int CountOwned(Player p, int type, int ai0Key)
    {
        int c = 0;
        foreach (Projectile pr in Main.ActiveProjectiles)
        {
            if (pr.owner == p.whoAmI && pr.type == type && (int)pr.ai[0] == ai0Key)
                c++;
        }
        return c;
    }

    private static Vector2 ClampSpot(Vector2 origin, Vector2 raw, float maxDist)
    {
        if (!float.IsFinite(raw.X) || !float.IsFinite(raw.Y)) return origin;
        Vector2 d = raw - origin;
        float len = d.Length();
        if (len <= maxDist || len < 1f) return raw;
        return origin + d / len * maxDist;
    }

    private static Vector2 FindGroundBelow(Vector2 start, float maxDrop)
    {
        for (float y = 0f; y <= maxDrop; y += 12f)
        {
            Vector2 probe = start + new Vector2(0f, y);
            if (Collision.SolidCollision(probe - new Vector2(6f, 2f), 12, 8))
                return probe - new Vector2(0f, 6f);
        }
        return start;
    }

    private static void OverclockNearbyFields(Player p, int fieldType, int key, Vector2 near, float radius)
    {
        float rSq = radius * radius;
        foreach (Projectile pr in Main.ActiveProjectiles)
        {
            if (pr.owner == p.whoAmI && pr.type == fieldType && (int)pr.ai[0] == key && pr.Center.DistanceSQ(near) <= rSq)
            {
                pr.ai[2] = 150f; // 2.5s overclock fire rate
                pr.netUpdate = true;
            }
        }
    }

    private static void TriggerAlphaDecoys(Player p, IEntitySource src, int fieldType, int boltType, Vector2 cursor, int dmg, float kb)
    {
        foreach (Projectile pr in Main.ActiveProjectiles)
        {
            if (pr.owner != p.whoAmI || pr.type != fieldType || (int)pr.ai[0] != 170) continue;
            Vector2 d = (cursor - pr.Center).SafeNormalize(Vector2.UnitX * p.direction);
            Spawn(src, pr.Center + d * 14f, d * 21f, boltType, dmg, kb, p.whoAmI, 171, 0f, 0f);
            pr.localAI[1] = 10f; // Decoy muzzle flash
        }
    }

    private static void TriggerNecronObelisk(Player p, IEntitySource src, int fieldType, int beamType, int dmg, float kb)
    {
        foreach (Projectile pr in Main.ActiveProjectiles)
        {
            if (pr.owner != p.whoAmI || pr.type != fieldType || (int)pr.ai[0] != 310) continue;
            Vector2 delta = p.MountedCenter - pr.Center;
            float dist = delta.Length();
            if (dist < 24f || dist > 780f) continue;
            Vector2 d = delta / dist;
            Spawn(src, pr.Center, d, beamType, dmg, kb, p.whoAmI, 310, dist, 0f);
            BattleEffects.Play("Gauss", pr.Center, 0.50f, 0.14f, 2);
        }
    }

    private static Vector2 ResolveForeseenOrCursor(Vector2 origin, Vector2 cursor, float range)
    {
        int best = InsigniaTarget.FindNearest(cursor, 280f, requireLoS: false,
            scoreBias: n => n.GetGlobalNPC<InsigniaGlobalNpc>().ForeseenTicks > 0 ? 0.15f : 1.0f);
        if (best >= 0 && Main.npc[best].Center.Distance(origin) <= range)
            return Main.npc[best].Center;
        return ClampSpot(origin, cursor, range);
    }

    private static Vector2 ResolveMarkerlightOrCursor(Vector2 origin, Vector2 cursor, float range)
    {
        int best = InsigniaTarget.FindNearest(cursor, 320f, requireLoS: true,
            scoreBias: n => n.GetGlobalNPC<InsigniaGlobalNpc>().MarkerlightTicks > 0 ? 0.12f : 1.0f);
        if (best >= 0 && Main.npc[best].Center.Distance(origin) <= range)
            return Main.npc[best].Center;
        return ClampSpot(origin, cursor, range);
    }

    private static void CleanseCommonDebuffs(Player p)
    {
        ReadOnlySpan<int> debuffs = [
            BuffID.Poisoned, BuffID.OnFire, BuffID.OnFire3, BuffID.CursedInferno,
            BuffID.Slow, BuffID.Weak, BuffID.Darkness, BuffID.Silenced, BuffID.Bleeding
        ];
        foreach (int b in debuffs)
            p.ClearBuff(b);
    }
}
