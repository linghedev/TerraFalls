using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ColossusSystem : Expedition
{
    public static ColossusSystem Instance => ModContent.GetInstance<ColossusSystem>();

    public override int Channel => ColossusData.ChannelId;
    public override bool IsBattle => false;

    // Persistent Factory Industrial Production Line state (near Conquest.Site(2)).
    public int Stage { get; private set; }
    public byte MaterialsMask { get; private set; }
    public int TaskProgress { get; private set; }
    public bool TaskActive { get; private set; }
    public Vector2 GantryPos { get; private set; }

    public bool IsBuilt => Stage >= ColossusData.TotalStages || Conquest.Won(ColossusData.TitanBuiltBit);
    public bool IsCurrentStageInvested => Stage < ColossusData.TotalStages && (MaterialsMask & (1 << Stage)) != 0;

    // Live World Colossus Mech state (single world unit, server-authoritative).
    public ColossusState State { get; private set; }
    public int PilotWhoAmI { get; private set; } = -1;
    public Vector2 StationedPos { get; private set; }
    public int Facing { get; private set; } = 1;
    public Vector2 Aim { get; private set; }
    public Vector2 SiegeTarget { get; private set; }

    public int Hull { get; private set; } = ColossusData.MaxHull;
    public int Fuel { get; private set; } = ColossusData.MaxFuel;
    public int Charge { get; private set; } = ColossusData.MaxCharge;
    public int Heat { get; private set; }
    public int Descent { get; private set; }
    public int DescentTotal { get; private set; } = ColossusData.DescentDuration;
    public int RefitCooldown { get; private set; }
    public int PrimaryCooldown { get; private set; }
    public int SecondaryCooldown { get; private set; }
    public int OverheatTicks { get; private set; }
    public ColossusSiegePhase SiegePhase { get; private set; }
    public int SiegeTicks { get; private set; }
    public int LandSquash { get; private set; }
    public int VentTicks { get; private set; }
    public int MuzzleFlash { get; private set; }
    public float ArmRecoil { get; private set; }
    public float ShoulderRecoil { get; private set; }
    public float WalkPhase { get; private set; }
    public float SentryRecoil { get; private set; }
    public Vector2 SentryAim { get; private set; }

    public float DescentHeight => Descent <= 0 || DescentTotal <= 0
        ? 0f
        : (DescentTotal >= 50 ? 740f : 260f) * (1f - MathF.Pow(1f - Descent / (float)DescentTotal, 1.55f));

    public bool IsOverclocked => Heat >= ColossusData.OverclockHeatThreshold && OverheatTicks == 0;
    public bool IsPilotedBy(Player p) => p != null && p.active && PilotWhoAmI == p.whoAmI &&
        (State == ColossusState.Piloted || State == ColossusState.Descending);

    // Server-side internal simulation counters.
    private int _taskSubTicks;
    private int _weldCueTimer;
    private bool _taskResumeWanted;
    private int _inputMask;
    private int _inputStale;
    private int _idleFireTicks;
    private int _fuelTick;
    private int _mountGrace;
    private int _sentryCooldown;
    private int _syncTicker;
    private int _gantryResolveTick;
    private int _airTicks;
    private int _lowFuelWarned;
    private readonly int[] _boostCooldown = new int[Main.maxPlayers];

    public override void ClearWorld()
    {
        Stage = 0;
        MaterialsMask = 0;
        TaskProgress = 0;
        TaskActive = false;
        GantryPos = Vector2.Zero;
        ResetMechState(clearRefit: true);
        _taskSubTicks = _weldCueTimer = _gantryResolveTick = 0;
        _taskResumeWanted = false;
        Array.Clear(_boostCooldown);
    }

    public override void OnWorldUnload() => ClearWorld();

    private void ResetMechState(bool clearRefit)
    {
        State = ColossusState.Docked;
        PilotWhoAmI = -1;
        StationedPos = Vector2.Zero;
        Facing = 1;
        Aim = Vector2.Zero;
        SiegeTarget = Vector2.Zero;
        Hull = ColossusData.MaxHull;
        Fuel = ColossusData.MaxFuel;
        Charge = ColossusData.MaxCharge;
        Heat = 0;
        Descent = 0;
        DescentTotal = ColossusData.DescentDuration;
        if (clearRefit) RefitCooldown = 0;
        PrimaryCooldown = SecondaryCooldown = OverheatTicks = 0;
        SiegePhase = ColossusSiegePhase.None;
        SiegeTicks = LandSquash = VentTicks = MuzzleFlash = 0;
        ArmRecoil = ShoulderRecoil = WalkPhase = SentryRecoil = 0f;
        SentryAim = Vector2.Zero;
        _inputMask = _inputStale = _idleFireTicks = _fuelTick = _mountGrace = _sentryCooldown = _airTicks = _lowFuelWarned = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        int saveStage = IsBuilt ? ColossusData.TotalStages : Math.Clamp(Stage, 0, ColossusData.TotalStages);
        tag["colossusStage"] = saveStage;
        tag["colossusMatMask"] = (int)(IsBuilt ? 0x0F : (MaterialsMask & 0x0F));
        tag["colossusTaskProg"] = IsBuilt ? 100 : Math.Clamp(TaskProgress, 0, 100);
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Stage = Math.Clamp(tag.GetInt("colossusStage"), 0, ColossusData.TotalStages);
        MaterialsMask = (byte)(tag.GetInt("colossusMatMask") & 0x0F);
        TaskProgress = Math.Clamp(tag.GetInt("colossusTaskProg"), 0, 100);
        TaskActive = false;
        _taskResumeWanted = IsCurrentStageInvested && !IsBuilt && TaskProgress >= 100;
        ResetMechState(clearRefit: true);
    }

    public override void NetSend(BinaryWriter writer) => WriteStatePayload(writer);

    public override void NetReceive(BinaryReader reader) => ReadStatePayload(reader);

    internal Vector2 ResolveGantryPos()
    {
        Vector2 site = Conquest.Site(ColossusData.FactorySiteId);
        if (site != Vector2.Zero && float.IsFinite(site.X) && float.IsFinite(site.Y))
        {
            if (GantryPos == Vector2.Zero || Vector2.DistanceSquared(GantryPos, site) > 640f * 640f)
            {
                Vector2 candidate = site + new Vector2(140f, 0f);
                if (Crusade.Ground(candidate, out Vector2 floor, 120, 180, 14, 24))
                    GantryPos = floor;
                else if (Crusade.Ground(site, out floor, 120, 180, 14, 24))
                    GantryPos = floor;
                else
                    GantryPos = site;
            }
            return GantryPos;
        }

        if (GantryPos == Vector2.Zero && Main.spawnTileX > 20 && Main.spawnTileY > 20)
        {
            Vector2 fallback = new(Main.spawnTileX * 16f + 220f, Main.spawnTileY * 16f);
            GantryPos = Crusade.Ground(fallback, out Vector2 floor, 120, 180, 14, 24) ? floor : fallback;
        }
        return GantryPos;
    }

    internal bool IsPlayerNearFactory(Player p)
    {
        if (p == null || !p.active) return false;
        if (Conquest.Near(p, ColossusData.FactorySiteId, ColossusData.FactoryProximity))
            return true;
        Vector2 g = ResolveGantryPos();
        return g != Vector2.Zero && p.DistanceSQ(g) <= ColossusData.FactoryProximity * ColossusData.FactoryProximity;
    }

    // Shared weapon origin geometry used by BOTH server projectile spawns and client muzzle/beam visuals.
    internal static Vector2 GetPlasmaMuzzle(Vector2 foot, int facing, Vector2 aim, float armRecoil, out Vector2 dir)
    {
        Vector2 pivot = foot + new Vector2(54f * facing, -138f);
        dir = (aim - pivot).SafeNormalize(Vector2.UnitX * facing);
        // Clamp extreme backward aiming slightly so barrel stays anatomically attached to forward torso.
        if (dir.X * facing < -0.22f)
            dir = new Vector2(-0.22f * facing, MathF.Sign(dir.Y == 0f ? -0.1f : dir.Y) * 0.975f);
        Vector2 muzzle = pivot + dir * (66f - armRecoil * 16f);
        if (!Collision.CanHitLine(foot - Vector2.UnitY * 120f, 2, 2, muzzle, 2, 2))
            muzzle = pivot + dir * 22f;
        return muzzle;
    }

    internal static Vector2 GetSiegeEmitter(Vector2 foot, int facing, float shoulderRecoil)
    {
        return foot + new Vector2((-38f - shoulderRecoil * 18f) * facing, -214f + shoulderRecoil * 6f);
    }

    internal static Vector2 GetDorsalVent(Vector2 foot, int facing)
    {
        return foot + new Vector2(-28f * facing, -236f);
    }

    public override string Status(Player p, int value)
    {
        if (!IsBuilt)
        {
            string stageName = Words.Text("Ascension.Colossus.StageName" + Stage);
            if (!IsCurrentStageInvested)
                return Words.Text("Ascension.Colossus.StatusNeedMat", Stage + 1, ColossusData.TotalStages, stageName);
            return Words.Text("Ascension.Colossus.StatusTask", Stage + 1, ColossusData.TotalStages, stageName, TaskProgress);
        }

        if (State == ColossusState.Piloted && (uint)PilotWhoAmI < Main.maxPlayers && Main.player[PilotWhoAmI].active)
            return Words.Text("Ascension.Colossus.StatusPiloted", Main.player[PilotWhoAmI].name, Hull / 10, Fuel / 10);
        if (State == ColossusState.Stationed)
            return Words.Text("Ascension.Colossus.StatusStationed", Hull / 10, Fuel / 10);
        if (RefitCooldown > 0)
            return Words.Text("Ascension.Colossus.StatusRefit", (RefitCooldown + 59) / 60);
        return Words.Text("Ascension.Colossus.StatusReady", Hull / 10, Fuel / 10);
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active)
            return;

        SyncBuiltFlag();

        switch (action)
        {
            case ColossusData.ActionStatus:
                Words.Tell(p, "Ascension.Colossus.StatusLine", ColossusData.GoldBright, Status(p, value));
                SendStatePacket(p.whoAmI);
                break;

            case ColossusData.ActionInvest:
                HandleInvest(p);
                break;

            case ColossusData.ActionFabricate:
                HandleFabricate(p);
                break;

            case ColossusData.ActionClaimRelay:
                HandleClaimRelay(p);
                break;

            case ColossusData.ActionDeployOrBoard:
                HandleDeployOrBoard(p, aim);
                break;

            case ColossusData.ActionStation:
                HandleStation(p);
                break;

            case ColossusData.ActionWithdraw:
                HandleWithdraw(p);
                break;

            case ColossusData.ActionFieldRefit:
                HandleFieldRefit(p);
                break;

            case ColossusData.ActionPilotInput:
                HandlePilotInput(p, value, aim);
                break;
        }
    }

    private void SyncBuiltFlag()
    {
        if (Conquest.Won(ColossusData.TitanBuiltBit) && Stage < ColossusData.TotalStages)
        {
            Stage = ColossusData.TotalStages;
            MaterialsMask = 0x0F;
            TaskProgress = 100;
            TaskActive = false;
        }
    }

    private void HandleInvest(Player p)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedClean", Color.Orange);
            return;
        }
        if (IsBuilt)
        {
            Words.Tell(p, "Ascension.Colossus.AlreadyBuilt", ColossusData.GoldBright);
            return;
        }
        if (!IsPlayerNearFactory(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedFactory", Color.Orange);
            return;
        }
        if (IsCurrentStageInvested)
        {
            Words.Tell(p, "Ascension.Colossus.StageAlreadyInvested", ColossusData.PlasmaCyan, TaskProgress);
            return;
        }

        var costs = ColossusData.GetStageCosts(Stage);
        if (!ColossusData.TryConsumeMaterials(p, costs))
        {
            Words.Tell(p, "Ascension.Colossus.MissingMaterials", Color.Orange, FormatCostSummary(costs));
            return;
        }

        MaterialsMask |= (byte)(1 << Stage);
        TaskActive = true;
        _taskResumeWanted = false;
        _weldCueTimer = 1;
        Vector2 g = ResolveGantryPos();
        BroadcastVfx(ColossusVfxCue.WeldPulse, g, Vector2.Zero, Stage);
        Words.Announce("Ascension.Colossus.Invested", ColossusData.GoldBright, p.name, Stage + 1, Words.Arg("Ascension.Colossus.StageName" + Stage));

        if (TaskProgress >= 100 && CompleteCurrentStage(p))
            return;

        SendStatePacket();
        Conquest.SyncWorld();
    }

    private void HandleFabricate(Player p)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedClean", Color.Orange);
            return;
        }
        if (IsBuilt)
        {
            Words.Tell(p, "Ascension.Colossus.AlreadyBuilt", ColossusData.GoldBright);
            return;
        }
        if (!IsPlayerNearFactory(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedFactory", Color.Orange);
            return;
        }
        if (!IsCurrentStageInvested)
        {
            var costs = ColossusData.GetStageCosts(Stage);
            Words.Tell(p, "Ascension.Colossus.NeedInvestFirst", Color.Orange, FormatCostSummary(costs));
            return;
        }

        if (!TaskActive)
        {
            TaskActive = true;
            _taskResumeWanted = false;
            _weldCueTimer = 1;
            if (TaskProgress >= 100 && CompleteCurrentStage(p))
                return;
            Words.Tell(p, "Ascension.Colossus.CycleStarted", ColossusData.PlasmaCyan, Stage + 1, Words.Arg("Ascension.Colossus.StageName" + Stage));
        }
        else if ((uint)p.whoAmI < Main.maxPlayers && _boostCooldown[p.whoAmI] == 0)
        {
            _boostCooldown[p.whoAmI] = 120;
            TaskProgress = Math.Min(100, TaskProgress + 6);
            BroadcastVfx(ColossusVfxCue.WeldPulse, ResolveGantryPos(), Vector2.Zero, Stage);
            Words.Tell(p, "Ascension.Colossus.CycleBoost", ColossusData.PlasmaCyan, TaskProgress);
            if (TaskProgress >= 100 && CompleteCurrentStage(p))
                return;
        }
        SendStatePacket();
    }

    private void HandleClaimRelay(Player p)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedClean", Color.Orange);
            return;
        }
        if (!IsBuilt)
        {
            Words.Tell(p, "Ascension.Colossus.NotBuiltYet", Color.Orange);
            return;
        }
        int relayType = ModContent.ItemType<ColossusControlRelay>();
        if (p.HasItem(relayType))
        {
            Words.Tell(p, "Ascension.Colossus.AlreadyHasRelay", ColossusData.GoldBright);
            return;
        }
        Conquest.Give(p, relayType, 1);
        Words.Tell(p, "Ascension.Colossus.RelayGranted", ColossusData.GoldBright);
    }

    private void HandleDeployOrBoard(Player p, Vector2 aim)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedClean", Color.Orange);
            return;
        }
        if (!IsBuilt)
        {
            Words.Tell(p, "Ascension.Colossus.NotBuiltYet", Color.Orange);
            return;
        }

        // Strict mutual exclusion with legacy Dreadnought / Imperial Knight WalkerPilot.
        var oldWalker = p.GetModPlayer<WalkerPilot>();
        if (oldWalker.Model != Order.None)
        {
            Words.Tell(p, "Ascension.Colossus.WalkerConflict", Color.OrangeRed);
            return;
        }

        int mountId = ModContent.MountType<ColossusMount>();
        if (State is ColossusState.Piloted or ColossusState.Descending)
        {
            if (PilotWhoAmI == p.whoAmI)
                return;
            string pilotName = (uint)PilotWhoAmI < Main.maxPlayers && Main.player[PilotWhoAmI].active
                ? Main.player[PilotWhoAmI].name : "?";
            Words.Tell(p, "Ascension.Colossus.Occupied", Color.Orange, pilotName);
            return;
        }

        if (p.mount.Active && p.mount.Type != mountId)
        {
            Words.Tell(p, "Ascension.Colossus.DismountFirst", Color.Orange);
            return;
        }
        if (p.gravDir != 1 || !p.mount.CanMount(mountId, p))
        {
            Words.Tell(p, "Ascension.Colossus.NoSpace", Color.Orange);
            return;
        }

        // Case A: Stationed nearby -> Board immediately with preserved Hull/Fuel/Heat.
        if (State == ColossusState.Stationed && p.DistanceSQ(StationedPos) <= ColossusData.BoardRange * ColossusData.BoardRange)
        {
            if (Fuel <= 10 || Hull <= 10)
            {
                Words.Tell(p, "Ascension.Colossus.LowReserve", Color.Orange);
                return;
            }
            PilotWhoAmI = p.whoAmI;
            State = ColossusState.Piloted;
            _mountGrace = 18;
            Facing = p.direction;
            Aim = SanitizeAim(p, aim);
            SiegePhase = ColossusSiegePhase.None;
            SiegeTicks = 0;
            _inputMask = _inputStale = 0;

            CancelArmorManeuvers(p);
            p.mount.SetMount(mountId, p);
            p.AddBuff(ModContent.BuffType<ColossusLink>(), 20);
            BroadcastVfx(ColossusVfxCue.Station, p.Bottom, Vector2.Zero, 1);
            Words.Tell(p, "Ascension.Colossus.Boarded", ColossusData.PlasmaCyan);
            SendStatePacket();
            return;
        }

        // Case B: Docked OR Stationed far away -> Deploy via Orbital/Rapid Drop!
        if (RefitCooldown > 0)
        {
            Words.Tell(p, "Ascension.Colossus.Refitting", Color.Orange, (RefitCooldown + 59) / 60);
            return;
        }
        if (!HasDeployClearance(p))
        {
            Words.Tell(p, "Ascension.Colossus.NoSpace", Color.Orange);
            return;
        }

        bool wasStationed = State == ColossusState.Stationed;
        PilotWhoAmI = p.whoAmI;
        State = ColossusState.Descending;
        DescentTotal = p.ZoneOverworldHeight ? ColossusData.DescentDuration : 24;
        Descent = DescentTotal;
        Facing = p.direction;
        Aim = SanitizeAim(p, aim);
        SiegePhase = ColossusSiegePhase.None;
        SiegeTicks = 0;
        OverheatTicks = 0;
        if (!wasStationed)
        {
            Hull = Math.Max(Hull, ColossusData.MaxHull / 2);
            Fuel = Math.Max(Fuel, ColossusData.MaxFuel / 2);
            Charge = ColossusData.MaxCharge;
            Heat = 0;
        }
        else
        {
            Hull = Math.Max(Hull, 250);
            Fuel = Math.Max(Fuel, 250);
        }
        _inputMask = _inputStale = _lowFuelWarned = 0;
        CancelArmorManeuvers(p);

        Words.Announce("Ascension.Colossus.Deploying", ColossusData.GoldBright, p.name);
        SendStatePacket();
    }

    private void HandleStation(Player p)
    {
        if (State != ColossusState.Piloted || PilotWhoAmI != p.whoAmI)
            return;
        StationInternal(p);
    }

    private void HandleWithdraw(Player p)
    {
        if (!Conquest.Clean(p)) return;
        if (State == ColossusState.Docked)
        {
            Words.Tell(p, "Ascension.Colossus.AlreadyDocked", ColossusData.GoldBright);
            return;
        }
        if ((State is ColossusState.Piloted or ColossusState.Descending) && PilotWhoAmI != p.whoAmI)
        {
            Words.Tell(p, "Ascension.Colossus.OnlyPilotWithdraw", Color.Orange);
            return;
        }
        WithdrawInternal(emergency: false, disconnect: false);
    }

    private void HandleFieldRefit(Player p)
    {
        if (!Conquest.Clean(p) || !IsBuilt) return;
        if (State != ColossusState.Docked)
        {
            Words.Tell(p, "Ascension.Colossus.NeedDockedForRefit", Color.Orange);
            return;
        }
        if (!IsPlayerNearFactory(p))
        {
            Words.Tell(p, "Ascension.Colossus.NeedFactory", Color.Orange);
            return;
        }
        if (Hull >= ColossusData.MaxHull && Fuel >= ColossusData.MaxFuel && RefitCooldown <= 0)
        {
            Words.Tell(p, "Ascension.Colossus.AlreadyFull", ColossusData.PlasmaCyan);
            return;
        }
        if (!ColossusData.TryConsumeRefitBars(p, 2))
        {
            Words.Tell(p, "Ascension.Colossus.NeedRefitBars", Color.Orange);
            return;
        }

        Hull = ColossusData.MaxHull;
        Fuel = ColossusData.MaxFuel;
        Charge = ColossusData.MaxCharge;
        Heat = 0;
        RefitCooldown = 0;
        BroadcastVfx(ColossusVfxCue.WeldPulse, ResolveGantryPos(), Vector2.Zero, 4);
        Words.Tell(p, "Ascension.Colossus.RefitDone", ColossusData.PlasmaCyan);
        SendStatePacket();
    }

    private void HandlePilotInput(Player p, int mask, Vector2 aim)
    {
        if (PilotWhoAmI != p.whoAmI || !Conquest.Clean(p))
            return;

        if ((mask & 8) != 0 && State is ColossusState.Piloted or ColossusState.Descending)
        {
            WithdrawInternal(emergency: false, disconnect: false);
            return;
        }
        if (State != ColossusState.Piloted)
            return;

        Aim = SanitizeAim(p, aim);
        Facing = Aim.X >= p.Center.X ? 1 : -1;

        if ((mask & 4) != 0)
        {
            StationInternal(p);
            return;
        }

        _inputMask = mask & 3;
        _inputStale = 26;
    }

    internal void StationInternal(Player p)
    {
        if (State != ColossusState.Piloted || PilotWhoAmI != p.whoAmI)
            return;

        Vector2 spot = Crusade.Ground(p.Bottom, out Vector2 floor, 64, 150, 8, 22) ? floor : p.Bottom;
        int mountId = ModContent.MountType<ColossusMount>();
        if (p.mount.Active && p.mount.Type == mountId)
            p.mount.Dismount(p);

        State = ColossusState.Stationed;
        PilotWhoAmI = -1;
        StationedPos = spot;
        SentryAim = spot + new Vector2(Facing * 240f, -138f);
        SiegePhase = ColossusSiegePhase.None;
        SiegeTicks = 0;
        _inputMask = _inputStale = 0;
        _sentryCooldown = 36;

        BroadcastVfx(ColossusVfxCue.Station, spot, Vector2.Zero, 0);
        Words.Announce("Ascension.Colossus.Stationed", ColossusData.PlasmaCyan, p.name);
        SendStatePacket();
    }

    internal void WithdrawInternal(bool emergency, bool disconnect)
    {
        if (State == ColossusState.Docked)
            return;

        Vector2 cuePos = State == ColossusState.Stationed ? StationedPos : ResolveGantryPos();
        if ((uint)PilotWhoAmI < Main.maxPlayers && Main.player[PilotWhoAmI] is { active: true } pilot)
        {
            cuePos = pilot.Bottom;
            int mountId = ModContent.MountType<ColossusMount>();
            if (pilot.mount.Active && pilot.mount.Type == mountId)
                pilot.mount.Dismount(pilot);
            if (emergency && !pilot.dead && !pilot.ghost)
                pilot.SetImmuneTimeForAllTypes(45);
        }

        int damageRatioCooldown = (int)((1f - Hull / (float)ColossusData.MaxHull) * 900f);
        RefitCooldown = disconnect ? ColossusData.RefitDisconnectTicks
            : emergency ? ColossusData.RefitEmergencyTicks
            : Math.Max(ColossusData.RefitNormalTicks, damageRatioCooldown);

        State = ColossusState.Docked;
        PilotWhoAmI = -1;
        Descent = 0;
        SiegePhase = ColossusSiegePhase.None;
        SiegeTicks = OverheatTicks = 0;
        _inputMask = _inputStale = 0;

        BroadcastVfx(ColossusVfxCue.Withdraw, cuePos, Vector2.Zero, emergency ? 1 : 0);
        if (emergency)
            Words.Announce("Ascension.Colossus.EmergencyWithdraw", Color.OrangeRed);
        else if (!disconnect)
            Words.Announce("Ascension.Colossus.Withdrawn", ColossusData.GoldBright);

        SendStatePacket();
    }

    internal void ApplyHullDamage(Player pilot, int hullLoss)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || State != ColossusState.Piloted || PilotWhoAmI != pilot.whoAmI)
            return;

        Hull = Math.Max(0, Hull - hullLoss);
        BroadcastVfx(ColossusVfxCue.HullImpact, pilot.Center - Vector2.UnitY * 60f, Vector2.Zero, hullLoss);
        if (Hull <= 0)
        {
            WithdrawInternal(emergency: true, disconnect: false);
            return;
        }
        SendStatePacket();
    }

    internal void NotifyBossHit(int ownerWhoAmI, int bonusCharge)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || State != ColossusState.Piloted || PilotWhoAmI != ownerWhoAmI)
            return;
        Charge = Math.Min(ColossusData.MaxCharge, Charge + bonusCharge);
    }

    internal void NotifyClientArmRecoil(int ownerWhoAmI)
    {
        if (Main.dedServ) return;
        if (State == ColossusState.Piloted && PilotWhoAmI == ownerWhoAmI)
        {
            ArmRecoil = 1f;
            MuzzleFlash = 6;
        }
    }

    internal void NotifyCombatKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || IsBuilt)
            return;
        if (!ColossusData.StageAcceptsCombatProgress(Stage))
            return;
        if (!OathValidator.CanCountNpc(npc, allowDead: true))
            return;

        Player actor = FindEligibleCombatActor(npc);
        if (actor == null)
            return;

        int gain = npc.boss ? (Stage == 1 ? 35 : 40) : (Main.hardMode ? 4 : 2);
        int cap = IsCurrentStageInvested ? 100 : 95;
        if (TaskProgress >= cap)
            return;

        TaskProgress = Math.Min(cap, TaskProgress + gain);
        if (TaskProgress >= 100 && IsCurrentStageInvested && CompleteCurrentStage(actor))
            return;

        SendStatePacket();
    }

    internal void OnPilotDisconnectOrDeath(Player p, bool disconnect)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if ((State is ColossusState.Piloted or ColossusState.Descending) && PilotWhoAmI == p.whoAmI)
            WithdrawInternal(emergency: !disconnect, disconnect: disconnect);
    }

    public override void PostUpdateWorld()
    {
        SyncBuiltFlag();

        if (++_gantryResolveTick >= 180 || GantryPos == Vector2.Zero)
        {
            _gantryResolveTick = 0;
            ResolveGantryPos();
        }

        // Client-side cosmetic decay so animations stay silky smooth between packets.
        if (ArmRecoil > 0.01f) ArmRecoil *= 0.80f; else ArmRecoil = 0f;
        if (ShoulderRecoil > 0.01f) ShoulderRecoil *= 0.86f; else ShoulderRecoil = 0f;
        if (SentryRecoil > 0.01f) SentryRecoil *= 0.82f; else SentryRecoil = 0f;
        if (LandSquash > 0) LandSquash--;
        if (VentTicks > 0) VentTicks--;
        if (MuzzleFlash > 0) MuzzleFlash--;

        // Client visual walk phase & ambient lighting update.
        if (!Main.dedServ)
            UpdateClientCosmetics();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < Main.maxPlayers; i++)
            if (_boostCooldown[i] > 0) _boostCooldown[i]--;

        // 1. Factory Production Line active fabrication cycle.
        UpdateFactoryProduction();

        // 2. Drydock recovery & refit countdown.
        if (RefitCooldown > 0) RefitCooldown--;
        if (State == ColossusState.Docked && IsBuilt)
        {
            if (Hull < ColossusData.MaxHull) Hull = Math.Min(ColossusData.MaxHull, Hull + 4);
            if (Fuel < ColossusData.MaxFuel) Fuel = Math.Min(ColossusData.MaxFuel, Fuel + 5);
            if (Charge < ColossusData.MaxCharge) Charge = Math.Min(ColossusData.MaxCharge, Charge + 12);
            if (Heat > 0) Heat = Math.Max(0, Heat - 2);
            if (++_syncTicker >= 45)
            {
                _syncTicker = 0;
                SendStatePacket();
            }
            return;
        }

        // 3. Stationed Autonomous Sentry Overwatch.
        if (State == ColossusState.Stationed)
        {
            UpdateStationedSentry();
            return;
        }

        // 4. Active Pilot validation (Descent & Piloted combat).
        if ((uint)PilotWhoAmI >= Main.maxPlayers || !Main.player[PilotWhoAmI].active)
        {
            WithdrawInternal(emergency: false, disconnect: true);
            return;
        }

        Player pilot = Main.player[PilotWhoAmI];
        if (pilot.dead || pilot.ghost || pilot.gravDir != 1)
        {
            WithdrawInternal(emergency: true, disconnect: false);
            return;
        }

        // Enforce strict anti-exploit mutual exclusion with legacy WalkerPilot.
        var oldWalker = pilot.GetModPlayer<WalkerPilot>();
        if (oldWalker.Model != Order.None)
            oldWalker.Leave();

        if (State == ColossusState.Descending)
        {
            UpdateDescent(pilot);
            return;
        }

        if (State == ColossusState.Piloted)
            UpdatePiloted(pilot);
    }

    private void UpdateFactoryProduction()
    {
        if (IsBuilt || !IsCurrentStageInvested)
        {
            _taskResumeWanted = false;
            return;
        }

        // Require an eligible clean foreman near the factory (pauses during SP debug/drill or
        // while no clean player is nearby, preserving invested materials and progress).
        Player foreman = FindEligibleForemanNearFactory();
        if (foreman == null)
        {
            if (TaskActive)
            {
                TaskActive = false;
                _taskResumeWanted = true;
                SendStatePacket();
            }
            return;
        }

        if (!TaskActive)
        {
            if (!_taskResumeWanted)
                return;

            TaskActive = true;
            _taskResumeWanted = false;
            _weldCueTimer = 1;
            SendStatePacket();
        }

        if (TaskProgress >= 100)
        {
            CompleteCurrentStage(foreman);
            return;
        }

        int duration = ColossusData.GetStageCycleDurationTicks(Stage);
        _taskSubTicks += 100;
        if (_taskSubTicks >= duration)
        {
            int steps = _taskSubTicks / duration;
            _taskSubTicks %= duration;
            TaskProgress = Math.Min(100, TaskProgress + steps);
            if (TaskProgress >= 100)
            {
                CompleteCurrentStage(foreman);
                return;
            }
            if (TaskProgress % 5 == 0)
                SendStatePacket();
        }

        if (++_weldCueTimer >= 28)
        {
            _weldCueTimer = 0;
            BroadcastVfx(ColossusVfxCue.WeldPulse, ResolveGantryPos(), Vector2.Zero, Stage);
        }
    }

    private bool CompleteCurrentStage(Player actor)
    {
        if (IsBuilt || !IsCurrentStageInvested)
            return false;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (!Conquest.Clean(Main.LocalPlayer))
            {
                if (TaskActive)
                {
                    TaskActive = false;
                    _taskResumeWanted = true;
                    SendStatePacket();
                }
                else
                {
                    _taskResumeWanted = true;
                }
                return false;
            }
            actor ??= Main.LocalPlayer;
        }
        else
        {
            if (actor == null || !Conquest.Clean(actor))
                actor = FindEligibleForemanNearFactory();
            if (actor == null)
            {
                if (TaskActive)
                {
                    TaskActive = false;
                    _taskResumeWanted = true;
                    SendStatePacket();
                }
                else
                {
                    _taskResumeWanted = true;
                }
                return false;
            }
        }

        int finished = Stage;
        Stage = Math.Min(ColossusData.TotalStages, Stage + 1);
        TaskProgress = Stage >= ColossusData.TotalStages ? 100 : 0;
        TaskActive = false;
        _taskResumeWanted = false;
        _taskSubTicks = 0;

        Vector2 g = ResolveGantryPos();
        if (Stage >= ColossusData.TotalStages)
        {
            Hull = ColossusData.MaxHull;
            Fuel = ColossusData.MaxFuel;
            Charge = ColossusData.MaxCharge;
            Heat = 0;
            RefitCooldown = 0;
            State = ColossusState.Docked;

            Conquest.Win(ColossusData.TitanBuiltBit, g);
            BroadcastVfx(ColossusVfxCue.Commissioned, g, Vector2.Zero, 4);
            Words.Announce("Ascension.Colossus.Built", ColossusData.GoldBright);

            int relayType = ModContent.ItemType<ColossusControlRelay>();
            bool gaveAny = false;
            foreach (var pl in Main.ActivePlayers)
            {
                if (Conquest.Clean(pl) && IsPlayerNearFactory(pl) && !pl.HasItem(relayType))
                {
                    Conquest.Give(pl, relayType, 1);
                    gaveAny = true;
                }
            }
            if (!gaveAny && actor != null && Conquest.Clean(actor) && !actor.HasItem(relayType))
                Conquest.Give(actor, relayType, 1);
        }
        else
        {
            BroadcastVfx(ColossusVfxCue.StageAdvance, g, Vector2.Zero, finished);
            Words.Announce("Ascension.Colossus.StageDone", ColossusData.PlasmaCyan,
                finished + 1, Words.Arg("Ascension.Colossus.StageName" + finished));
        }

        SendStatePacket();
        Conquest.SyncWorld();
        return true;
    }

    private void UpdateDescent(Player pilot)
    {
        if (--Descent > 0)
        {
            if (Descent % 8 == 0) SendStatePacket();
            return;
        }

        int mountId = ModContent.MountType<ColossusMount>();
        if (pilot.mount.Active || pilot.gravDir != 1 || !pilot.mount.CanMount(mountId, pilot))
        {
            Words.Tell(pilot, "Ascension.Colossus.NoSpace", Color.Orange);
            State = ColossusState.Docked;
            PilotWhoAmI = -1;
            SendStatePacket();
            return;
        }

        State = ColossusState.Piloted;
        _mountGrace = 18;
        LandSquash = 24;
        VentTicks = 34;
        pilot.mount.SetMount(mountId, pilot);
        pilot.AddBuff(ModContent.BuffType<ColossusLink>(), 20);
        BroadcastVfx(ColossusVfxCue.Touchdown, pilot.Bottom, Vector2.Zero, 0);

        // Authoritative touchdown shockwave clears crowding enemies without harming tiles.
        SpawnAuthorizedShot(pilot, ModContent.ProjectileType<ColossusShockwave>(),
            pilot.Bottom - Vector2.UnitY * 18f, Vector2.Zero,
            ColossusData.TouchdownDamage(), 11f, 2f, 0f, 0f);

        SendStatePacket();
    }

    private void UpdatePiloted(Player pilot)
    {
        int mountId = ModContent.MountType<ColossusMount>();
        bool mounted = pilot.mount.Active && pilot.mount.Type == mountId;
        if (_mountGrace > 0) _mountGrace--;
        if (_mountGrace == 0 && !mounted)
        {
            // Player unmounted via vanilla key -> Station Colossus cleanly!
            StationInternal(pilot);
            return;
        }

        pilot.AddBuff(ModContent.BuffType<ColossusLink>(), 16);

        // Timers & reactor charge recovery.
        if (PrimaryCooldown > 0) PrimaryCooldown--;
        if (SecondaryCooldown > 0) SecondaryCooldown--;
        if (OverheatTicks > 0)
        {
            OverheatTicks--;
            Heat = Math.Max(0, Heat - 2);
            VentTicks = Math.Max(VentTicks, 12);
        }

        bool braced = Math.Abs(pilot.velocity.X) < 0.35f && pilot.velocity.Y == 0f;
        int chargeGain = SiegePhase == ColossusSiegePhase.Charging ? 0 : (braced ? 9 : 6);
        Charge = Math.Min(ColossusData.MaxCharge, Charge + chargeGain);

        // Thermal dissipation.
        _idleFireTicks++;
        if (OverheatTicks == 0 && SiegePhase == ColossusSiegePhase.None && _idleFireTicks > 16 && Heat > 0)
        {
            int cool = _idleFireTicks > 34 ? 2 : 1;
            if (Heat >= 50 && VentTicks == 0 && _idleFireTicks == 18)
                VentTicks = 24;
            Heat = Math.Max(0, Heat - cool);
        }

        // Reactor Fuel upkeep.
        if (++_fuelTick >= 6)
        {
            _fuelTick = 0;
            Fuel = Math.Max(0, Fuel - 1);
            if (Fuel <= 220 && _lowFuelWarned == 0)
            {
                _lowFuelWarned = 1;
                Words.Tell(pilot, "Ascension.Colossus.LowFuel", Color.Orange);
            }
            if (Fuel <= 0)
            {
                WithdrawInternal(emergency: true, disconnect: false);
                return;
            }
        }

        // Siege Strike 3-phase execution.
        if (SiegePhase != ColossusSiegePhase.None)
        {
            UpdateSiegeSequence(pilot);
        }
        else
        {
            if (--_inputStale <= 0) _inputMask = 0;

            if (mounted && !pilot.CCed && !pilot.noItems && OverheatTicks == 0)
            {
                if ((_inputMask & 2) != 0 && SecondaryCooldown == 0 && Charge >= ColossusData.SiegeChargeCost)
                    StartSiegeStrike(pilot);
                else if ((_inputMask & 1) != 0 && PrimaryCooldown == 0 && Charge >= ColossusData.PrimaryChargeCost)
                    FirePlasmaDestructor(pilot);
            }
        }

        if (++_syncTicker >= 12)
        {
            _syncTicker = 0;
            SendStatePacket();
        }
    }

    private void FirePlasmaDestructor(Player pilot)
    {
        bool overclocked = IsOverclocked;
        Vector2 muzzle = GetPlasmaMuzzle(pilot.Bottom, Facing, Aim, 0f, out Vector2 dir);
        float speed = overclocked ? 25.5f : 22f;
        int dmg = ColossusData.PlasmaDamage(overclocked);

        // Twin superheavy barrels fire a tight paired plasma-rail salvo.
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 muzzleA = muzzle + perp * 5f;
        Vector2 muzzleB = muzzle - perp * 5f;
        SpawnAuthorizedShot(pilot, ModContent.ProjectileType<ColossusPlasmaShell>(),
            muzzleA, dir * speed, dmg, overclocked ? 9.5f : 7.5f, overclocked ? 1f : 0f, 0f, 0f);
        SpawnAuthorizedShot(pilot, ModContent.ProjectileType<ColossusPlasmaShell>(),
            muzzleB, dir.RotatedBy(Facing * 0.018f) * (speed * 0.96f), (int)(dmg * 0.65f), 5f, overclocked ? 1f : 0f, 0f, 0f);

        Charge -= ColossusData.PrimaryChargeCost;
        PrimaryCooldown = overclocked ? ColossusData.PrimaryCooldownTicks - 3 : ColossusData.PrimaryCooldownTicks;
        Heat = Math.Min(ColossusData.MaxHeat, Heat + (overclocked ? 13 : 11));
        _idleFireTicks = 0;
        ArmRecoil = 1f;
        MuzzleFlash = 6;

        if (Heat >= ColossusData.MaxHeat)
            TriggerThermalOverload(pilot);
        else
            SendStatePacket();
    }

    private void StartSiegeStrike(Player pilot)
    {
        Charge -= ColossusData.SiegeChargeCost;
        SecondaryCooldown = ColossusData.SecondaryCooldownTicks;
        SiegePhase = ColossusSiegePhase.Charging;
        SiegeTicks = ColossusData.SiegeChargeTicks;
        SiegeTarget = Aim;
        _idleFireTicks = 0;

        Vector2 emitter = GetSiegeEmitter(pilot.Bottom, Facing, 0f);
        BroadcastVfx(ColossusVfxCue.SiegeCharge, emitter, SiegeTarget, Facing);
        SendStatePacket();
    }

    private void UpdateSiegeSequence(Player pilot)
    {
        if (SiegePhase == ColossusSiegePhase.Charging)
        {
            // Gently track aim during first half of charge, then lock final corridor.
            if (SiegeTicks > ColossusData.SiegeChargeTicks / 2)
                SiegeTarget = Vector2.Lerp(SiegeTarget, Aim, 0.25f);

            if (--SiegeTicks <= 0)
            {
                SiegePhase = ColossusSiegePhase.Firing;
                SiegeTicks = ColossusData.SiegeFireTicks;
                ShoulderRecoil = 1f;
                ArmRecoil = 0.65f;
                LandSquash = 18;
                VentTicks = 44;
                Heat = Math.Min(ColossusData.MaxHeat, Heat + 42);
                _idleFireTicks = 0;

                Vector2 emitter = GetSiegeEmitter(pilot.Bottom, Facing, 0f);
                Vector2 dir = (SiegeTarget - emitter).SafeNormalize(Vector2.UnitX * Facing);
                SpawnAuthorizedShot(pilot, ModContent.ProjectileType<ColossusSiegeBeam>(),
                    emitter, dir, ColossusData.SiegeBeamDamage(), 12f, SiegeTarget.X, SiegeTarget.Y, 0f);

                BroadcastVfx(ColossusVfxCue.SiegeFire, emitter, SiegeTarget, Facing);
                SendStatePacket();
            }
            return;
        }

        if (SiegePhase == ColossusSiegePhase.Firing)
        {
            if (--SiegeTicks <= 0)
            {
                SiegePhase = ColossusSiegePhase.Venting;
                SiegeTicks = ColossusData.SiegeVentTicks;
                VentTicks = Math.Max(VentTicks, 30);
                if (Heat >= ColossusData.MaxHeat)
                    TriggerThermalOverload(pilot);
                else
                    SendStatePacket();
            }
            return;
        }

        if (SiegePhase == ColossusSiegePhase.Venting)
        {
            Heat = Math.Max(0, Heat - 1);
            if (--SiegeTicks <= 0)
            {
                SiegePhase = ColossusSiegePhase.None;
                SendStatePacket();
            }
        }
    }

    private void TriggerThermalOverload(Player pilot)
    {
        OverheatTicks = ColossusData.OverheatLockTicks;
        VentTicks = ColossusData.OverheatLockTicks;
        SiegePhase = ColossusSiegePhase.None;
        SiegeTicks = 0;
        BroadcastVfx(ColossusVfxCue.ThermalVent, pilot.Bottom, Vector2.Zero, Facing);
        SpawnAuthorizedShot(pilot, ModContent.ProjectileType<ColossusShockwave>(),
            pilot.Center - Vector2.UnitY * 40f, Vector2.Zero,
            (int)MathF.Round(160f * ColossusData.ProgressionScale()), 10f, 3f, 0f, 0f);
        Words.Tell(pilot, "Ascension.Colossus.Overheat", ColossusData.SiegeAmber);
        SendStatePacket();
    }

    private void UpdateStationedSentry()
    {
        // Slow sentry upkeep; auto-withdraw if fuel depleted.
        if (++_fuelTick >= 10)
        {
            _fuelTick = 0;
            Fuel = Math.Max(0, Fuel - 1);
            if (Fuel <= 0)
            {
                WithdrawInternal(emergency: false, disconnect: false);
                return;
            }
        }

        if (Heat > 0 && Main.GameUpdateCount % 4 == 0) Heat--;
        if (Charge < ColossusData.MaxCharge) Charge = Math.Min(ColossusData.MaxCharge, Charge + 4);

        if (_sentryCooldown > 0)
        {
            _sentryCooldown--;
        }
        else
        {
            _sentryCooldown = 38;
            int targetIdx = DoctrineTargetFilter.FindNearestValidNpc(
                StationedPos - Vector2.UnitY * 130f, ColossusData.SentryRange, null, requireLineOfSight: true);
            if (targetIdx >= 0)
            {
                NPC target = Main.npc[targetIdx];
                Player carrier = FindNearestActivePlayer(StationedPos, 1800f);
                if (carrier != null)
                {
                    Facing = target.Center.X >= StationedPos.X ? 1 : -1;
                    SentryAim = target.Center;
                    Vector2 muzzle = GetPlasmaMuzzle(StationedPos, Facing, target.Center, 0f, out Vector2 dir);
                    SpawnAuthorizedShot(carrier, ModContent.ProjectileType<ColossusPlasmaShell>(),
                        muzzle, dir * 20f, ColossusData.SentryDamage(), 5f, 2f, 0f, 0f);
                    SentryRecoil = 1f;
                    BroadcastVfx(ColossusVfxCue.SentryShot, muzzle, target.Center, Facing);
                    SendStatePacket();
                    return;
                }
            }
        }

        if (++_syncTicker >= 30)
        {
            _syncTicker = 0;
            SendStatePacket();
        }
    }

    private void UpdateClientCosmetics()
    {
        if (Main.gameMenu || !Main.LocalPlayer.active) return;

        // Ambient light & welding dust at the Factory Drydock.
        Vector2 g = ResolveGantryPos();
        if (g != Vector2.Zero && Main.LocalPlayer.DistanceSQ(g) < 2200f * 2200f)
        {
            Lighting.AddLight(g - Vector2.UnitY * 140f,
                IsBuilt ? new Vector3(0.32f, 0.72f, 0.92f) : new Vector3(0.82f, 0.56f, 0.24f));
            if (TaskActive && Main.GameUpdateCount % (BattleEffects.Reduced ? 8 : 4) == 0)
            {
                float craneX = MathF.Sin(Main.GameUpdateCount * 0.045f) * 62f;
                float workY = -54f - Stage * 42f;
                Vector2 weldPos = g + new Vector2(craneX, workY);
                BattleEffects.Sparks(weldPos, DustID.Torch, 3, 4.2f, 1.15f, new Vector2(0f, 2.2f), gravity: true);
                Lighting.AddLight(weldPos, 1.1f, 0.78f, 0.35f);
            }
        }

        // Piloted mech walking gait, footfall weight, and dorsal exhaust.
        if (State is ColossusState.Piloted or ColossusState.Descending &&
            (uint)PilotWhoAmI < Main.maxPlayers && Main.player[PilotWhoAmI] is { active: true } pilot)
        {
            if (State == ColossusState.Descending)
            {
                if (Descent > 0 && Descent < DescentTotal - 6 && Main.GameUpdateCount % 2 == 0)
                {
                    Vector2 body = pilot.Bottom - Vector2.UnitY * DescentHeight;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        BattleEffects.Sparks(body + new Vector2(side * 44f, -32f), DustID.IceTorch, 3, 2.5f, 1.6f, Vector2.UnitY * 6.5f);
                        BattleEffects.Sparks(body + new Vector2(side * 44f, -26f), DustID.Torch, 2, 2f, 1.35f, Vector2.UnitY * 5.2f);
                    }
                    Lighting.AddLight(body - Vector2.UnitY * 40f, 0.48f, 0.88f, 1.25f);
                }
                return;
            }

            if (pilot.whoAmI == Main.myPlayer)
            {
                Aim = SanitizeAim(pilot, Main.MouseWorld);
                Facing = Aim.X >= pilot.Center.X ? 1 : -1;
            }

            bool onGround = pilot.velocity.Y == 0f;
            if (!onGround)
            {
                _airTicks++;
                if (_airTicks % 2 == 0)
                {
                    Vector2 vent = GetDorsalVent(pilot.Bottom, Facing);
                    BattleEffects.Sparks(vent, DustID.IceTorch, 2, 1.8f, 1.25f, new Vector2(-Facing * 1.6f, 4.2f));
                }
            }
            else
            {
                if (_airTicks >= 10)
                {
                    LandSquash = Math.Min(18, _airTicks / 2 + 6);
                    bool hard = _airTicks >= 22;
                    BattleEffects.Play("Step", pilot.Bottom, hard ? 0.84f : 0.56f, -0.44f);
                    BattleEffects.Sparks(pilot.Bottom, DustID.Smoke, hard ? 16 : 8, 3.8f, 1.35f, -Vector2.UnitY * 1.6f);
                    if (hard)
                    {
                        BattleEffects.Kick(pilot.Bottom, 5.2f, 900f);
                        EngineEffects.SpawnShockwave(pilot.Bottom, 14f, 96f, ColossusData.GoldBright * 0.8f, Color.White * 0.65f, 12, grounded: true);
                    }
                }
                _airTicks = 0;

                if (Math.Abs(pilot.velocity.X) > 0.18f)
                {
                    int prevStep = (int)(WalkPhase / MathHelper.Pi);
                    WalkPhase += Math.Abs(pilot.velocity.X) * 0.044f;
                    int nextStep = (int)(WalkPhase / MathHelper.Pi);
                    if (nextStep != prevStep)
                    {
                        bool alt = nextStep % 2 == 0;
                        BattleEffects.Play("Step", pilot.Bottom, 0.62f, -0.44f + (alt ? 0.03f : -0.03f));
                        BattleEffects.Play("Servo", pilot.Bottom, 0.30f, -0.34f);
                        Vector2 footPos = pilot.Bottom + new Vector2((alt ? 24f : -24f) * Facing, -2f);
                        BattleEffects.Sparks(footPos, DustID.Smoke, 7, 2.2f, 1.3f, -Vector2.UnitY * 1.1f);
                        BattleEffects.Kick(pilot.Bottom, 2.1f, 560f);
                    }
                }
            }

            // Optics, thermal barrel glow, and dorsal steam vents.
            if (Main.LocalPlayer.DistanceSQ(pilot.Center) < 2400f * 2400f)
            {
                Lighting.AddLight(pilot.Bottom + new Vector2(18f * Facing, -184f), 0.45f, 0.88f, 1.15f);
                if (VentTicks > 0 && VentTicks % (BattleEffects.Reduced ? 5 : 3) == 0)
                {
                    Vector2 vent = GetDorsalVent(pilot.Bottom, Facing);
                    EngineEffects.SpawnSmoke(vent, 1, 8f, 2.4f, new Color(72, 80, 96),
                        OverheatTicks > 0 ? ColossusData.SiegeAmber : ColossusData.PlasmaCore, 10f, 28);
                }
                if (SiegePhase == ColossusSiegePhase.Charging && Main.GameUpdateCount % 2 == 0)
                {
                    Vector2 emitter = GetSiegeEmitter(pilot.Bottom, Facing, ShoulderRecoil);
                    BattleEffects.Sparks(emitter + Main.rand.NextVector2CircularEdge(26f, 26f),
                        DustID.Torch, 2, 1.2f, 1.3f, Vector2.Zero);
                    Lighting.AddLight(emitter, 1.2f, 0.85f, 0.36f);
                }
            }
        }
        else if (State == ColossusState.Stationed && Main.LocalPlayer.DistanceSQ(StationedPos) < 2200f * 2200f)
        {
            Lighting.AddLight(StationedPos + new Vector2(16f * Facing, -184f), 0.36f, 0.78f, 0.96f);
        }
    }

    // -------------------------------------------------------------------------
    // Networking: SERVER -> CLIENT packets via Conquest.Packet(8)
    // -------------------------------------------------------------------------

    internal void SendStatePacket(int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write((byte)ColossusPacketOp.FullState);
        WriteStatePayload(packet);
        packet.Send(toClient);
    }

    private void WriteStatePayload(BinaryWriter w)
    {
        w.Write((byte)Stage);
        w.Write(MaterialsMask);
        w.Write((byte)Math.Clamp(TaskProgress, 0, 100));
        w.Write(TaskActive);
        w.Write((byte)State);
        w.Write((short)PilotWhoAmI);
        w.Write((sbyte)Facing);
        w.Write((ushort)Math.Clamp(Hull, 0, ColossusData.MaxHull));
        w.Write((ushort)Math.Clamp(Fuel, 0, ColossusData.MaxFuel));
        w.Write((ushort)Math.Clamp(Charge, 0, ColossusData.MaxCharge));
        w.Write((byte)Math.Clamp(Heat, 0, ColossusData.MaxHeat));
        w.Write((byte)Math.Clamp(Descent, 0, 255));
        w.Write((byte)Math.Clamp(DescentTotal, 1, 255));
        w.Write((ushort)Math.Clamp(RefitCooldown, 0, 65000));
        w.Write((ushort)Math.Clamp(SecondaryCooldown, 0, 65000));
        w.Write((ushort)Math.Clamp(OverheatTicks, 0, 65000));
        w.Write((byte)SiegePhase);
        w.Write((byte)Math.Clamp(SiegeTicks, 0, 255));
        w.Write(StationedPos.X);
        w.Write(StationedPos.Y);
        w.Write(Aim.X);
        w.Write(Aim.Y);
        w.Write(SiegeTarget.X);
        w.Write(SiegeTarget.Y);
    }

    private void ReadStatePayload(BinaryReader r)
    {
        var prevState = State;
        var prevSiege = SiegePhase;
        int prevPilot = PilotWhoAmI;

        Stage = Math.Clamp((int)r.ReadByte(), 0, ColossusData.TotalStages);
        MaterialsMask = r.ReadByte();
        TaskProgress = Math.Clamp((int)r.ReadByte(), 0, 100);
        TaskActive = r.ReadBoolean();
        State = (ColossusState)r.ReadByte();
        PilotWhoAmI = r.ReadInt16();
        Facing = r.ReadSByte() >= 0 ? 1 : -1;
        Hull = r.ReadUInt16();
        Fuel = r.ReadUInt16();
        Charge = r.ReadUInt16();
        Heat = r.ReadByte();
        Descent = r.ReadByte();
        DescentTotal = Math.Max(1, (int)r.ReadByte());
        RefitCooldown = r.ReadUInt16();
        SecondaryCooldown = r.ReadUInt16();
        OverheatTicks = r.ReadUInt16();
        SiegePhase = (ColossusSiegePhase)r.ReadByte();
        SiegeTicks = r.ReadByte();

        Vector2 stPos = new(r.ReadSingle(), r.ReadSingle());
        Vector2 aim = new(r.ReadSingle(), r.ReadSingle());
        Vector2 siege = new(r.ReadSingle(), r.ReadSingle());
        if (float.IsFinite(stPos.X) && float.IsFinite(stPos.Y)) StationedPos = stPos;
        if (float.IsFinite(siege.X) && float.IsFinite(siege.Y)) SiegeTarget = siege;
        if (float.IsFinite(aim.X) && float.IsFinite(aim.Y) &&
            (PilotWhoAmI != Main.myPlayer || State != ColossusState.Piloted))
            Aim = aim;

        // Keep local player mount cleanly synchronized on client transitions.
        if (Main.netMode == NetmodeID.MultiplayerClient && Main.LocalPlayer is { active: true } local)
        {
            int mountId = ModContent.MountType<ColossusMount>();
            bool shouldBeMounted = State == ColossusState.Piloted && PilotWhoAmI == local.whoAmI && !local.dead && !local.ghost;
            if (shouldBeMounted && (!local.mount.Active || local.mount.Type != mountId))
            {
                CancelArmorManeuvers(local);
                local.mount.SetMount(mountId, local);
            }
            else if (!shouldBeMounted && local.mount.Active && local.mount.Type == mountId &&
                (prevPilot == local.whoAmI || prevState == ColossusState.Piloted))
            {
                local.mount.Dismount(local);
            }
        }

        if (prevSiege != ColossusSiegePhase.Firing && SiegePhase == ColossusSiegePhase.Firing)
        {
            ShoulderRecoil = 1f;
            ArmRecoil = 0.65f;
            LandSquash = 18;
            VentTicks = 40;
        }
    }

    private void SpawnAuthorizedShot(Player owner, int projType, Vector2 start, Vector2 vel,
        int damage, float knockback, float ai0, float ai1, float ai2)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || owner == null || !owner.active || owner.dead || owner.ghost)
            return;

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket p = Conquest.Packet(Channel);
            p.Write((byte)ColossusPacketOp.AuthorizedShot);
            p.Write(projType);
            p.Write(start.X);
            p.Write(start.Y);
            p.Write(vel.X);
            p.Write(vel.Y);
            p.Write(damage);
            p.Write(knockback);
            p.Write(ai0);
            p.Write(ai1);
            p.Write(ai2);
            p.Send(owner.whoAmI);
            return;
        }

        Projectile.NewProjectile(owner.GetSource_Misc("wh40k_colossus"), start, vel, projType,
            damage, knockback, owner.whoAmI, ai0, ai1, ai2);
    }

    private void BroadcastVfx(ColossusVfxCue cue, Vector2 a, Vector2 b, int extra)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayVfxCue(cue, a, b, extra);
            return;
        }
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket p = Conquest.Packet(Channel);
            p.Write((byte)ColossusPacketOp.WorldVfx);
            p.Write((byte)cue);
            p.Write(a.X);
            p.Write(a.Y);
            p.Write(b.X);
            p.Write(b.Y);
            p.Write((short)extra);
            p.Send();
        }
    }

    public override void Read(BinaryReader r)
    {
        try
        {
            var op = (ColossusPacketOp)r.ReadByte();
            if (op == ColossusPacketOp.FullState)
            {
                ReadStatePayload(r);
                return;
            }

            if (op == ColossusPacketOp.AuthorizedShot)
            {
                int type = r.ReadInt32();
                if (type != ModContent.ProjectileType<ColossusPlasmaShell>() &&
                    type != ModContent.ProjectileType<ColossusSiegeBeam>() &&
                    type != ModContent.ProjectileType<ColossusShockwave>())
                    return;

                Vector2 start = new(r.ReadSingle(), r.ReadSingle());
                Vector2 vel = new(r.ReadSingle(), r.ReadSingle());
                int dmg = r.ReadInt32();
                float kb = r.ReadSingle();
                float ai0 = r.ReadSingle(), ai1 = r.ReadSingle(), ai2 = r.ReadSingle();

                Player local = Main.LocalPlayer;
                if (local == null || !local.active || local.dead || local.ghost) return;
                if (!float.IsFinite(start.LengthSquared()) || !float.IsFinite(vel.LengthSquared()) ||
                    !float.IsFinite(kb + ai0 + ai1 + ai2))
                    return;

                if (type == ModContent.ProjectileType<ColossusPlasmaShell>() && ai0 < 1.5f)
                {
                    ArmRecoil = 1f;
                    MuzzleFlash = 6;
                }

                Projectile.NewProjectile(local.GetSource_Misc("wh40k_colossus"), start, vel, type,
                    dmg, kb, local.whoAmI, ai0, ai1, ai2);
                return;
            }

            if (op == ColossusPacketOp.WorldVfx)
            {
                var cue = (ColossusVfxCue)r.ReadByte();
                Vector2 a = new(r.ReadSingle(), r.ReadSingle());
                Vector2 b = new(r.ReadSingle(), r.ReadSingle());
                int extra = r.ReadInt16();
                if (float.IsFinite(a.X) && float.IsFinite(a.Y))
                    PlayVfxCue(cue, a, b, extra);
            }
        }
        catch (EndOfStreamException) { }
    }

    private void PlayVfxCue(ColossusVfxCue cue, Vector2 a, Vector2 b, int extra)
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return;
        if (Main.LocalPlayer.DistanceSQ(a) > 2600f * 2600f && Main.LocalPlayer.DistanceSQ(b) > 2600f * 2600f)
            return;

        switch (cue)
        {
            case ColossusVfxCue.Touchdown:
                LandSquash = 24;
                VentTicks = 36;
                BattleEffects.Play("Landing", a, 1f, -0.36f);
                BattleEffects.Play("Hammer", a, 0.72f, -0.40f);
                BattleEffects.Kick(a, 10f, 1800f);
                BattleEffects.Burst(a, ColossusData.GoldBright, 36, 12f);
                EngineEffects.SpawnShockwave(a, 22f, 185f, ColossusData.GoldBright, ColossusData.PlasmaCore, 22, grounded: true);
                EngineEffects.SpawnDebris(a - Vector2.UnitY * 6f, 24, 4f, 11f, ColossusData.SteelDark, ColossusData.GoldBright, -5.8f);
                EngineEffects.SpawnSmoke(a - Vector2.UnitY * 8f, 14, 58f, 2.2f, ColossusData.SteelDark, ColossusData.GoldBright, 14f, 48);
                EngineEffects.SpawnScorch(a, 92f, ColossusData.PlasmaCyan, 240);
                EngineEffects.PulseAmbient(a, new Color(130, 205, 255), 0.18f, 1500f, 5, 0.86f);
                break;

            case ColossusVfxCue.SiegeCharge:
                BattleEffects.Play("Lock", a, 0.92f, -0.28f);
                BattleEffects.Play("Boost", a, 0.74f, -0.36f);
                BattleEffects.Burst(a, ColossusData.SiegeAmber, 18, 6.5f);
                break;

            case ColossusVfxCue.SiegeFire:
                ShoulderRecoil = 1f;
                ArmRecoil = 0.65f;
                LandSquash = 18;
                VentTicks = 42;
                break;

            case ColossusVfxCue.ThermalVent:
                VentTicks = ColossusData.OverheatLockTicks;
                BattleEffects.Play("Alarm", a, 0.78f, -0.22f);
                BattleEffects.Play("Servo", a, 0.82f, -0.38f);
                EngineEffects.SpawnSmoke(a - Vector2.UnitY * 220f, 12, 34f, 2.6f, ColossusData.SteelDark, ColossusData.PlasmaCore, 13f, 42);
                break;

            case ColossusVfxCue.Withdraw:
                BattleEffects.Play("Boost", a, 0.86f, -0.32f);
                BattleEffects.Play("Servo", a, 0.72f, -0.28f);
                EngineEffects.SpawnSmoke(a - Vector2.UnitY * 80f, 12, 42f, 2.4f, ColossusData.SteelDark,
                    extra > 0 ? ColossusData.SiegeAmber : ColossusData.PlasmaCore, 12f, 40);
                BattleEffects.Burst(a - Vector2.UnitY * 80f, extra > 0 ? Color.OrangeRed : ColossusData.PlasmaCyan, 24, 9f);
                break;

            case ColossusVfxCue.Station:
                BattleEffects.Play("Servo", a, 0.74f, extra > 0 ? -0.14f : -0.30f);
                BattleEffects.Play("Step", a, 0.68f, -0.40f);
                EngineEffects.SpawnSmoke(a - Vector2.UnitY * 12f, 6, 36f, 1.4f, ColossusData.SteelDark, ColossusData.PlasmaCore, 10f, 30);
                break;

            case ColossusVfxCue.WeldPulse:
                BattleEffects.Play("Servo", a - Vector2.UnitY * 100f, 0.44f, -0.18f);
                Vector2 sparkAt = a + new Vector2(Main.rand.NextFloat(-56f, 56f), -50f - extra * 40f);
                BattleEffects.Sparks(sparkAt, DustID.Torch, 12, 5.2f, 1.3f, new Vector2(0f, 1.8f), gravity: true);
                EngineEffects.SpawnSmoke(sparkAt, 2, 10f, 1.5f, ColossusData.SteelDark, ColossusData.SiegeAmber, 8f, 26);
                break;

            case ColossusVfxCue.StageAdvance:
                BattleEffects.Play("Ready", a - Vector2.UnitY * 120f, 0.88f, -0.14f);
                BattleEffects.Burst(a - Vector2.UnitY * (70f + extra * 42f), ColossusData.GoldBright, 26, 8.5f);
                BattleEffects.Kick(a, 4.5f, 1100f);
                break;

            case ColossusVfxCue.Commissioned:
                BattleEffects.Play("Victory", a - Vector2.UnitY * 140f, 0.96f, -0.10f);
                BattleEffects.Play("Toll", a - Vector2.UnitY * 140f, 0.88f, -0.26f);
                BattleEffects.Kick(a, 8.5f, 1800f);
                BattleEffects.Burst(a - Vector2.UnitY * 150f, ColossusData.GoldBright, 42, 12f);
                EngineEffects.SpawnShockwave(a, 24f, 210f, ColossusData.GoldBright, ColossusData.PlasmaCore, 24, grounded: true);
                EngineEffects.PulseAmbient(a, new Color(255, 224, 150), 0.20f, 1800f, 8, 0.88f);
                break;

            case ColossusVfxCue.SentryShot:
                SentryRecoil = 1f;
                SentryAim = b;
                break;

            case ColossusVfxCue.HullImpact:
                BattleEffects.Play("Hammer", a, 0.54f, 0.14f);
                BattleEffects.Sparks(a, DustID.Electric, 8, 5f, 1.2f);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static void CancelArmorManeuvers(Player p)
    {
        if (p.TryGetModPlayer<PowerArmor>(out var armor))
        {
            armor.CancelManeuvers(broadcast: false);
            armor.DonningTimer = 0;
        }
    }

    private static bool HasDeployClearance(Player p)
    {
        Vector2 topLeft = p.Bottom - new Vector2(36f, 156f);
        return !Collision.SolidCollision(topLeft, 72, 148) && !Collision.LavaCollision(topLeft, 72, 148);
    }

    private static Vector2 SanitizeAim(Player p, Vector2 raw)
    {
        if (!float.IsFinite(raw.X) || !float.IsFinite(raw.Y))
            return p.Center + Vector2.UnitX * p.direction * 320f;
        Vector2 delta = raw - p.Center;
        float lenSq = delta.LengthSquared();
        if (!float.IsFinite(lenSq) || lenSq < 16f)
            return p.Center + Vector2.UnitX * p.direction * 320f;
        if (lenSq > ColossusData.MaxAimRange * ColossusData.MaxAimRange)
            return p.Center + Vector2.Normalize(delta) * ColossusData.MaxAimRange;
        return raw;
    }

    private Player FindEligibleForemanNearFactory()
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Player local = Main.LocalPlayer;
            return Conquest.Clean(local) && IsPlayerNearFactory(local) ? local : null;
        }

        foreach (var pl in Main.ActivePlayers)
        {
            if (Conquest.Clean(pl) && IsPlayerNearFactory(pl))
                return pl;
        }
        return null;
    }

    private static Player FindEligibleCombatActor(NPC npc)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return Conquest.Clean(Main.LocalPlayer) ? Main.LocalPlayer : null;

        if (npc != null)
        {
            if ((uint)npc.lastInteraction < Main.maxPlayers)
            {
                Player last = Main.player[npc.lastInteraction];
                if (Conquest.Clean(last))
                    return last;
            }

            if (npc.playerInteraction != null)
            {
                for (int i = 0; i < Main.maxPlayers && i < npc.playerInteraction.Length; i++)
                {
                    if (npc.playerInteraction[i] && Conquest.Clean(Main.player[i]))
                        return Main.player[i];
                }
            }

            Player near = FindNearestCleanPlayer(npc.Center, 2200f);
            if (near != null)
                return near;
        }

        return null;
    }

    private static Player FindNearestCleanPlayer(Vector2 pos, float maxDist)
    {
        Player best = null;
        float bestSq = maxDist * maxDist;
        foreach (var p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            float sq = p.DistanceSQ(pos);
            if (sq < bestSq)
            {
                bestSq = sq;
                best = p;
            }
        }
        return best;
    }

    private static Player FindNearestActivePlayer(Vector2 pos, float maxDist)
    {
        Player best = null;
        float bestSq = maxDist * maxDist;
        foreach (var p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost) continue;
            float sq = p.DistanceSQ(pos);
            if (sq < bestSq)
            {
                bestSq = sq;
                best = p;
            }
        }
        return best;
    }

    private static string FormatCostSummary(ColossusData.MaterialCost[] costs)
    {
        string[] parts = new string[costs.Length];
        for (int i = 0; i < costs.Length; i++)
            parts[i] = Words.Text("Ascension.Colossus." + costs[i].LabelKey) + " x" + costs[i].Count;
        return string.Join(", ", parts);
    }
}

public sealed class ColossusGlobalNPC : GlobalNPC
{
    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ColossusSystem.Instance?.NotifyCombatKill(npc);
    }
}
