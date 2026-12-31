using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Lore-consistent, server-authoritative classification of the 94 Ascension SealWeapons (00..93),
/// Veterans weapon upgrades, Trophy arms, and Ascension NPCs/debuffs for the 24 Legion Oaths.
/// Keeps every weapon family bounded strictly to matching lore/mechanics so unrelated oaths can
/// never be bypassed and hostile/trap/test projectiles can never spoof player credit.
/// </summary>
internal static class ArmoryOaths
{
    private static int SafeInt(float value)
    {
        if (!float.IsFinite(value) || value < int.MinValue + 1 || value > int.MaxValue - 1)
            return -1;
        return (int)value;
    }

    internal static bool IsValidFriendlyPlayerProjectile(Projectile p)
        => p != null && p.friendly && !p.hostile && !p.trap;

    private static bool TryGetInsigniaFaction(int subKind, out int factionId)
    {
        if (subKind < 0)
        {
            factionId = -1;
            return false;
        }
        factionId = subKind / 10;
        return (uint)factionId < (uint)InsigniaCatalog.Count;
    }

    // Loyalist Imperial melee signatures only (excludes Traitor Legions 11/12/15/21, Chaos 29,
    // Xenos 30/31/32/33, and non-melee Loyalist signatures such as Grey Knights Magic halberd 19).
    private static bool IsLoyalistMeleeInsigniaFaction(int factionId)
        => factionId is 1 or 2 or 3 or 4 or 7 or 8 or 18 or 23 or 25;

    // Imperial-forged Edge melee weapons (34..40, 42..44). Explicitly excludes Xenos/Necrodermis
    // Phase-Scythe Reaver (41) and Void/Warp endgame Void-Crowned Executioner (45), mirroring
    // the legacy exclusion of Chainaxe and StormLance from Black Templars Imperial Melee.
    private static bool IsImperialEdgeWeaponId(int weaponId)
        => weaponId is 34 or 35 or 36 or 37 or 38 or 39 or 40 or 42 or 43 or 44;

    // --- Projectile SubKind Extraction (Synced ai[0] for Multiplexed Projectiles) ---

    internal static int GetProjectileSubKind(Projectile p)
    {
        if (p == null)
            return -1;

        int type = p.type;
        if (type == ModContent.ProjectileType<InsigniaBladeProj>()
            || type == ModContent.ProjectileType<InsigniaBoltProj>()
            || type == ModContent.ProjectileType<InsigniaBeamProj>()
            || type == ModContent.ProjectileType<InsigniaFieldProj>()
            || type == ModContent.ProjectileType<InsigniaWingProj>()
            || type == ModContent.ProjectileType<EdgeSwingProj>()
            || type == ModContent.ProjectileType<EdgeChargeProj>()
            || type == ModContent.ProjectileType<EdgeGuardProj>()
            || type == ModContent.ProjectileType<EdgePlungeProj>()
            || type == ModContent.ProjectileType<EdgeImpactProj>()
            || type == ModContent.ProjectileType<EdgeTempestBoltProj>()
            || type == ModContent.ProjectileType<CohortBoltProj>()
            || type == ModContent.ProjectileType<CohortBeamProj>()
            || type == ModContent.ProjectileType<CohortBlastProj>()
            || type == ModContent.ProjectileType<OrdnanceBlastProj>())
        {
            return SafeInt(p.ai[0]);
        }

        if (type == ModContent.ProjectileType<FusilladeLongLasBeamProj>())
            return p.ai[0] > 0.5f ? 1 : 0;

        if (type == ModContent.ProjectileType<FusilladeSiegeLanceProj>())
            return Math.Clamp(SafeInt(p.ai[0]), 0, 3);

        if (type == ModContent.ProjectileType<OrdnanceLascannonProj>())
            return Math.Clamp(SafeInt(p.ai[0]), 0, 960);

        if (type == ModContent.ProjectileType<CanticlesArcBeamProj>())
            return Math.Clamp(SafeInt(p.ai[0]), 0, 1400);

        return -1;
    }

    // --- Plasma Family (Dark Angels Oath) ---

    internal static bool IsPlasmaItem(Item item)
    {
        if (item == null || item.IsAir)
            return false;

        return item.type == ModContent.ItemType<SealWeapon00>()   // Caliban Plasma-Brand (Dark Angels)
            || item.type == ModContent.ItemType<SealWeapon90>();  // Sunfury Plasma Siege Cannon (Ordnance)
    }

