using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

public enum InsigniaHoldKind : byte
{
    MeleeBlade = 0,
    MeleePolearm = 1,
    MeleeHeavy = 2,
    MeleeClaws = 3,
    MeleeWhip = 4,
    RangedRifle = 5,
    RangedHeavy = 6,
    MagicStaff = 7,
    MagicProjector = 8,
    SummonCommand = 9
}

public sealed class InsigniaSpec
{
    public int FactionId { get; }
    public InsigniaHoldKind HoldKind { get; }
    public DamageClass DamageClass { get; }
    public int BaseDamage { get; }
    public int UseTime { get; }
    public int AltUseTime { get; }
    public float Knockback { get; }
    public int ArmorPen { get; }
    public int Mana { get; }
    public int AltMana { get; }
    public bool UsesBullets { get; }
    public float AmmoSaveChance { get; }
    public int Rarity { get; }
    public int ValueGold { get; }
    public float ShootSpeed { get; }
    public int Width { get; }
    public int Height { get; }
    public Color Shadow { get; }
    public Color Primary { get; }
    public Color Secondary { get; }
    public Color Highlight { get; }
    public Color Accent { get; }
    public string BackingTexture { get; }
    public string CastSound { get; }
    public string AltSound { get; }
    public string ImpactSound { get; }
    public float Pitch { get; }
    public int PrimaryDust { get; }
    public int AccentDust { get; }
    public bool IsMeleeOwnedSwing =>
        HoldKind is InsigniaHoldKind.MeleeBlade or InsigniaHoldKind.MeleePolearm
            or InsigniaHoldKind.MeleeHeavy or InsigniaHoldKind.MeleeClaws or InsigniaHoldKind.MeleeWhip;

    public InsigniaSpec(
        int factionId,
        InsigniaHoldKind holdKind,
        DamageClass damageClass,
        int baseDamage,
        int useTime,
        int altUseTime,
        float knockback,
        int armorPen,
        int mana,
        int altMana,
        bool usesBullets,
        float ammoSaveChance,
        int rarity,
        int valueGold,
        float shootSpeed,
        int width,
        int height,
        Color primary,
        Color secondary,
        Color accent,
        string backingTexture,
        string castSound,
        string altSound,
        string impactSound,
        float pitch,
        int primaryDust,
        int accentDust)
    {
        FactionId = factionId;
        HoldKind = holdKind;
        DamageClass = damageClass;
        BaseDamage = baseDamage;
        UseTime = useTime;
        AltUseTime = altUseTime;
        Knockback = knockback;
        ArmorPen = armorPen;
        Mana = mana;
        AltMana = altMana;
        UsesBullets = usesBullets;
        AmmoSaveChance = ammoSaveChance;
        Rarity = rarity;
        ValueGold = valueGold;
        ShootSpeed = shootSpeed;
        Width = width;
        Height = height;
        Primary = primary;
        Secondary = secondary;
        Accent = accent;
        Shadow = Color.Lerp(primary, new Color(14, 14, 22), 0.46f);
        Highlight = Color.Lerp(secondary, Color.White, 0.36f);
        BackingTexture = backingTexture;
        CastSound = castSound;
        AltSound = altSound;
        ImpactSound = impactSound;
        Pitch = pitch;
        PrimaryDust = primaryDust;
        AccentDust = accentDust;
    }
}

public static class InsigniaCatalog
{
    public const int Count = 34;

    private const string TexPlasma = "Warhammer40kMod/Content/Items/Weapons/PlasmaGun";
    private const string TexLance = "Warhammer40kMod/Content/Items/Weapons/StormLance";
    private const string TexChainaxe = "Warhammer40kMod/Content/Items/Weapons/Chainaxe";
    private const string TexHammer = "Warhammer40kMod/Content/Items/Weapons/ThunderHammer";
    private const string TexSword = "Warhammer40kMod/Content/Items/Weapons/PowerSword";
    private const string TexBolter = "Warhammer40kMod/Content/Items/Weapons/Bolter";
    private const string TexChainsword = "Warhammer40kMod/Content/Items/Weapons/Chainsword";
    private const string TexSonic = "Warhammer40kMod/Content/Items/Weapons/SonicBlaster";
    private const string TexMelta = "Warhammer40kMod/Content/Items/Weapons/Meltagun";
    private const string TexStaff = "Warhammer40kMod/Content/Items/Weapons/WarpStaff";
    private const string TexLasgun = "Warhammer40kMod/Content/Items/Weapons/Lasgun";
    private const string TexEviscerator = "Warhammer40kMod/Content/Items/Weapons/Eviscerator";
    private const string TexGauss = "Warhammer40kMod/Content/Items/Weapons/GaussFlayer";

