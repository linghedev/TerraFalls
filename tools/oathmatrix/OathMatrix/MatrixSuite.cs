using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Doctrines;
using Warhammer40kMod.Content.Projectiles;

namespace OathMatrix;

internal enum ProjKind
{
    NeutralBullet,
    PlasmaBolt,
    FieldRayLas,
    FieldRayGauss,
    FieldRayWarp,
    StormJavelin,
    PowerArc
}

internal enum MotionMode
{
    Grounded,
    Fast,
    Airborne
}

internal sealed class KillCase
{
    public string Scenario;
    public int NpcType = NPCID.Zombie;
    public int NpcLifeMax = 100;
    public int NpcLife = 100;
    public int NpcDefense = 6;
    public float NpcDx = 72f;
    public int NpcBuffId;
    public bool ApplyTerror;
    public bool ApplyLitany;
    public ProjKind Proj = ProjKind.NeutralBullet;
    public int ForceCrit = -1; // -1 disable crit, +1 force crit
    public int PlayerHp;       // 0 = full HP
    public MotionMode Motion = MotionMode.Grounded;
    public int ExpectedDelta;
}

internal sealed class KillMatrixSpec
{
    public LegionId Legion;
    public string Scope;
    public string LogicNote;
    public KillCase Deny;
    public KillCase Allow;
}

internal struct StatSnapshot
{
    public int Defense;
    public float Endurance;
    public float MoveSpeed;
    public int Aggro;
    public float JumpBoost;
    public int ManaMax;
    public float ManaCost;
    public float GenDmg;
    public float MeleeDmg;
    public float RangedDmg;
    public float MagicDmg;
    public float GenCrit;
    public float RangedCrit;
    public float GenSpd;
    public float MeleeSpd;
    public float GenPen;
    public float RangedPen;
    public bool ImmuneBurning;
    public bool ImmunePoison;
    public bool ImmuneVenom;
    public bool ImmuneConfused;
    public bool ImmuneCursed;
    public bool ImmuneShadow;
}

public sealed class MatrixLab : ModSystem
{
    internal static MatrixLab Current;
    private static OathMatrixGuard Guard => OathMatrixGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;

    private bool _selected, _entered;
    private int _menuTicks, _tick;
    private string _phase = "init";
    private int _phaseTick;
    private int _arenaX, _arenaY;
    private Vector2 _origin;

    private readonly List<NPC> _pinned = new();
    private bool _allowRealHurt;
    internal int ForceCritMode; // -1 disable, 0 natural, +1 force
    private MotionMode _motionMode = MotionMode.Grounded;
    private bool _holdMotion;

    // 24-legion judgment state
    private int _legionIdx;
    private int _subStep;
    private int _subTick;
    private int _progBefore;
    private NPC _activeTarget;
    private SampleOutcome _denyOut, _allowOut;
    private Dictionary<LegionId, KillMatrixSpec> _killSpecs;

    // Imperial Fists special state
    private Projectile _ifShield;
    private int _ifIntercepts0, _ifIntercepts1;

    // Emperor's Children special state
    private SampleOutcome _ecExtraOut;

    // Trait & armor state
    private StatSnapshot _baseAstartes, _baseTerminator;
    private bool _nlDayNoBonus;

    // Dark Angels heat state
    private int _heatStage;
    private int _heatTick;
    private bool _heatControlMelted, _heatDaBelowSurvived, _heatDaNoDoubleSub, _heatDaCrossMelted;
    private bool _heatDaTermSurvived, _heatDaUnequipMelted, _heatDaSwitchMelted, _heatDaNonOverchargeClamped;
    private float _heatAfterBelow, _heatNextTick;

    // Anti-farm trial taint state
    private NPC _taintNpc;
    private bool _taintFlagSeen;

    internal bool Running => Guard?.IsMatrix == true && _entered && !Main.gameMenu && !Guard.Done &&
                             Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.active;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal bool IsPinned(NPC npc) => npc != null && _pinned.Contains(npc);

    internal void OnMenuTick()
    {
        if (_selected || !Main.gameMenu) return;
        if (++_menuTicks >= 8 && Main.menuMode == 0)
        {
            _selected = true;
            string plrPath = Path.Combine(Main.SavePath, "Players", "Vanguard.plr");
            string wldPath = Path.Combine(Main.SavePath, "Worlds", "WrathField.wld");
            if (!File.Exists(plrPath)) throw new FileNotFoundException("Missing isolated player", plrPath);
            if (!File.Exists(wldPath)) throw new FileNotFoundException("Missing isolated world", wldPath);
            var pf = Player.GetFileData(plrPath, false);
            if (pf == null || pf.IsCloudSave) throw new InvalidOperationException("Invalid isolated player file");
            pf.SetAsActive();
            var wf = WorldFile.GetAllMetadata(wldPath, false);
            if (wf == null || wf.IsCloudSave || wf.Name != "WrathField")
                throw new InvalidOperationException("Invalid isolated world file");
            wf.SetAsActive();
            Guard.Log("matrix_launch", new { player = pf.Name, world = wf.Name });
            Main.menuMode = 10;
            WorldGen.playWorld();
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.IsMatrix != true || Main.netMode != NetmodeID.SinglePlayer) return;
        Main.autoSave = false;
        _entered = true;
        _tick = 0;
        _phase = "setup";
        _phaseTick = 0;
        Guard.Log("world_loaded", new { world = Main.worldName, lang = Language.ActiveCulture.Name });
    }

    private void SetPhase(string next)
    {
        _phase = next;
        _phaseTick = 0;
        _subStep = 0;
        _subTick = 0;
        _allowRealHurt = false;
        ForceCritMode = 0;
        _holdMotion = false;
        _motionMode = MotionMode.Grounded;
        Guard.Log("phase", new { next, tick = _tick });
    }