    internal static bool IsPlasmaProjectile(Projectile p)
        => IsValidFriendlyPlayerProjectile(p) && IsPlasmaProjectile(p.type, GetProjectileSubKind(p));

    internal static bool IsPlasmaProjectile(int projType, int subKind)
    {
        if (projType == ModContent.ProjectileType<InsigniaBoltProj>())
            return subKind is 0 or 1; // Dark Angels emerald plasma bolt & delayed unstable plasma orb

        if (projType == ModContent.ProjectileType<InsigniaBeamProj>())
            return subKind == 0; // Dark Angels Annihilator Plasma Lance

        if (projType == ModContent.ProjectileType<OrdnancePlasmaSiegeProj>()
            || projType == ModContent.ProjectileType<OrdnanceThermalPoolProj>()
            || projType == ModContent.ProjectileType<OrdnanceVentArcProj>())
        {
            return true;
        }

        if (projType == ModContent.ProjectileType<OrdnanceBlastProj>())
            return subKind == (int)OrdnanceBlastKind.PlasmaSiege;

        return false;
    }

    // --- Imperial Melee Family (Black Templars Oath) ---

    internal static bool IsImperialMeleeItem(Item item)
    {
        if (item == null || item.IsAir)
            return false;

        int t = item.type;
        if (t == ModContent.ItemType<OathGlaive>())
            return true;

        // Loyalist Imperial melee signatures (Insignia)
        if (t == ModContent.ItemType<SealWeapon01>()      // Chogoris Storm-Glaive (White Scars)
            || t == ModContent.ItemType<SealWeapon02>()   // Fenris Frostfang Axe (Space Wolves)
            || t == ModContent.ItemType<SealWeapon03>()   // Phalanx Bastion-Maul (Imperial Fists)
            || t == ModContent.ItemType<SealWeapon04>()   // Sanguinary Pinion-Blade (Blood Angels)
            || t == ModContent.ItemType<SealWeapon07>()   // Nocturne Drake-Hammer (Salamanders)
            || t == ModContent.ItemType<SealWeapon08>()   // Deliverance Shadow-Claws (Raven Guard)
            || t == ModContent.ItemType<SealWeapon18>()   // Eternal Crusader-Blade (Black Templars)
            || t == ModContent.ItemType<SealWeapon23>()   // Outer-Dark Jaw-Saw (Carcharodons)
            || t == ModContent.ItemType<SealWeapon25>())  // Auramite Guardian-Spear (Golden Guardians)
        {
            return true;
        }

        // Imperial-forged Edge melee family (excludes 41 Phase-Scythe Reaver & 45 Void-Crowned Executioner)
        return t == ModContent.ItemType<SealWeapon34>()   // Vanguard Trench Dirk
            || t == ModContent.ItemType<SealWeapon35>()   // Bastion Breacher Maul
            || t == ModContent.ItemType<SealWeapon36>()   // Duelist Sabre-Buckler
            || t == ModContent.ItemType<SealWeapon37>()   // Trench Pike-Halberd
            || t == ModContent.ItemType<SealWeapon38>()   // Serrated Hook-Cleaver
            || t == ModContent.ItemType<SealWeapon39>()   // Valkyrie Wing-Glaives
            || t == ModContent.ItemType<SealWeapon40>()   // Aegis Tower-Lance
            || t == ModContent.ItemType<SealWeapon42>()   // Furnace Chain-Flail
            || t == ModContent.ItemType<SealWeapon43>()   // Tempest Naginata
            || t == ModContent.ItemType<SealWeapon44>();  // Sun-Anvil Greatsword
    }

    internal static bool IsImperialMeleeProjectile(Projectile p)
        => IsValidFriendlyPlayerProjectile(p) && IsImperialMeleeProjectile(p.type, GetProjectileSubKind(p));

