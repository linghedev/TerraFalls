using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 9 Expedition module: Reliquary.
/// Owns five distinct optional exploration adventures across the five real world landmarks
/// (City, Cathedral, Works, Hive, Tomb) using Conquest.Site(s) and Conquest.Post(f) via Conquest.Home(f).
/// Strictly server-authoritative, replayable, zero permanent tile edits, clean isolation from other campaigns.
/// </summary>
public sealed partial class ReliquarySystem : Expedition
{
    public static ReliquarySystem Instance => ModContent.GetInstance<ReliquarySystem>();

    public override int Channel => ReliquaryData.ChannelId;
    public override bool IsBattle => Active;

    public bool Active => Phase != ReliquaryPhase.Idle;
    public ReliquaryPhase Phase { get; private set; }
    public int SiteId { get; private set; }
    public ushort Serial { get; private set; }
    public bool IsReplay { get; private set; }
    public Vector2 SiteOrigin { get; private set; }
    public int Tick { get; private set; }
    public int AwayTicks { get; private set; }
    public int EndTicks { get; private set; }

    // Shared compact progress registers (meaning defined per site in ReliquarySites.cs)
    // City:      ObjectiveCount = bells rung (0..3), ObjectiveGoal = 3, AuxValue = route resonance ticks, AuxTimer = next bell (0..2)
    // Cathedral: ObjectiveCount = censers lit (0..3), ObjectiveGoal = 3, AuxValue = Faith (0..100), AuxTimer = flame carriers count
    // Works:     ObjectiveCount = grid MW (0..12), ObjectiveGoal = 12, AuxValue = sync % (0..100), AuxTimer = active fault node (-1 if none)
    // Hive:      ObjectiveCount = clutches purged (0..4), ObjectiveGoal = 4, AuxValue = maturing clutch node index (-1 if none), AuxTimer = hatch ticks left
    // Tomb:      ObjectiveCount = pylons shattered (0..3), ObjectiveGoal = 3, AuxValue = reanimations countered, AuxTimer = active reanimating fluxes
    public int ObjectiveCount { get; private set; }
    public int ObjectiveGoal { get; private set; }
    public int AuxValue { get; private set; }
    public int AuxTimer { get; private set; }

    public int NodeCount { get; private set; }
    public readonly ReliquaryNode[] Nodes = new ReliquaryNode[ReliquaryData.MaxNodes];
    public readonly ReliquaryReanimFlux[] Fluxes = new ReliquaryReanimFlux[ReliquaryData.MaxFluxes];
    public readonly ReliquaryHazard[] Hazards = new ReliquaryHazard[ReliquaryData.MaxHazards];

    private const byte PacketSnapshot = 0;
    private const byte PacketDamageCue = 1;
    private const int CombatTargetSlots = ReliquaryData.MaxFluxes + ReliquaryData.MaxNodes;

    private enum ReliquaryDamageKind : byte
    {
        WorksConduitArc = 0
    }

    private sealed class ProjHitRecord
    {
        public int Type;
        public int Owner;
        public int Identity;
        public readonly ulong[] ReadyAt = new ulong[CombatTargetSlots];
    }

    // Server-only transient tracking
    private readonly HashSet<string> _claimedNames = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ProjHitRecord> _projHitRecords = new();
    private readonly Dictionary<long, ulong> _idStaticHitGate = new();
    private readonly List<int> _staleProjKeys = new();
    private readonly List<long> _staleStaticKeys = new();
    private readonly uint[] _meleeSwingHitMask = new uint[Main.maxPlayers];
    private readonly int[] _meleeLastAnim = new int[Main.maxPlayers];
    private readonly int[] _meleeLastItem = new int[Main.maxPlayers];
    private uint _damageSeq;
    private readonly ulong[] _arcStrikeStamp = new ulong[Main.maxPlayers];
    private readonly ulong[] _cinderPoolStamp = new ulong[Main.maxPlayers];
    private int _spawnTimer;
    private int _hazardTimer;
    private int _syncThrottle;

    // Client/SP damage cue deduplication
    private ushort _appliedDamageSerial;
    private uint _appliedDamageSeq;
    private readonly ulong[] _appliedDamageKindStamp = new ulong[1];

    // Client-side helper event hook (invoked on SP and MP clients)
    internal static Action<ReliquaryCue, Vector2, byte> OnClientCue;

    public override void ClearWorld()
    {
        if (Serial != 0)
            ReliquaryUnit.ClearRun(Serial);
        ResetRuntime();
        Serial = 0;
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void PreSaveAndQuit()
    {
        if (Active && Main.netMode != NetmodeID.MultiplayerClient)
        {
            ReliquaryUnit.ClearRun(Serial);
            ResetRuntime();
        }
    }

    private void ResetRuntime()
    {
        Phase = ReliquaryPhase.Idle;
        SiteId = 0;
        IsReplay = false;
        SiteOrigin = Vector2.Zero;
        Tick = 0;
        AwayTicks = 0;
        EndTicks = 0;
        ObjectiveCount = 0;
        ObjectiveGoal = 0;
        AuxValue = 0;
        AuxTimer = 0;
        NodeCount = 0;
        Array.Clear(Nodes);
        Array.Clear(Fluxes);
        Array.Clear(Hazards);
        _claimedNames.Clear();
        _projHitRecords.Clear();
        _idStaticHitGate.Clear();
        _staleProjKeys.Clear();
        _staleStaticKeys.Clear();
        Array.Clear(_meleeSwingHitMask);
        Array.Clear(_meleeLastAnim);
        Array.Clear(_meleeLastItem);
        _damageSeq = 0;
        Array.Clear(_arcStrikeStamp);
        Array.Clear(_cinderPoolStamp);
        _appliedDamageSerial = 0;
        _appliedDamageSeq = 0;
        Array.Clear(_appliedDamageKindStamp);
        _spawnTimer = 0;
        _hazardTimer = 0;
        _syncThrottle = 0;
    }

    // =========================================================================
    // Atlas Status Summary
    // =========================================================================
    public override string Status(Player p, int value)
    {
        if (value is >= 0 and < ReliquaryData.SiteCount)
        {
            if (Active && SiteId == value)
                return ActiveObjectiveLine();

            if (Conquest.Site(value) == Vector2.Zero)
                return Words.Text("Ascension.Reliquary.StatusUnavailable");

            if (Active && SiteId != value)
                return Words.Text("Ascension.Reliquary.StatusOtherActive",
                    Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(SiteId)));

            bool won = Conquest.Won(16 + value);
            return Words.Text(won ? "Ascension.Reliquary.StatusCleared" : "Ascension.Reliquary.StatusReady",
                Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(value)));
        }