    private void ClearArena()
    {
        foreach (var n in Main.ActiveNPCs)
        {
            if (n.townNPC) continue;
            if (!n.friendly || _pinned.Contains(n))
                n.active = false;
        }
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.owner == Pilot.whoAmI || p.hostile || p.ModProjectile?.Mod.Name == "Warhammer40kMod")
                p.active = false;
        }
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (item != null && item.active && Vector2.DistanceSquared(item.Center, _origin) <= 1200f * 1200f)
                item.TurnToAir();
        }
        _pinned.Clear();
        _activeTarget = null;
        _ifShield = null;
    }

    private void EquipArmor(string prefix)
    {
        Pilot.armor[0] = new Item(Reflect.ItemType(prefix + "Helmet"));
        Pilot.armor[1] = new Item(Reflect.ItemType(prefix + "Breastplate"));
        Pilot.armor[2] = new Item(Reflect.ItemType(prefix + "Greaves"));
    }

    private void UnequipArmor()
    {
        for (int i = 0; i < 3; i++)
            Pilot.armor[i].TurnToAir();
    }

    private void ResetPlayerPosition(float dx = 0f, float dy = 0f)
    {
        Pilot.Bottom = _origin + new Vector2(dx, dy);
        Pilot.fallStart = (int)(Pilot.position.Y / 16f);
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
    }

    private void ResetOathState(uint honoredMask = 0u)
    {
        var op = Pilot.GetModPlayer<OathPlayer>();
        var tag = new TagCompound();
        if (honoredMask != 0u)
            tag["oathHonoredMask"] = (int)(honoredMask & LegionCatalog.AllMask);
        op.LoadData(tag);
    }

    private NPC SpawnTestNpc(int npcType, float dx, int lifeMax, int life, int defense)
    {
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)_origin.Y, npcType);
        if (slot >= Main.maxNPCs)
            throw new InvalidOperationException($"No NPC slot available for type {npcType}");
        NPC n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, 0f);
        if (lifeMax > 0) n.lifeMax = lifeMax;
        n.life = life > 0 ? Math.Min(life, n.lifeMax) : n.lifeMax;
        if (defense >= 0) n.defense = n.defDefense = defense;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = -1;
        _pinned.Add(n);
        return n;
    }

    private Projectile SpawnKillProj(ProjKind kind, NPC target, int damage = 800)
    {
        Vector2 pos = target.Center;
        Vector2 vel = new(0.5f, 0f);
        int type;
        float ai0 = 0f;

        switch (kind)
        {
            case ProjKind.PlasmaBolt:
                type = ModContent.ProjectileType<PlasmaBoltProjectile>();
                break;
            case ProjKind.FieldRayLas:
                type = ModContent.ProjectileType<FieldRay>();
                pos = target.Center - new Vector2(40f, 0f);
                vel = new Vector2(1f, 0f);
                ai0 = (float)RayKind.Las;
                break;
            case ProjKind.FieldRayGauss:
                type = ModContent.ProjectileType<FieldRay>();
                pos = target.Center - new Vector2(40f, 0f);
                vel = new Vector2(1f, 0f);
                ai0 = (float)RayKind.Gauss;
                break;
            case ProjKind.FieldRayWarp:
                type = ModContent.ProjectileType<FieldRay>();
                ai0 = (float)RayKind.Warp;
                break;
            case ProjKind.StormJavelin:
                type = ModContent.ProjectileType<StormJavelin>();
                break;
            case ProjKind.PowerArc:
                type = ModContent.ProjectileType<PowerArc>();
                vel = new Vector2(1f, 0f);
                break;
            default:
                type = ProjectileID.Bullet;
                break;
        }

        int id = Projectile.NewProjectile(Pilot.GetSource_FromThis(), pos, vel, type, damage, 0f, Pilot.whoAmI, ai0);
        if (id >= Main.maxProjectiles)
            throw new InvalidOperationException($"No projectile slot available for {kind}");
        Projectile p = Main.projectile[id];
        if (ForceCritMode < 0) p.CritChance = 0;
        else if (ForceCritMode > 0) p.CritChance = 100;
        return p;
    }

    private void BuildKillSpecs()
    {
        int necronType = Reflect.NpcType("NecronWarrior");
        int chaosType = Reflect.NpcType("ChaosSpaceMarine");
        int xenosType = Reflect.NpcType("TyranidHormagaunt");

        _killSpecs = new Dictionary<LegionId, KillMatrixSpec>
        {
            [LegionId.DarkAngels] = new()
            {
                Legion = LegionId.DarkAngels,
                Scope = "live_combat_hook",
                LogicNote = "Controlled arena 1-shot kills via Projectile.Damage -> OathPlayer.HandleResolvedHitInfo -> OathCombatNpc.OnKill.",
                Deny = new KillCase { Scenario = "Non-plasma Bullet kill on Zombie", Proj = ProjKind.NeutralBullet, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "PlasmaBoltProjectile kill on Zombie", Proj = ProjKind.PlasmaBolt, ExpectedDelta = 1 }
            },
            [LegionId.WhiteScars] = new()
            {
                Legion = LegionId.WhiteScars,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Controlled player velocity (0 vs 9.0 px/t >= 6.5) held at ModPlayer.PostUpdate before Projectile.Update -> real kill hook.",
                Deny = new KillCase { Scenario = "Stationary grounded kill (vel=0)", Motion = MotionMode.Grounded, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "High-speed kill (vel=9.0 >= 6.5)", Motion = MotionMode.Fast, ExpectedDelta = 1 }
            },
            [LegionId.SpaceWolves] = new()
            {
                Legion = LegionId.SpaceWolves,
                Scope = "live_combat_hook",
                LogicNote = "Controlled close-range Zombie kill without vs with BuffID.Frostburn through real combat hook.",
                Deny = new KillCase { Scenario = "Close kill (48px) without Frostburn/Bleed", NpcDx = 48f, NpcBuffId = 0, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Close kill (48px <= 176px) with Frostburn", NpcDx = 48f, NpcBuffId = BuffID.Frostburn, ExpectedDelta = 1 }
            },
            [LegionId.BloodAngels] = new()
            {
                Legion = LegionId.BloodAngels,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Controlled grounded vs airborne altitude (-110px, vy=-1.5) driving OathValidator.IsPlayerGrounded + kill hook.",
                Deny = new KillCase { Scenario = "Grounded kill (IsPlayerGrounded=true)", Motion = MotionMode.Grounded, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Airborne kill (110px above ground, vy=-1.5)", Motion = MotionMode.Airborne, ExpectedDelta = 1 }
            },
            [LegionId.IronHands] = new()
            {
                Legion = LegionId.IronHands,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Non-tough Zombie (100 HP, 6 DEF) vs real NecronWarrior (185 HP, 16 DEF) at >=50% HP via real kill hook.",
                Deny = new KillCase { Scenario = "Non-tough Zombie (100 HP, 6 DEF) at full HP", NpcType = NPCID.Zombie, NpcLifeMax = 100, NpcLife = 100, NpcDefense = 6, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Real NecronWarrior (185 HP, 16 DEF) at full HP", NpcType = necronType, NpcLifeMax = 0, NpcLife = 0, NpcDefense = -1, ExpectedDelta = 1 }
            },
            [LegionId.Salamanders] = new()
            {
                Legion = LegionId.Salamanders,
                Scope = "live_combat_hook",
                LogicNote = "Controlled Zombie kill without vs with BuffID.OnFire3 through real OathTargets.IsBurningOrOiled.",
                Deny = new KillCase { Scenario = "Kill Zombie without burn/oil debuff", NpcBuffId = 0, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill Zombie with BuffID.OnFire3", NpcBuffId = BuffID.OnFire3, ExpectedDelta = 1 }
            },
            [LegionId.RavenGuard] = new()
            {
                Legion = LegionId.RavenGuard,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Crit deterministically disabled vs forced via ModPlayer.ModifyHitNPCWithProj before real OathPlayer.HandleResolvedHitInfo.",
                Deny = new KillCase { Scenario = "Non-crit Bullet kill (DisableCrit)", ForceCrit = -1, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Guaranteed crit Bullet kill (SetCrit)", ForceCrit = 1, ExpectedDelta = 1 }
            },
            [LegionId.IronWarriors] = new()
            {
                Legion = LegionId.IronWarriors,
                Scope = "live_combat_hook",
                LogicNote = "Real FieldRay(Las) vs FieldRay(Gauss) 1-shot kill verifying P1-2 GaussFlayer -> OathHitFlags.SiegeWeapon mapping.",
                Deny = new KillCase { Scenario = "FieldRay(RayKind.Las) non-siege kill without Ichor", Proj = ProjKind.FieldRayLas, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "FieldRay(RayKind.Gauss) siege beam kill (P1-2)", Proj = ProjKind.FieldRayGauss, ExpectedDelta = 1 }
            },
            [LegionId.NightLords] = new()
            {
                Legion = LegionId.NightLords,
                Scope = "internal_api_reflection",
                LogicNote = "Daytime no-Terror deny vs daytime DoctrineCombatNpc.ApplyTerror(300) allow via reflection before real kill hook.",
                Deny = new KillCase { Scenario = "Daytime kill without TerrorTicks", ApplyTerror = false, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Daytime kill with DoctrineCombatNpc.ApplyTerror(300)", ApplyTerror = true, ExpectedDelta = 1 }
            },
            [LegionId.WorldEaters] = new()
            {
                Legion = LegionId.WorldEaters,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Controlled player HP (100% vs 60% <= 75%) with real Melee projectile StormJavelin through kill hook.",
                Deny = new KillCase { Scenario = "Melee StormJavelin kill at 100% HP (>75%)", Proj = ProjKind.StormJavelin, PlayerHp = 0, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Melee StormJavelin kill at 60% HP (240/400 <= 75%)", Proj = ProjKind.StormJavelin, PlayerHp = 240, ExpectedDelta = 1 }
            },
            [LegionId.DeathGuard] = new()
            {
                Legion = LegionId.DeathGuard,
                Scope = "live_combat_hook",
                LogicNote = "Controlled Zombie kill without vs with BuffID.Venom through real OathTargets.IsToxicOrBlighted.",
                Deny = new KillCase { Scenario = "Kill Zombie without toxic/blight debuff", NpcBuffId = 0, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill Zombie with BuffID.Venom", NpcBuffId = BuffID.Venom, ExpectedDelta = 1 }
            },
            [LegionId.ThousandSons] = new()
            {
                Legion = LegionId.ThousandSons,
                Scope = "live_combat_hook",
                LogicNote = "Ranged Bullet vs Magic FieldRay(RayKind.Warp) verifying ResolveProjectileDamageKind Magic flag + kill hook.",
                Deny = new KillCase { Scenario = "Ranged Bullet kill (non-Magic)", Proj = ProjKind.NeutralBullet, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Magic FieldRay(RayKind.Warp) kill", Proj = ProjKind.FieldRayWarp, ExpectedDelta = 1 }
            },
            [LegionId.SonsOfHorus] = new()
            {
                Legion = LegionId.SonsOfHorus,
                Scope = "live_combat_hook",
                LogicNote = "Zombie with lifeMax=150 (<300) vs elite lifeMax=350 (>=300) through real SpeartipPoints kill hook.",
                Deny = new KillCase { Scenario = "Non-boss Zombie with lifeMax=150 (<300)", NpcLifeMax = 150, NpcLife = 150, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Elite Zombie with lifeMax=350 (>=300)", NpcLifeMax = 350, NpcLife = 350, ExpectedDelta = 1 }
            },
            [LegionId.WordBearers] = new()
            {
                Legion = LegionId.WordBearers,
                Scope = "internal_api_reflection",
                LogicNote = "No-curse deny vs Litany-only (DoctrineCombatNpc.ApplyLitany via reflection) verifying P0-1 OnKill ordering preservation.",
                Deny = new KillCase { Scenario = "Kill Zombie without Litany/ShadowFlame/CursedInferno", ApplyLitany = false, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill Zombie with LitanyTicks only (P0-1 regression)", ApplyLitany = true, ExpectedDelta = 1 }
            },
            [LegionId.AlphaLegion] = new()
            {
                Legion = LegionId.AlphaLegion,
                Scope = "live_combat_hook",
                LogicNote = "Close-range (72px < 352px) vs long-range (440px >= 352px) Bullet kill through real distance attribution.",
                Deny = new KillCase { Scenario = "Close-range Bullet kill (72px < 352px)", NpcDx = 72f, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Long-range Bullet kill (440px >= 352px)", NpcDx = 440f, ExpectedDelta = 1 }
            },
            [LegionId.BlackTemplars] = new()
            {
                Legion = LegionId.BlackTemplars,
                Scope = "live_combat_hook",
                LogicNote = "Non-Imperial Melee StormJavelin vs Imperial Melee PowerArc verifying OathHitFlags.ImperialMelee.",
                Deny = new KillCase { Scenario = "Non-Imperial Melee StormJavelin kill", Proj = ProjKind.StormJavelin, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Imperial Melee PowerArc kill", Proj = ProjKind.PowerArc, ExpectedDelta = 1 }
            },
            [LegionId.GreyKnights] = new()
            {
                Legion = LegionId.GreyKnights,
                Scope = "live_combat_hook",
                LogicNote = "Real TyranidHormagaunt (non-Chaos) vs ChaosSpaceMarine through OathTargets.IsChaosOrDaemon.",
                Deny = new KillCase { Scenario = "Kill non-Chaos TyranidHormagaunt", NpcType = xenosType, NpcLifeMax = 0, NpcLife = 0, NpcDefense = -1, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill ChaosSpaceMarine", NpcType = chaosType, NpcLifeMax = 0, NpcLife = 0, NpcDefense = -1, ExpectedDelta = 1 }
            },
            [LegionId.Deathwatch] = new()
            {
                Legion = LegionId.Deathwatch,
                Scope = "live_combat_hook",
                LogicNote = "Real ChaosSpaceMarine (non-Xenos) vs TyranidHormagaunt through OathTargets.IsXenos.",
                Deny = new KillCase { Scenario = "Kill non-Xenos ChaosSpaceMarine", NpcType = chaosType, NpcLifeMax = 0, NpcLife = 0, NpcDefense = -1, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill TyranidHormagaunt (Xenos)", NpcType = xenosType, NpcLifeMax = 0, NpcLife = 0, NpcDefense = -1, ExpectedDelta = 1 }
            },
            [LegionId.BlackLegion] = new()
            {
                Legion = LegionId.BlackLegion,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Non-boss Zombie deny vs real NPCID.KingSlime (npc.boss=true, pre-lowered to 50 HP) kill via real OnKill hook.",
                Deny = new KillCase { Scenario = "Kill non-boss Zombie", NpcType = NPCID.Zombie, NpcLifeMax = 100, NpcLife = 100, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Kill real boss NPCID.KingSlime (50 HP)", NpcType = NPCID.KingSlime, NpcLifeMax = 0, NpcLife = 50, NpcDefense = 0, ExpectedDelta = 1 }
            },
            [LegionId.BloodRavens] = new()
            {
                Legion = LegionId.BloodRavens,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Non-crit Bullet deny vs guaranteed crit Bullet allow via ModPlayer.ModifyHitNPCWithProj -> real kill hook.",
                Deny = new KillCase { Scenario = "Non-crit Ranged Bullet kill without Prescience", ForceCrit = -1, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Ranged Crit Bullet kill (SetCrit)", ForceCrit = 1, ExpectedDelta = 1 }
            },
            [LegionId.Carcharodons] = new()
            {
                Legion = LegionId.Carcharodons,
                Scope = "controlled_state_plus_real_judgment",
                LogicNote = "Full-HP 1-shot Melee deny vs <=50% HP (40/100) wounded Melee allow verifying pre-hit TargetWounded capture.",
                Deny = new KillCase { Scenario = "Full-HP (100/100) 1-shot Melee StormJavelin kill", Proj = ProjKind.StormJavelin, NpcLifeMax = 100, NpcLife = 100, ExpectedDelta = 0 },
                Allow = new KillCase { Scenario = "Wounded (40/100 <= 50%) Melee StormJavelin kill", Proj = ProjKind.StormJavelin, NpcLifeMax = 100, NpcLife = 40, ExpectedDelta = 1 }
            }
        };
    }

    private void SetupArena()
    {
        _arenaX = Main.spawnTileX + 140;
        _arenaY = (int)Main.worldSurface - 32;
        if (!WorldGen.InWorld(_arenaX, _arenaY, 100))
            throw new InvalidOperationException("Arena out of world bounds");

        _origin = new Vector2(_arenaX * 16 + 8, _arenaY * 16);
        Main.dayTime = true;
        Main.time = 36000;
        Main.raining = false;
        Main.rainTime = 0;

        for (int i = _arenaX - 80; i <= _arenaX + 80; i++)
        {
            for (int j = _arenaY - 55; j <= _arenaY + 4; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (j >= _arenaY)
                {
                    t.HasTile = true;
                    t.TileType = (ushort)(j == _arenaY ? TileID.Grass : TileID.Dirt);
                }
            }
        }
        for (int i = _arenaX - 78; i <= _arenaX + 78; i++)
            WorldGen.SquareTileFrame(i, _arenaY);

        Guard.RecordPreset("arena_flat_surface",
            "Flattened isolated test arena floor & sky clearance inside obj/oathmatrix-* save only",
            new { tileX = _arenaX, tileY = _arenaY, spanX = 160, clearHeight = 55 });

        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.statMana = Pilot.statManaMax = 200;
        Pilot.inventory[0].TurnToAir();
        Pilot.selectedItem = 0;
        EquipArmor("Astartes");
        ResetPlayerPosition();

        // Permanently unlock all 24 legions on the isolated character without enabling DebugUnlockAll
        // so real OathValidator.CanAdvanceOath runs cleanly for every legion.
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        dp.LoadData(new TagCompound
        {
            ["unlockedMask"] = (int)LegionCatalog.AllMask,
            ["selectedLegion"] = (int)LegionId.Ultramarines
        });
        ResetOathState(0u);

        bool allUnlocked = Enumerable.Range(0, LegionCatalog.Count).All(i => dp.IsPermanentlyUnlocked((LegionId)i));
        Guard.RecordPreset("oathmatrix_unlock_all_permanent",
            "Seeded DoctrinePlayer.LoadData with AllMask on isolated Vanguard (DebugUnlockAll=false) to allow real oath tracking for all 24 legions",
            new { unlockedCount = dp.CountUnlocked(), allUnlocked });

        BuildKillSpecs();
    }

    internal void ApplyMotionHold(Player player)
    {
        if (!Running || !_holdMotion || player.whoAmI != Main.myPlayer) return;
        switch (_motionMode)
        {
            case MotionMode.Fast:
                player.Bottom = _origin;
                player.velocity = new Vector2(9f, 0f);
                break;
            case MotionMode.Airborne:
                player.Bottom = _origin + new Vector2(0f, -110f);
                player.velocity = new Vector2(0f, -1.5f);
                break;
            default:
                player.Bottom = _origin;
                player.velocity = Vector2.Zero;
                break;
        }
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _phaseTick++;
            if (_tick > 4500)
            {
                Guard.RecordCheck("timeout", "harness", "live_combat_hook", false, $"Timed out in phase {_phase} (legion={_legionIdx}, step={_subStep}) at tick {_tick}");
                Guard.WriteResult(false, "OathMatrix suite timed out");
                Main.instance.Exit();
                return;
            }

            Main.hasFocus = true;
            if (!_allowRealHurt)
            {
                Pilot.immune = true;
                Pilot.immuneTime = 4;
                Pilot.immuneNoBlink = true;
            }

            switch (_phase)
            {
                case "setup":
                    if (_phaseTick == 8) SetupArena();
                    else if (_phaseTick == 14)
                    {
                        _legionIdx = 0;
                        SetPhase("judgments");
                    }
                    break;
                case "judgments":
                    TickJudgments();
                    break;
                case "trait_baseline":
                    TickTraitBaseline();
                    break;
                case "trait_sweep":
                    TickTraitSweep();
                    break;
                case "armor_and_switch":
                    TickArmorAndSwitch();
                    break;
                case "dark_angels_heat":
                    TickDarkAngelsHeat();
                    break;
                case "anti_farm_and_save":
                    TickAntiFarmAndSave();
                    break;
                case "done":
                    FinishSuite();
                    break;
            }
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", "harness", "live_combat_hook", false, $"Phase={_phase}, legion={_legionIdx}, step={_subStep}: {ex}");
            Guard.WriteResult(false, ex.ToString());
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // SUITE 1: 24-Legion Oath Judgment Matrix (Allow + Deny per Legion)
    // =========================================================================

    private void TickJudgments()
    {
        if (_legionIdx >= LegionCatalog.Count)
        {
            ClearArena();
            bool all24 = Guard.LegionJudgments.Count == LegionCatalog.Count;
            Guard.RecordCheck("oath_matrix_24_complete", "oath_judgment", "live_combat_hook", all24,
                $"covered={Guard.LegionJudgments.Count}/24, passed={Guard.LegionJudgments.Count(j => j.passed)}/24");
            SetPhase("trait_baseline");
            return;
        }

        LegionId legion = (LegionId)_legionIdx;
        if (legion == LegionId.ImperialFists)
            TickImperialFistsJudgment();
        else if (legion == LegionId.Ultramarines)
            TickUltramarinesJudgment();
        else if (legion == LegionId.EmperorsChildren)
            TickEmperorsChildrenJudgment();
        else
            TickStandardKillJudgment(legion);
    }

    private void TickStandardKillJudgment(LegionId legion)
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        var spec = _killSpecs[legion];
        _subTick++;

        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ClearArena();
                EquipArmor("Astartes");
                Main.dayTime = true;
                Main.time = 36000;
                ResetPlayerPosition();
                Pilot.statLife = spec.Deny.PlayerHp > 0 ? spec.Deny.PlayerHp : Pilot.statLifeMax2;
                dp.RequestSelectLegion(legion);
                _motionMode = spec.Deny.Motion;
                _holdMotion = true;
            }
            else if (_subTick >= 3)
            {
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 1)
        {
            _progBefore = op.Progress(legion);
            _activeTarget = SpawnTestNpc(spec.Deny.NpcType, spec.Deny.NpcDx, spec.Deny.NpcLifeMax, spec.Deny.NpcLife, spec.Deny.NpcDefense);
            ApplyTargetMarkers(_activeTarget, spec.Deny);
            ForceCritMode = spec.Deny.ForceCrit;
            SpawnKillProj(spec.Deny.Proj, _activeTarget);
            _subStep = 2;
            _subTick = 0;
            return;
        }

        if (_subStep == 2)
        {
            if (_activeTarget.active && _subTick < 20)
                return;

            bool died = !_activeTarget.active;
            int after = op.Progress(legion);
            int delta = after - _progBefore;
            _denyOut = new SampleOutcome
            {
                scenario = spec.Deny.Scenario,
                before = _progBefore,
                after = after,
                delta = delta,
                expectedDelta = spec.Deny.ExpectedDelta,
                passed = died && delta == spec.Deny.ExpectedDelta,
                detail = $"targetDied={died}, progress={_progBefore}->{after}"
            };

            ClearArena();
            ForceCritMode = 0;
            _holdMotion = false;
            _subStep = 3;
            _subTick = 0;
            return;
        }

        if (_subStep == 3)
        {
            if (_subTick == 1)
            {
                ResetPlayerPosition();
                Pilot.statLife = spec.Allow.PlayerHp > 0 ? spec.Allow.PlayerHp : Pilot.statLifeMax2;
                _motionMode = spec.Allow.Motion;
                _holdMotion = true;
            }
            else if (_subTick >= 3)
            {
                _subStep = 4;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 4)
        {
            _progBefore = op.Progress(legion);
            _activeTarget = SpawnTestNpc(spec.Allow.NpcType, spec.Allow.NpcDx, spec.Allow.NpcLifeMax, spec.Allow.NpcLife, spec.Allow.NpcDefense);
            ApplyTargetMarkers(_activeTarget, spec.Allow);
            ForceCritMode = spec.Allow.ForceCrit;
            SpawnKillProj(spec.Allow.Proj, _activeTarget);
            _subStep = 5;
            _subTick = 0;
            return;
        }

        if (_subStep == 5)
        {
            if (_activeTarget.active && _subTick < 20)
                return;

            bool died = !_activeTarget.active;
            int after = op.Progress(legion);
            int delta = after - _progBefore;
            _allowOut = new SampleOutcome
            {
                scenario = spec.Allow.Scenario,
                before = _progBefore,
                after = after,
                delta = delta,
                expectedDelta = spec.Allow.ExpectedDelta,
                passed = died && delta == spec.Allow.ExpectedDelta,
                detail = $"targetDied={died}, progress={_progBefore}->{after}"
            };

            bool ok = _denyOut.passed && _allowOut.passed;
            var rec = new LegionJudgmentRecord
            {
                id = (int)legion,
                legion = legion.ToString(),
                target = op.Target(legion),
                scope = spec.Scope,
                logicOnlyNote = spec.LogicNote,
                passed = ok,
                deny = _denyOut,
                allow = _allowOut
            };
            Guard.LegionJudgments.Add(rec);
            Guard.RecordCheck($"oath_judge_{(int)legion:D2}_{legion}", "oath_judgment", spec.Scope, ok,
                $"deny[{_denyOut.delta}/{_denyOut.expectedDelta} ok={_denyOut.passed}] allow[{_allowOut.delta}/{_allowOut.expectedDelta} ok={_allowOut.passed}]");

            ClearArena();
            Pilot.statLife = Pilot.statLifeMax2;
            ForceCritMode = 0;
            _holdMotion = false;
            _motionMode = MotionMode.Grounded;
            _legionIdx++;
            _subStep = 0;
            _subTick = 0;
        }
    }

    private void ApplyTargetMarkers(NPC target, KillCase spec)
    {
        if (spec.NpcBuffId > 0)
            target.AddBuff(spec.NpcBuffId, 300);
        if (spec.ApplyTerror || spec.ApplyLitany)
        {
            var docNpc = target.GetGlobalNPC<DoctrineCombatNpc>();
            if (spec.ApplyTerror)
                Reflect.CallRequired(docNpc, "ApplyTerror", 300);
            if (spec.ApplyLitany)
                Reflect.CallRequired(docNpc, "ApplyLitany", 270, Pilot.whoAmI, 40, 1);
        }
    }

    // Legion #3: Imperial Fists — Real DoctrineZoneProj + OathProjectileTracker PreAI/PostAI trap filter vs hostile intercept
    private void TickImperialFistsJudgment()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        _subTick++;

        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ClearArena();
                EquipArmor("Astartes");
                ResetPlayerPosition();
                Pilot.statLife = Pilot.statLifeMax2;
                dp.RequestSelectLegion(LegionId.ImperialFists);
                _holdMotion = true;
                _motionMode = MotionMode.Grounded;
            }
            else if (_subTick == 3)
            {
                // Valid nearby combat NPC required by OathValidator.HasNearbyValidCombatNpc(1800f)
                SpawnTestNpc(NPCID.Zombie, 180f, 200, 200, 6);
                int sid = Projectile.NewProjectile(
                    Pilot.GetSource_FromThis(),
                    Pilot.Center + new Vector2(54f, 0f),
                    Vector2.Zero,
                    ModContent.ProjectileType<DoctrineZoneProj>(),
                    50, 0f, Pilot.whoAmI,
                    (float)LegionId.ImperialFists, 1f, 0f);
                _ifShield = Main.projectile[sid];
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 1)
        {
            if (_subTick < 2) return;
            _progBefore = op.Progress(LegionId.ImperialFists);
            _ifIntercepts0 = Reflect.Get<int>(_ifShield.ModProjectile, "InterceptCount", -1);
            int tid = Projectile.NewProjectile(
                new EntitySource_WorldEvent("oathmatrix"),
                _ifShield.Center,
                new Vector2(0.01f, 0f),
                ProjectileID.PoisonDartTrap,
                30, 0f, Main.myPlayer);
            Projectile trap = Main.projectile[tid];
            trap.hostile = true;
            trap.friendly = false;
            trap.trap = true;
            _subStep = 2;
            _subTick = 0;
            return;
        }

        if (_subStep == 2)
        {
            if (_subTick < 4) return;
            _ifIntercepts1 = Reflect.Get<int>(_ifShield.ModProjectile, "InterceptCount", -1);
            int afterTrap = op.Progress(LegionId.ImperialFists);
            int deltaTrap = afterTrap - _progBefore;
            bool interceptedTrap = _ifIntercepts1 > _ifIntercepts0;
            _denyOut = new SampleOutcome
            {
                scenario = "Phalanx Bastion intercepts PoisonDartTrap (trap=true) near valid combat NPC",
                before = _progBefore,
                after = afterTrap,
                delta = deltaTrap,
                expectedDelta = 0,
                passed = _ifShield.active && interceptedTrap && deltaTrap == 0,
                detail = $"shieldActive={_ifShield.active}, intercepts={_ifIntercepts0}->{_ifIntercepts1}, progress={_progBefore}->{afterTrap}"
            };

            _progBefore = afterTrap;
            int hid = Projectile.NewProjectile(
                new EntitySource_WorldEvent("oathmatrix"),
                _ifShield.Center,
                new Vector2(0.01f, 0f),
                ModContent.ProjectileType<ChaosBoltProjectile>(),
                30, 0f, Main.myPlayer);
            Projectile hostile = Main.projectile[hid];
            hostile.hostile = true;
            hostile.friendly = false;
            hostile.trap = false;
            _subStep = 3;
            _subTick = 0;
            return;
        }

        if (_subStep == 3)
        {
            if (_subTick < 4) return;
            int intercepts2 = Reflect.Get<int>(_ifShield.ModProjectile, "InterceptCount", -1);
            int afterHostile = op.Progress(LegionId.ImperialFists);
            int deltaHostile = afterHostile - _progBefore;
            bool interceptedHostile = intercepts2 > _ifIntercepts1;
            _allowOut = new SampleOutcome
            {
                scenario = "Phalanx Bastion intercepts hostile ChaosBoltProjectile near valid combat NPC",
                before = _progBefore,
                after = afterHostile,
                delta = deltaHostile,
                expectedDelta = 1,
                passed = _ifShield.active && interceptedHostile && deltaHostile == 1,
                detail = $"shieldActive={_ifShield.active}, intercepts={_ifIntercepts1}->{intercepts2}, progress={_progBefore}->{afterHostile}"
            };

            bool ok = _denyOut.passed && _allowOut.passed;
            Guard.LegionJudgments.Add(new LegionJudgmentRecord
            {
                id = (int)LegionId.ImperialFists,
                legion = LegionId.ImperialFists.ToString(),
                target = op.Target(LegionId.ImperialFists),
                scope = "live_combat_hook",
                logicOnlyNote = "Real DoctrineZoneProj + OathProjectileTracker PreAI/PostAI with controlled trap & hostile projectiles (not live siege).",
                passed = ok,
                deny = _denyOut,
                allow = _allowOut
            });
            Guard.RecordCheck("oath_judge_03_ImperialFists", "oath_judgment", "live_combat_hook", ok,
                $"denyTrap[{_denyOut.detail}] allowHostile[{_allowOut.detail}]");

            ClearArena();
            _holdMotion = false;
            _legionIdx++;
            _subStep = 0;
            _subTick = 0;
        }
    }

    // Legion #6: Ultramarines — Real OathSystem.PostUpdateEverything() with Crusade Sandbox vs Real defense victory
    private void TickUltramarinesJudgment()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        var world = Crusade.World;
        _subTick++;

        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ClearArena();
                EquipArmor("Astartes");
                ResetPlayerPosition();
                Pilot.statLife = Pilot.statLifeMax2;
                dp.RequestSelectLegion(LegionId.Ultramarines);
                if (world.Active || world.Ending)
                    world.ClearWorld();
            }
            else if (_subTick == 3)
            {
                _progBefore = op.Progress(LegionId.Ultramarines);
                Reflect.CallRequired(world, "Start", Pilot, Front.Hive, true, (Vector2?)_origin);
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 1)
        {
            if (_subTick == 2)
            {
                if (!world.Active || !world.Sandbox)
                    throw new InvalidOperationException($"Expected active Sandbox Crusade, got Active={world.Active}, Sandbox={world.Sandbox}");
                Reflect.CallRequired(world, "Finish", true);
                _subStep = 2;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 2)
        {
            if (_subTick < 3) return;
            int afterSandbox = op.Progress(LegionId.Ultramarines);
            int deltaSandbox = afterSandbox - _progBefore;
            _denyOut = new SampleOutcome
            {
                scenario = "Crusade Front Defense victory with Sandbox=true (practice defense)",
                before = _progBefore,
                after = afterSandbox,
                delta = deltaSandbox,
                expectedDelta = 0,
                passed = world.Stage == AssaultPhase.Won && deltaSandbox == 0 && !op.Honored(LegionId.Ultramarines),
                detail = $"stage={world.Stage}, serial={world.Serial}, progress={_progBefore}->{afterSandbox}"
            };

            // ResetTest preserves Serial monotonically so the next real defense gets a fresh Serial.
            Reflect.CallRequired(world, "ResetTest");
            _subStep = 3;
            _subTick = 0;
            return;
        }

        if (_subStep == 3)
        {
            if (_subTick == 2)
            {
                _progBefore = op.Progress(LegionId.Ultramarines);
                Reflect.CallRequired(world, "Start", Pilot, Front.Hive, false, (Vector2?)_origin);
                _subStep = 4;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 4)
        {
            if (_subTick == 2)
            {
                if (!world.Active || world.Sandbox)
                    throw new InvalidOperationException($"Expected active real Crusade, got Active={world.Active}, Sandbox={world.Sandbox}");
                Reflect.CallRequired(world, "Finish", true);
                _subStep = 5;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 5)
        {
            if (_subTick < 3) return;
            int afterReal = op.Progress(LegionId.Ultramarines);
            int deltaReal = afterReal - _progBefore;
            bool honoredNow = op.Honored(LegionId.Ultramarines);
            _allowOut = new SampleOutcome
            {
                scenario = "Crusade Front Defense victory with Sandbox=false while armored within Beacon radius",
                before = _progBefore,
                after = afterReal,
                delta = deltaReal,
                expectedDelta = 1,
                passed = world.Stage == AssaultPhase.Won && deltaReal == 1 && honoredNow,
                detail = $"stage={world.Stage}, serial={world.Serial}, progress={_progBefore}->{afterReal}, honored={honoredNow}"
            };

            bool ok = _denyOut.passed && _allowOut.passed;
            Guard.LegionJudgments.Add(new LegionJudgmentRecord
            {
                id = (int)LegionId.Ultramarines,
                legion = LegionId.Ultramarines.ToString(),
                target = op.Target(LegionId.Ultramarines),
                scope = "internal_api_reflection",
                logicOnlyNote = "Triggered Crusade.Start/Finish/ResetTest via reflection -> real OathSystem.PostUpdateEverything() settlement (did not play 3 full defense waves).",
                passed = ok,
                deny = _denyOut,
                allow = _allowOut
            });
            Guard.RecordCheck("oath_judge_06_Ultramarines", "oath_judgment", "internal_api_reflection", ok,
                $"denySandbox[{_denyOut.detail}] allowReal[{_allowOut.detail}]");

            world.ClearWorld();
            ClearArena();
            // Clear Ultramarines honor so subsequent judgment checks run with zero active passive bonuses.
            ResetOathState(0u);
            _legionIdx++;
            _subStep = 0;
            _subTick = 0;
        }
    }

    // Legion #9: Emperor's Children — Unarmored deny + Armored unscathed allow + Real Player.Hurt streak reset
    private void TickEmperorsChildrenJudgment()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        _subTick++;

        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ClearArena();
                UnequipArmor();
                ResetPlayerPosition();
                Pilot.statLife = Pilot.statLifeMax2;
                dp.RequestSelectLegion(LegionId.EmperorsChildren);
                _holdMotion = true;
                _motionMode = MotionMode.Grounded;
            }
            else if (_subTick == 3)
            {
                _progBefore = op.Progress(LegionId.EmperorsChildren);
                _activeTarget = SpawnTestNpc(NPCID.Zombie, 72f, 100, 100, 6);
                ForceCritMode = -1;
                SpawnKillProj(ProjKind.NeutralBullet, _activeTarget);
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 1)
        {
            if (_activeTarget.active && _subTick < 20) return;
            bool died = !_activeTarget.active;
            int after = op.Progress(LegionId.EmperorsChildren);
            _denyOut = new SampleOutcome
            {
                scenario = "Kill Zombie while unarmored (no Power Armor)",
                before = _progBefore,
                after = after,
                delta = after - _progBefore,
                expectedDelta = 0,
                passed = died && after == _progBefore,
                detail = $"targetDied={died}, progress={_progBefore}->{after}"
            };

            ClearArena();
            EquipArmor("Astartes");
            Pilot.statLife = Pilot.statLifeMax2;
            _subStep = 2;
            _subTick = 0;
            return;
        }

        if (_subStep == 2)
        {
            if (_subTick < 3) return;
            _progBefore = op.Progress(LegionId.EmperorsChildren);
            _activeTarget = SpawnTestNpc(NPCID.Zombie, 72f, 100, 100, 6);
            ForceCritMode = -1;
            SpawnKillProj(ProjKind.NeutralBullet, _activeTarget);
            _subStep = 3;
            _subTick = 0;
            return;
        }

        if (_subStep == 3)
        {
            if (_activeTarget.active && _subTick < 20) return;
            bool died = !_activeTarget.active;
            int after = op.Progress(LegionId.EmperorsChildren);
            _allowOut = new SampleOutcome
            {
                scenario = "Unscathed kill while armored in Astartes set",
                before = _progBefore,
                after = after,
                delta = after - _progBefore,
                expectedDelta = 1,
                passed = died && after - _progBefore == 1,
                detail = $"targetDied={died}, progress={_progBefore}->{after}"
            };

            // Trigger real Player.Hurt -> OathPlayer.OnHurt -> ServerBreakUnscathedStreak()
            int beforeHurt = after;
            int hpBefore = Pilot.statLife;
            _allowRealHurt = true;
            Pilot.immune = false;
            Pilot.immuneTime = 0;
            Pilot.Hurt(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("oathmatrix_streak_break")),
                90, -1, pvp: false, quiet: true, dodgeable: false);
            _allowRealHurt = false;
            int hpAfter = Pilot.statLife;
            int afterHurt = op.Progress(LegionId.EmperorsChildren);
            _ecExtraOut = new SampleOutcome
            {
                scenario = "Real Player.Hurt breaks unscathed streak (1 -> 0)",
                before = beforeHurt,
                after = afterHurt,
                delta = afterHurt - beforeHurt,
                expectedDelta = -beforeHurt,
                passed = hpAfter < hpBefore && afterHurt == 0,
                detail = $"hp={hpBefore}->{hpAfter}, progress={beforeHurt}->{afterHurt}"
            };

            bool ok = _denyOut.passed && _allowOut.passed && _ecExtraOut.passed;
            Guard.LegionJudgments.Add(new LegionJudgmentRecord
            {
                id = (int)LegionId.EmperorsChildren,
                legion = LegionId.EmperorsChildren.ToString(),
                target = op.Target(LegionId.EmperorsChildren),
                scope = "live_combat_hook",
                logicOnlyNote = "Real unarmored deny, armored kill allow, and real Player.Hurt -> OathPlayer.OnHurt streak reset.",
                passed = ok,
                deny = _denyOut,
                allow = _allowOut,
                extra = _ecExtraOut
            });
            Guard.RecordCheck("oath_judge_09_EmperorsChildren", "oath_judgment", "live_combat_hook", ok,
                $"denyUnarmored[{_denyOut.detail}] allow[{_allowOut.detail}] hurtReset[{_ecExtraOut.detail}]");

            ClearArena();
            Pilot.statLife = Pilot.statLifeMax2;
            ForceCritMode = 0;
            _holdMotion = false;
            _legionIdx++;
            _subStep = 0;
            _subTick = 0;
        }
    }

    // =========================================================================
    // SUITE 2: 24-Legion Trait Following, Non-Stacking, Armor Sets & Unequip
    // =========================================================================

    private static StatSnapshot CaptureStats(Player p) => new()
    {
        Defense = p.statDefense,
        Endurance = p.endurance,
        MoveSpeed = p.moveSpeed,
        Aggro = p.aggro,
        JumpBoost = p.jumpSpeedBoost,
        ManaMax = p.statManaMax2,
        ManaCost = p.manaCost,
        GenDmg = p.GetDamage(DamageClass.Generic).Additive,
        MeleeDmg = p.GetDamage(DamageClass.Melee).Additive,
        RangedDmg = p.GetDamage(DamageClass.Ranged).Additive,
        MagicDmg = p.GetDamage(DamageClass.Magic).Additive,
        GenCrit = p.GetCritChance(DamageClass.Generic),
        RangedCrit = p.GetCritChance(DamageClass.Ranged),
        GenSpd = p.GetAttackSpeed(DamageClass.Generic),
        MeleeSpd = p.GetAttackSpeed(DamageClass.Melee),
        GenPen = p.GetArmorPenetration(DamageClass.Generic),
        RangedPen = p.GetArmorPenetration(DamageClass.Ranged),
        ImmuneBurning = p.buffImmune[BuffID.Burning],
        ImmunePoison = p.buffImmune[BuffID.Poisoned],
        ImmuneVenom = p.buffImmune[BuffID.Venom],
        ImmuneConfused = p.buffImmune[BuffID.Confused],
        ImmuneCursed = p.buffImmune[BuffID.CursedInferno],
        ImmuneShadow = p.buffImmune[BuffID.ShadowFlame]
    };

    private static int CountActiveBonuses(OathPlayer op)
    {
        int count = 0;
        for (int i = 0; i < LegionCatalog.Count; i++)
            if (op.IsActiveBonus((LegionId)i)) count++;
        return count;
    }

    private void TickTraitBaseline()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();

        if (_phaseTick == 1)
        {
            ClearArena();
            Main.dayTime = true;
            Main.time = 36000;
            Pilot.inventory[0].TurnToAir();
            Pilot.selectedItem = 0;
            Pilot.statLife = Pilot.statLifeMax2;
            ResetPlayerPosition();
            _holdMotion = true;
            _motionMode = MotionMode.Grounded;
            ResetOathState(0u);
            EquipArmor("Astartes");
            dp.RequestSelectLegion(LegionId.Ultramarines);
        }
        else if (_phaseTick == 5)
        {
            _baseAstartes = CaptureStats(Pilot);
            EquipArmor("Terminator");
        }
        else if (_phaseTick == 9)
        {
            _baseTerminator = CaptureStats(Pilot);
            EquipArmor("Astartes");
            Pilot.statLife = Pilot.statLifeMax2;
            ResetOathState(LegionCatalog.AllMask);
            Guard.RecordPreset("oathmatrix_honor_all_for_trait_sweep",
                "Seeded OathPlayer.LoadData with AllMask on isolated character to verify all 24 traits, non-stacking, and armor-set guards",
                new { completedCount = op.CompletedCount });
        }
        else if (_phaseTick == 12)
        {
            bool seedOk = op.CompletedCount == 24;
            Guard.RecordCheck("trait_baseline_and_honor_seed", "trait_matrix", "controlled_state_plus_real_judgment", seedOk,
                $"completedCount={op.CompletedCount}, baseAstartesDef={_baseAstartes.Defense}, baseTermDef={_baseTerminator.Defense}, baseMana={_baseAstartes.ManaMax}");
            _legionIdx = 0;
            SetPhase("trait_sweep");
            _holdMotion = true;
            _motionMode = MotionMode.Grounded;
        }
    }

    private void TickTraitSweep()
    {
        if (_legionIdx >= LegionCatalog.Count)
        {
            Main.dayTime = true;
            Main.time = 36000;
            bool all24 = Guard.LegionTraits.Count == LegionCatalog.Count;
            Guard.RecordCheck("trait_matrix_24_complete", "trait_matrix", "controlled_state_plus_real_judgment", all24,
                $"covered={Guard.LegionTraits.Count}/24, passed={Guard.LegionTraits.Count(t => t.passed)}/24");
            SetPhase("armor_and_switch");
            return;
        }

        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        LegionId id = (LegionId)_legionIdx;
        _subTick++;

        if (_subTick == 1)
        {
            Main.dayTime = true;
            Main.time = 36000;
            Pilot.statLife = Pilot.statLifeMax2;
            dp.RequestSelectLegion(id);
            return;
        }

        if (id == LegionId.NightLords)
        {
            if (_subTick == 4)
            {
                StatSnapshot daySnap = CaptureStats(Pilot);
                _nlDayNoBonus = Math.Abs(daySnap.GenDmg - _baseAstartes.GenDmg) < 0.01f
                    && Math.Abs(daySnap.GenCrit - _baseAstartes.GenCrit) < 0.5f;
                // Set early night (1200 << midnight 16200) to avoid debug-night-skip trigger.
                Main.dayTime = false;
                Main.time = 1200.0;
                return;
            }
            if (_subTick < 7) return;
        }
        else if (_subTick < 4)
        {
            return;
        }

        StatSnapshot cur = CaptureStats(Pilot);
        bool isActive = op.IsActiveBonus(id);
        int activeCount = CountActiveBonuses(op);
        bool noManaLeak = id == LegionId.ThousandSons || cur.ManaMax == _baseAstartes.ManaMax;
        bool noHeatLeak = id == LegionId.DarkAngels || Math.Abs(op.PlasmaHeatGainMultiplier - 1f) < 0.001f;
        bool grantsDef = id is LegionId.ImperialFists or LegionId.IronHands or LegionId.Salamanders or LegionId.IronWarriors;
        bool noDefLeak = grantsDef || cur.Defense == _baseAstartes.Defense;
        bool noStackLeak = activeCount == 1 && noManaLeak && noHeatLeak && noDefLeak;

        (bool statOk, string statDetail) = EvaluateTraitStat(id, cur, op);
        bool ok = isActive && noStackLeak && statOk;

        Guard.LegionTraits.Add(new LegionTraitRecord
        {
            id = (int)id,
            legion = id.ToString(),
            scope = "controlled_state_plus_real_judgment",
            passed = ok,
            isActiveBonus = isActive,
            activeBonusCount = activeCount,
            noStackLeak = noStackLeak,
            detail = statDetail
        });
        Guard.RecordCheck($"oath_trait_{(int)id:D2}_{id}", "trait_matrix", "controlled_state_plus_real_judgment", ok,
            $"active={isActive}, activeCount={activeCount}, noStack={noStackLeak}, {statDetail}");

        if (id == LegionId.NightLords)
        {
            Main.dayTime = true;
            Main.time = 36000;
        }
        _legionIdx++;
        _subTick = 0;
    }

    private (bool ok, string detail) EvaluateTraitStat(LegionId id, StatSnapshot cur, OathPlayer op)
    {
        static bool Near(float actual, float expected, float tol = 0.015f) => Math.Abs(actual - expected) <= tol;
        StatSnapshot b = _baseAstartes;

        return id switch
        {
            LegionId.DarkAngels => (
                Near(cur.RangedPen - b.RangedPen, 8f, 0.5f)
                && Near(cur.RangedCrit - b.RangedCrit, 8f, 0.5f)
                && Near(op.PlasmaHeatGainMultiplier, 0.80f, 0.005f),
                $"rangedPen+={cur.RangedPen - b.RangedPen:0.#}, rangedCrit+={cur.RangedCrit - b.RangedCrit:0.#}, heatMult={op.PlasmaHeatGainMultiplier:0.00}"
            ),
            LegionId.WhiteScars => (
                Near(cur.MoveSpeed - b.MoveSpeed, 0.14f) && Near(cur.JumpBoost - b.JumpBoost, 0.8f, 0.1f),
                $"moveSpd+={cur.MoveSpeed - b.MoveSpeed:0.00}, jump+={cur.JumpBoost - b.JumpBoost:0.0}"
            ),
            LegionId.SpaceWolves => (
                Near(cur.MeleeSpd - b.MeleeSpd, 0.12f),
                $"meleeSpd+={cur.MeleeSpd - b.MeleeSpd:0.00}"
            ),
            LegionId.ImperialFists => (
                cur.Defense - b.Defense == 10 && Near(cur.Endurance - b.Endurance, 0.06f) && Near(cur.GenDmg - b.GenDmg, 0.10f),
                $"def+={cur.Defense - b.Defense}, end+={cur.Endurance - b.Endurance:0.00}, groundedDmg+={cur.GenDmg - b.GenDmg:0.00}"
            ),
            LegionId.BloodAngels => (
                Near(cur.MeleeDmg - b.MeleeDmg, 0.12f) && Near(cur.JumpBoost - b.JumpBoost, 1.6f, 0.1f),
                $"meleeDmg+={cur.MeleeDmg - b.MeleeDmg:0.00}, jump+={cur.JumpBoost - b.JumpBoost:0.0}"
            ),
            LegionId.IronHands => (
                cur.Defense - b.Defense == 8 && Near(cur.Endurance - b.Endurance, 0.06f)
                && Near(cur.GenDmg - b.GenDmg, 0.10f) && Near(cur.GenPen - b.GenPen, 12f, 0.5f),
                $"def+={cur.Defense - b.Defense}, end+={cur.Endurance - b.Endurance:0.00}, genDmg+={cur.GenDmg - b.GenDmg:0.00}, pen+={cur.GenPen - b.GenPen:0.#}"
            ),
            LegionId.Ultramarines => (
                Near(cur.GenDmg - b.GenDmg, 0.07f) && Near(cur.GenCrit - b.GenCrit, 6f, 0.5f) && Near(cur.MoveSpeed - b.MoveSpeed, 0.08f),
                $"genDmg+={cur.GenDmg - b.GenDmg:0.00}, crit+={cur.GenCrit - b.GenCrit:0.#}, move+={cur.MoveSpeed - b.MoveSpeed:0.00}"
            ),
            LegionId.Salamanders => (
                cur.Defense - b.Defense == 6 && cur.ImmuneBurning && !b.ImmuneBurning,
                $"def+={cur.Defense - b.Defense}, immuneBurning={cur.ImmuneBurning} (base={b.ImmuneBurning})"
            ),
            LegionId.RavenGuard => (
                cur.Aggro - b.Aggro == -350 && Near(cur.GenCrit - b.GenCrit, 10f, 0.5f) && Near(cur.MoveSpeed - b.MoveSpeed, 0.10f),
                $"aggroDelta={cur.Aggro - b.Aggro}, crit+={cur.GenCrit - b.GenCrit:0.#}, move+={cur.MoveSpeed - b.MoveSpeed:0.00}"
            ),
            LegionId.EmperorsChildren => (
                Near(cur.GenSpd - b.GenSpd, 0.12f) && Near(cur.MoveSpeed - b.MoveSpeed, 0.08f)
                && Near(cur.GenDmg - b.GenDmg, 0.12f) && Near(cur.GenCrit - b.GenCrit, 6f, 0.5f),
                $"genSpd+={cur.GenSpd - b.GenSpd:0.00}, move+={cur.MoveSpeed - b.MoveSpeed:0.00}, highHpDmg+={cur.GenDmg - b.GenDmg:0.00}"
            ),
            LegionId.IronWarriors => (
                Near(cur.GenPen - b.GenPen, 14f, 0.5f) && Near(cur.RangedDmg - b.RangedDmg, 0.10f) && cur.Defense - b.Defense == 6,
                $"pen+={cur.GenPen - b.GenPen:0.#}, rangedDmg+={cur.RangedDmg - b.RangedDmg:0.00}, def+={cur.Defense - b.Defense}"
            ),
            LegionId.NightLords => (
                _nlDayNoBonus && Near(cur.GenDmg - b.GenDmg, 0.10f) && Near(cur.GenCrit - b.GenCrit, 8f, 0.5f),
                $"dayInactive={_nlDayNoBonus}, nightDmg+={cur.GenDmg - b.GenDmg:0.00}, nightCrit+={cur.GenCrit - b.GenCrit:0.#}"
            ),
            LegionId.WorldEaters => (
                Near(cur.MeleeSpd - b.MeleeSpd, 0.10f) && Near(cur.MeleeDmg - b.MeleeDmg, 0.10f),
                $"meleeSpd+={cur.MeleeSpd - b.MeleeSpd:0.00}, meleeDmg+={cur.MeleeDmg - b.MeleeDmg:0.00}"
            ),
            LegionId.DeathGuard => (
                Near(cur.Endurance - b.Endurance, 0.08f) && cur.ImmunePoison && cur.ImmuneVenom && !b.ImmunePoison,
                $"end+={cur.Endurance - b.Endurance:0.00}, immunePoison={cur.ImmunePoison}, immuneVenom={cur.ImmuneVenom}"
            ),
            LegionId.ThousandSons => (
                Near(cur.MagicDmg - b.MagicDmg, 0.12f) && cur.ManaMax - b.ManaMax == 40 && Near(cur.ManaCost - b.ManaCost, -0.12f),
                $"magicDmg+={cur.MagicDmg - b.MagicDmg:0.00}, manaMax+={cur.ManaMax - b.ManaMax}, manaCostDelta={cur.ManaCost - b.ManaCost:0.00}"
            ),
            LegionId.SonsOfHorus => (
                Near(cur.GenPen - b.GenPen, 12f, 0.5f) && Near(cur.GenCrit - b.GenCrit, 8f, 0.5f),
                $"pen+={cur.GenPen - b.GenPen:0.#}, crit+={cur.GenCrit - b.GenCrit:0.#}"
            ),
            LegionId.WordBearers => (
                Near(cur.MagicDmg - b.MagicDmg, 0.10f) && Near(cur.GenDmg - b.GenDmg, 0.05f),
                $"magicDmg+={cur.MagicDmg - b.MagicDmg:0.00}, genDmg+={cur.GenDmg - b.GenDmg:0.00}"
            ),
            LegionId.AlphaLegion => (
                cur.Aggro - b.Aggro == -400 && Near(cur.RangedDmg - b.RangedDmg, 0.08f) && Near(cur.RangedCrit - b.RangedCrit, 8f, 0.5f),
                $"aggroDelta={cur.Aggro - b.Aggro}, rangedDmg+={cur.RangedDmg - b.RangedDmg:0.00}, rangedCrit+={cur.RangedCrit - b.RangedCrit:0.#}"
            ),
            LegionId.BlackTemplars => (
                Near(cur.MeleeDmg - b.MeleeDmg, 0.12f) && Near(cur.MeleeSpd - b.MeleeSpd, 0.08f) && cur.ImmuneConfused && !b.ImmuneConfused,
                $"meleeDmg+={cur.MeleeDmg - b.MeleeDmg:0.00}, meleeSpd+={cur.MeleeSpd - b.MeleeSpd:0.00}, immuneConfused={cur.ImmuneConfused}"
            ),
            LegionId.GreyKnights => (
                Near(cur.Endurance - b.Endurance, 0.08f) && cur.ImmuneConfused && cur.ImmuneCursed && cur.ImmuneShadow,
                $"end+={cur.Endurance - b.Endurance:0.00}, immuneChaosDebuffs={cur.ImmuneConfused && cur.ImmuneCursed && cur.ImmuneShadow}"
            ),
            LegionId.Deathwatch => (
                Near(cur.GenPen - b.GenPen, 10f, 0.5f) && Near(cur.RangedCrit - b.RangedCrit, 8f, 0.5f),
                $"pen+={cur.GenPen - b.GenPen:0.#}, rangedCrit+={cur.RangedCrit - b.RangedCrit:0.#}"
            ),
            LegionId.BlackLegion => (
                Near(cur.GenDmg - b.GenDmg, 0.10f) && Near(cur.GenPen - b.GenPen, 12f, 0.5f)
                && Near(cur.GenCrit - b.GenCrit, 6f, 0.5f) && Near(cur.Endurance - b.Endurance, 0.05f),
                $"genDmg+={cur.GenDmg - b.GenDmg:0.00}, pen+={cur.GenPen - b.GenPen:0.#}, crit+={cur.GenCrit - b.GenCrit:0.#}, end+={cur.Endurance - b.Endurance:0.00}"
            ),
            LegionId.BloodRavens => (
                Near(cur.GenCrit - b.GenCrit, 10f, 0.5f) && Near(cur.MagicDmg - b.MagicDmg, 0.08f) && Near(cur.RangedDmg - b.RangedDmg, 0.08f),
                $"crit+={cur.GenCrit - b.GenCrit:0.#}, magicDmg+={cur.MagicDmg - b.MagicDmg:0.00}, rangedDmg+={cur.RangedDmg - b.RangedDmg:0.00}"
            ),
            LegionId.Carcharodons => (
                Near(cur.GenPen - b.GenPen, 10f, 0.5f),
                $"pen+={cur.GenPen - b.GenPen:0.#}"
            ),
            _ => (false, "unknown legion")
        };
    }

    private void TickArmorAndSwitch()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        _subTick++;

        // Step 0: ThousandSons in Astartes -> active (+40 mana)
        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ResetOathState(LegionCatalog.AllMask);
                EquipArmor("Astartes");
                dp.RequestSelectLegion(LegionId.ThousandSons);
            }
            else if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = op.IsActiveBonus(LegionId.ThousandSons) && s.ManaMax == _baseAstartes.ManaMax + 40;
                Guard.RecordCheck("armor_astartes_full_enables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax} (base={_baseAstartes.ManaMax})");
                EquipArmor("Terminator");
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        // Step 1: ThousandSons in Terminator -> active (+40 mana)
        if (_subStep == 1)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = op.IsActiveBonus(LegionId.ThousandSons) && s.ManaMax == _baseTerminator.ManaMax + 40;
                Guard.RecordCheck("armor_terminator_full_enables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax} (baseTerm={_baseTerminator.ManaMax})");
                EquipArmor("Astartes");
                Pilot.armor[0].TurnToAir(); // partial 2/3 Astartes
                _subStep = 2;
                _subTick = 0;
            }
            return;
        }

        // Step 2: Partial Astartes (helmet removed) -> trait immediately disabled
        if (_subStep == 2)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.ThousandSons) && CountActiveBonuses(op) == 0 && s.ManaMax == _baseAstartes.ManaMax;
                Guard.RecordCheck("armor_unequip_helmet_disables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, activeCount={CountActiveBonuses(op)}, manaMax={s.ManaMax} (base={_baseAstartes.ManaMax})");
                UnequipArmor();
                _subStep = 3;
                _subTick = 0;
            }
            return;
        }

        // Step 3: Fully unequipped (0/3) -> disabled
        if (_subStep == 3)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.ThousandSons) && CountActiveBonuses(op) == 0 && s.ManaMax == _baseAstartes.ManaMax;
                Guard.RecordCheck("armor_unequip_all_disables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax}");
                EquipArmor("Scout");
                _subStep = 4;
                _subTick = 0;
            }
            return;
        }

        // Step 4: Scout armor full set -> not Power Armor -> disabled
        if (_subStep == 4)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.ThousandSons) && CountActiveBonuses(op) == 0 && s.ManaMax == _baseAstartes.ManaMax;
                Guard.RecordCheck("armor_scout_set_disables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax}");
                // Mixed Astartes + Terminator pieces -> PowerSuit.None
                EquipArmor("Astartes");
                Pilot.armor[1] = new Item(Reflect.ItemType("TerminatorBreastplate"));
                _subStep = 5;
                _subTick = 0;
            }
            return;
        }

        // Step 5: Mixed Astartes + Terminator -> not a valid set -> disabled
        if (_subStep == 5)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.ThousandSons) && CountActiveBonuses(op) == 0 && s.ManaMax == _baseAstartes.ManaMax;
                Guard.RecordCheck("armor_mixed_suit_disables_trait", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax}");
                EquipArmor("Astartes");
                _subStep = 6;
                _subTick = 0;
            }
            return;
        }

        // Step 6: Re-equip Astartes restores trait, then switch to SpaceWolves swaps trait cleanly
        if (_subStep == 6)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool restored = op.IsActiveBonus(LegionId.ThousandSons) && s.ManaMax == _baseAstartes.ManaMax + 40;
                Guard.RecordCheck("armor_reequip_restores_trait", "armor_isolation", "controlled_state_plus_real_judgment", restored,
                    $"active={op.IsActiveBonus(LegionId.ThousandSons)}, manaMax={s.ManaMax}");
                dp.RequestSelectLegion(LegionId.SpaceWolves);
                _subStep = 7;
                _subTick = 0;
            }
            return;
        }

        // Step 7: Legion switch swaps ThousandSons -> SpaceWolves cleanly
        if (_subStep == 7)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.ThousandSons)
                    && op.IsActiveBonus(LegionId.SpaceWolves)
                    && s.ManaMax == _baseAstartes.ManaMax
                    && Math.Abs((s.MeleeSpd - _baseAstartes.MeleeSpd) - 0.12f) <= 0.015f;
                Guard.RecordCheck("trait_follows_legion_switch", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"activeTS={op.IsActiveBonus(LegionId.ThousandSons)}, activeSW={op.IsActiveBonus(LegionId.SpaceWolves)}, manaMax={s.ManaMax}, meleeSpdDelta={s.MeleeSpd - _baseAstartes.MeleeSpd:0.00}");

                // Unhonor Ultramarines while keeping other 23 honored -> switching to unhonored gives 0 active traits
                ResetOathState(LegionCatalog.AllMask & ~(1u << (int)LegionId.Ultramarines));
                dp.RequestSelectLegion(LegionId.Ultramarines);
                _subStep = 8;
                _subTick = 0;
            }
            return;
        }

        // Step 8: Switching to unhonored legion yields zero active traits
        if (_subStep == 8)
        {
            if (_subTick == 4)
            {
                StatSnapshot s = CaptureStats(Pilot);
                bool ok = !op.IsActiveBonus(LegionId.Ultramarines)
                    && CountActiveBonuses(op) == 0
                    && s.ManaMax == _baseAstartes.ManaMax
                    && Math.Abs(s.MeleeSpd - _baseAstartes.MeleeSpd) <= 0.01f;
                Guard.RecordCheck("trait_inactive_on_unhonored_legion", "armor_isolation", "controlled_state_plus_real_judgment", ok,
                    $"honoredUM={op.Honored(LegionId.Ultramarines)}, activeCount={CountActiveBonuses(op)}, meleeSpdDelta={s.MeleeSpd - _baseAstartes.MeleeSpd:0.00}");
                SetPhase("dark_angels_heat");
            }
        }
    }

    // =========================================================================
    // SUITE 3: Dark Angels Plasma Heat Overload Threshold
    // =========================================================================

    private void TickDarkAngelsHeat()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        var wp = Pilot.GetModPlayer<WarhammerPlayer>();
        int overheatBuff = ModContent.BuffType<PlasmaOverheat>();
        _heatTick++;

        // Stage 0: Control — DarkAngels selected & armored, NOT honored: 85 + 18 = 103 >= 100 -> meltdown
        if (_heatStage == 0)
        {
            if (_heatTick == 1)
            {
                EquipArmor("Astartes");
                ResetOathState(0u);
                dp.RequestSelectLegion(LegionId.DarkAngels);
                Pilot.ClearBuff(overheatBuff);
                wp.PlasmaHeat = 0f;
            }
            else if (_heatTick == 4)
            {
                wp.PlasmaHeat = 85f;
                wp.HeatDecayDelay = 45;
                bool melted = wp.AddPlasmaHeat(18f, isOvercharge: true);
                _heatControlMelted = melted && wp.PlasmaHeat == 0f && Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_control_unhonored_melts", "dark_angels_heat", "controlled_state_plus_real_judgment", _heatControlMelted,
                    $"85+18(overcharge) unhonored: melted={melted}, heatAfter={wp.PlasmaHeat:0.0}, hasOverheatBuff={Pilot.HasBuff(overheatBuff)}");

                // Honor Dark Angels for Stage 1
                Pilot.ClearBuff(overheatBuff);
                ResetOathState(1u << (int)LegionId.DarkAngels);
                _heatStage = 1;
                _heatTick = 0;
            }
            return;
        }

        // Stage 1: Honored DarkAngels + Astartes: 85 + 18*0.80 = 99.4 < 100 -> survives, no double-subtraction next tick, then +2*0.80 = 101 -> melts
        if (_heatStage == 1)
        {
            if (_heatTick == 4)
            {
                Pilot.ClearBuff(overheatBuff);
                wp.PlasmaHeat = 85f;
                wp.HeatDecayDelay = 45;
                bool meltedBelow = wp.AddPlasmaHeat(18f, isOvercharge: true);
                _heatAfterBelow = wp.PlasmaHeat;
                _heatDaBelowSurvived = !meltedBelow && Math.Abs(_heatAfterBelow - 99.4f) < 0.05f && !Pilot.HasBuff(overheatBuff);
            }
            else if (_heatTick == 5)
            {
                // Verify OathPlayer.PostUpdate did not apply legacy -20% fallback on top of ApplyPlasmaHeatModifier
                _heatNextTick = wp.PlasmaHeat;
                _heatDaNoDoubleSub = Math.Abs(_heatNextTick - 99.4f) < 0.05f;
                Guard.RecordCheck("da_heat_honored_mitigates_below_threshold", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaBelowSurvived && _heatDaNoDoubleSub,
                    $"85+18*0.80: survived={_heatDaBelowSurvived}, heatNow={_heatAfterBelow:0.00}, heatNextTick={_heatNextTick:0.00} (noDoubleSub={_heatDaNoDoubleSub}), mult={op.PlasmaHeatGainMultiplier:0.00}");

                // Now push over 100: 99.4 + 2*0.80 = 101.0 >= 100 -> melts
                bool meltedCross = wp.AddPlasmaHeat(2f, isOvercharge: true);
                _heatDaCrossMelted = meltedCross && wp.PlasmaHeat == 0f && Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_honored_melts_above_mitigated_threshold", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaCrossMelted,
                    $"99.4+2*0.80: melted={meltedCross}, heatAfter={wp.PlasmaHeat:0.0}, hasOverheatBuff={Pilot.HasBuff(overheatBuff)}");

                // Stage 2: Terminator armor
                Pilot.ClearBuff(overheatBuff);
                EquipArmor("Terminator");
                _heatStage = 2;
                _heatTick = 0;
            }
            return;
        }

        // Stage 2: Honored DarkAngels + Terminator -> survives 85 + 18
        if (_heatStage == 2)
        {
            if (_heatTick == 4)
            {
                Pilot.ClearBuff(overheatBuff);
                wp.PlasmaHeat = 85f;
                wp.HeatDecayDelay = 45;
                bool meltedTerm = wp.AddPlasmaHeat(18f, isOvercharge: true);
                _heatDaTermSurvived = !meltedTerm && Math.Abs(wp.PlasmaHeat - 99.4f) < 0.05f && !Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_terminator_mitigates_threshold", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaTermSurvived,
                    $"Terminator 85+18*0.80: melted={meltedTerm}, heatAfter={wp.PlasmaHeat:0.00}");

                // Stage 3: Unequip helmet -> mitigation lost -> melts
                Pilot.ClearBuff(overheatBuff);
                EquipArmor("Astartes");
                Pilot.armor[0].TurnToAir();
                _heatStage = 3;
                _heatTick = 0;
            }
            return;
        }

        // Stage 3: Honored DarkAngels + partial armor -> melts
        if (_heatStage == 3)
        {
            if (_heatTick == 4)
            {
                Pilot.ClearBuff(overheatBuff);
                wp.PlasmaHeat = 85f;
                wp.HeatDecayDelay = 45;
                bool meltedUnequip = wp.AddPlasmaHeat(18f, isOvercharge: true);
                _heatDaUnequipMelted = meltedUnequip && wp.PlasmaHeat == 0f && Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_unequipped_loses_mitigation", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaUnequipMelted,
                    $"Unequipped 85+18: melted={meltedUnequip}, mult={op.PlasmaHeatGainMultiplier:0.00}, hasOverheatBuff={Pilot.HasBuff(overheatBuff)}");

                // Stage 4: Re-equip Astartes, switch away to Ultramarines -> mitigation lost -> melts
                Pilot.ClearBuff(overheatBuff);
                EquipArmor("Astartes");
                dp.RequestSelectLegion(LegionId.Ultramarines);
                _heatStage = 4;
                _heatTick = 0;
            }
            return;
        }

        // Stage 4: Switched away to Ultramarines -> melts, then non-overcharge clamp check
        if (_heatStage == 4)
        {
            if (_heatTick == 4)
            {
                Pilot.ClearBuff(overheatBuff);
                wp.PlasmaHeat = 85f;
                wp.HeatDecayDelay = 45;
                bool meltedSwitch = wp.AddPlasmaHeat(18f, isOvercharge: true);
                _heatDaSwitchMelted = meltedSwitch && wp.PlasmaHeat == 0f && Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_switched_legion_loses_mitigation", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaSwitchMelted,
                    $"Switched to Ultramarines 85+18: melted={meltedSwitch}, mult={op.PlasmaHeatGainMultiplier:0.00}");

                // Non-overcharge clamp check (re-select DarkAngels)
                Pilot.ClearBuff(overheatBuff);
                dp.RequestSelectLegion(LegionId.DarkAngels);
                _heatStage = 5;
                _heatTick = 0;
            }
            return;
        }

        if (_heatStage == 5)
        {
            if (_heatTick == 3)
            {
                wp.PlasmaHeat = 95f;
                wp.HeatDecayDelay = 45;
                bool meltedNorm = wp.AddPlasmaHeat(18f, isOvercharge: false);
                _heatDaNonOverchargeClamped = !meltedNorm && Math.Abs(wp.PlasmaHeat - WarhammerPlayer.MaxPlasmaHeat) < 0.05f && !Pilot.HasBuff(overheatBuff);
                Guard.RecordCheck("da_heat_non_overcharge_clamps_without_meltdown", "dark_angels_heat", "controlled_state_plus_real_judgment",
                    _heatDaNonOverchargeClamped,
                    $"isOvercharge=false 95+18*0.80: melted={meltedNorm}, heatAfter={wp.PlasmaHeat:0.00}");

                wp.PlasmaHeat = 0f;
                Pilot.ClearBuff(overheatBuff);
                SetPhase("anti_farm_and_save");
            }
        }
    }

    // =========================================================================
    // SUITE 4: Trial Taint Guard & TagCompound Save/Load Round-Trip
    // =========================================================================

    private void TickAntiFarmAndSave()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();
        _subTick++;

        if (_subStep == 0)
        {
            if (_subTick == 1)
            {
                ClearArena();
                EquipArmor("Astartes");
                ResetPlayerPosition();
                ResetOathState(0u);
                dp.RequestSelectLegion(LegionId.DarkAngels);
                LegionDebugApi.UnlockAll(Pilot, true);
            }
            else if (_subTick == 3)
            {
                // Damage NPC during Trial -> must mark TaintedByDebug = true
                _taintNpc = SpawnTestNpc(NPCID.Zombie, 72f, 200, 200, 6);
                ForceCritMode = -1;
                SpawnKillProj(ProjKind.PlasmaBolt, _taintNpc, damage: 40);
                _subStep = 1;
                _subTick = 0;
            }
            return;
        }

        if (_subStep == 1)
        {
            if (_subTick < 4) return;
            _taintFlagSeen = _taintNpc.active && Reflect.Get<bool>(_taintNpc.GetGlobalNPC<OathCombatNpc>(), "TaintedByDebug", false);
            // Exit Trial and finish killing the tainted NPC with PlasmaBolt -> must stay 0
            LegionDebugApi.UnlockAll(Pilot, false);
            dp.RequestSelectLegion(LegionId.DarkAngels);
            SpawnKillProj(ProjKind.PlasmaBolt, _taintNpc, damage: 800);
            _subStep = 2;
            _subTick = 0;
            return;
        }

        if (_subStep == 2)
        {
            if (_taintNpc.active && _subTick < 20) return;
            bool died = !_taintNpc.active;
            int progAfter = op.Progress(LegionId.DarkAngels);
            bool taintOk = _taintFlagSeen && died && progAfter == 0 && !LegionDebugApi.GetSnapshot(Pilot).DebugUnlockAll;
            Guard.RecordCheck("oath_trial_taint_blocks_after_exit", "anti_farm_save", "live_combat_hook", taintOk,
                $"taintFlagSeen={_taintFlagSeen}, targetDied={died}, progress={progAfter}");

            // TagCompound SaveData / LoadData round-trip check
            uint expectedMask = (1u << (int)LegionId.ImperialFists) | (1u << (int)LegionId.RavenGuard);
            int[] seedProg = new int[LegionCatalog.Count];
            seedProg[(int)LegionId.DarkAngels] = 5;
            seedProg[(int)LegionId.SpaceWolves] = 7;
            op.LoadData(new TagCompound
            {
                ["oathHonoredMask"] = (int)expectedMask,
                ["oathProgress"] = seedProg
            });
            var saved = new TagCompound();
            op.SaveData(saved);
            op.LoadData(new TagCompound());
            bool clearedOk = op.CompletedCount == 0 && op.Progress(LegionId.DarkAngels) == 0;
            op.LoadData(saved);
            bool roundTripOk = clearedOk
                && op.CompletedCount == 2
                && op.Honored(LegionId.ImperialFists)
                && op.Honored(LegionId.RavenGuard)
                && !op.Honored(LegionId.DarkAngels)
                && op.Progress(LegionId.DarkAngels) == 5
                && op.Progress(LegionId.SpaceWolves) == 7
                && op.Progress(LegionId.Ultramarines) == 0;
            Guard.RecordCheck("oath_tagcompound_roundtrip", "anti_farm_save", "controlled_state_plus_real_judgment", roundTripOk,
                $"cleared={clearedOk}, completed={op.CompletedCount}, DA={op.Progress(LegionId.DarkAngels)}/12, SW={op.Progress(LegionId.SpaceWolves)}/14");

            SetPhase("done");
        }
    }

    private void FinishSuite()
    {
        ClearArena();
        Guard.WriteResult(true, "Completed 24-legion Oath judgment matrix, 24-legion trait/armor matrix, Dark Angels heat overload threshold, and anti-farm/save checks",
            new
            {
                totalTicks = _tick,
                legionsTested = Guard.LegionJudgments.Count,
                traitsTested = Guard.LegionTraits.Count
            });
        Main.instance.Exit();
    }
}

public sealed class MatrixProbePlayerHooks : ModPlayer
{
    public override void PostUpdate()
    {
        MatrixLab.Current?.ApplyMotionHold(Player);
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        var lab = MatrixLab.Current;
        if (lab == null || !lab.Running || Player.whoAmI != Main.myPlayer)
            return;
        if (lab.ForceCritMode < 0)
            modifiers.DisableCrit();
        else if (lab.ForceCritMode > 0)
            modifiers.SetCrit();
    }
}

public sealed class MatrixProbeNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (MatrixLab.Current?.IsPinned(npc) == true)
        {
            npc.velocity = Vector2.Zero;
            return false;
        }
        return true;
    }
}