    internal static bool IsImperialMeleeProjectile(int projType, int subKind)
    {
        // Veterans PowerSword RMB Disruption Guard & Riposte Arcs
        if (projType == ModContent.ProjectileType<VeteransPowerGuardProj>()
            || projType == ModContent.ProjectileType<VeteransPowerRiposteArcProj>())
        {
            return true;
        }

        // Trophy OathGlaive (Emperor's Wrath Imperial war-glaive)
        if (projType == ModContent.ProjectileType<OathGlaiveSwingProj>()
            || projType == ModContent.ProjectileType<OathGlaiveThrowProj>()
            || projType == ModContent.ProjectileType<OathWaveProj>())
        {
            return true;
        }

        // Insignia Loyalist Imperial melee projectiles
        if (projType == ModContent.ProjectileType<InsigniaBladeProj>())
            return TryGetInsigniaFaction(subKind, out int f) && IsLoyalistMeleeInsigniaFaction(f);

        if (projType == ModContent.ProjectileType<InsigniaBoltProj>())
            return TryGetInsigniaFaction(subKind, out int f) && f is 1 or 2 or 3 or 7 or 18 or 25;

        if (projType == ModContent.ProjectileType<InsigniaFieldProj>())
            return TryGetInsigniaFaction(subKind, out int f) && f is 1 or 3 or 7 or 18;

        if (projType == ModContent.ProjectileType<InsigniaWingProj>())
            return subKind == 20; // Space Wolves spectral frost-wolves (DamageClass.Melee)

        // Edge Imperial melee projectiles (strictly excludes 41 PhaseScythe & 45 VoidExecutioner)
        if (projType == ModContent.ProjectileType<EdgeSwingProj>())
            return subKind >= 0 && IsImperialEdgeWeaponId(subKind % 100);

        if (projType == ModContent.ProjectileType<EdgeChargeProj>()
            || projType == ModContent.ProjectileType<EdgeGuardProj>()
            || projType == ModContent.ProjectileType<EdgePlungeProj>())
        {
            return IsImperialEdgeWeaponId(subKind);
        }

        if (projType == ModContent.ProjectileType<EdgeFlailProj>()
            || projType == ModContent.ProjectileType<EdgeThrownDirkProj>()
            || projType == ModContent.ProjectileType<EdgeHookProj>()
            || projType == ModContent.ProjectileType<EdgeGaleBladeProj>()
            || projType == ModContent.ProjectileType<EdgeTempestBoltProj>())
        {
            return true;
        }

        if (projType == ModContent.ProjectileType<EdgeImpactProj>())
        {
            return subKind is >= 0 and <= 11
                && subKind != (int)EdgeImpactStyle.PhaseShear
                && subKind != (int)EdgeImpactStyle.VoidVerdict;
        }

        return false;
    }

    // --- Siege / Bolter / Breacher / Heavy Ordnance Family (Iron Warriors Oath) ---

    internal static bool IsSiegeItem(Item item)
    {
        if (item == null || item.IsAir)
            return false;

        int t = item.type;

        // Signature Siege / Bolter / Warhammer / Artillery / Titan weapons (Insignia)
        if (t == ModContent.ItemType<SealWeapon03>()      // Phalanx Bastion-Maul
            || t == ModContent.ItemType<SealWeapon06>()   // Macragge Codex Bolter
            || t == ModContent.ItemType<SealWeapon07>()   // Nocturne Drake-Hammer
            || t == ModContent.ItemType<SealWeapon10>()   // Olympia Siege-Mortar (Iron Warriors)
            || t == ModContent.ItemType<SealWeapon20>()   // Watch-Fortress Stalker (Bolter)
            || t == ModContent.ItemType<SealWeapon24>()   // Cadia Volley-Autocannon & Basilisk
            || t == ModContent.ItemType<SealWeapon28>())  // God-Engine Sunfury Carbine (Titan)
        {
            return true;
        }

        // Edge Siege Breacher Maul
        if (t == ModContent.ItemType<SealWeapon35>())     // Bastion Breacher Maul
            return true;

        // Fusillade Siege / Storm Bolter / Assault Cannon / Siege Rail (excludes light rifles/flamers/needlers)
        if (t == ModContent.ItemType<SealWeapon50>()      // Twin-Linked Storm Carbine (.75 Bolt)
            || t == ModContent.ItemType<SealWeapon53>()   // Rotary Assault Cannon
            || t == ModContent.ItemType<SealWeapon57>())  // Twin-Rail Siege Marksman
        {
            return true;
        }

        // Cohort heavy bipedal Automaton Siege-Strider (excludes light minions/sentries)
        if (t == ModContent.ItemType<SealWeapon80>())     // Automaton Maniple Cortex
            return true;

        // Heavy Ordnance Arsenal (all 12 heavy siege / anti-armor / orbital bombardment arms)
        return t == ModContent.ItemType<SealWeapon82>()   // Bastion Missile Launcher
            || t == ModContent.ItemType<SealWeapon83>()   // Reaper Heavy Autocannon
            || t == ModContent.ItemType<SealWeapon84>()   // Earthshaker Siege Mortar
            || t == ModContent.ItemType<SealWeapon85>()   // Predator Twin Lascannon
            || t == ModContent.ItemType<SealWeapon86>()   // Whirlwind Cluster Pod
            || t == ModContent.ItemType<SealWeapon87>()   // Tarantula Heavy Sentry
            || t == ModContent.ItemType<SealWeapon88>()   // Valkyrie Rail Cannon
            || t == ModContent.ItemType<SealWeapon89>()   // Singularity Grav-Cannon
            || t == ModContent.ItemType<SealWeapon90>()   // Sunfury Plasma Siege Cannon
            || t == ModContent.ItemType<SealWeapon91>()   // Macro-Battery Designator
            || t == ModContent.ItemType<SealWeapon92>()   // Aegis Lance Relayer
            || t == ModContent.ItemType<SealWeapon93>();  // Cyclonic Dawn Superweapon
    }