        if (Active)
            return ActiveObjectiveLine();

        int cleared = 0;
        for (int s = 0; s < ReliquaryData.SiteCount; s++)
            if (Conquest.Won(16 + s)) cleared++;
        return Words.Text("Ascension.Reliquary.StatusSummary", cleared, ReliquaryData.SiteCount);
    }

    internal string ActiveObjectiveLine()
    {
        if (!Active) return "";
        if (Phase == ReliquaryPhase.CacheReady)
            return Words.Text("Ascension.Reliquary.ObjOpenCache");
        if (Phase == ReliquaryPhase.Cleared)
            return Words.Text("Ascension.Reliquary.ObjCleared");

        return SiteId switch
        {
            0 => AuxValue > 0
                ? Words.Text("Ascension.Reliquary.ObjCityTimed", ObjectiveCount, ObjectiveGoal, (AuxValue + 59) / 60)
                : Words.Text("Ascension.Reliquary.ObjCity", ObjectiveCount, ObjectiveGoal),
            1 => Words.Text("Ascension.Reliquary.ObjCathedral", ObjectiveCount, ObjectiveGoal, AuxValue),
            2 => AuxTimer >= 0
                ? Words.Text("Ascension.Reliquary.ObjWorksFault", ObjectiveCount, ObjectiveGoal, AuxValue)
                : ObjectiveCount >= ObjectiveGoal
                    ? Words.Text("Ascension.Reliquary.ObjWorksSync", AuxValue)
                    : Words.Text("Ascension.Reliquary.ObjWorksGrid", ObjectiveCount, ObjectiveGoal),
            3 => AuxValue >= 0
                ? Words.Text("Ascension.Reliquary.ObjHiveMaturing", ObjectiveCount, ObjectiveGoal, (AuxTimer + 59) / 60)
                : Words.Text("Ascension.Reliquary.ObjHive", ObjectiveCount, ObjectiveGoal),
            4 => AuxTimer > 0
                ? Words.Text("Ascension.Reliquary.ObjTombCounter", ObjectiveCount, ObjectiveGoal, AuxTimer, AuxValue)
                : Words.Text("Ascension.Reliquary.ObjTomb", ObjectiveCount, ObjectiveGoal, AuxValue),
            _ => ""
        };
    }

    // =========================================================================
    // Server/SP Action Entry Point (Channel 9)
    // =========================================================================
    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p is not { active: true, dead: false, ghost: false })
            return;

        switch (action)
        {
            case ReliquaryData.ActionStart:
                TryStartSite(p, value);
                break;

            case ReliquaryData.ActionInteract:
                TryInteract(p, value, aim);
                break;

            case ReliquaryData.ActionPulse:
                TryPulseOrFold(p, aim);
                break;

            case ReliquaryData.ActionWithdraw:
                if (Active && (IsParticipant(p) || Main.netMode == NetmodeID.SinglePlayer))
                    EndAdventure(manualWithdraw: true);
                else if (!Active)
                    Words.Tell(p, "Ascension.Reliquary.MsgNotActive", Color.Silver);
                break;
        }
    }

    private void TryStartSite(Player p, int site)
    {
        if (site < 0 || site >= ReliquaryData.SiteCount)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgBadSite", Color.Orange);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Reliquary.MsgNotClean", Color.Orange);
            return;
        }

        if (Active)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgBusy", Color.Orange);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgBusy", Color.Orange);
            return;
        }

        Vector2 sitePos = Conquest.Site(site);
        if (!ReliquaryData.ValidWorldPos(sitePos))
        {
            Words.Tell(p, "Ascension.Reliquary.MsgNoSite", Color.Orange);
            return;
        }

        if (!Conquest.Near(p, site, ReliquaryData.StartRange))
        {
            Words.Tell(p, "Ascension.Reliquary.MsgTooFar", Color.Orange,
                Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(site)));
            return;
        }

        ResetRuntime();
        Serial = (ushort)(0x4000 | ((Serial + 1) & 0x3FFF));
        SiteId = site;
        IsReplay = Conquest.Won(16 + site);
        SiteOrigin = ReliquaryData.TryFindFloor(sitePos, out Vector2 floor, 4, 8) ? floor : sitePos;
        Phase = ReliquaryPhase.Active;

        // Clear any leftover per-player adventure flame/gate state on nearby participants
        foreach (Player ap in Main.ActivePlayers)
        {
            if (ap.dead || ap.ghost) continue;
            var rp = ap.GetModPlayer<ReliquaryPlayer>();
            rp.FlameTicks = 0;
            rp.GateCooldown = 0;
            rp.PhaseGraceTicks = 0;
        }

        BuildSiteLayout(site, SiteOrigin);

        string siteName = Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(site));
        Words.Announce(IsReplay ? "Ascension.Reliquary.MsgStartReplay" : "Ascension.Reliquary.MsgStart",
            ReliquaryData.SiteAccent(site), siteName);
        SendClueText(p);
        SyncState(ReliquaryCue.Start, SiteOrigin, (byte)site);
    }

    private void TryInteract(Player p, int value, Vector2 aim)
    {
        if (!Active || Phase == ReliquaryPhase.Cleared) return;
        var rp = p.GetModPlayer<ReliquaryPlayer>();
        if (rp.InteractCooldown > 0) return;
        rp.InteractCooldown = 12;

        // Priority in Tomb: countering a nearby active Reanimation Flux!
        if (SiteId == (int)ReliquarySite.Tomb && value == 0)
        {
            int fluxIdx = FindNearestFlux(p.Center, aim, ReliquaryData.InteractRange + 28f);
            if (fluxIdx >= 0)
            {
                CounterReanimationFlux(p, fluxIdx, viaInteract: true);
                return;
            }
        }

        int nodeIdx = -1;
        if (value >= 1 && value <= NodeCount)
        {
            int idx = value - 1;
            if (Vector2.DistanceSquared(p.Center, Nodes[idx].Position - Vector2.UnitY * 26f) <=
                (ReliquaryData.InteractRange + 32f) * (ReliquaryData.InteractRange + 32f))
            {
                nodeIdx = idx;
            }
        }
        else if (value == 0)
        {
            nodeIdx = FindBestInteractableNode(p, aim, ReliquaryData.InteractRange + 20f);
        }

        if (nodeIdx < 0)
        {
            // Fallback: check if player is right on top of a Tomb Reanimation Flux even when passing an index
            if (SiteId == (int)ReliquarySite.Tomb)
            {
                int fluxIdx = FindNearestFlux(p.Center, aim, ReliquaryData.InteractRange + 28f);
                if (fluxIdx >= 0)
                {
                    CounterReanimationFlux(p, fluxIdx, viaInteract: true);
                    return;
                }
            }
            Words.Tell(p, "Ascension.Reliquary.MsgNothingNear", Color.Silver);
            return;
        }

        InteractNode(p, nodeIdx);
    }

    private void TryPulseOrFold(Player p, Vector2 aim)
    {
        if (!Active)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgNotActive", Color.Silver);
            return;
        }

        // In Tomb, Action 2 directly activates a nearby Folding-Space Gate if standing at one
        if (SiteId == (int)ReliquarySite.Tomb)
        {
            for (int i = 0; i < NodeCount; i++)
            {
                if (Nodes[i].Kind != ReliquaryNodeKind.TombGate || Nodes[i].State != 1) continue;
                if (Vector2.DistanceSquared(p.Center, Nodes[i].Position - Vector2.UnitY * 32f) <=
                    ReliquaryData.InteractRange * ReliquaryData.InteractRange)
                {
                    InteractNode(p, i);
                    return;
                }
            }
        }

        // Otherwise send a compass/clue ping to the next objective station
        int focus = FindNextObjectiveNode();
        if (focus >= 0)
        {
            Vector2 delta = Nodes[focus].Position - p.Center;
            int tiles = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 16f));
            string dirKey = MathF.Abs(delta.X) >= MathF.Abs(delta.Y)
                ? (delta.X < 0 ? "Ascension.Reliquary.DirWest" : "Ascension.Reliquary.DirEast")
                : (delta.Y < 0 ? "Ascension.Reliquary.DirUp" : "Ascension.Reliquary.DirDown");
            string loc = FormatNodeLocation(Nodes[focus]);
            Words.Tell(p, "Ascension.Reliquary.MsgBearing", ReliquaryData.SiteAccent(SiteId),
                loc, Words.Text(dirKey), tiles);
            SyncState(ReliquaryCue.Clue, Nodes[focus].Position, (byte)focus);
        }
        else
        {
            SendClueText(p);
        }
    }

    // =========================================================================
    // Main Simulation Tick (Server / SP)
    // =========================================================================
    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Tick++;
            return;
        }

        Tick++;

        if (Phase == ReliquaryPhase.Cleared)
        {
            EndTicks--;
            if (EndTicks <= 0)
                EndAdventure(manualWithdraw: false);
            return;
        }

        if (Tick >= ReliquaryData.MaxRunTicks)
        {
            EndAdventure(manualWithdraw: true);
            return;
        }

        Player leader = FindNearestParticipant(out int partyCount);
        if (leader == null)
        {
            AwayTicks++;
            if (AwayTicks >= ReliquaryData.WithdrawalTicks)
            {
                EndAdventure(manualWithdraw: true);
                return;
            }
            if (AwayTicks % 24 == 1)
                SyncState(ReliquaryCue.None, Vector2.Zero, 0);
            return;
        }

        bool returned = AwayTicks > 0;
        AwayTicks = 0;

        // Tick down node timers
        for (int i = 0; i < NodeCount; i++)
        {
            if (Nodes[i].Timer > 0 && Nodes[i].Kind != ReliquaryNodeKind.HiveClutch)
                Nodes[i].Timer--;
        }

        // Tick down hazards
        UpdateHazards();

        // Evaluate weapon/projectile hits on destructible nodes & Tomb Reanimation Fluxes
        EvaluateCombatHits();

        // Site-specific mechanics
        UpdateSiteLogic(leader, partyCount);

        // Prune ID-static projectile hit gate periodically
        if (Tick % 120 == 0 && _idStaticHitGate.Count > 0)
        {
            ulong now = Main.GameUpdateCount;
            _staleStaticKeys.Clear();
            foreach (var kv in _idStaticHitGate)
            {
                if (kv.Value <= now)
                    _staleStaticKeys.Add(kv.Key);
            }
            for (int i = 0; i < _staleStaticKeys.Count; i++)
                _idStaticHitGate.Remove(_staleStaticKeys[i]);
        }

        // Throttled periodic state sync
        int period = (SiteId == (int)ReliquarySite.Tomb && AuxTimer > 0) ||
                     (SiteId == (int)ReliquarySite.City && AuxValue > 0) ? 10 : 22;
        if (returned || ++_syncThrottle >= period)
        {
            _syncThrottle = 0;
            SyncState(ReliquaryCue.None, Vector2.Zero, 0);
        }
    }

    private void EndAdventure(bool manualWithdraw)
    {
        if (!Active) return;

        ushort oldSerial = Serial;
        int oldSite = SiteId;
        Vector2 oldOrigin = SiteOrigin;
        ReliquaryPhase oldPhase = Phase;

        ReliquaryUnit.ClearRun(oldSerial);

        foreach (Player ap in Main.ActivePlayers)
        {
            var rp = ap.GetModPlayer<ReliquaryPlayer>();
            rp.FlameTicks = 0;
            rp.GateCooldown = 0;
            rp.PhaseGraceTicks = 0;
        }

        ResetRuntime();

        if (manualWithdraw && oldPhase != ReliquaryPhase.Cleared)
        {
            Words.Announce("Ascension.Reliquary.MsgWithdraw", Color.LightGray,
                Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(oldSite)));
            SyncState(ReliquaryCue.Withdraw, oldOrigin, (byte)oldSite);
        }
        else
        {
            SyncState(ReliquaryCue.None, oldOrigin, 0);
        }
    }

    // =========================================================================
    // Combat Hit Evaluation against Destructible Nodes & Reanimation Fluxes
    // =========================================================================
    private void EvaluateCombatHits()
    {
        if (Phase != ReliquaryPhase.Active) return;
        ulong now = Main.GameUpdateCount;

        // Prune hit records for inactive or replaced projectile slots every tick
        if (_projHitRecords.Count > 0)
        {
            _staleProjKeys.Clear();
            foreach (var kv in _projHitRecords)
            {
                int slot = kv.Key;
                ProjHitRecord rec = kv.Value;
                if ((uint)slot >= Main.maxProjectiles)
                {
                    _staleProjKeys.Add(slot);
                    continue;
                }
                Projectile cur = Main.projectile[slot];
                if (!cur.active || cur.type != rec.Type || cur.owner != rec.Owner || cur.identity != rec.Identity)
                    _staleProjKeys.Add(slot);
            }
            for (int i = 0; i < _staleProjKeys.Count; i++)
                _projHitRecords.Remove(_staleProjKeys[i]);
        }

        // 1. Friendly projectiles (including held chainswords/hammers/beams & custom Colliding/ModifyDamageHitbox)
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!proj.friendly || proj.hostile || proj.damage <= 0 || proj.penetrate == 0) continue;
            if ((uint)proj.owner >= Main.maxPlayers) continue;
            Player owner = Main.player[proj.owner];
            if (!owner.active || owner.dead || owner.ghost) continue;

            // Respect CanDamage() so windup, charging, follow-through, and visual-only projectiles never ghost-hit
            if (ProjectileLoader.CanDamage(proj) == false) continue;

            Rectangle projHitbox = proj.Hitbox;
            ProjectileLoader.ModifyDamageHitbox(proj, ref projHitbox);
            if (projHitbox.Width <= 0 || projHitbox.Height <= 0) continue;

            _projHitRecords.TryGetValue(proj.whoAmI, out ProjHitRecord rec);
            bool usesStaticGate = proj.usesIDStaticNPCImmunity && proj.idStaticNPCHitCooldown > 0;

            if (SiteId == (int)ReliquarySite.Tomb)
            {
                for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
                {
                    if (!Fluxes[f].Active) continue;
                    int targetSlot = f;
                    if (!CanProjectileHitTarget(proj, rec, usesStaticGate, targetSlot, now, out long staticKey))
                        continue;

                    Rectangle targetRect = GetFluxHitbox(in Fluxes[f]);
                    if (!proj.Colliding(projHitbox, targetRect))
                        continue;
                    if (proj.ownerHitCheck && !CanOwnerReachTarget(owner, targetRect))
                        continue;

                    rec = RecordProjectileHit(proj, rec, usesStaticGate, staticKey, targetSlot, now);
                    DamageReanimationFlux(owner, f, Math.Max(20, proj.damage));

                    if (ConsumeProjectilePenetration(proj))
                        break;
                    if (Phase != ReliquaryPhase.Active)
                        return;
                }
            }

            if (!proj.active || proj.penetrate == 0) continue;

            for (int i = 0; i < NodeCount; i++)
            {
                if (!Nodes[i].IsDestructible) continue;
                int targetSlot = ReliquaryData.MaxFluxes + i;
                if (!CanProjectileHitTarget(proj, rec, usesStaticGate, targetSlot, now, out long staticKey))
                    continue;

                Rectangle targetRect = GetNodeHitbox(in Nodes[i]);
                if (!proj.Colliding(projHitbox, targetRect))
                    continue;
                if (proj.ownerHitCheck && !CanOwnerReachTarget(owner, targetRect))
                    continue;

                rec = RecordProjectileHit(proj, rec, usesStaticGate, staticKey, targetSlot, now);
                DamageDestructibleNode(owner, i, Math.Max(18, proj.damage));

                if (ConsumeProjectilePenetration(proj))
                    break;
                if (Phase != ReliquaryPhase.Active)
                    return;
            }
        }

        // 2. Anchored melee swings (!held.noMelee) with real swing hitbox + ItemLoader.UseItemHitbox
        for (int idx = 0; idx < Main.maxPlayers; idx++)
        {
            Player p = Main.player[idx];
            if (p == null || !p.active || p.dead || p.ghost || p.itemAnimation <= 0)
            {
                _meleeSwingHitMask[idx] = 0;
                _meleeLastAnim[idx] = 0;
                continue;
            }

            Item held = p.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0 || held.noMelee)
            {
                _meleeSwingHitMask[idx] = 0;
                _meleeLastAnim[idx] = p.itemAnimation;
                _meleeLastItem[idx] = held?.type ?? 0;
                continue;
            }

            // Detect new swing start so each target is struck at most once per swing (no double damage)
            if (p.itemAnimation > _meleeLastAnim[idx] || held.type != _meleeLastItem[idx])
                _meleeSwingHitMask[idx] = 0;
            _meleeLastAnim[idx] = p.itemAnimation;
            _meleeLastItem[idx] = held.type;

            // Skip if weapon is driven by an active damaging held projectile (already evaluated in pass 1)
            if ((uint)p.heldProj < Main.maxProjectiles
                && Main.projectile[p.heldProj] is { active: true, friendly: true, hostile: false } hp
                && hp.owner == idx && hp.damage > 0)
                continue;

            if (held.useStyle is not (ItemUseStyleID.Swing or ItemUseStyleID.Thrust))
                continue;

            Rectangle meleeRect = BuildMeleeSwingHitbox(p, held);
            bool noHitbox = false;
            ItemLoader.UseItemHitbox(held, p, ref meleeRect, ref noHitbox);
            if (noHitbox || meleeRect.Width <= 0 || meleeRect.Height <= 0)
                continue;

            if (SiteId == (int)ReliquarySite.Tomb)
            {
                for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
                {
                    if (!Fluxes[f].Active) continue;
                    uint bit = 1u << f;
                    if ((_meleeSwingHitMask[idx] & bit) != 0) continue;

                    Rectangle targetRect = GetFluxHitbox(in Fluxes[f]);
                    if (!meleeRect.Intersects(targetRect) || !CanOwnerReachTarget(p, targetRect))
                        continue;

                    _meleeSwingHitMask[idx] |= bit;
                    DamageReanimationFlux(p, f, Math.Max(26, held.damage));
                    if (Phase != ReliquaryPhase.Active)
                        return;
                }
            }

            for (int i = 0; i < NodeCount; i++)
            {
                if (!Nodes[i].IsDestructible) continue;
                uint bit = 1u << (ReliquaryData.MaxFluxes + i);
                if ((_meleeSwingHitMask[idx] & bit) != 0) continue;

                Rectangle targetRect = GetNodeHitbox(in Nodes[i]);
                if (!meleeRect.Intersects(targetRect) || !CanOwnerReachTarget(p, targetRect))
                    continue;

                _meleeSwingHitMask[idx] |= bit;
                DamageDestructibleNode(p, i, Math.Max(22, held.damage));
                if (Phase != ReliquaryPhase.Active)
                    return;
            }
        }
    }

    private static Rectangle GetFluxHitbox(in ReliquaryReanimFlux flux) =>
        new((int)(flux.Position.X - 26f), (int)(flux.Position.Y - 56f), 52, 56);

    private static Rectangle GetNodeHitbox(in ReliquaryNode node) => node.Kind switch
    {
        ReliquaryNodeKind.HiveClutch => new Rectangle((int)(node.Position.X - 24f), (int)(node.Position.Y - 48f), 48, 48),
        ReliquaryNodeKind.TombPylon => new Rectangle((int)(node.Position.X - 22f), (int)(node.Position.Y - 76f), 44, 76),
        ReliquaryNodeKind.WorksBreaker => new Rectangle((int)(node.Position.X - 22f), (int)(node.Position.Y - 52f), 44, 52),
        _ => new Rectangle((int)(node.Position.X - 24f), (int)(node.Position.Y - 54f), 48, 54)
    };

    private static bool CanOwnerReachTarget(Player owner, Rectangle targetRect)
    {
        int insetX = Math.Min(4, targetRect.Width / 4);
        int insetY = Math.Min(4, targetRect.Height / 4);
        Vector2 targetPos = new(targetRect.X + insetX, targetRect.Y + insetY);
        int targetW = Math.Max(4, targetRect.Width - insetX * 2);
        int targetH = Math.Max(4, targetRect.Height - insetY * 2);
        return Collision.CanHit(owner.position, owner.width, owner.height, targetPos, targetW, targetH);
    }

    private bool CanProjectileHitTarget(Projectile proj, ProjHitRecord rec, bool usesStaticGate, int targetSlot, ulong now, out long staticKey)
    {
        staticKey = 0;
        if (rec != null && rec.ReadyAt[targetSlot] > now)
            return false;

        if (usesStaticGate)
        {
            staticKey = ((long)proj.owner << 32) | ((long)proj.type << 8) | (uint)targetSlot;
            if (_idStaticHitGate.TryGetValue(staticKey, out ulong readyAt) && readyAt > now)
                return false;
        }

        return true;
    }

    private ProjHitRecord RecordProjectileHit(Projectile proj, ProjHitRecord rec, bool usesStaticGate, long staticKey, int targetSlot, ulong now)
    {
        if (rec == null)
        {
            rec = new ProjHitRecord
            {
                Type = proj.type,
                Owner = proj.owner,
                Identity = proj.identity
            };
            _projHitRecords[proj.whoAmI] = rec;
        }

        rec.ReadyAt[targetSlot] = ComputeProjectileHitCooldown(proj, now);
        if (usesStaticGate)
            _idStaticHitGate[staticKey] = now + (ulong)Math.Max(4, proj.idStaticNPCHitCooldown);
        return rec;
    }

    private static ulong ComputeProjectileHitCooldown(Projectile proj, ulong now)
    {
        if (proj.usesLocalNPCImmunity)
        {
            if (proj.localNPCHitCooldown < 0)
                return ulong.MaxValue;
            return now + (ulong)Math.Max(4, proj.localNPCHitCooldown);
        }

        if (proj.usesIDStaticNPCImmunity && proj.idStaticNPCHitCooldown > 0)
            return now + (ulong)Math.Max(4, proj.idStaticNPCHitCooldown);

        if (proj.penetrate == 1)
            return ulong.MaxValue;

        return now + 14;
    }

    private static bool ConsumeProjectilePenetration(Projectile proj)
    {
        if (proj.penetrate <= 0)
            return false;

        proj.penetrate--;
        if (proj.penetrate <= 0)
        {
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
            proj.Kill();
            return true;
        }
        return false;
    }

    private static Rectangle BuildMeleeSwingHitbox(Player p, Item held)
    {
        float scale = MathF.Max(0.25f, p.GetAdjustedItemScale(held));
        int baseW = Math.Max(8, (int)(Math.Max(16, held.width) * scale));
        int baseH = Math.Max(8, (int)(Math.Max(16, held.height) * scale));

        Vector2 anchor = p.itemLocation;
        if (anchor == Vector2.Zero || Vector2.DistanceSquared(anchor, p.Center) > 160f * 160f)
            anchor = p.MountedCenter + new Vector2(p.direction * 10f, 0f);

        int x, y, w, h;
        if (held.useStyle == ItemUseStyleID.Thrust)
        {
            w = (int)(baseW * 1.4f);
            h = (int)(baseH * 1.1f);
            x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
            y = (int)anchor.Y - h / 2;
        }
        else
        {
            float swingFrac = p.itemAnimation / (float)Math.Max(1, p.itemAnimationMax);
            if (swingFrac > 0.666f)
            {
                w = baseW * 2;
                h = (int)(baseH * 1.1f);
                x = (int)anchor.X - baseW;
                y = (int)anchor.Y - (int)(baseH * 1.4f);
            }
            else if (swingFrac > 0.333f)
            {
                w = (int)(baseW * 1.8f);
                h = (int)(baseH * 1.4f);
                x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
                y = (int)anchor.Y - baseH + (int)(baseH * 0.1f);
            }
            else
            {
                w = (int)(baseW * 1.8f);
                h = (int)(baseH * 1.2f);
                x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
                y = (int)anchor.Y - baseH + (int)(baseH * 0.4f);
            }
        }

        if (p.gravDir < 0f)
            y = (int)(2f * anchor.Y - (y + h));

        return new Rectangle(x, y, w, h);
    }

    // =========================================================================
    // Cache Unlock & Reward Granting (Unique Functional Rewards + Replay)
    // =========================================================================
    private void UnlockCache()
    {
        if (Phase == ReliquaryPhase.CacheReady || Phase == ReliquaryPhase.Cleared) return;
        Phase = ReliquaryPhase.CacheReady;

        // Collapse any lingering fluxes and hazards so opening the cache is celebratory & clean
        Array.Clear(Fluxes);
        Array.Clear(Hazards);
        ReliquaryUnit.ClearRun(Serial);

        Vector2 cachePos = SiteOrigin;
        for (int i = 0; i < NodeCount; i++)
        {
            if (Nodes[i].Kind == ReliquaryNodeKind.Cache)
            {
                Nodes[i].State = 1; // Unlocked!
                cachePos = Nodes[i].Position;
                break;
            }
        }

        Words.Announce("Ascension.Reliquary.MsgCacheReady", ReliquaryData.SiteAccent(SiteId),
            Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(SiteId)));
        SyncState(ReliquaryCue.CacheUnlocked, cachePos, (byte)SiteId);
    }

    private void OpenCache(Player opener, int cacheNodeIndex)
    {
        if (Phase != ReliquaryPhase.CacheReady || Nodes[cacheNodeIndex].State != 1) return;
        if (!Conquest.Clean(opener))
        {
            Words.Tell(opener, "Ascension.Reliquary.MsgNotClean", Color.Orange);
            return;
        }

        Nodes[cacheNodeIndex].State = 2; // Opened
        Phase = ReliquaryPhase.Cleared;
        EndTicks = ReliquaryData.CelebrateTicks;

        Vector2 cachePos = Nodes[cacheNodeIndex].Position;
        int winBit = 16 + SiteId;
        bool firstClear = !Conquest.Won(winBit);
        Conquest.Win(winBit, cachePos);

        int rewardType = SiteRewardItemType(SiteId);
        int replayMatType = SiteReplayMaterialType(SiteId);

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            if (p.whoAmI != opener.whoAmI &&
                p.DistanceSQ(cachePos) > 1650f * 1650f &&
                p.DistanceSQ(SiteOrigin) > 1650f * 1650f)
                continue;
            if (string.IsNullOrEmpty(p.name) || !_claimedNames.Add(p.name))
                continue;

            if (!PlayerOwnsItem(p, rewardType))
            {
                Conquest.Give(p, rewardType, 1);
                Words.Tell(p, "Ascension.Reliquary.MsgRewardGranted", Color.Gold,
                    Lang.GetItemNameValue(rewardType));
            }
            else
            {
                Conquest.Give(p, ModContent.ItemType<CeramiteBar>(), 2);
                Conquest.Give(p, replayMatType, 3);
                Conquest.Give(p, ItemID.GoldCoin, 1);
                Words.Tell(p, "Ascension.Reliquary.MsgReplaySupply", Color.LightGoldenrodYellow);
            }
        }

        string siteName = Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(SiteId));
        Words.Announce(firstClear ? "Ascension.Reliquary.MsgFirstClear" : "Ascension.Reliquary.MsgReplayClear",
            Color.Gold, siteName);
        SyncState(ReliquaryCue.CacheOpened, cachePos, (byte)SiteId);
    }

    internal static int SiteRewardItemType(int site) => site switch
    {
        0 => ModContent.ItemType<ReliquaryWatchBell>(),
        1 => ModContent.ItemType<ReliquarySacredCenser>(),
        2 => ModContent.ItemType<ReliquaryDynamoCoil>(),
        3 => ModContent.ItemType<ReliquaryBioGland>(),
        4 => ModContent.ItemType<ReliquaryPhaseKey>(),
        _ => ModContent.ItemType<ReliquaryWatchBell>()
    };

    private static int SiteReplayMaterialType(int site) => site switch
    {
        0 => ModContent.ItemType<CeramiteScrap>(),
        1 => ModContent.ItemType<WarpEssence>(),
        2 => ModContent.ItemType<RageCog>(),
        3 => ModContent.ItemType<TyranidChitin>(),
        4 => ModContent.ItemType<NecrodermisShard>(),
        _ => ModContent.ItemType<CeramiteScrap>()
    };

    private static bool PlayerOwnsItem(Player p, int itemType)
    {
        if (p == null || itemType <= 0) return false;
        if (p.HasItem(itemType)) return true;
        for (int i = 0; i < p.armor.Length; i++)
            if (p.armor[i]?.type == itemType) return true;
        for (int i = 0; i < p.bank.item.Length; i++)
            if (p.bank.item[i]?.type == itemType) return true;
        return false;
    }

    // =========================================================================
    // Participant & Helper Queries
    // =========================================================================
    internal bool IsParticipant(Player p)
    {
        if (!Active || p is not { active: true, dead: false, ghost: false }) return false;
        if (Vector2.DistanceSquared(p.Center, SiteOrigin) <= ReliquaryData.LeaveSiteRange * ReliquaryData.LeaveSiteRange)
            return true;
        for (int i = 0; i < NodeCount; i++)
        {
            if (Vector2.DistanceSquared(p.Center, Nodes[i].Position) <= ReliquaryData.LeaveNodeRange * ReliquaryData.LeaveNodeRange)
                return true;
        }
        return false;
    }

    private Player FindNearestParticipant(out int count)
    {
        Player best = null;
        float bestSq = float.MaxValue;
        count = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsParticipant(p)) continue;
            count++;
            float dSq = Vector2.DistanceSquared(p.Center, SiteOrigin);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = p;
            }
        }
        return best;
    }

    private int CountActiveGuardians()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.TryGetGlobalNPC<ReliquaryUnit>(out var unit) && unit.RunSerial == Serial)
                count++;
        }
        return count;
    }

    private int SpawnGuardian(int npcType, Vector2 feetPos, sbyte linkNode = -1, float hpScale = 1f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return -1;
        Vector2 spawn = ReliquaryData.TryFindFloor(feetPos, out Vector2 floor, 8, 12) ? floor : feetPos;
        int idx = NPC.NewNPC(new EntitySource_WorldEvent("ReliquaryAdventure"),
            (int)spawn.X, (int)(spawn.Y - 12f), npcType);
        if ((uint)idx >= Main.maxNPCs) return -1;

        NPC npc = Main.npc[idx];
        var unit = npc.GetGlobalNPC<ReliquaryUnit>();
        unit.RunSerial = Serial;
        unit.SiteId = (byte)SiteId;
        unit.LinkNode = linkNode;

        if (hpScale != 1f)
        {
            npc.lifeMax = Math.Max(40, (int)(npc.lifeMax * hpScale));
            npc.life = npc.lifeMax;
        }
        npc.netUpdate = true;
        return idx;
    }

    internal string FormatNodeLocation(in ReliquaryNode node)
    {
        if (node.FactionId >= 0)
        {
            string fName = Conquest.Faction(node.FactionId);
            if (!string.IsNullOrEmpty(fName))
                return fName;
        }
        return Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(SiteId));
    }

    private int FindBestInteractableNode(Player p, Vector2 aim, float reach)
    {
        float reachSq = reach * reach;
        int best = -1;
        float bestScore = float.MaxValue;

        for (int i = 0; i < NodeCount; i++)
        {
            if (!IsNodeActionable(i)) continue;
            Vector2 center = Nodes[i].Position - Vector2.UnitY * 28f;
            float distSq = Vector2.DistanceSquared(p.Center, center);
            if (distSq > reachSq) continue;

            float aimDist = Vector2.Distance(aim, center);
            float score = MathF.Sqrt(distSq) + MathF.Min(aimDist, 180f) * 0.65f;
            // Prioritize unlocked Cache or Faults slightly
            if (Nodes[i].Kind == ReliquaryNodeKind.Cache && Nodes[i].State == 1) score -= 50f;
            if (Nodes[i].Kind == ReliquaryNodeKind.WorksBreaker && Nodes[i].State == 2) score -= 45f;

            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        return best;
    }

    internal bool IsNodeActionable(int i)
    {
        if ((uint)i >= (uint)NodeCount) return false;
        ref readonly var n = ref Nodes[i];
        return n.Kind switch
        {
            ReliquaryNodeKind.Clue => true,
            ReliquaryNodeKind.CityBell => Phase == ReliquaryPhase.Active,
            ReliquaryNodeKind.CathedralBrazier => Phase == ReliquaryPhase.Active,
            ReliquaryNodeKind.CathedralCenser => Phase == ReliquaryPhase.Active,
            ReliquaryNodeKind.WorksDynamo => Phase == ReliquaryPhase.Active,
            ReliquaryNodeKind.WorksBreaker => Phase == ReliquaryPhase.Active,
            ReliquaryNodeKind.WorksStabilizer => Phase == ReliquaryPhase.Active && n.State < 3,
            ReliquaryNodeKind.HiveClutch => Phase == ReliquaryPhase.Active && n.State < 3,
            ReliquaryNodeKind.TombGate => Phase is ReliquaryPhase.Active or ReliquaryPhase.CacheReady,
            ReliquaryNodeKind.TombPhasePrism => Phase == ReliquaryPhase.Active && n.State == 0,
            ReliquaryNodeKind.TombPylon => Phase == ReliquaryPhase.Active && n.State == 0,
            ReliquaryNodeKind.Cache => Phase == ReliquaryPhase.CacheReady && n.State == 1,
            _ => false
        };
    }

    internal int FindNextObjectiveNode()
    {
        if (!Active) return -1;
        if (Phase == ReliquaryPhase.CacheReady)
        {
            for (int i = 0; i < NodeCount; i++)
                if (Nodes[i].Kind == ReliquaryNodeKind.Cache) return i;
            return -1;
        }

        switch (SiteId)
        {
            case 0: // City: next un-rung bell in sequence AuxTimer (0..2)
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.CityBell && Nodes[i].Param == AuxTimer) return i;
                break;

            case 1: // Cathedral: first cold censer
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.CathedralCenser && Nodes[i].State == 0) return i;
                break;

            case 2: // Works: fault first, then unpowered breaker, then stabilizer
                if (AuxTimer >= 0 && AuxTimer < NodeCount) return AuxTimer;
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.WorksBreaker && Nodes[i].State == 0) return i;
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.WorksStabilizer) return i;
                break;

            case 3: // Hive: maturing clutch first, then any unpurged clutch
                if (AuxValue >= 0 && AuxValue < NodeCount && Nodes[AuxValue].State < 3) return AuxValue;
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.HiveClutch && Nodes[i].State < 3) return i;
                break;

            case 4: // Tomb: first intact Pylon (or unaligned PhasePrism if still locked)
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.TombPylon && Nodes[i].State == 0) return i;
                break;
        }
        return -1;
    }

    // =========================================================================
    // Network Synchronization (NetSend/NetReceive + Conquest.Packet(9) / Read)
    // =========================================================================
    private bool DispatchDamageCue(Player target, ReliquaryDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        if (!Active || Serial == 0 || target is not { active: true, dead: false, ghost: false }) return false;
        if ((uint)target.whoAmI >= Main.maxPlayers || damage <= 0) return false;

        ulong stamp = Main.GameUpdateCount + 1UL;
        if (_arcStrikeStamp[target.whoAmI] == stamp)
            return false;
        _arcStrikeStamp[target.whoAmI] = stamp;

        uint seq = ++_damageSeq;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (target.whoAmI == Main.myPlayer)
                ApplyLocalDamageCue(Serial, seq, kind, damage, hitDir);
            return true;
        }

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write(PacketDamageCue);
            pkt.Write(Serial);
            pkt.Write(seq);
            pkt.Write((byte)target.whoAmI);
            pkt.Write((byte)kind);
            pkt.Write(damage);
            pkt.Write(hitDir);
            pkt.Send(toClient: target.whoAmI);
            return true;
        }

        return false;
    }

    private void TryExecuteClientDamageCue(ushort serial, uint seq, byte targetWhoAmI, ReliquaryDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || Main.gameMenu) return;
        if (targetWhoAmI != Main.myPlayer) return;
        if (kind != ReliquaryDamageKind.WorksConduitArc) return;
        if (SiteId != (int)ReliquarySite.Works || Phase != ReliquaryPhase.Active) return;
        if (damage <= 0 || damage > 10000) return;

        ApplyLocalDamageCue(serial, seq, kind, damage, hitDir);
    }

    private void ApplyLocalDamageCue(ushort serial, uint seq, ReliquaryDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (!Active || Serial == 0 || serial == 0 || Serial != serial || seq == 0) return;

        int kindIdx = (int)kind;
        if ((uint)kindIdx >= (uint)_appliedDamageKindStamp.Length) return;

        if (serial == _appliedDamageSerial && seq <= _appliedDamageSeq) return;
        ulong stamp = Main.GameUpdateCount + 1UL;
        if (_appliedDamageKindStamp[kindIdx] == stamp) return;

        Player lp = Main.LocalPlayer;
        if (lp is not { active: true, dead: false, ghost: false } || lp.whoAmI != Main.myPlayer) return;

        _appliedDamageSerial = serial;
        _appliedDamageSeq = seq;
        _appliedDamageKindStamp[kindIdx] = stamp;

        int dir = Math.Clamp((int)hitDir, -1, 1);
        lp.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "Ascension.Reliquary.DeathArc", lp.name)),
            damage, dir);
    }

    internal void SyncState(ReliquaryCue cue, Vector2 cuePos, byte cueParam)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (cue != ReliquaryCue.None && !Main.dedServ)
                OnClientCue?.Invoke(cue, cuePos, cueParam);
            return;
        }

        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write(PacketSnapshot);
        WriteSnapshot(pkt, cue, cuePos, cueParam);
        pkt.Send();
    }

    public override void NetSend(BinaryWriter writer)
    {
        WriteSnapshot(writer, ReliquaryCue.None, Vector2.Zero, 0);
    }

    public override void NetReceive(BinaryReader reader)
    {
        ReadSnapshot(reader, triggerCue: false);
    }

    public override void Read(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        byte op = reader.ReadByte();
        if (op == PacketSnapshot)
        {
            ReadSnapshot(reader, triggerCue: true);
        }
        else if (op == PacketDamageCue)
        {
            ushort serial = reader.ReadUInt16();
            uint seq = reader.ReadUInt32();
            byte targetWhoAmI = reader.ReadByte();
            var kind = (ReliquaryDamageKind)reader.ReadByte();
            int damage = reader.ReadInt32();
            sbyte hitDir = reader.ReadSByte();
            TryExecuteClientDamageCue(serial, seq, targetWhoAmI, kind, damage, hitDir);
        }
    }

    private void WriteSnapshot(BinaryWriter w, ReliquaryCue cue, Vector2 cuePos, byte cueParam)
    {
        w.Write((byte)Phase);
        w.Write((byte)SiteId);
        w.Write(Serial);
        w.Write(IsReplay);
        w.Write((byte)cue);
        if (cue != ReliquaryCue.None)
        {
            w.Write(cuePos.X);
            w.Write(cuePos.Y);
            w.Write(cueParam);
        }

        if (Phase == ReliquaryPhase.Idle) return;

        w.Write(SiteOrigin.X);
        w.Write(SiteOrigin.Y);
        w.Write(Tick);
        w.Write((short)AwayTicks);
        w.Write((short)EndTicks);
        w.Write((short)ObjectiveCount);
        w.Write((short)ObjectiveGoal);
        w.Write((short)AuxValue);
        w.Write((short)AuxTimer);

        w.Write((byte)NodeCount);
        for (int i = 0; i < NodeCount; i++)
        {
            ref readonly var n = ref Nodes[i];
            w.Write((byte)n.Kind);
            w.Write(n.Position.X);
            w.Write(n.Position.Y);
            w.Write(n.FactionId);
            w.Write(n.State);
            w.Write(n.Param);
            w.Write(n.LinkIndex);
            w.Write(n.Hp);
            w.Write(n.MaxHp);
            w.Write(n.Timer);
        }

        byte activeFluxes = 0;
        for (int i = 0; i < ReliquaryData.MaxFluxes; i++)
            if (Fluxes[i].Active) activeFluxes++;
        w.Write(activeFluxes);
        for (int i = 0; i < ReliquaryData.MaxFluxes; i++)
        {
            ref readonly var f = ref Fluxes[i];
            if (!f.Active) continue;
            w.Write(f.Position.X);
            w.Write(f.Position.Y);
            w.Write(f.NpcType);
            w.Write(f.SourcePylonNode);
            w.Write(f.TicksLeft);
            w.Write(f.MaxTicks);
            w.Write(f.Hp);
            w.Write(f.MaxHp);
        }

        byte activeHazards = 0;
        for (int i = 0; i < ReliquaryData.MaxHazards; i++)
            if (Hazards[i].Active) activeHazards++;
        w.Write(activeHazards);
        for (int i = 0; i < ReliquaryData.MaxHazards; i++)
        {
            ref readonly var h = ref Hazards[i];
            if (!h.Active) continue;
            w.Write(h.Kind);
            w.Write(h.Start.X);
            w.Write(h.Start.Y);
            w.Write(h.End.X);
            w.Write(h.End.Y);
            w.Write(h.TicksLeft);
            w.Write(h.MaxTicks);
        }
    }

    private void ReadSnapshot(BinaryReader r, bool triggerCue)
    {
        Phase = (ReliquaryPhase)r.ReadByte();
        SiteId = r.ReadByte();
        Serial = r.ReadUInt16();
        IsReplay = r.ReadBoolean();
        ReliquaryCue cue = (ReliquaryCue)r.ReadByte();
        Vector2 cuePos = Vector2.Zero;
        byte cueParam = 0;
        if (cue != ReliquaryCue.None)
        {
            cuePos = new Vector2(r.ReadSingle(), r.ReadSingle());
            cueParam = r.ReadByte();
        }

        if (Phase == ReliquaryPhase.Idle)
        {
            NodeCount = 0;
            Array.Clear(Nodes);
            Array.Clear(Fluxes);
            Array.Clear(Hazards);
            AwayTicks = 0;
            EndTicks = 0;
            _appliedDamageSerial = 0;
            _appliedDamageSeq = 0;
            Array.Clear(_appliedDamageKindStamp);
            if (triggerCue && cue != ReliquaryCue.None && !Main.dedServ)
                OnClientCue?.Invoke(cue, cuePos, cueParam);
            return;
        }

        SiteOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
        Tick = r.ReadInt32();
        AwayTicks = r.ReadInt16();
        EndTicks = r.ReadInt16();
        ObjectiveCount = r.ReadInt16();
        ObjectiveGoal = r.ReadInt16();
        AuxValue = r.ReadInt16();
        AuxTimer = r.ReadInt16();

        NodeCount = Math.Clamp((int)r.ReadByte(), 0, ReliquaryData.MaxNodes);
        Array.Clear(Nodes);
        for (int i = 0; i < NodeCount; i++)
        {
            Nodes[i] = new ReliquaryNode
            {
                Kind = (ReliquaryNodeKind)r.ReadByte(),
                Position = new Vector2(r.ReadSingle(), r.ReadSingle()),
                FactionId = r.ReadSByte(),
                State = r.ReadByte(),
                Param = r.ReadByte(),
                LinkIndex = r.ReadSByte(),
                Hp = r.ReadInt16(),
                MaxHp = r.ReadInt16(),
                Timer = r.ReadInt16()
            };
        }

        Array.Clear(Fluxes);
        int fCount = Math.Clamp((int)r.ReadByte(), 0, ReliquaryData.MaxFluxes);
        for (int i = 0; i < fCount; i++)
        {
            Fluxes[i] = new ReliquaryReanimFlux
            {
                Active = true,
                Position = new Vector2(r.ReadSingle(), r.ReadSingle()),
                NpcType = r.ReadInt16(),
                SourcePylonNode = r.ReadSByte(),
                TicksLeft = r.ReadInt16(),
                MaxTicks = r.ReadInt16(),
                Hp = r.ReadInt16(),
                MaxHp = r.ReadInt16()
            };
        }

        Array.Clear(Hazards);
        int hCount = Math.Clamp((int)r.ReadByte(), 0, ReliquaryData.MaxHazards);
        for (int i = 0; i < hCount; i++)
        {
            Hazards[i] = new ReliquaryHazard
            {
                Active = true,
                Kind = r.ReadByte(),
                Start = new Vector2(r.ReadSingle(), r.ReadSingle()),
                End = new Vector2(r.ReadSingle(), r.ReadSingle()),
                TicksLeft = r.ReadInt16(),
                MaxTicks = r.ReadInt16()
            };
        }

        if (triggerCue && cue != ReliquaryCue.None && !Main.dedServ)
            OnClientCue?.Invoke(cue, cuePos, cueParam);
    }
}