    public static readonly InsigniaSpec[] All =
    [
        // 00: Dark Angels — Caliban Plasma-Brand (Ranged Plasma + Annihilator Lance)
        new(0, InsigniaHoldKind.RangedHeavy, DamageClass.Ranged,
            baseDamage: 92, useTime: 20, altUseTime: 28, knockback: 5.5f, armorPen: 24,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 16f, width: 58, height: 30,
            primary: new Color(24, 82, 52), secondary: new Color(220, 208, 170), accent: new Color(78, 248, 172),
            backingTexture: TexPlasma, castSound: "Overload", altSound: "Burst", impactSound: "Las",
            pitch: 0.04f, primaryDust: DustID.GreenTorch, accentDust: DustID.Electric),

        // 01: White Scars — Chogoris Storm-Glaive (Melee Polearm + Gale Rush Lightning Pillars)
        new(1, InsigniaHoldKind.MeleePolearm, DamageClass.Melee,
            baseDamage: 84, useTime: 16, altUseTime: 18, knockback: 5.2f, armorPen: 16,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 1f, width: 64, height: 64,
            primary: new Color(216, 222, 228), secondary: new Color(192, 38, 44), accent: new Color(110, 232, 255),
            backingTexture: TexLance, castSound: "Cleave", altSound: "Boost", impactSound: "Strike",
            pitch: 0.16f, primaryDust: DustID.Electric, accentDust: DustID.FrostStaff),

        // 02: Space Wolves — Fenris Frostfang Axe (Melee Axe + Spectral Wolf Pack Throw)
        new(2, InsigniaHoldKind.MeleeHeavy, DamageClass.Melee,
            baseDamage: 96, useTime: 22, altUseTime: 20, knockback: 6.5f, armorPen: 18,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 15f, width: 58, height: 58,
            primary: new Color(96, 130, 158), secondary: new Color(224, 186, 74), accent: new Color(138, 232, 255),
            backingTexture: TexChainaxe, castSound: "Cleave", altSound: "Roar", impactSound: "Strike",
            pitch: 0.06f, primaryDust: DustID.Frost, accentDust: DustID.IceTorch),

        // 03: Imperial Fists — Phalanx Bastion-Maul (Melee Shield-Maul + Intercepting Aegis Wall)
        new(3, InsigniaHoldKind.MeleeHeavy, DamageClass.Melee,
            baseDamage: 102, useTime: 24, altUseTime: 20, knockback: 8.5f, armorPen: 20,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 1f, width: 60, height: 60,
            primary: new Color(218, 168, 38), secondary: new Color(46, 48, 58), accent: new Color(255, 228, 122),
            backingTexture: TexHammer, castSound: "Hammer", altSound: "Shield", impactSound: "Strike",
            pitch: -0.10f, primaryDust: DustID.GoldFlame, accentDust: DustID.Enchanted_Gold),

        // 04: Blood Angels — Sanguinary Pinion-Blade (Aerial Melee Combo + Winged Meteor Dive)
        new(4, InsigniaHoldKind.MeleeBlade, DamageClass.Melee,
            baseDamage: 94, useTime: 17, altUseTime: 22, knockback: 6.0f, armorPen: 20,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 1f, width: 62, height: 62,
            primary: new Color(184, 30, 38), secondary: new Color(234, 190, 78), accent: new Color(255, 124, 68),
            backingTexture: TexSword, castSound: "Cleave", altSound: "Boost", impactSound: "Landing",
            pitch: 0.04f, primaryDust: DustID.Torch, accentDust: DustID.GoldFlame),

        // 05: Iron Hands — Medusa Servo-Breech (Summon Bionic Cannon + Gorgon Servo-Turrets)
        new(5, InsigniaHoldKind.SummonCommand, DamageClass.Summon,
            baseDamage: 78, useTime: 19, altUseTime: 24, knockback: 4.0f, armorPen: 22,
            mana: 0, altMana: 12, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 16f, width: 58, height: 32,
            primary: new Color(56, 62, 74), secondary: new Color(182, 194, 210), accent: new Color(102, 212, 255),
            backingTexture: TexBolter, castSound: "Bolt", altSound: "Servo", impactSound: "Las",
            pitch: -0.06f, primaryDust: DustID.Electric, accentDust: DustID.Smoke),

        // 06: Ultramarines — Macragge Codex Bolter (Bullet Burst + Triangulated Tactical Volley)
        new(6, InsigniaHoldKind.RangedRifle, DamageClass.Ranged,
            baseDamage: 66, useTime: 16, altUseTime: 26, knockback: 4.5f, armorPen: 18,
            mana: 0, altMana: 0, usesBullets: true, ammoSaveChance: 0.30f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 16f, width: 54, height: 28,
            primary: new Color(36, 86, 174), secondary: new Color(228, 186, 76), accent: new Color(118, 202, 255),
            backingTexture: TexBolter, castSound: "Bolt", altSound: "Lock", impactSound: "Burst",
            pitch: 0.04f, primaryDust: DustID.Torch, accentDust: DustID.BlueTorch),

        // 07: Salamanders — Nocturne Drake-Hammer (Molten Anvil Slam + Cascading Magma Geysers)
        new(7, InsigniaHoldKind.MeleeHeavy, DamageClass.Melee,
            baseDamage: 108, useTime: 25, altUseTime: 26, knockback: 8.2f, armorPen: 22,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 1f, width: 62, height: 62,
            primary: new Color(34, 126, 60), secondary: new Color(224, 148, 38), accent: new Color(255, 134, 42),
            backingTexture: TexHammer, castSound: "Hammer", altSound: "Melta", impactSound: "Burst",
            pitch: -0.08f, primaryDust: DustID.Torch, accentDust: DustID.SolarFlare),

        // 08: Raven Guard — Deliverance Shadow-Claws (Scissor Flurry + Shadowstep Backstab Blink)
        new(8, InsigniaHoldKind.MeleeClaws, DamageClass.Melee,
            baseDamage: 74, useTime: 12, altUseTime: 16, knockback: 3.5f, armorPen: 28,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 1f, width: 46, height: 46,
            primary: new Color(40, 44, 60), secondary: new Color(192, 200, 216), accent: new Color(148, 138, 250),
            backingTexture: TexChainsword, castSound: "Cleave", altSound: "Blink", impactSound: "Strike",
            pitch: 0.18f, primaryDust: DustID.Shadowflame, accentDust: DustID.PurpleTorch),

        // 09: Emperor's Children — Palatine Sonic-Harp (Harmonic Rings + 3-Wave Cacophony Fan)
        new(9, InsigniaHoldKind.MagicProjector, DamageClass.Magic,
            baseDamage: 88, useTime: 19, altUseTime: 26, knockback: 5.0f, armorPen: 18,
            mana: 9, altMana: 16, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 7, shootSpeed: 13f, width: 58, height: 34,
            primary: new Color(142, 46, 158), secondary: new Color(234, 192, 80), accent: new Color(255, 114, 218),
            backingTexture: TexSonic, castSound: "Sonic", altSound: "Wave", impactSound: "Burst",
            pitch: 0.10f, primaryDust: DustID.PinkTorch, accentDust: DustID.GoldFlame),

        // 10: Iron Warriors — Olympia Siege-Mortar (Shrapnel Shells + 4-Shell Rolling Barrage)
        new(10, InsigniaHoldKind.RangedHeavy, DamageClass.Ranged,
            baseDamage: 106, useTime: 26, altUseTime: 32, knockback: 7.2f, armorPen: 26,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 7, shootSpeed: 14.5f, width: 60, height: 34,
            primary: new Color(96, 102, 114), secondary: new Color(228, 180, 38), accent: new Color(255, 156, 56),
            backingTexture: TexMelta, castSound: "Missile", altSound: "Burst", impactSound: "Landing",
            pitch: -0.14f, primaryDust: DustID.Torch, accentDust: DustID.Smoke),

        // 11: Night Lords — Nostramo Terror-Glaive (Barbed Lightning Sweep + Terror Shriek Vault)
        new(11, InsigniaHoldKind.MeleePolearm, DamageClass.Melee,
            baseDamage: 96, useTime: 18, altUseTime: 20, knockback: 5.5f, armorPen: 22,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 1f, width: 64, height: 64,
            primary: new Color(30, 46, 108), secondary: new Color(172, 36, 50), accent: new Color(114, 182, 255),
            backingTexture: TexLance, castSound: "Cleave", altSound: "Blink", impactSound: "Strike",
            pitch: -0.12f, primaryDust: DustID.Electric, accentDust: DustID.Blood),

        // 12: World Eaters — Nuceria Butcher-Axes (Frenzy Dual Chop + Chain-Cyclone Dash)
        new(12, InsigniaHoldKind.MeleeClaws, DamageClass.Melee,
            baseDamage: 94, useTime: 15, altUseTime: 22, knockback: 6.2f, armorPen: 24,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 7, shootSpeed: 1f, width: 56, height: 56,
            primary: new Color(162, 24, 30), secondary: new Color(200, 148, 56), accent: new Color(255, 72, 54),
            backingTexture: TexChainaxe, castSound: "Saw", altSound: "Roar", impactSound: "Cleave",
            pitch: -0.05f, primaryDust: DustID.Blood, accentDust: DustID.Torch),

        // 13: Death Guard — Barbarus Plague-Censer (Blight Glob Cast + Miasma Trench Cloud)
        new(13, InsigniaHoldKind.MagicStaff, DamageClass.Magic,
            baseDamage: 86, useTime: 22, altUseTime: 26, knockback: 4.0f, armorPen: 18,
            mana: 10, altMana: 16, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 7, shootSpeed: 12.5f, width: 56, height: 56,
            primary: new Color(102, 124, 68), secondary: new Color(168, 138, 68), accent: new Color(148, 234, 88),
            backingTexture: TexStaff, castSound: "Spit", altSound: "Wave", impactSound: "Burst",
            pitch: -0.18f, primaryDust: DustID.CursedTorch, accentDust: DustID.GreenFairy),

        // 14: Thousand Sons — Prospero Astral-Khopesh (Kinesis Shard + Orbiting Phantom Khopeshes)
        new(14, InsigniaHoldKind.MagicStaff, DamageClass.Magic,
            baseDamage: 96, useTime: 19, altUseTime: 16, knockback: 4.2f, armorPen: 24,
            mana: 11, altMana: 14, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 14f, width: 56, height: 56,
            primary: new Color(28, 120, 152), secondary: new Color(228, 188, 76), accent: new Color(96, 244, 255),
            backingTexture: TexStaff, castSound: "Warp", altSound: "Split", impactSound: "Las",
            pitch: 0.12f, primaryDust: DustID.IceTorch, accentDust: DustID.GoldFlame),

        // 15: Sons of Horus — Cthonia Speartip-Talon (Brutal Talon Thrust + Decapitation Lunge)
        new(15, InsigniaHoldKind.MeleeClaws, DamageClass.Melee,
            baseDamage: 122, useTime: 17, altUseTime: 24, knockback: 7.0f, armorPen: 32,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Yellow, valueGold: 9, shootSpeed: 1f, width: 58, height: 58,
            primary: new Color(52, 130, 114), secondary: new Color(228, 186, 76), accent: new Color(124, 248, 210),
            backingTexture: TexSword, castSound: "Cleave", altSound: "Rush", impactSound: "Hammer",
            pitch: -0.04f, primaryDust: DustID.Vortex, accentDust: DustID.GoldFlame),

        // 16: Word Bearers — Colchis Litany-Crozius (Twin Spiral Hex Bolts + Dark Litany Ritual)
        new(16, InsigniaHoldKind.MagicStaff, DamageClass.Magic,
            baseDamage: 94, useTime: 21, altUseTime: 28, knockback: 4.5f, armorPen: 24,
            mana: 12, altMana: 20, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 7, shootSpeed: 13.5f, width: 56, height: 56,
            primary: new Color(128, 26, 40), secondary: new Color(84, 86, 98), accent: new Color(242, 74, 128),
            backingTexture: TexStaff, castSound: "Warp", altSound: "Toll", impactSound: "Rift",
            pitch: -0.12f, primaryDust: DustID.CrimsonTorch, accentDust: DustID.PinkTorch),

        // 17: Alpha Legion — Hydra Mirror-Carbine (Precision Sniper + Holo-Decoy Crossfire)
        new(17, InsigniaHoldKind.RangedRifle, DamageClass.Ranged,
            baseDamage: 108, useTime: 22, altUseTime: 18, knockback: 4.2f, armorPen: 30,
            mana: 0, altMana: 0, usesBullets: true, ammoSaveChance: 0.35f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 20f, width: 64, height: 24,
            primary: new Color(28, 126, 138), secondary: new Color(180, 204, 214), accent: new Color(98, 248, 214),
            backingTexture: TexLasgun, castSound: "Las", altSound: "Blink", impactSound: "Gauss",
            pitch: 0.18f, primaryDust: DustID.Vortex, accentDust: DustID.IceTorch),

        // 18: Black Templars — Eternal Crusader-Blade (Consecrated Sweeps + Crusade Vow Banner)
        new(18, InsigniaHoldKind.MeleeBlade, DamageClass.Melee,
            baseDamage: 104, useTime: 19, altUseTime: 24, knockback: 6.8f, armorPen: 22,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 1f, width: 64, height: 64,
            primary: new Color(36, 38, 48), secondary: new Color(232, 234, 240), accent: new Color(255, 216, 104),
            backingTexture: TexEviscerator, castSound: "Cleave", altSound: "Honours", impactSound: "Strike",
            pitch: 0.04f, primaryDust: DustID.GoldFlame, accentDust: DustID.Enchanted_Gold),

        // 19: Grey Knights — Titan Nemesis-Halberd (Force Cleave + Purifying Aegis Double Nova)
        new(19, InsigniaHoldKind.MagicStaff, DamageClass.Magic,
            baseDamage: 118, useTime: 20, altUseTime: 26, knockback: 6.5f, armorPen: 30,
            mana: 11, altMana: 22, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Yellow, valueGold: 9, shootSpeed: 14f, width: 66, height: 66,
            primary: new Color(158, 176, 198), secondary: new Color(228, 190, 88), accent: new Color(128, 228, 255),
            backingTexture: TexLance, castSound: "Cleave", altSound: "Shield", impactSound: "Strike",
            pitch: 0.15f, primaryDust: DustID.IceTorch, accentDust: DustID.Electric),

        // 20: Deathwatch — Watch-Fortress Stalker (4-Mode Special-Issue Bolter + Locked Salvo)
        new(20, InsigniaHoldKind.RangedRifle, DamageClass.Ranged,
            baseDamage: 92, useTime: 16, altUseTime: 24, knockback: 5.0f, armorPen: 28,
            mana: 0, altMana: 0, usesBullets: true, ammoSaveChance: 0.30f,
            rarity: ItemRarityID.Yellow, valueGold: 8, shootSpeed: 17f, width: 58, height: 28,
            primary: new Color(36, 40, 50), secondary: new Color(202, 210, 222), accent: new Color(242, 74, 70),
            backingTexture: TexBolter, castSound: "Bolt", altSound: "Lock", impactSound: "Gauss",
            pitch: 0.06f, primaryDust: DustID.Torch, accentDust: DustID.CrimsonTorch),

        // 21: Black Legion — Despoiler Rift-Talon (Warp-Rending Cleaves + Pulling Rift Implosion)
        new(21, InsigniaHoldKind.MeleeBlade, DamageClass.Melee,
            baseDamage: 128, useTime: 18, altUseTime: 26, knockback: 7.5f, armorPen: 34,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Cyan, valueGold: 10, shootSpeed: 1f, width: 66, height: 66,
            primary: new Color(30, 26, 40), secondary: new Color(220, 176, 66), accent: new Color(206, 114, 255),
            backingTexture: TexEviscerator, castSound: "Cleave", altSound: "Rift", impactSound: "Strike",
            pitch: -0.14f, primaryDust: DustID.Shadowflame, accentDust: DustID.PurpleTorch),

        // 22: Blood Ravens — Aurelia Relic-Scepter (Homing Scry Bolts + 3 Convergent Relic Beams)
        new(22, InsigniaHoldKind.MagicStaff, DamageClass.Magic,
            baseDamage: 100, useTime: 20, altUseTime: 28, knockback: 4.5f, armorPen: 24,
            mana: 11, altMana: 18, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 13.5f, width: 56, height: 56,
            primary: new Color(142, 32, 42), secondary: new Color(224, 208, 170), accent: new Color(255, 192, 94),
            backingTexture: TexStaff, castSound: "Split", altSound: "Las", impactSound: "Strike",
            pitch: 0.09f, primaryDust: DustID.GoldFlame, accentDust: DustID.Torch),

        // 23: Carcharodons — Outer-Dark Jaw-Saw (Lunging Jaw Cleave + Silent Void-Shark Ambush)
        new(23, InsigniaHoldKind.MeleeHeavy, DamageClass.Melee,
            baseDamage: 112, useTime: 19, altUseTime: 20, knockback: 6.5f, armorPen: 28,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 1f, width: 60, height: 60,
            primary: new Color(98, 110, 122), secondary: new Color(218, 222, 228), accent: new Color(114, 230, 228),
            backingTexture: TexChainaxe, castSound: "Saw", altSound: "Rush", impactSound: "Cleave",
            pitch: -0.09f, primaryDust: DustID.Blood, accentDust: DustID.Vortex),

        // 24: Imperial Guard — Cadia Volley-Autocannon (Heavy Autocannon + Basilisk Artillery Flare)
        new(24, InsigniaHoldKind.RangedHeavy, DamageClass.Ranged,
            baseDamage: 74, useTime: 15, altUseTime: 30, knockback: 5.5f, armorPen: 18,
            mana: 0, altMana: 0, usesBullets: true, ammoSaveChance: 0.35f,
            rarity: ItemRarityID.LightRed, valueGold: 6, shootSpeed: 17f, width: 62, height: 30,
            primary: new Color(76, 94, 62), secondary: new Color(168, 158, 124), accent: new Color(255, 186, 68),
            backingTexture: TexBolter, castSound: "Bolt", altSound: "Missile", impactSound: "Burst",
            pitch: -0.16f, primaryDust: DustID.Torch, accentDust: DustID.Smoke),

        // 25: Golden Guardians — Auramite Guardian-Spear (Fast Glaive Flurry + Integrated Bolter Salvo)
        new(25, InsigniaHoldKind.MeleePolearm, DamageClass.Melee,
            baseDamage: 126, useTime: 15, altUseTime: 16, knockback: 6.8f, armorPen: 30,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Cyan, valueGold: 10, shootSpeed: 18f, width: 68, height: 68,
            primary: new Color(224, 178, 56), secondary: new Color(178, 34, 44), accent: new Color(255, 244, 176),
            backingTexture: TexLance, castSound: "Cleave", altSound: "Bolt", impactSound: "Honours",
            pitch: 0.14f, primaryDust: DustID.GoldFlame, accentDust: DustID.Enchanted_Gold),

        // 26: Battle Sisters — Sanctum Brazier-Flamer (Holy Fire Stream + Miracle Flame Pillar)
        new(26, InsigniaHoldKind.MagicProjector, DamageClass.Magic,
            baseDamage: 78, useTime: 10, altUseTime: 28, knockback: 3.5f, armorPen: 20,
            mana: 7, altMana: 20, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 12f, width: 58, height: 32,
            primary: new Color(42, 38, 46), secondary: new Color(224, 214, 196), accent: new Color(255, 152, 54),
            backingTexture: TexMelta, castSound: "Melta", altSound: "Honours", impactSound: "Burst",
            pitch: 0.08f, primaryDust: DustID.Torch, accentDust: DustID.GoldFlame),

        // 27: Mechanists — Forge-World Galvanic Arc-Rifle (Chain Arc Slugs + Servo-Coil Pylon)
        new(27, InsigniaHoldKind.RangedRifle, DamageClass.Ranged,
            baseDamage: 94, useTime: 19, altUseTime: 26, knockback: 4.5f, armorPen: 26,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 19f, width: 64, height: 26,
            primary: new Color(142, 42, 36), secondary: new Color(196, 152, 74), accent: new Color(102, 232, 255),
            backingTexture: TexGauss, castSound: "Gauss", altSound: "Servo", impactSound: "Las",
            pitch: 0.10f, primaryDust: DustID.Electric, accentDust: DustID.IceTorch),

        // 28: Titans — God-Engine Sunfury Carbine (Thermal Shells + Charged Volcano Beam)
        new(28, InsigniaHoldKind.RangedHeavy, DamageClass.Ranged,
            baseDamage: 144, useTime: 28, altUseTime: 36, knockback: 9.0f, armorPen: 36,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Cyan, valueGold: 10, shootSpeed: 15.5f, width: 66, height: 36,
            primary: new Color(74, 78, 88), secondary: new Color(230, 174, 42), accent: new Color(255, 94, 48),
            backingTexture: TexMelta, castSound: "Overload", altSound: "Rift", impactSound: "Landing",
            pitch: -0.22f, primaryDust: DustID.SolarFlare, accentDust: DustID.Torch),

        // 29: Chaos — Eightfold Daemon-Reaver (Four-Aspect Cleave + Eightfold Chaos Star Field)
        new(29, InsigniaHoldKind.MeleeBlade, DamageClass.Melee,
            baseDamage: 126, useTime: 18, altUseTime: 28, knockback: 7.2f, armorPen: 32,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Cyan, valueGold: 10, shootSpeed: 1f, width: 66, height: 66,
            primary: new Color(46, 22, 46), secondary: new Color(198, 148, 54), accent: new Color(246, 72, 148),
            backingTexture: TexEviscerator, castSound: "Cleave", altSound: "Warp", impactSound: "Rift",
            pitch: -0.08f, primaryDust: DustID.Shadowflame, accentDust: DustID.CrimsonTorch),

        // 30: Hive — Synapse Venom-Lash (Bio-Whip Synapse Tag + Seeker Ripper Spores)
        new(30, InsigniaHoldKind.MeleeWhip, DamageClass.SummonMeleeSpeed,
            baseDamage: 92, useTime: 20, altUseTime: 22, knockback: 4.5f, armorPen: 20,
            mana: 0, altMana: 10, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Lime, valueGold: 8, shootSpeed: 14f, width: 58, height: 58,
            primary: new Color(104, 46, 124), secondary: new Color(224, 206, 166), accent: new Color(176, 246, 86),
            backingTexture: TexChainsword, castSound: "Chitin", altSound: "Spit", impactSound: "Burst",
            pitch: 0.08f, primaryDust: DustID.CursedTorch, accentDust: DustID.Venom),

        // 31: Tomb — Dynasty Gauss-Warscythe (Hyperphase Scythe + Cross-Cutting Gauss Obelisk)
        new(31, InsigniaHoldKind.MeleePolearm, DamageClass.Melee,
            baseDamage: 124, useTime: 19, altUseTime: 24, knockback: 6.5f, armorPen: 34,
            mana: 0, altMana: 0, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Yellow, valueGold: 9, shootSpeed: 1f, width: 66, height: 66,
            primary: new Color(34, 40, 44), secondary: new Color(148, 166, 152), accent: new Color(68, 252, 134),
            backingTexture: TexLance, castSound: "Gauss", altSound: "Warp", impactSound: "Las",
            pitch: -0.06f, primaryDust: DustID.GreenTorch, accentDust: DustID.TerraBlade),

        // 32: Orc Scrap — Waaagh! Kustom Choppa-Blasta (Scrap Dakka Storm + Rokkit Choppa Charge)
        new(32, InsigniaHoldKind.RangedHeavy, DamageClass.Ranged,
            baseDamage: 68, useTime: 12, altUseTime: 24, knockback: 5.8f, armorPen: 16,
            mana: 0, altMana: 0, usesBullets: true, ammoSaveChance: 0.40f,
            rarity: ItemRarityID.Pink, valueGold: 7, shootSpeed: 15f, width: 60, height: 34,
            primary: new Color(178, 40, 32), secondary: new Color(128, 124, 114), accent: new Color(255, 198, 56),
            backingTexture: TexSonic, castSound: "Bolt", altSound: "Roar", impactSound: "Burst",
            pitch: -0.12f, primaryDust: DustID.Torch, accentDust: DustID.Smoke),

        // 33: Blue Suits & Drones — Sept Rail-Drone Carbine (Markerlight Pulse + Synced Drone Rail-Beam)
        new(33, InsigniaHoldKind.SummonCommand, DamageClass.Summon,
            baseDamage: 108, useTime: 18, altUseTime: 26, knockback: 5.0f, armorPen: 30,
            mana: 0, altMana: 14, usesBullets: false, ammoSaveChance: 0f,
            rarity: ItemRarityID.Yellow, valueGold: 9, shootSpeed: 18f, width: 60, height: 28,
            primary: new Color(46, 114, 192), secondary: new Color(230, 236, 242), accent: new Color(96, 232, 255),
            backingTexture: TexLasgun, castSound: "Las", altSound: "Lock", impactSound: "Gauss",
            pitch: 0.14f, primaryDust: DustID.IceTorch, accentDust: DustID.Electric)
    ];

    public static InsigniaSpec Get(int factionId) =>
        (uint)factionId < (uint)All.Length ? All[factionId] : All[0];
}