    internal static bool IsSiegeProjectile(Projectile p)
        => IsValidFriendlyPlayerProjectile(p) && IsSiegeProjectile(p.type, GetProjectileSubKind(p));

    internal static bool IsSiegeProjectile(int projType, int subKind)
    {
        // Veterans GaussFlayer RMB Molecular Flay Arc
        if (projType == ModContent.ProjectileType<VeteransGaussArcProj>())
            return true;

        // Insignia Siege / Bolter / Warhammer / Artillery / Titan projectiles
        if (projType == ModContent.ProjectileType<InsigniaBladeProj>())
            return TryGetInsigniaFaction(subKind, out int f) && f is 3 or 7;

        if (projType == ModContent.ProjectileType<InsigniaBoltProj>())
            return TryGetInsigniaFaction(subKind, out int f) && f is 3 or 6 or 7 or 10 or 20 or 24 or 28;

        if (projType == ModContent.ProjectileType<InsigniaBeamProj>())
            return subKind == 280; // Titan Volcano Lance

        if (projType == ModContent.ProjectileType<InsigniaFieldProj>())
            return TryGetInsigniaFaction(subKind, out int f) && f is 3 or 7;

        // Edge Bastion Breacher Maul projectiles
        if (projType == ModContent.ProjectileType<EdgeSwingProj>())
            return subKind >= 0 && subKind % 100 == (int)EdgeWeaponId.BreacherMaul;

        if (projType == ModContent.ProjectileType<EdgeChargeProj>()
            || projType == ModContent.ProjectileType<EdgeGuardProj>())
        {
            return subKind == (int)EdgeWeaponId.BreacherMaul;
        }

        if (projType == ModContent.ProjectileType<EdgeImpactProj>())
            return subKind == (int)EdgeImpactStyle.BreacherCrater;

        // Fusillade Storm Bolter, Assault Cannon, Twin-Rail Siege Marksman
        if (projType == ModContent.ProjectileType<FusilladeStormBoltProj>()
            || projType == ModContent.ProjectileType<FusilladeStormBlastProj>()
            || projType == ModContent.ProjectileType<FusilladeRotaryRoundProj>()
            || projType == ModContent.ProjectileType<FusilladeDepletedCoreProj>()
            || projType == ModContent.ProjectileType<FusilladeRailSlugProj>()
            || projType == ModContent.ProjectileType<FusilladeSiegeLanceProj>())
        {
            return true;
        }

        // Cohort Automaton Siege-Strider (SealWeapon80) projectiles only
        if (projType == ModContent.ProjectileType<CohortUnit80>())
            return true;

        if (projType == ModContent.ProjectileType<CohortBoltProj>())
            return subKind is (int)CohortBoltStyle.RotaryRound or (int)CohortBoltStyle.SiegeRocket;

        if (projType == ModContent.ProjectileType<CohortBeamProj>())
            return subKind == (int)CohortBeamStyle.SiegeOverdriveBeam;

        if (projType == ModContent.ProjectileType<CohortBlastProj>())
            return subKind == (int)CohortBlastStyle.SiegeRocketBlast;

        // Heavy Ordnance damaging projectiles (excludes non-damaging Focus/Charge/Beacon controllers)
        if (projType == ModContent.ProjectileType<OrdnanceBlastProj>())
            return subKind is >= 0 and <= 9;

        return projType == ModContent.ProjectileType<OrdnanceRocketProj>()
            || projType == ModContent.ProjectileType<OrdnanceShrapnelProj>()
            || projType == ModContent.ProjectileType<OrdnanceAutocannonProj>()
            || projType == ModContent.ProjectileType<OrdnanceMortarProj>()
            || projType == ModContent.ProjectileType<OrdnanceMortarFlareProj>()
            || projType == ModContent.ProjectileType<OrdnanceClusterCarrierProj>()
            || projType == ModContent.ProjectileType<OrdnanceClusterBombletProj>()
            || projType == ModContent.ProjectileType<OrdnanceMicroMissileProj>()
            || projType == ModContent.ProjectileType<OrdnanceSentryProj>()
            || projType == ModContent.ProjectileType<OrdnanceLascannonProj>()
            || projType == ModContent.ProjectileType<OrdnanceRailSlugProj>()
            || projType == ModContent.ProjectileType<OrdnanceGravWellProj>()
            || projType == ModContent.ProjectileType<OrdnancePlasmaSiegeProj>()
            || projType == ModContent.ProjectileType<OrdnanceThermalPoolProj>()
            || projType == ModContent.ProjectileType<OrdnanceVentArcProj>()
            || projType == ModContent.ProjectileType<OrdnanceMacroShellProj>()
            || projType == ModContent.ProjectileType<OrdnanceOrbitalLanceProj>()
            || projType == ModContent.ProjectileType<OrdnanceCyclonicProj>()
            || projType == ModContent.ProjectileType<OrdnanceSolarSpearProj>();
    }

    // --- Aerial Dive / Plunge Attacks (Blood Angels Oath) ---

    internal static bool IsDiveProjectile(Projectile p)
        => IsValidFriendlyPlayerProjectile(p) && IsDiveProjectile(p.type, GetProjectileSubKind(p));

    internal static bool IsDiveProjectile(int projType, int subKind)
    {
        if (projType == ModContent.ProjectileType<InsigniaBladeProj>())
            return subKind == 43; // Blood Angels Sanguinary Pinion-Blade RMB Angelic Descent

        if (projType == ModContent.ProjectileType<EdgePlungeProj>())
            return true; // Trench Pike-Halberd & Sun-Anvil Greatsword aerial plunges

        if (projType == ModContent.ProjectileType<EdgeImpactProj>())
            return subKind == (int)EdgeImpactStyle.PlungeShock;

        return false;
    }

    // --- Authoritative Server Tick-0 DamageClass Resolution ---
    // Insignia*Proj and OrdnanceBlastProj assign Projectile.DamageType inside AI() rather than
    // SetDefaults(). Resolving from synced ai[0] guarantees tick-0 kills on dedicated servers
    // carry their exact Melee/Ranged/Magic class.

    internal static bool TryResolveDamageKind(int projType, int subKind, out byte damageKind)
    {
        if (projType == ModContent.ProjectileType<InsigniaBladeProj>()
            || projType == ModContent.ProjectileType<InsigniaBoltProj>()
            || projType == ModContent.ProjectileType<InsigniaBeamProj>()
            || projType == ModContent.ProjectileType<InsigniaFieldProj>()
            || projType == ModContent.ProjectileType<InsigniaWingProj>())
        {
            if (TryGetInsigniaFaction(subKind, out int factionId))
            {
                DamageClass dc = InsigniaCatalog.Get(factionId).DamageClass;
                if (dc.CountsAsClass(DamageClass.Melee)) damageKind = 1;
                else if (dc.CountsAsClass(DamageClass.Ranged)) damageKind = 2;
                else if (dc.CountsAsClass(DamageClass.Magic)) damageKind = 3;
                else damageKind = 0;
                return true;
            }
        }

        if (projType == ModContent.ProjectileType<OrdnanceBlastProj>() && subKind is >= 0 and <= 9)
        {
            damageKind = subKind is (int)OrdnanceBlastKind.GravImplosion
                or (int)OrdnanceBlastKind.PlasmaSiege
                or (int)OrdnanceBlastKind.CyclonicPillar
                ? (byte)3
                : (byte)2;
            return true;
        }

        damageKind = 0;
        return false;
    }

    // --- Server-Authoritative Hit Validation Bounds for Long Beams, Sky Columns & Tethers ---
    // Regular projectiles remain tightly clamped at 440px in OathPlayer; only true hitscan rays,
    // orbital columns, and chain tethers receive their exact authored reach + latency margin.

    internal static bool TryGetMaxHitValidationDistance(int projType, int subKind, out float maxDist)
    {
        if (projType == ModContent.ProjectileType<InsigniaBeamProj>())
        {
            maxDist = subKind switch
            {
                280 => 1020f, // Titan Volcano Lance (900px + slack)
                330 => 920f,  // Sept Rail-Beam (800px + slack)
                0 => 840f,    // Dark Angels Plasma Annihilator (720px + slack)
                310 => 780f,  // Dynasty Gauss Tether Obelisk beam
                220 => 680f,  // Blood Ravens Relic Beam (560px + slack)
                _ => 480f     // Arc chains & miracle flame pillar
            };
            return true;
        }

        if (projType == ModContent.ProjectileType<FusilladeLongLasBeamProj>())
        {
            maxDist = subKind > 0 ? 1220f : 1080f; // 1120px overload / 980px standard + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<FusilladeThermalRayProj>())
        {
            maxDist = 840f; // 740px beam + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<FusilladeMarkerBeamProj>())
        {
            maxDist = 1120f; // 1020px marker beam + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<FusilladeSiegeLanceProj>())
        {
            maxDist = 1380f + Math.Clamp(subKind, 0, 3) * 120f; // 1280..1640px lance + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<FusilladeArcLinkProj>())
        {
            maxDist = 620f; // 520px pylon link + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<OrdnanceLascannonProj>())
        {
            int len = subKind > 0 ? Math.Clamp(subKind, 120, 960) : 960;
            maxDist = len + 120f;
            return true;
        }

        if (projType == ModContent.ProjectileType<OrdnanceOrbitalLanceProj>())
        {
            maxDist = 1120f; // 980px vertical sky column + scissor offset + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<OrdnanceCyclonicProj>())
        {
            maxDist = 1020f; // 860px solar pillar + 166px wing offset + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<CohortBeamProj>())
        {
            maxDist = 1020f; // 860px max order range + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<CohortBlastProj>()
            && subKind == (int)CohortBlastStyle.OrbitalTriangulationStrike)
        {
            maxDist = 780f; // 640px orbital column height + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<CanticlesArcBeamProj>())
        {
            int len = subKind > 0 ? Math.Clamp(subKind, 120, 1280) : 960;
            maxDist = len + 120f;
            return true;
        }

        if (projType == ModContent.ProjectileType<CanticlesAstralPinProj>())
        {
            maxDist = 780f; // 680px weft thread span + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<EdgeTempestBoltProj>())
        {
            maxDist = 520f; // 416px Iai seam + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<VeteransLasHotshotProj>())
        {
            maxDist = 1120f; // 1020px beam + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<VeteransGaussArcProj>())
        {
            maxDist = 1560f; // 760px ray + up to 3x 240px chain jumps + slack
            return true;
        }

        if (projType == ModContent.ProjectileType<VeteransStormBoltProj>())
        {
            maxDist = 720f; // Sky lightning column drop + slack
            return true;
        }

        maxDist = 0f;
        return false;
    }

    // --- Direct SyncedStrike AoE Pre-Stamp Detection ---
    // InsigniaBoltProj.ExplodeAoE and InsigniaFieldProj (key 160) invoke NPC.StrikeNPC directly
    // rather than through projectile collision hooks, so OathProjectileTracker pre-stamps valid
    // blast targets right before ModProjectile.OnKill / AI executes the splash.

    internal static bool TryGetPreKillSplashRadius(Projectile p, out float radius)
    {
        if (IsValidFriendlyPlayerProjectile(p) && p.type == ModContent.ProjectileType<InsigniaBoltProj>())
        {
            switch (SafeInt(p.ai[0]))
            {
                case 100: radius = 78f; return true;  // Iron Warriors Olympia Siege-Mortar
                case 280: radius = 102f; return true; // Titans Sunfury thermal shell
                case 61:                              // Ultramarines underbarrel volley
                case 102:                             // Iron Warriors rolling artillery shell
                case 322:                             // Orc scrap-rokkit
                    radius = 80f;
                    return true;
            }
        }

        radius = 0f;
        return false;
    }

    internal static bool TryGetPreAiSplashRadius(Projectile p, out float radius)
    {
        if (IsValidFriendlyPlayerProjectile(p))
        {
            if (p.type == ModContent.ProjectileType<InsigniaBoltProj>()
                && SafeInt(p.ai[0]) == 241
                && p.Center.Y >= p.ai[1])
            {
                radius = 96f; // Imperial Guard Basilisk falling artillery shell
                return true;
            }

            if (p.type == ModContent.ProjectileType<InsigniaFieldProj>()
                && SafeInt(p.ai[0]) == 160
                && p.timeLeft == 4)
            {
                radius = 142f; // Word Bearers Dark Litany climax (Radius 118 + 24)
                return true;
            }
        }

        radius = 0f;
        return false;
    }

    // --- Ascension NPC & Debuff Integration ---

    // Destructible encounter props, boss pylons, bombs, and trial decoys are mechanic hazards,
    // never farmable kills or elite Speartip points.
    internal static bool IsNonCountableMechanicNpc(NPC npc)
    {
        if (npc?.ModNPC == null)
            return false;

        if (npc.ModNPC is TrialsFoeNpc trialFoe && trialFoe.IsDecoy)
            return true;

        return npc.ModNPC is TrialsObjectiveNpc
            or WatchShockBomb
            or ScourgeCounterNode
            or OrchardHeartPod
            or RefractionPrismNodeNpc
            or VelvetResonatorNpc
            or VelvetShackleNpc
            or BroodheartIncubator
            or EpitaphChoirNode
            or EpitaphTombGate
            or PortentsNodeNpc;
    }

    internal static bool IsAscensionChaosOrDaemonNpc(NPC npc)
        => npc?.ModNPC is BrassAvatar
            or OrchardColossus
            or RefractionAvatar
            or VelvetCantorNpc
            or ApothecaryWarpEcho
            or ApothecaryWarpConduit
            or ApothecaryAstralWarden;

    internal static bool IsAscensionXenosNpc(NPC npc)
        => npc?.ModNPC is BroodheartMatriarch;

    internal static bool HasAscensionLitanyDebuff(NPC npc)
        => npc != null && npc.HasBuff(ModContent.BuffType<InsigniaHexBuff>());

    internal static bool HasAscensionBurnDebuff(NPC npc)
        => npc != null && (npc.HasBuff(ModContent.BuffType<EdgeSunderBuff>()) || npc.HasBuff(BuffID.Daybreak));

    internal static bool HasAscensionTerrorMark(NPC npc)
        => npc != null && npc.TryGetGlobalNPC<InsigniaGlobalNpc>(out var g) && g.TerrorMarkTicks > 0;

    internal static bool HasAscensionPrescienceMark(NPC npc)
        => npc != null && (npc.HasBuff(ModContent.BuffType<ApothecaryPrescienceDebuff>())
            || (npc.TryGetGlobalNPC<InsigniaGlobalNpc>(out var g) && g.ForeseenTicks > 0));

    internal static bool HasAscensionCombatDebuff(NPC npc)
    {
        if (npc == null)
            return false;

        if (npc.HasBuff(ModContent.BuffType<InsigniaHexBuff>())
            || npc.HasBuff(ModContent.BuffType<EdgeExposedBuff>())
            || npc.HasBuff(ModContent.BuffType<EdgeSunderBuff>())
            || npc.HasBuff(ModContent.BuffType<EdgeDoomBuff>())
            || npc.HasBuff(ModContent.BuffType<OrdnanceGravCrushBuff>())
            || npc.HasBuff(ModContent.BuffType<VeteransGaussRiftDebuff>())
            || npc.HasBuff(ModContent.BuffType<VeteransDiscordDebuff>())
            || npc.HasBuff(ModContent.BuffType<ApothecarySunderedDebuff>())
            || npc.HasBuff(ModContent.BuffType<ApothecaryAuspexDebuff>())
            || npc.HasBuff(ModContent.BuffType<ApothecaryPrescienceDebuff>()))
        {
            return true;
        }

        if (npc.TryGetGlobalNPC<InsigniaGlobalNpc>(out var g)
            && (g.HexedTicks > 0 || g.TerrorMarkTicks > 0 || g.ForeseenTicks > 0
                || g.MagmaBrandTicks > 0 || g.SonicEchoTicks > 0))
        {
            return true;
        }

        return false;
    }
}
