using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Doctrines;

namespace Warhammer40kMod.Common.Doctrines;

public sealed class DoctrinePlayer : ModPlayer
{
    private const int SaveVersion = 1;

    private struct ServerProjTrack
    {
        public short Identity;
        public int Type;
        public LegionId Legion;
        public Vector2 Center;
        public uint StampTick;
    }

    private struct HitDedupeEntry
    {
        public short ProjIdentity;
        public short NpcIndex;
        public uint StampTick;
    }

    // Persistent character data
    public LegionId SelectedLegion { get; internal set; } = LegionId.Ultramarines;
    public uint UnlockedMask { get; internal set; } = LegionCatalog.StarterMask;
    public int CooldownTicks { get; internal set; }
    private readonly int[] _masteryXp = new int[LegionCatalog.Count];

    // Non-persistent single-player trial state
    private bool _debugUnlockAll;
    private LegionId? _preTrialLegion;
    private int _preTrialCooldown;

    // Autosaves during a preview use exactly the same selection as ending it normally.
    private LegionId PermanentSelection
    {
        get
        {
            LegionId choice = _preTrialLegion ?? SelectedLegion;
            return IsPermanentlyUnlocked(choice) ? choice : LegionId.Ultramarines;
        }
    }
    private readonly int[] _trialRankOverride = new int[LegionCatalog.Count];

    // Active combat runtime state
    internal PowerSuit ActiveSuit { get; private set; }
    internal LegionId ActiveArtLegion { get; private set; } = LegionId.Ultramarines;
    internal int ActiveTicks { get; private set; }
    internal int ActiveMaxTicks { get; private set; }
    internal int CastAnimTicks { get; private set; }

    internal bool DebugUnlockAll
    {
        get => Main.netMode == NetmodeID.SinglePlayer && _debugUnlockAll;
        set
        {
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                _debugUnlockAll = false;
                _preTrialLegion = null;
                Array.Clear(_trialRankOverride);
                return;
            }

            if (value && !_debugUnlockAll)
            {
                Chapters.ChapterWorld.World.MakePractice(Player);
                _preTrialLegion = PermanentSelection;
                _preTrialCooldown = CooldownTicks;
                Array.Clear(_trialRankOverride);
                _debugUnlockAll = true;
            }
            else if (!value && _debugUnlockAll)
            {
                _debugUnlockAll = false;
                Array.Clear(_trialRankOverride);
                ClearTrialCombatResidue();
                SelectedLegion = PermanentSelection;
                CooldownTicks = _preTrialCooldown;
                _preTrialLegion = null;
            }
        }
    }

    // Mobility / dive / multi-stage choreography
    internal int DashTicks { get; private set; }
    internal LegionId DashLegion { get; private set; }
    private Vector2 _dashVelocity;
    internal int DivePhase { get; private set; } // 0=none, 1=ascent, 2=dive (Blood Angels)
    private int _diveTimer;
    private int _divePhaseTicks;
    private Vector2 _diveTarget;
    private int _diveDamage;
    private int _diveRank = 1;

    // Server-authoritative MP Blood Angels dive pending window
    private bool _mpDivePending;
    private int _mpDiveTimeout;
    private int _mpDiveDamage;
    private int _mpDiveRank = 1;
    private Vector2 _mpDiveOrigin;

    // Staggered burst queue (Emperor's Children, Deathwatch, World Eaters, White Scars)
    private int _burstRemaining;
    private int _burstInterval;
    private int _burstTimer;
    private LegionId _burstLegion;
    private Vector2 _burstAim;
    private Vector2 _burstOrigin;
    private int _burstDamage;
    private int _burstRank = 1;
    private int _burstStep;

    // Server-authoritative cast verification, rate-limiting & hit deduplication
    private LegionId _castLegion = LegionId.Ultramarines;
    private int _castDamage;
    private int _castWindowTicks;
    private int _castHitReportsRemaining;
    private int _castMasteryXpRemaining;
    private int _litanyDetonationWindowTicks;
    private int _selectRateLimitTicks;
    private readonly ServerProjTrack[] _serverProjs = new ServerProjTrack[24];
    private int _serverProjCursor;
    private readonly HitDedupeEntry[] _hitDedupe = new HitDedupeEntry[32];
    private int _hitDedupeCursor;

    // Iron Hands servo-turret pulse & Black Templars zeal swings & heal throttling
    private int _turretTimer;
    internal int ZealCharges { get; private set; }
    private int _zealCooldown;
    private int _prevItemAnimation;
    private int _healBudget;
    private int _progressPollTimer;
    private int _savedCooldownOnLoad;
    private bool _restoredOnServer;
    private bool _artKeyHeld;
    private bool _codexKeyHeld;

    public bool HasPowerArmor => DoctrineTargetFilter.DetectEquippedSuit(Player) != PowerSuit.None;
    public bool IsTerminator => DoctrineTargetFilter.DetectEquippedSuit(Player) == PowerSuit.Terminator;
    public bool IsArtReady => CooldownTicks <= 0 && HasPowerArmor
        && !Player.dead && !Player.ghost && !Player.CCed && !Player.noItems
        && Player.GetModPlayer<WalkerPilot>().Model == Order.None
        && !DoctrineTargetFilter.IsProvingGroundActive() && IsUnlocked(SelectedLegion);
    public int MaxCooldownForCurrent => DoctrineTargetFilter.ComputeCooldown(LegionCatalog.Get(SelectedLegion), GetRank(SelectedLegion), ActiveSuit != PowerSuit.None ? ActiveSuit : PowerSuit.Astartes);

    public int GetXp(LegionId id) => (uint)id < LegionCatalog.Count ? _masteryXp[(int)id] : 0;

    public int GetRank(LegionId id)
    {
        int baseRank = LegionCatalog.RankForXp(GetXp(id));
        if (Main.netMode == NetmodeID.SinglePlayer && _debugUnlockAll && (uint)id < LegionCatalog.Count)
            return _trialRankOverride[(int)id] > 0 ? _trialRankOverride[(int)id] : baseRank;
        return baseRank;
    }

    public bool IsPermanentlyUnlocked(LegionId id)
    {
        int bit = (int)id;
        if ((uint)bit >= LegionCatalog.Count) return false;
        if ((UnlockedMask & (1u << bit)) != 0) return true;
        return LegionCatalog.IsProgressUnlocked(id);
    }

    public bool IsUnlocked(LegionId id)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && _debugUnlockAll)
            return (uint)id < LegionCatalog.Count;
        return IsPermanentlyUnlocked(id);
    }

    public int CountUnlocked()
    {
        int total = 0;
        for (int i = 0; i < LegionCatalog.Count; i++)
            if (IsUnlocked((LegionId)i)) total++;
        return total;
    }

    public override void SaveData(TagCompound tag)
    {
        tag["doctrineVersion"] = SaveVersion;
        tag["selectedLegion"] = (int)PermanentSelection;
        tag["unlockedMask"] = (int)(UnlockedMask & LegionCatalog.AllMask);
        tag["cooldownTicks"] = Math.Clamp(_debugUnlockAll ? _preTrialCooldown : CooldownTicks, 0, 6000);
        tag["masteryXp"] = (int[])_masteryXp.Clone();
    }

    public override void LoadData(TagCompound tag)
    {
        uint rawMask = tag.ContainsKey("unlockedMask") ? (uint)tag.GetInt("unlockedMask") : 0u;
        UnlockedMask = (rawMask & LegionCatalog.AllMask) | LegionCatalog.StarterMask;

        // Safe migration for pre-1.1.0 characters (no doctrine keys present -> Ultramarines).
        // Also ensure saved selection is within the character's unlocked mask (never a trial-only legion).
        if (tag.ContainsKey("selectedLegion"))
        {
            int sel = tag.GetInt("selectedLegion");
            if ((uint)sel < LegionCatalog.Count && (UnlockedMask & (1u << sel)) != 0)
                SelectedLegion = (LegionId)sel;
            else
                SelectedLegion = LegionId.Ultramarines;
        }
        else
        {
            SelectedLegion = LegionId.Ultramarines;
        }

        _savedCooldownOnLoad = CooldownTicks = Math.Clamp(tag.GetInt("cooldownTicks"), 0, 6000);

        Array.Clear(_masteryXp);
        if (tag.ContainsKey("masteryXp"))
        {
            int[] loaded = tag.GetIntArray("masteryXp");
            int len = Math.Min(loaded.Length, _masteryXp.Length);
            for (int i = 0; i < len; i++)
                _masteryXp[i] = Math.Clamp(loaded[i], 0, 9999);
        }

        _debugUnlockAll = false;
        _preTrialLegion = null;
        Array.Clear(_trialRankOverride);
        ResetTransientState();
    }

    public override void OnEnterWorld()
    {
        ResetTransientState();
        _debugUnlockAll = false;
        _preTrialLegion = null;
        Array.Clear(_trialRankOverride);
        _restoredOnServer = false;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            RefreshWorldUnlocks(announce: false);
            if (!IsPermanentlyUnlocked(SelectedLegion))
                SelectedLegion = LegionId.Ultramarines;
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
        {
            if (!IsPermanentlyUnlocked(SelectedLegion))
                SelectedLegion = LegionId.Ultramarines;
            FieldOrders.SendLegionRestore(
                SelectedLegion,
                UnlockedMask,
                (ushort)Math.Clamp(Math.Max(_savedCooldownOnLoad, CooldownTicks), 0, 6000),
                _masteryXp);
            _savedCooldownOnLoad = 0;
        }
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode == NetmodeID.Server)
            DoctrineSystem.SaveServerRecord(this);

        ResetTransientState();
        _debugUnlockAll = false;
        _preTrialLegion = null;
        Array.Clear(_trialRankOverride);
        _restoredOnServer = false;
    }

    public override void UpdateDead()
    {
        bool hadActive = HasActiveCombatState();
        ResetTransientState();
        if (CooldownTicks > 0) CooldownTicks--;
        if (_debugUnlockAll && _preTrialCooldown > 0) _preTrialCooldown--;
        if (_selectRateLimitTicks > 0) _selectRateLimitTicks--;
        if (hadActive && Main.netMode == NetmodeID.Server)
        {
            DoctrineSystem.SaveServerRecord(this);
            FieldOrders.BroadcastLegionState(this);
        }
    }

    public override void OnRespawn()
    {
        ResetTransientState();
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.BroadcastLegionState(this);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.BroadcastLegionState(this, toWho);
    }

    private bool HasActiveCombatState()
        => ActiveTicks > 0 || ActiveMaxTicks > 0 || CastAnimTicks > 0
        || DashTicks > 0 || DivePhase > 0 || _mpDivePending
        || _burstRemaining > 0 || ZealCharges > 0 || _turretTimer > 0;

    private void CancelActiveStanceForArmorLoss()
    {
        if (!HasActiveCombatState())
            return;

        ActiveTicks = 0;
        ActiveMaxTicks = 0;
        CastAnimTicks = 0;
        DashTicks = 0;
        DivePhase = 0;
        _diveTimer = 0;
        _divePhaseTicks = 0;
        _mpDivePending = false;
        _mpDiveTimeout = 0;
        _burstRemaining = 0;
        _burstTimer = 0;
        _turretTimer = 0;
        ZealCharges = 0;
        _zealCooldown = 0;
        _healBudget = 0;
        // Preserve CooldownTicks so unequipping armor mid-art cannot reset cooldown.
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.BroadcastLegionState(this);
    }

    private void ClearTrialCombatResidue()
    {
        ResetTransientState();
        if (Player == null || !Player.active)
            return;

        // Despawn residual trial-origin Doctrine projectiles silently (skip OnKill finale blasts)
        // so delayed hits after trial ends can never grant permanent mastery XP.
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Player.whoAmI || !FieldOrders.IsAllowedDoctrineProjectile(p.type))
                continue;
            p.damage = 0;
            p.active = false;
            p.timeLeft = 0;
        }

        // Clear trial art kill-credit & ritual marks on NPCs so delayed kills after trial ends
        // cannot credit permanent mastery XP or trigger trial detonations.
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.TryGetGlobalNPC<DoctrineCombatNpc>(out var tracker))
                continue;
            if (tracker.LastArtOwner == Player.whoAmI)
                tracker.LastArtStampTicks = 0;
            if (tracker.LitanyOwner == Player.whoAmI)
            {
                tracker.LitanyTicks = 0;
                tracker.LitanyDamage = 0;
            }
        }
    }

    internal void ResetTransientState()
    {
        ActiveTicks = 0;
        ActiveMaxTicks = 0;
        CastAnimTicks = 0;
        DashTicks = 0;
        DivePhase = 0;
        _diveTimer = 0;
        _divePhaseTicks = 0;
        _mpDivePending = false;
        _mpDiveTimeout = 0;
        _burstRemaining = 0;
        _burstTimer = 0;
        _turretTimer = 0;
        ZealCharges = 0;
        _zealCooldown = 0;
        _prevItemAnimation = 0;
        _healBudget = 0;
        _castWindowTicks = 0;
        _castHitReportsRemaining = 0;
        _castMasteryXpRemaining = 0;
        _litanyDetonationWindowTicks = 0;
    }

    internal bool SetDebugRankSinglePlayer(LegionId id, int rank)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || (uint)id >= LegionCatalog.Count)
            return false;

        // Debug rank previews must never call AwardMasteryServer, even for starter legions.
        if (!_debugUnlockAll && !LegionDebugApi.UnlockAll(Player))
            return false;
        _trialRankOverride[(int)id] = Math.Clamp(rank, 1, LegionCatalog.MaxRank);
        return true;
    }

    internal void RefreshWorldUnlocks(bool announce)
    {
        uint worldMask = LegionCatalog.EvaluateWorldUnlockedMask();
        uint newlyUnlocked = worldMask & ~UnlockedMask;
        if (newlyUnlocked == 0) return;

        UnlockedMask |= worldMask;
        if (announce && Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            for (int i = 0; i < LegionCatalog.Count; i++)
            {
                if ((newlyUnlocked & (1u << i)) != 0)
                    Main.NewText(DoctrineText.Get("Msg.Unlocked", DoctrineText.LegionName((LegionId)i)), Color.Gold);
            }
        }
        else if (Main.netMode == NetmodeID.Server)
        {
            FieldOrders.BroadcastLegionState(this);
        }
    }

    // --- Client requests ---

    public void RequestSelectLegion(LegionId id)
    {
        if (Player.whoAmI != Main.myPlayer || (uint)id >= LegionCatalog.Count)
            return;

        if (!IsUnlocked(id))
        {
            Main.NewText(DoctrineText.Get("Msg.Locked", DoctrineText.LegionName(id)), Color.Orange);
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            FieldOrders.SendLegionSelect(id);
            return;
        }

        ServerHandleSelect(id);
    }

    public bool RequestCastArt(Vector2? explicitAim = null)
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;

        if (Player.dead || Player.ghost || Player.CCed || Player.noItems)
            return false;

        if (Player.GetModPlayer<WalkerPilot>().Model != Order.None)
        {
            Main.NewText(DoctrineText.Get("Msg.WalkerBusy"), Color.Orange);
            return false;
        }

        if (!HasPowerArmor)
        {
            Main.NewText(DoctrineText.Get("Msg.NeedArmor"), Color.Orange);
            return false;
        }

        if (DoctrineTargetFilter.IsProvingGroundActive())
        {
            Main.NewText(DoctrineText.Get("Msg.ProvingGround"), Color.Orange);
            return false;
        }

        if (CooldownTicks > 0)
        {
            Main.NewText(DoctrineText.Get("Msg.Cooling", CooldownTicks / 60f), Color.Orange);
            return false;
        }

        if (!IsUnlocked(SelectedLegion))
        {
            Main.NewText(DoctrineText.Get("Msg.Locked", DoctrineText.LegionName(SelectedLegion)), Color.Orange);
            return false;
        }

        Vector2 aim = explicitAim ?? (Main.dedServ ? Player.Center + Vector2.UnitX * Player.direction * 200f : Main.MouseWorld);
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            FieldOrders.SendLegionCast(aim);
            return true;
        }

        return ServerHandleCast(aim);
    }

    // --- Authoritative server / SP handlers ---

    internal void ServerHandleRestore(byte rawSelected, uint savedMask, ushort savedCooldown, ushort[] savedXp)
    {
        if (_restoredOnServer) return;
        _restoredOnServer = true;

        uint worldMask = LegionCatalog.EvaluateWorldUnlockedMask();
        UnlockedMask = (savedMask & LegionCatalog.AllMask) | worldMask | LegionCatalog.StarterMask;
        CooldownTicks = Math.Max(CooldownTicks, Math.Clamp((int)savedCooldown, 0, 6000));

        if (savedXp != null)
        {
            int len = Math.Min(savedXp.Length, LegionCatalog.Count);
            for (int i = 0; i < len; i++)
            {
                if ((UnlockedMask & (1u << i)) != 0)
                    _masteryXp[i] = Math.Max(_masteryXp[i], Math.Clamp((int)savedXp[i], 0, 9999));
            }
        }

        DoctrineSystem.ServerSessionRecord cached = null;
        if (DoctrineSystem.TryGetServerRecord(Player.name, out cached))
        {
            UnlockedMask = (UnlockedMask | (cached.UnlockedMask & LegionCatalog.AllMask)) | LegionCatalog.StarterMask;
            long elapsed = Math.Max(0L, (long)Main.GameUpdateCount - cached.CooldownStampTick);
            int remainingCd = Math.Max(0, cached.CooldownTicks - (int)Math.Min(6000L, elapsed));
            CooldownTicks = Math.Max(CooldownTicks, remainingCd);
            for (int i = 0; i < LegionCatalog.Count; i++)
                _masteryXp[i] = Math.Max(_masteryXp[i], Math.Clamp(cached.MasteryXp[i], 0, 9999));
        }

        if (rawSelected < LegionCatalog.Count && IsPermanentlyUnlocked((LegionId)rawSelected))
            SelectedLegion = (LegionId)rawSelected;
        else if (cached != null && cached.HasSelected && IsPermanentlyUnlocked(cached.SelectedLegion))
            SelectedLegion = cached.SelectedLegion;
        else
            SelectedLegion = LegionId.Ultramarines;

        DoctrineSystem.SaveServerRecord(this);
        FieldOrders.BroadcastLegionState(this);
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            int clientVal = savedXp != null && i < savedXp.Length ? savedXp[i] : 0;
            if (_masteryXp[i] > clientVal)
                FieldOrders.SendMasteryUpdate(Player, (LegionId)i, _masteryXp[i], rankedUp: false);
        }
    }

    internal void ServerHandleSelect(LegionId id)
    {
        if ((uint)id >= LegionCatalog.Count) return;
        if (Main.netMode == NetmodeID.Server && _selectRateLimitTicks > 0) return;
        RefreshWorldUnlocks(announce: false);
        if (!IsUnlocked(id)) return;

        bool changed = SelectedLegion != id;
        if (!changed) return;

        SelectedLegion = id;
        if (Main.netMode == NetmodeID.Server)
            _selectRateLimitTicks = 6;

        // Prevent cooldown bypass or aura stacking when swapping mid-combat.
        if (ActiveTicks > 0 || DashTicks > 0 || DivePhase > 0 || _mpDivePending || _burstRemaining > 0 || ZealCharges > 0)
        {
            ResetTransientState();
            CooldownTicks = Math.Max(CooldownTicks, 120);
        }

        if (Main.netMode == NetmodeID.SinglePlayer && Player.whoAmI == Main.myPlayer)
        {
            Main.NewText(DoctrineText.Get("Msg.Switched", DoctrineText.LegionName(id), DoctrineText.ArtName(id)),
                LegionCatalog.Get(id).Accent);
        }
        else if (Main.netMode == NetmodeID.Server)
        {
            DoctrineSystem.SaveServerRecord(this);
            FieldOrders.BroadcastLegionState(this);
        }
    }

    internal bool ServerHandleCast(Vector2 rawAim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        if (!Player.active || Player.dead || Player.ghost || Player.CCed || Player.noItems) return false;
        if (Player.GetModPlayer<WalkerPilot>().Model != Order.None) return false;

        PowerSuit suit = DoctrineTargetFilter.DetectEquippedSuit(Player);
        if (suit == PowerSuit.None) return false;
        if (DoctrineTargetFilter.IsProvingGroundActive()) return false;
        if (CooldownTicks > 0) return false;

        RefreshWorldUnlocks(announce: false);
        if (!IsUnlocked(SelectedLegion)) return false;

        LegionProfile profile = LegionCatalog.Get(SelectedLegion);
        int rank = GetRank(SelectedLegion);
        Vector2 aim = DoctrineTargetFilter.ClampAim(Player, rawAim, profile.Range);
        int damage = DoctrineTargetFilter.ComputeScaledDamage(Player, profile, rank, suit);

        CooldownTicks = DoctrineTargetFilter.ComputeCooldown(profile, rank, suit);
        ActiveArtLegion = SelectedLegion;
        ActiveTicks = profile.DurationTicks;
        ActiveMaxTicks = profile.DurationTicks;
        CastAnimTicks = 22;
        _healBudget = rank >= 3 ? 42 : 30;
        _castLegion = SelectedLegion;
        _castDamage = damage;
        _castWindowTicks = Math.Max(profile.DurationTicks, 300) + 120;
        _castHitReportsRemaining = 32;
        _castMasteryXpRemaining = 24;
        Player.ChangeDir(aim.X >= Player.Center.X ? 1 : -1);

        ExecuteLegionChoreography(profile, aim, damage, rank, out Vector2 resolvedDest, out byte movementFlags);

        if (Main.netMode == NetmodeID.Server)
        {
            DoctrineSystem.SaveServerRecord(this);
            FieldOrders.BroadcastLegionState(this);
            FieldOrders.BroadcastLegionVisual(Player, SelectedLegion, aim, rank, resolvedDest, movementFlags);
        }
        else
        {
            ClientPlayCastEffects(SelectedLegion, aim, rank, resolvedDest, movementFlags);
        }

        return true;
    }

    internal void RecordServerProjectile(Projectile p)
    {
        if (Main.netMode != NetmodeID.Server || p == null || p.owner != Player.whoAmI)
            return;

        uint now = Main.GameUpdateCount;
        LegionId legion = DoctrineProjUtil.GetLegion(p);
        for (int i = 0; i < _serverProjs.Length; i++)
        {
            if (_serverProjs[i].Identity == p.identity && _serverProjs[i].Type == p.type)
            {
                _serverProjs[i].Legion = legion;
                _serverProjs[i].Center = p.Center;
                _serverProjs[i].StampTick = now;
                return;
            }
        }

        _serverProjs[_serverProjCursor] = new ServerProjTrack
        {
            Identity = (short)p.identity,
            Type = p.type,
            Legion = legion,
            Center = p.Center,
            StampTick = now
        };
        _serverProjCursor = (_serverProjCursor + 1) % _serverProjs.Length;
    }

    internal void NoteLitanyDetonationServer()
    {
        if (Main.netMode != NetmodeID.Server) return;
        _litanyDetonationWindowTicks = Math.Max(_litanyDetonationWindowTicks, 45);
        _castWindowTicks = Math.Max(_castWindowTicks, 45);
        _castHitReportsRemaining = Math.Max(_castHitReportsRemaining, 10);
    }

    internal void ServerHandleHitReport(short npcIndex, short projIdentity)
    {
        if (Main.netMode != NetmodeID.Server || !Player.active || Player.dead || Player.ghost)
            return;
        if (_castWindowTicks <= 0 || _castHitReportsRemaining <= 0)
            return;
        if ((uint)npcIndex >= Main.maxNPCs || projIdentity < 0)
            return;

        NPC npc = Main.npc[npcIndex];
        if (!DoctrineTargetFilter.CanAffectNpc(npc, Player))
            return;

        // Verify an actual server-known Doctrine projectile owned by this player.
        int projType = 0;
        LegionId projLegion = LegionId.Ultramarines;
        Vector2 projCenter = Vector2.Zero;
        bool found = false;

        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.owner != Player.whoAmI || p.identity != projIdentity) continue;
            if (!FieldOrders.IsAllowedDoctrineProjectile(p.type)) continue;
            projType = p.type;
            projLegion = DoctrineProjUtil.GetLegion(p);
            projCenter = p.Center;
            found = true;
            break;
        }

        if (!found)
        {
            uint now = Main.GameUpdateCount;
            for (int i = 0; i < _serverProjs.Length; i++)
            {
                if (_serverProjs[i].Identity == projIdentity && _serverProjs[i].Type > 0
                    && now - _serverProjs[i].StampTick <= 20)
                {
                    projType = _serverProjs[i].Type;
                    projLegion = _serverProjs[i].Legion;
                    projCenter = _serverProjs[i].Center;
                    found = true;
                    break;
                }
            }
        }

        if (!found)
            return;

        bool isLitanyDetonation = projLegion == LegionId.WordBearers
            && projType == ModContent.ProjectileType<DoctrineShockwaveProj>()
            && _litanyDetonationWindowTicks > 0;
        if (projLegion != _castLegion && !isLitanyDetonation)
            return;

        // Spatial plausibility check against server-side projectile position (hitbox-aware for large bosses).
        LegionProfile profile = LegionCatalog.Get(projLegion);
        float maxDist = projType == ModContent.ProjectileType<DoctrineLanceProj>()
            ? Math.Max(profile.Range, 760f) + 280f
            : 380f;
        Vector2 closestPoint = npc.Hitbox.ClosestPointInRect(projCenter);
        if (Vector2.DistanceSquared(projCenter, closestPoint) > maxDist * maxDist)
            return;

        // Per-(projectile, npc) deduplication and rate limiting.
        uint curTick = Main.GameUpdateCount;
        uint minInterval = projType == ModContent.ProjectileType<DoctrineZoneProj>() ? 18u
            : projType == ModContent.ProjectileType<DoctrineBladeProj>() ? 14u
            : 120u;

        for (int i = 0; i < _hitDedupe.Length; i++)
        {
            if (_hitDedupe[i].ProjIdentity == projIdentity && _hitDedupe[i].NpcIndex == npcIndex
                && curTick - _hitDedupe[i].StampTick < minInterval)
            {
                return;
            }
        }

        _hitDedupe[_hitDedupeCursor] = new HitDedupeEntry
        {
            ProjIdentity = projIdentity,
            NpcIndex = npcIndex,
            StampTick = curTick
        };
        _hitDedupeCursor = (_hitDedupeCursor + 1) % _hitDedupe.Length;
        _castHitReportsRemaining--;

        int rank = GetRank(projLegion);
        var tracker = npc.GetGlobalNPC<DoctrineCombatNpc>();
        tracker.MarkHitByArt(Player, projLegion);

        if (DoctrineTargetFilter.CanGrantMastery(npc) && _castMasteryXpRemaining > 0)
        {
            int grant = Math.Min(npc.boss ? 5 : 2, _castMasteryXpRemaining);
            _castMasteryXpRemaining -= grant;
            AwardMasteryServer(projLegion, grant);
        }

        switch (projLegion)
        {
            case LegionId.BloodAngels:
                HealFromArt(6);
                break;

            case LegionId.NightLords:
                if (tracker.ApplyTerror(300))
                    FieldOrders.BroadcastNpcMarks(npc);
                break;

            case LegionId.WordBearers:
                if (projType == ModContent.ProjectileType<DoctrineZoneProj>()
                    && tracker.ApplyLitany(270, Player.whoAmI, Math.Max(30, _castDamage), rank))
                    FieldOrders.BroadcastNpcMarks(npc);
                break;

            case LegionId.BloodRavens:
                if (tracker.ApplyPrescience(360))
                    FieldOrders.BroadcastNpcMarks(npc);
                break;
        }
    }

    internal void ServerHandleDiveImpact(Vector2 reportedImpact)
    {
        if (Main.netMode != NetmodeID.Server || !_mpDivePending || !Player.active || Player.dead || Player.ghost)
            return;

        _mpDivePending = false;
        _mpDiveTimeout = 0;

        if (DoctrineTargetFilter.DetectEquippedSuit(Player) == PowerSuit.None)
            return;

        // Clamp reported impact position to plausible distance around player and cast origin.
        Vector2 impact = reportedImpact;
        if (!WorldGen.InWorld((int)(impact.X / 16f), (int)(impact.Y / 16f), 8)
            || Vector2.DistanceSquared(impact, Player.Center) > 180f * 180f
            || Vector2.DistanceSquared(impact, _mpDiveOrigin) > 860f * 860f)
        {
            impact = Player.Bottom - new Vector2(0f, 10f);
        }

        FieldOrders.SpawnDoctrineProjectile(Player, impact, Vector2.Zero,
            ModContent.ProjectileType<DoctrineShockwaveProj>(), _mpDiveDamage, 8f,
            (int)LegionId.BloodAngels, _mpDiveRank, 0f);
    }

    internal void ClientReceiveSync(
        LegionId selected,
        uint unlockedMask,
        int cooldownTicks,
        LegionId activeLegion,
        int activeTicks,
        int activeMaxTicks,
        int selectedRank,
        int selectedXp)
    {
        SelectedLegion = selected;
        UnlockedMask = (unlockedMask & LegionCatalog.AllMask) | LegionCatalog.StarterMask;
        CooldownTicks = Math.Clamp(cooldownTicks, 0, 6000);
        ActiveArtLegion = activeLegion;
        ActiveTicks = (Player.dead || Player.ghost) ? 0 : Math.Clamp(activeTicks, 0, 1200);
        ActiveMaxTicks = (Player.dead || Player.ghost) ? 0 : Math.Clamp(activeMaxTicks, 0, 1200);
        if (ActiveTicks == 0)
        {
            ZealCharges = 0;
            CastAnimTicks = 0;
        }
        if ((uint)selected < LegionCatalog.Count)
            _masteryXp[(int)selected] = Math.Max(_masteryXp[(int)selected], Math.Clamp(selectedXp, 0, 9999));
    }

    internal void ClientReceiveMastery(LegionId id, int xp, bool rankedUp)
    {
        if ((uint)id >= LegionCatalog.Count) return;
        int clamped = Math.Clamp(xp, 0, 9999);
        int prev = _masteryXp[(int)id];
        int next = Math.Max(prev, clamped);
        bool actuallyRankedUp = rankedUp && LegionCatalog.RankForXp(next) > LegionCatalog.RankForXp(prev);
        _masteryXp[(int)id] = next;

        if (actuallyRankedUp && Player.whoAmI == Main.myPlayer)
        {
            int rank = LegionCatalog.RankForXp(next);
            Main.NewText(DoctrineText.Get("Msg.RankUp", DoctrineText.LegionName(id), rank), Color.Gold);
            BattleEffects.Play("Honours", Player.Center, 0.72f);
            BattleEffects.Burst(Player.Center, Color.Gold, 22, 6.5f);
        }
    }

    internal void ClientReceiveHeal(int amount)
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead || Player.ghost) return;
        int clamped = Math.Clamp(amount, 0, 42);
        if (clamped > 0)
            Player.Heal(clamped);
    }

    internal void AwardMasteryServer(LegionId id, int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)id >= LegionCatalog.Count || amount <= 0)
            return;
        // Trial mode or un-earned legions must never pollute persisted mastery progress.
        if (_debugUnlockAll || !IsPermanentlyUnlocked(id) || Main.netMode == NetmodeID.SinglePlayer &&
            (Player.GetModPlayer<Players.DebugProtection>().Active || Chapters.ChapterWorld.World.Scene.Practice
             || Systems.Crusade.World.Sandbox || DoctrineTargetFilter.IsProvingGroundActive()))
            return;

        int beforeRank = LegionCatalog.RankForXp(_masteryXp[(int)id]);
        int nextXp = Math.Clamp(_masteryXp[(int)id] + amount, 0, 9999);
        if (nextXp == _masteryXp[(int)id]) return;

        _masteryXp[(int)id] = nextXp;
        int afterRank = LegionCatalog.RankForXp(nextXp);
        bool rankedUp = afterRank > beforeRank;

        if (Main.netMode == NetmodeID.Server)
        {
            DoctrineSystem.SaveServerRecord(this);
            FieldOrders.SendMasteryUpdate(Player, id, nextXp, rankedUp);
        }
        else if (rankedUp && Player.whoAmI == Main.myPlayer)
        {
            Main.NewText(DoctrineText.Get("Msg.RankUp", DoctrineText.LegionName(id), afterRank), Color.Gold);
            BattleEffects.Play("Honours", Player.Center, 0.72f);
            BattleEffects.Burst(Player.Center, Color.Gold, 22, 6.5f);
        }
    }

    internal void OnDoctrineKillServer(NPC killed)
    {
        if (ActiveTicks <= 0 || Player.dead || Player.ghost || ActiveSuit == PowerSuit.None) return;
        if (ActiveArtLegion == LegionId.WorldEaters)
            HealFromArt(8);
    }

    internal void HealFromArt(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0 || _healBudget <= 0
            || !Player.active || Player.dead || Player.ghost)
            return;
        int heal = Math.Min(amount, _healBudget);
        _healBudget -= heal;
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.SendHealUpdate(Player, (byte)Math.Clamp(heal, 1, 42));
        else
            Player.Heal(heal);
    }

    // --- Visual & audio feedback on clients ---

    internal void ClientPlayCastEffects(LegionId id, Vector2 aimWorld, int rank, Vector2 resolvedDest, byte movementFlags)
    {
        if (Main.dedServ || !Player.active || Player.dead || Player.ghost) return;
        LegionProfile profile = LegionCatalog.Get(id);
        CastAnimTicks = 22;
        BattleEffects.Play(profile.CastSound, Player.Center, 0.76f, profile.Pitch);
        BattleEffects.Burst(Player.Center, profile.Accent, rank >= 3 ? 20 : 14, 5.8f);
        BattleEffects.Sparks(Player.Center, DustID.TintableDustLighted, 10, 4.2f, 1.15f);
        BattleEffects.Kick(Player.Center, rank >= 3 ? 4.4f : 3.2f, 760f);

        // In Multiplayer, the owning client has movement authority; apply the
        // server-validated mobility/cleanse/vent response locally after approval.
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer
            && !Player.dead && !Player.ghost && HasPowerArmor)
        {
            ApplyClientAuthorizedMovement(id, aimWorld, rank, resolvedDest, movementFlags);
        }
    }

    private bool CanPerformDisplacement()
    {
        if (Player.dead || Player.ghost) return false;
        if (Player.mount.Active) return false;
        if (Player.grappling[0] >= 0) return false;
        if (Player.gravDir != 1f) return false;
        if (Player.pulley || Player.sleeping.isSleeping || Player.sitting.isSitting) return false;
        if (Player.CCed || Player.stoned || Player.webbed || Player.frozen || Player.tongued || Player.shimmering) return false;
        if (Player.GetModPlayer<WalkerPilot>().Model != Order.None) return false;
        return true;
    }

    private Vector2 ResolveClientBlinkDest(Vector2 origin, Vector2 dir, float maxDist, Vector2 serverDest)
    {
        if (float.IsFinite(serverDest.X) && float.IsFinite(serverDest.Y)
            && Vector2.DistanceSquared(origin, serverDest) <= (maxDist + 96f) * (maxDist + 96f)
            && IsBlinkBoxSafe(serverDest))
        {
            return serverDest;
        }
        return FindSafeBlinkPoint(origin, dir, maxDist);
    }

    private void ApplyClientAuthorizedMovement(LegionId id, Vector2 aim, int rank, Vector2 resolvedDest, byte movementFlags)
    {
        Vector2 origin = Player.Center;
        Vector2 dir = (aim - origin).SafeNormalize(Vector2.UnitX * Player.direction);
        Player.ChangeDir(aim.X >= origin.X ? 1 : -1);

        // Utility effects (plasma venting / debuff cleanse) always run even if displacement is restricted.
        if (id == LegionId.DarkAngels)
        {
            var wp = Player.GetModPlayer<WarhammerPlayer>();
            if (wp.PlasmaHeat > 0f)
            {
                wp.PlasmaHeat = Math.Max(0f, wp.PlasmaHeat - 35f);
                wp.HeatDecayDelay = Math.Min(wp.HeatDecayDelay, 10);
            }
            return;
        }
        if (id == LegionId.GreyKnights)
        {
            CleanseDebuffs();
            return;
        }

        if ((movementFlags & 1) == 0 || !CanPerformDisplacement())
            return;

        switch (id)
        {
            case LegionId.WhiteScars:
                StartDash(LegionId.WhiteScars, new Vector2((aim.X >= origin.X ? 1f : -1f) * (rank >= 3 ? 21f : 18.5f), -0.6f), 17);
                Player.SetImmuneTimeForAllTypes(24);
                break;
            case LegionId.SpaceWolves:
                StartDash(LegionId.SpaceWolves, new Vector2(dir.X * 12f, Math.Min(-3f, dir.Y * 6f)), 10);
                break;
            case LegionId.BloodAngels:
                DivePhase = 1;
                _diveTimer = 14;
                _divePhaseTicks = 0;
                _diveTarget = aim;
                _diveRank = rank;
                Player.velocity = new Vector2(dir.X * 5.5f, -13.5f);
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.SetImmuneTimeForAllTypes(28);
                break;
            case LegionId.RavenGuard:
            {
                float maxDist = rank >= 3 ? 420f : 350f;
                Vector2 dest = ResolveClientBlinkDest(origin, dir, Math.Min(maxDist, origin.Distance(aim)), resolvedDest);
                FinishBlink(dest, dir * 6f, 30);
                break;
            }
            case LegionId.NightLords:
            {
                Vector2 dest = ResolveClientBlinkDest(origin, dir, Math.Min(260f, origin.Distance(aim)), resolvedDest);
                FinishBlink(dest, new Vector2(dir.X * 5f, -5.5f), 24);
                break;
            }
            case LegionId.WorldEaters:
                StartDash(LegionId.WorldEaters, new Vector2(dir.X * 13f, dir.Y * 4f), 14);
                break;
            case LegionId.SonsOfHorus:
                StartDash(LegionId.SonsOfHorus, dir * 15.5f, 12);
                Player.SetImmuneTimeForAllTypes(22);
                break;
            case LegionId.AlphaLegion:
                StartDash(LegionId.AlphaLegion, new Vector2(-dir.X, -0.35f).SafeNormalize(-Vector2.UnitX) * 12f, 10);
                Player.SetImmuneTimeForAllTypes(22);
                break;
            case LegionId.BlackTemplars:
                StartDash(LegionId.BlackTemplars, new Vector2(dir.X * 11f, dir.Y * 2f), 9);
                break;
            case LegionId.Carcharodons:
            {
                Vector2 dest = ResolveClientBlinkDest(origin, dir, Math.Min(280f, origin.Distance(aim)), resolvedDest);
                FinishBlink(dest, dir * 9f, 28);
                break;
            }
        }
    }

    // --- All 24 Legion Tactical Art Implementations ---

    private void ExecuteLegionChoreography(LegionProfile profile, Vector2 aim, int damage, int rank, out Vector2 resolvedDest, out byte movementFlags)
    {
        Vector2 origin = Player.Center;
        resolvedDest = origin;
        bool canDisplace = CanPerformDisplacement();
        movementFlags = (byte)(canDisplace ? 1 : 0);

        Vector2 dir = (aim - origin).SafeNormalize(Vector2.UnitX * Player.direction);
        int shockType = ModContent.ProjectileType<DoctrineShockwaveProj>();
        int lanceType = ModContent.ProjectileType<DoctrineLanceProj>();
        int bladeType = ModContent.ProjectileType<DoctrineBladeProj>();
        int zoneType = ModContent.ProjectileType<DoctrineZoneProj>();

        switch (profile.Id)
        {
            case LegionId.DarkAngels:
            {
                // Vent plasma heat if carrying heat, fire emerald Plasma Annihilator Beam + delayed unstable plasma orbs.
                var wp = Player.GetModPlayer<WarhammerPlayer>();
                if (wp.PlasmaHeat > 0f)
                {
                    wp.PlasmaHeat = Math.Max(0f, wp.PlasmaHeat - 35f);
                    wp.HeatDecayDelay = Math.Min(wp.HeatDecayDelay, 10);
                }
                FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 24f, dir * 18f, lanceType,
                    (int)(damage * 1.45f), profile.Knockback, (int)LegionId.DarkAngels, rank, 0f);
                int orbs = rank >= 3 ? 4 : 3;
                for (int i = 1; i <= orbs; i++)
                {
                    Vector2 orbPos = origin + dir * (110f * i);
                    if (!Collision.CanHitLine(origin, 2, 2, orbPos, 2, 2)) break;
                    FieldOrders.SpawnDoctrineProjectile(Player, orbPos, Vector2.Zero, zoneType,
                        (int)(damage * 0.75f), 4.5f, (int)LegionId.DarkAngels, rank + i * 10, 22f + i * 7f);
                }
                break;
            }

            case LegionId.WhiteScars:
            {
                // Stormseer Gale Rush: horizontal lightning-lance dash + trailing sky lightning pillars.
                if (canDisplace)
                {
                    float dashDir = aim.X >= origin.X ? 1f : -1f;
                    StartDash(LegionId.WhiteScars, new Vector2(dashDir * (rank >= 3 ? 21f : 18.5f), -0.6f), 17);
                    Player.SetImmuneTimeForAllTypes(24);
                }
                QueueBurst(LegionId.WhiteScars, aim, (int)(damage * 1.1f), rank, rank >= 3 ? 4 : 3, 5);
                break;
            }

            case LegionId.SpaceWolves:
            {
                // Fenrisian Frost Hunt: lunge + 3 (4 at Rank III) bounding spectral frost-wolf fangs.
                if (canDisplace)
                    StartDash(LegionId.SpaceWolves, new Vector2(dir.X * 12f, Math.Min(-3f, dir.Y * 6f)), 10);
                int wolves = rank >= 3 ? 4 : 3;
                for (int i = 0; i < wolves; i++)
                {
                    float spread = (i - (wolves - 1) * 0.5f) * 0.14f;
                    Vector2 vel = dir.RotatedBy(spread) * (13.5f + i * 0.8f);
                    vel.Y = Math.Min(vel.Y, -2.5f - i * 0.7f);
                    FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 18f, vel, bladeType,
                        damage, profile.Knockback, (int)LegionId.SpaceWolves, rank + i * 10, 0f);
                }
                break;
            }

            case LegionId.ImperialFists:
            {
                // Phalanx Bastion: golden projectile-intercept shield wall + repulsor blast on expiry.
                Vector2 wallPos = origin + dir * 48f;
                FieldOrders.SpawnDoctrineProjectile(Player, wallPos, Vector2.Zero, zoneType,
                    damage, profile.Knockback, (int)LegionId.ImperialFists, rank, dir.ToRotation());
                FieldOrders.SpawnDoctrineProjectile(Player, origin, Vector2.Zero, shockType,
                    (int)(damage * 0.65f), 8f, (int)LegionId.ImperialFists, rank, 0f);
                break;
            }

            case LegionId.BloodAngels:
            {
                // Sanguinary Descent: winged upward leap -> steep meteor dive slam toward cursor!
                // When mounted/grappled/inverted-gravity, unleash an immediate in-place meteor shockwave.
                int slamDamage = (int)(damage * 1.4f);
                if (!canDisplace)
                {
                    FieldOrders.SpawnDoctrineProjectile(Player, origin, Vector2.Zero, shockType,
                        slamDamage, 8f, (int)LegionId.BloodAngels, rank, 0f);
                }
                else if (Main.netMode == NetmodeID.Server)
                {
                    // Owning client drives jump/dive physics and reports landing via DiveImpact (one-shot).
                    _mpDivePending = true;
                    _mpDiveTimeout = 75;
                    _mpDiveDamage = slamDamage;
                    _mpDiveRank = rank;
                    _mpDiveOrigin = origin;
                }
                else
                {
                    DivePhase = 1;
                    _diveTimer = 14;
                    _divePhaseTicks = 0;
                    _diveTarget = aim;
                    _diveDamage = slamDamage;
                    _diveRank = rank;
                    Player.velocity = new Vector2(dir.X * 5.5f, -13.5f);
                    Player.fallStart = (int)(Player.position.Y / 16f);
                    Player.SetImmuneTimeForAllTypes(28);
                }
                break;
            }

            case LegionId.IronHands:
            {
                // Gorgon Servo-Aegis: bionic overclock + orbiting servo-turrets firing periodically in PostUpdate.
                _turretTimer = 4;
                FieldOrders.SpawnDoctrineProjectile(Player, origin, Vector2.Zero, shockType,
                    (int)(damage * 0.75f), 5f, (int)LegionId.IronHands, rank, 0f);
                break;
            }

            case LegionId.Ultramarines:
            {
                // Codex Tactical Volley: central kraken lance + flanking converging fire lanes onto cursor.
                FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 20f, dir * 20f, lanceType,
                    (int)(damage * 1.15f), profile.Knockback, (int)LegionId.Ultramarines, rank, 0f);
                int flankPairs = rank >= 3 ? 2 : 1;
                Vector2 perp = new(-dir.Y, dir.X);
                for (int p = 1; p <= flankPairs; p++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 spawnPos = origin + perp * (side * 28f * p) - dir * 10f;
                        Vector2 convergeDir = (aim - spawnPos).SafeNormalize(dir);
                        FieldOrders.SpawnDoctrineProjectile(Player, spawnPos, convergeDir * 18.5f, lanceType,
                            (int)(damage * 0.8f), 3.5f, (int)LegionId.Ultramarines, rank + 10, 0f);
                    }
                }
                break;
            }

            case LegionId.Salamanders:
            {
                // Nocturne Magma Wall: 5 (6 at Rank III) sequential volcanic geysers along ground elevation.
                int count = rank >= 3 ? 6 : 5;
                float stepX = (aim.X >= origin.X ? 1f : -1f) * 68f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 sample = new(origin.X + stepX * (i + 1), origin.Y);
                    if (Crusade.Ground(sample, out Vector2 floor, 24, 36, 10, 22))
                        sample = floor - new Vector2(0f, 10f);
                    FieldOrders.SpawnDoctrineProjectile(Player, sample, Vector2.Zero, zoneType,
                        damage, profile.Knockback, (int)LegionId.Salamanders, rank + i * 10, i * 6f);
                }
                break;
            }

            case LegionId.RavenGuard:
            {
                // Shadowstep Blitz: safe tile-checked phase blink + twin lightning claw corridor slash.
                float maxDist = rank >= 3 ? 420f : 350f;
                Vector2 startCenter = origin;
                Vector2 endCenter;
                if (canDisplace)
                {
                    Vector2 dest = FindSafeBlinkPoint(origin, dir, Math.Min(maxDist, origin.Distance(aim)));
                    resolvedDest = dest;
                    FinishBlink(dest, dir * 6f, 30);
                    endCenter = dest;
                }
                else
                {
                    endCenter = origin + dir * Math.Clamp(origin.Distance(aim), 140f, maxDist);
                }

                // Corridor shadow slash from start to destination
                Vector2 mid = (startCenter + endCenter) * 0.5f;
                Vector2 seg = endCenter - startCenter;
                float len = Math.Max(48f, seg.Length());
                Vector2 segDir = seg.SafeNormalize(dir);
                FieldOrders.SpawnDoctrineProjectile(Player, startCenter, segDir * 22f, lanceType,
                    (int)(damage * 1.35f), profile.Knockback, (int)LegionId.RavenGuard, rank, len);
                FieldOrders.SpawnDoctrineProjectile(Player, mid, Vector2.Zero, shockType,
                    (int)(damage * 0.8f), 4f, (int)LegionId.RavenGuard, rank, 0f);
                break;
            }

            case LegionId.EmperorsChildren:
            {
                // Cacophony Crescendo: 3-phase expanding harmonic sonic fan toward cursor.
                QueueBurst(LegionId.EmperorsChildren, aim, damage, rank, 3, 8);
                break;
            }

            case LegionId.IronWarriors:
            {
                // Siege Breaker Barrage: 6 (8 at Rank III) parabolic artillery shells arcing into cursor corridor.
                int shells = rank >= 3 ? 8 : 6;
                for (int i = 0; i < shells; i++)
                {
                    float offset = (i - (shells - 1) * 0.5f) * 44f;
                    Vector2 targetSpot = aim + new Vector2(offset, 0f);
                    Vector2 launch = origin + new Vector2(-Player.direction * (16f + i * 6f), -34f);
                    Vector2 toTarget = targetSpot - launch;
                    float travelTicks = 28f + i * 3f;
                    Vector2 vel = new(toTarget.X / travelTicks, (toTarget.Y / travelTicks) - 0.19f * travelTicks);
                    FieldOrders.SpawnDoctrineProjectile(Player, launch, vel, bladeType,
                        damage, profile.Knockback, (int)LegionId.IronWarriors, rank + i * 10, targetSpot.Y);
                }
                break;
            }

            case LegionId.NightLords:
            {
                // Nostraman Terror Ambush: blink/leap above target, unleash Fear Shriek + chain lightning.
                Vector2 ambushCenter = origin;
                if (canDisplace)
                {
                    Vector2 jumpDest = FindSafeBlinkPoint(origin, dir, Math.Min(260f, origin.Distance(aim)));
                    resolvedDest = jumpDest;
                    FinishBlink(jumpDest, new Vector2(dir.X * 5f, -5.5f), 24);
                    ambushCenter = jumpDest;
                }
                FieldOrders.SpawnDoctrineProjectile(Player, ambushCenter, Vector2.Zero, shockType,
                    (int)(damage * 1.15f), profile.Knockback, (int)LegionId.NightLords, rank, 0f);

                int chains = rank >= 3 ? 4 : 3;
                int prev = -1;
                Vector2 from = ambushCenter;
                for (int i = 0; i < chains; i++)
                {
                    int targetId = DoctrineTargetFilter.FindNearestValidNpc(from, 360f, Player, true, prev);
                    if (targetId < 0) break;
                    NPC npc = Main.npc[targetId];
                    Vector2 boltDir = (npc.Center - from).SafeNormalize(dir);
                    FieldOrders.SpawnDoctrineProjectile(Player, from, boltDir * 24f, lanceType,
                        (int)(damage * 0.85f), 3f, (int)LegionId.NightLords, rank, from.Distance(npc.Center));
                    from = npc.Center;
                    prev = targetId;
                }
                break;
            }

            case LegionId.WorldEaters:
            {
                // Butcher's Nails Rampage: blood frenzy + 3-stage forward chain-cleave tornado.
                if (canDisplace)
                    StartDash(LegionId.WorldEaters, new Vector2(dir.X * 13f, dir.Y * 4f), 14);
                QueueBurst(LegionId.WorldEaters, aim, damage, rank, 3, 7);
                break;
            }

            case LegionId.DeathGuard:
            {
                // Plague Miasma Trench: 3 (4 at Rank III) expanding toxic censer clouds along ground ahead.
                int clouds = rank >= 3 ? 4 : 3;
                float step = (aim.X >= origin.X ? 1f : -1f) * 84f;
                for (int i = 0; i < clouds; i++)
                {
                    Vector2 pos = new(origin.X + step * (i + 0.6f), origin.Y);
                    if (Crusade.Ground(pos, out Vector2 floor, 32, 40, 10, 22))
                        pos = floor - new Vector2(0f, 18f);
                    FieldOrders.SpawnDoctrineProjectile(Player, pos, Vector2.Zero, zoneType,
                        damage, profile.Knockback, (int)LegionId.DeathGuard, rank + i * 10, 0f);
                }
                break;
            }

            case LegionId.ThousandSons:
            {
                // Kinesis Phantom Blades: 6 (8 at Rank III) floating psychic khopesh blades in star ring -> homing curve!
                int blades = rank >= 3 ? 8 : 6;
                for (int i = 0; i < blades; i++)
                {
                    float angle = MathHelper.TwoPi * i / blades;
                    Vector2 ringPos = origin + angle.ToRotationVector2() * 44f;
                    FieldOrders.SpawnDoctrineProjectile(Player, ringPos, dir * 14f, bladeType,
                        damage, profile.Knockback, (int)LegionId.ThousandSons, rank + i * 10, angle);
                }
                break;
            }

            case LegionId.SonsOfHorus:
            {
                // Speartip Decapitation: unstoppable sea-green & gold speartip wedge + forward combat vault.
                if (canDisplace)
                {
                    StartDash(LegionId.SonsOfHorus, dir * 15.5f, 12);
                    Player.SetImmuneTimeForAllTypes(22);
                }
                FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 18f, dir * 21f, lanceType,
                    (int)(damage * 1.35f), profile.Knockback, (int)LegionId.SonsOfHorus, rank, 0f);
                break;
            }

            case LegionId.WordBearers:
            {
                // Dark Litany Rite: burning Chaos-Star ritual circle at cursor pulsing dark warp flames.
                Vector2 ritePos = aim;
                if (Crusade.Ground(aim, out Vector2 floor, 32, 48, 8, 20))
                    ritePos = floor - new Vector2(0f, 8f);
                FieldOrders.SpawnDoctrineProjectile(Player, ritePos, Vector2.Zero, zoneType,
                    damage, profile.Knockback, (int)LegionId.WordBearers, rank, 0f);
                break;
            }

            case LegionId.AlphaLegion:
            {
                // Hydra Mirror Gambit: elusive sidestep + 2 (3 at Rank III) holographic sniper decoys!
                if (canDisplace)
                {
                    Vector2 evadeDir = new(-dir.X, -0.35f);
                    StartDash(LegionId.AlphaLegion, evadeDir.SafeNormalize(-Vector2.UnitX) * 12f, 10);
                    Player.SetImmuneTimeForAllTypes(22);
                }

                int decoys = rank >= 3 ? 3 : 2;
                for (int i = 0; i < decoys; i++)
                {
                    Vector2 decoyPos = origin + new Vector2((i - (decoys - 1) * 0.5f) * 62f, -4f);
                    FieldOrders.SpawnDoctrineProjectile(Player, decoyPos, Vector2.Zero, zoneType,
                        damage, profile.Knockback, (int)LegionId.AlphaLegion, rank + i * 10, dir.ToRotation());
                }
                break;
            }

            case LegionId.BlackTemplars:
            {
                // Crusader's Vow: banner zeal + immediate consecrated broadsword sweep + 3 (4 at Rank III) bonus swing waves.
                ZealCharges = rank >= 3 ? 4 : 3;
                _zealCooldown = 16;
                if (canDisplace)
                    StartDash(LegionId.BlackTemplars, new Vector2(dir.X * 11f, dir.Y * 2f), 9);
                FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 28f, dir * 14f, shockType,
                    (int)(damage * 1.2f), profile.Knockback, (int)LegionId.BlackTemplars, rank, dir.ToRotation());
                break;
            }

            case LegionId.GreyKnights:
            {
                // Purifying Aegis Nova: cleanse debuffs + double sanctic nova + radial Nemesis force lances.
                CleanseDebuffs();
                FieldOrders.SpawnDoctrineProjectile(Player, origin, Vector2.Zero, shockType,
                    (int)(damage * 1.25f), profile.Knockback, (int)LegionId.GreyKnights, rank, 0f);
                int lances = rank >= 3 ? 6 : 4;
                for (int i = 0; i < lances; i++)
                {
                    float angle = MathHelper.TwoPi * i / lances + MathHelper.PiOver4;
                    Vector2 lDir = angle.ToRotationVector2();
                    FieldOrders.SpawnDoctrineProjectile(Player, origin + lDir * 16f, lDir * 19f, lanceType,
                        (int)(damage * 0.85f), 5f, (int)LegionId.GreyKnights, rank, 0f);
                }
                break;
            }

            case LegionId.Deathwatch:
            {
                // Special Issue Kill-Team: 4 (5 at Rank III) rapid adaptive munition rounds.
                QueueBurst(LegionId.Deathwatch, aim, damage, rank, rank >= 3 ? 5 : 4, 4);
                break;
            }

            case LegionId.BlackLegion:
            {
                // Despoiler Rift Cleave: diagonal warp rift + 5 (7 at Rank III) converging obsidian talon blades + singularity!
                FieldOrders.SpawnDoctrineProjectile(Player, aim, Vector2.Zero, zoneType,
                    (int)(damage * 1.2f), profile.Knockback, (int)LegionId.BlackLegion, rank, dir.ToRotation());
                int talons = rank >= 3 ? 7 : 5;
                for (int i = 0; i < talons; i++)
                {
                    float angle = MathHelper.TwoPi * i / talons;
                    Vector2 spawnPos = aim + angle.ToRotationVector2() * 145f;
                    Vector2 vel = (aim - spawnPos).SafeNormalize(Vector2.UnitX) * 15f;
                    FieldOrders.SpawnDoctrineProjectile(Player, spawnPos, vel, bladeType,
                        (int)(damage * 0.78f), 4f, (int)LegionId.BlackLegion, rank + i * 10, angle);
                }
                break;
            }

            case LegionId.BloodRavens:
            {
                // Librarius Forewarning: psychic scry wave applying PrescienceMark + 3 (4 at Rank III) precision relic beams!
                FieldOrders.SpawnDoctrineProjectile(Player, origin, Vector2.Zero, shockType,
                    (int)(damage * 0.7f), 3f, (int)LegionId.BloodRavens, rank, 0f);

                var targets = CollectHighestHpValidTargets(origin, 720f, rank >= 3 ? 4 : 3);
                if (targets.Count == 0)
                {
                    FieldOrders.SpawnDoctrineProjectile(Player, aim - new Vector2(0f, 360f), Vector2.UnitY * 24f, lanceType,
                        (int)(damage * 1.15f), profile.Knockback, (int)LegionId.BloodRavens, rank, 420f);
                }
                else
                {
                    foreach (NPC npc in targets)
                    {
                        if (npc.GetGlobalNPC<DoctrineCombatNpc>().ApplyPrescience(360) && Main.netMode == NetmodeID.Server)
                            FieldOrders.BroadcastNpcMarks(npc);
                        FieldOrders.SpawnDoctrineProjectile(Player, npc.Center - new Vector2(0f, 340f), Vector2.UnitY * 24f, lanceType,
                            (int)(damage * 1.15f), profile.Knockback, (int)LegionId.BloodRavens, rank, 400f);
                    }
                }
                break;
            }

            case LegionId.Carcharodons:
            {
                // Void Shark Ambush: silent submerge shimmer + rapid lunge + crushing serrated execution jaws!
                Vector2 biteCenter = origin;
                if (canDisplace)
                {
                    Vector2 ambushDest = FindSafeBlinkPoint(origin, dir, Math.Min(280f, origin.Distance(aim)));
                    resolvedDest = ambushDest;
                    FinishBlink(ambushDest, dir * 9f, 28);
                    biteCenter = ambushDest;
                }
                FieldOrders.SpawnDoctrineProjectile(Player, biteCenter + dir * 28f, Vector2.Zero, shockType,
                    (int)(damage * 1.35f), profile.Knockback, (int)LegionId.Carcharodons, rank, dir.ToRotation());
                break;
            }
        }
    }

    private void StartDash(LegionId id, Vector2 vel, int ticks)
    {
        DashLegion = id;
        _dashVelocity = vel;
        DashTicks = ticks;
        Player.fallStart = (int)(Player.position.Y / 16f);
    }

    private void QueueBurst(LegionId id, Vector2 aim, int damage, int rank, int count, int interval)
    {
        _burstLegion = id;
        _burstAim = aim;
        _burstOrigin = Player.Center;
        _burstDamage = damage;
        _burstRank = rank;
        _burstRemaining = count;
        _burstInterval = Math.Max(1, interval);
        _burstTimer = 1;
        _burstStep = 0;
    }

    private void CleanseDebuffs()
    {
        int[] clears =
        [
            BuffID.OnFire, BuffID.OnFire3, BuffID.Poisoned, BuffID.Venom,
            BuffID.Bleeding, BuffID.CursedInferno, BuffID.ShadowFlame, BuffID.Confused
        ];
        foreach (int buff in clears)
            Player.ClearBuff(buff);
    }

    // Both the authority and owning client must stop at the same ledge. A safe
    // teleport alone is insufficient: the exit impulse can carry the player
    // several more tiles, especially during a Night Lords leap.
    private void FinishBlink(Vector2 destination, Vector2 exitVelocity, int immunityTicks)
    {
        bool blocked = Vector2.DistanceSquared(Player.Center, destination) < 1f;
        float speed = MathF.Abs(exitVelocity.X);
        if (!blocked && speed > 0.01f && HasSafeFloorWithin(destination, 8))
        {
            // Estimate the no-input slide until the player can stop. Do not count
            // on ground friction during the upward part of an ambush.
            float braking = MathF.Max(0.05f, Player.runSlowdown);
            float airTime = 2f * MathF.Max(0f, -exitVelocity.Y) / MathF.Max(0.1f, Player.gravity);
            float coast = speed * (1f + airTime + speed / (2f * braking));
            int probes = Math.Clamp((int)MathF.Ceiling(coast / 8f), 1, 48);
            int direction = Math.Sign(exitVelocity.X);
            for (int i = 1; i <= probes; i++)
            {
                Vector2 next = destination + new Vector2(direction * i * 8f, 0f);
                if (!IsBlinkBoxSafe(next) || !HasSafeFloorWithin(next, 8))
                {
                    blocked = true;
                    break;
                }
            }
        }

        Player.Teleport(destination - Player.Size * 0.5f, TeleportationStyleID.DebugTeleport);
        Player.velocity = blocked ? Vector2.Zero : exitVelocity;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.SetImmuneTimeForAllTypes(immunityTicks);
    }

    private bool IsBlinkBoxSafe(Vector2 center)
    {
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y))
            return false;
        Vector2 topLeft = center - Player.Size * 0.5f;
        if (!WorldGen.InWorld((int)(topLeft.X / 16f), (int)(topLeft.Y / 16f), 12)
            || !WorldGen.InWorld((int)((topLeft.X + Player.width) / 16f), (int)((topLeft.Y + Player.height) / 16f), 12))
            return false;
        if (Collision.SolidCollision(topLeft, Player.width, Player.height))
            return false;
        if (!Player.lavaImmune && Collision.LavaCollision(topLeft, Player.width, Player.height))
            return false;
        return true;
    }

    private bool HasSafeFloorWithin(Vector2 center, int maxDropTiles)
    {
        float leftX = center.X - Player.width * 0.5f + 1f;
        float rightX = center.X + Player.width * 0.5f - 1f;
        int leftTile = (int)MathF.Floor(leftX / 16f);
        int rightTile = (int)MathF.Floor(rightX / 16f);
        int footTileY = (int)MathF.Floor((center.Y + Player.height * 0.5f + 1f) / 16f);

        for (int dy = 0; dy <= maxDropTiles; dy++)
        {
            int ty = footTileY + dy;
            bool foundSupport = false;
            for (int tx = leftTile; tx <= rightTile; tx++)
            {
                if (!WorldGen.InWorld(tx, ty, 4))
                    return false;
                Tile tile = Framing.GetTileSafely(tx, ty);
                if (!Player.lavaImmune && tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Lava)
                    return false;
                if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                    foundSupport = true;
            }
            if (foundSupport)
                return true;
        }
        return false;
    }

    private Vector2 FindSafeBlinkPoint(Vector2 start, Vector2 dir, float maxDist)
    {
        if (maxDist < 8f || !float.IsFinite(maxDist) || !float.IsFinite(dir.X) || !float.IsFinite(dir.Y))
            return start;

        bool startGrounded = HasSafeFloorWithin(start, 1);
        // When grounded and blinking horizontally/downward, prevent blinking off cliffs or into lava pits.
        bool enforceCliffGuard = startGrounded && dir.Y >= -0.2f;
        // When aiming below chest at a grounded target, skim smoothly along terrain without clipping walls.
        bool allowGroundSkim = dir.Y > 0.001f && MathF.Abs(dir.X) >= 0.15f;

        Vector2 current = start;
        Vector2 best = start;
        const float stepSize = 12f;
        int steps = Math.Max(1, (int)MathF.Ceiling(maxDist / stepSize));
        float traveled = 0f;

        for (int i = 1; i <= steps; i++)
        {
            float stepLen = Math.Min(stepSize, maxDist - traveled);
            if (stepLen <= 0.5f)
                break;
            traveled += stepLen;

            Vector2 stepDelta = dir * stepLen;
            Vector2 candidate = current + stepDelta;
            bool moved = false;

            if (IsBlinkBoxSafe(candidate))
            {
                moved = true;
            }
            else if (allowGroundSkim)
            {
                Vector2 slide = new(current.X + stepDelta.X, current.Y);
                if (IsBlinkBoxSafe(slide))
                {
                    candidate = slide;
                    moved = true;
                }
                else
                {
                    // Allow climbing a single 1-tile terrain curb only with clear headroom and floor support.
                    Vector2 headroom = new(current.X, current.Y - 16f);
                    Vector2 stepUp = new(slide.X, current.Y - 16f);
                    if (IsBlinkBoxSafe(headroom) && IsBlinkBoxSafe(stepUp) && HasSafeFloorWithin(stepUp, 1))
                    {
                        candidate = stepUp;
                        moved = true;
                    }
                }
            }
            else if (startGrounded && MathF.Abs(dir.Y) <= 0.2f && MathF.Abs(dir.X) >= 0.5f)
            {
                Vector2 headroom = new(current.X, current.Y - 16f);
                Vector2 stepUp = new(current.X + stepDelta.X, current.Y - 16f);
                if (IsBlinkBoxSafe(headroom) && IsBlinkBoxSafe(stepUp) && HasSafeFloorWithin(stepUp, 1))
                {
                    candidate = stepUp;
                    moved = true;
                }
            }

            if (!moved)
                break;

            if (!Collision.CanHitLine(current, 4, 4, candidate, 4, 4))
                break;

            current = candidate;

            if (!enforceCliffGuard || HasSafeFloorWithin(candidate, 8))
                best = candidate;
        }
        return best;
    }

    private List<NPC> CollectHighestHpValidTargets(Vector2 origin, float range, int maxCount)
    {
        var list = new List<NPC>();
        float rangeSq = range * range;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (!DoctrineTargetFilter.CanAffectNpc(npc, Player)) continue;
            if (Vector2.DistanceSquared(origin, npc.Center) > rangeSq) continue;
            list.Add(npc);
        }
        list.Sort((a, b) => b.life.CompareTo(a.life));
        if (list.Count > maxCount)
            list.RemoveRange(maxCount, list.Count - maxCount);
        return list;
    }

    // --- Input handling ---

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        bool blocked = !Main.hasFocus || Main.drawingPlayerChat || Main.editSign || Main.editChest
            || Main.ingameOptionsWindow || PlayerInput.WritingText || Main.blockInput || Main.mapFullscreen;
        if (blocked)
        {
            _artKeyHeld = false;
            _codexKeyHeld = false;
            return;
        }

        // Direct-to-world safe key sampling (matches DebugPanel / WalkerPilot pattern).
        bool artDown = UI.KeyLabels.IsDown(DoctrineSystem.ArtKeyName, Keys.G);
        bool codexDown = UI.KeyLabels.IsDown(DoctrineSystem.CodexKeyName, Keys.K);

        bool artPressed = artDown && !_artKeyHeld;
        bool codexPressed = codexDown && !_codexKeyHeld;
        _artKeyHeld = artDown;
        _codexKeyHeld = codexDown;

        if (codexPressed && !Main.hideUI)
        {
            ModContent.GetInstance<DoctrineUISystem>()?.Toggle();
        }

        if (artPressed && !Player.mouseInterface)
        {
            var ui = ModContent.GetInstance<DoctrineUISystem>();
            if (ui == null || !ui.Open)
                RequestCastArt();
        }
    }

    // --- Equipment / Stance Buffs ---

    public override void PostUpdateEquips()
    {
        ActiveSuit = DoctrineTargetFilter.DetectEquippedSuit(Player);

        if (ActiveSuit == PowerSuit.None)
        {
            CancelActiveStanceForArmorLoss();
            return;
        }

        if (ActiveTicks <= 0 || Player.dead || Player.ghost)
            return;

        switch (ActiveArtLegion)
        {
            case LegionId.Ultramarines:
                Player.GetDamage(DamageClass.Generic) += 0.14f;
                Player.GetCritChance(DamageClass.Generic) += 10f;
                Player.moveSpeed += 0.12f;
                break;

            case LegionId.ImperialFists:
                Player.statDefense += 24;
                Player.endurance += 0.10f;
                Player.noKnockback = true;
                break;

            case LegionId.IronHands:
                Player.statDefense += 10;
                Player.endurance += 0.20f;
                Player.noKnockback = true;
                break;

            case LegionId.BlackTemplars:
                Player.GetDamage(DamageClass.Generic) += 0.22f;
                Player.moveSpeed += 0.15f;
                Player.noKnockback = true;
                Player.buffImmune[BuffID.Confused] = true;
                break;

            case LegionId.WhiteScars:
                Player.moveSpeed += 0.24f;
                Player.jumpSpeedBoost += 1.8f;
                break;

            case LegionId.SpaceWolves:
                Player.moveSpeed += 0.18f;
                Player.GetAttackSpeed(DamageClass.Generic) += 0.15f;
                break;

            case LegionId.BloodAngels:
                Player.GetAttackSpeed(DamageClass.Melee) += 0.18f;
                Player.GetDamage(DamageClass.Melee) += 0.14f;
                break;

            case LegionId.Salamanders:
                Player.statDefense += 12;
                Player.lavaImmune = true;
                Player.buffImmune[BuffID.OnFire] = true;
                Player.buffImmune[BuffID.OnFire3] = true;
                break;

            case LegionId.RavenGuard:
                Player.aggro -= 400;
                Player.moveSpeed += 0.16f;
                Player.GetCritChance(DamageClass.Generic) += 12f;
                break;

            case LegionId.EmperorsChildren:
                Player.GetAttackSpeed(DamageClass.Generic) += 0.16f;
                Player.moveSpeed += 0.15f;
                break;

            case LegionId.WorldEaters:
            {
                float missingRatio = 1f - MathHelper.Clamp(Player.statLife / (float)Math.Max(1, Player.statLifeMax2), 0f, 1f);
                Player.GetDamage(DamageClass.Generic) += 0.12f + 0.23f * missingRatio;
                Player.moveSpeed += 0.22f;
                break;
            }

            case LegionId.DeathGuard:
                Player.endurance += 0.18f;
                Player.lifeRegen += 6;
                break;

            case LegionId.SonsOfHorus:
                Player.GetDamage(DamageClass.Generic) += 0.15f;
                Player.statDefense += 10;
                break;

            case LegionId.GreyKnights:
                Player.endurance += 0.15f;
                Player.statDefense += 12;
                break;
        }
    }

    public override void PostUpdate()
    {
        int prevItemAnim = _prevItemAnimation;
        _prevItemAnimation = Player.itemAnimation;

        ActiveSuit = DoctrineTargetFilter.DetectEquippedSuit(Player);
        if (ActiveSuit == PowerSuit.None)
            CancelActiveStanceForArmorLoss();

        if (CooldownTicks > 0) CooldownTicks--;
        if (_debugUnlockAll && _preTrialCooldown > 0) _preTrialCooldown--;
        if (CastAnimTicks > 0) CastAnimTicks--;
        if (_zealCooldown > 0) _zealCooldown--;
        if (_castWindowTicks > 0) _castWindowTicks--;
        if (_litanyDetonationWindowTicks > 0) _litanyDetonationWindowTicks--;
        if (_selectRateLimitTicks > 0) _selectRateLimitTicks--;

        if (ActiveTicks > 0)
        {
            ActiveTicks--;
            if (ActiveTicks == 0)
                ZealCharges = 0;
        }

        // Periodically unlock newly earned legions as world milestones/defences complete.
        if (++_progressPollTimer >= 90)
        {
            _progressPollTimer = 0;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                RefreshWorldUnlocks(announce: true);
        }

        // Server fallback timeout for MP Blood Angels Sanguinary Descent
        if (_mpDivePending && Main.netMode == NetmodeID.Server)
        {
            if (Player.dead || Player.ghost || ActiveSuit == PowerSuit.None || !CanPerformDisplacement())
            {
                _mpDivePending = false;
                _mpDiveTimeout = 0;
            }
            else if (--_mpDiveTimeout <= 0)
            {
                ServerHandleDiveImpact(Player.Bottom - new Vector2(0f, 10f));
            }
        }

        bool aliveArmored = !Player.dead && !Player.ghost && ActiveSuit != PowerSuit.None;

        // Handle active dashes (cancel immediately if mounted/grappled/CCed/inverted-gravity/unarmored)
        if (DashTicks > 0 && aliveArmored)
        {
            if (!CanPerformDisplacement())
            {
                DashTicks = 0;
            }
            else
            {
                DashTicks--;
                Player.velocity = _dashVelocity;
                Player.fallStart = (int)(Player.position.Y / 16f);
                if (!Main.dedServ && DashTicks % 2 == 0)
                {
                    var p = LegionCatalog.Get(DashLegion);
                    BattleEffects.Sparks(Player.Center, DustID.TintableDustLighted, 2, 2.2f, 1f, -_dashVelocity * 0.25f);
                    Lighting.AddLight(Player.Center, p.Accent.ToVector3() * 0.55f);
                }
            }
        }

        // Handle Blood Angels two-stage Sanguinary Descent (SP & owning MP client)
        if (DivePhase > 0 && aliveArmored)
        {
            if (!CanPerformDisplacement())
                DivePhase = 0;
            else
                UpdateSanguinaryDescent();
        }

        // Handle staggered multi-shot / multi-wave bursts (authoritative peer only)
        if (_burstRemaining > 0 && Main.netMode != NetmodeID.MultiplayerClient && aliveArmored)
            UpdateBurstQueue();

        // Handle Iron Hands orbiting servo-turrets
        if (ActiveTicks > 0 && ActiveArtLegion == LegionId.IronHands && Main.netMode != NetmodeID.MultiplayerClient && aliveArmored)
            UpdateIronHandsTurrets();

        // Handle Black Templars Crusader's Vow bonus holy cleave on attacks (including held-projectile melee weapons)
        if (ActiveTicks > 0 && ActiveArtLegion == LegionId.BlackTemplars && ZealCharges > 0 && _zealCooldown <= 0
            && aliveArmored && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Item heldItem = Player.HeldItem;
            if (heldItem != null && !heldItem.IsAir && heldItem.damage > 0)
            {
                bool heldTriggered = TryFindActiveHeldWeaponProjectile(out Projectile activeHeld, out bool hasPendingHeld);
                bool animTriggered = !hasPendingHeld && Player.itemAnimation > 0
                    && (prevItemAnim == 0
                        || Player.itemAnimation > prevItemAnim
                        || Player.itemAnimation >= Math.Max(1, Player.itemAnimationMax - 1));

                if (heldTriggered || animTriggered)
                {
                    ZealCharges--;
                    _zealCooldown = 24;
                    int rank = GetRank(LegionId.BlackTemplars);
                    int dmg = DoctrineTargetFilter.ComputeScaledDamage(Player, LegionCatalog.Get(LegionId.BlackTemplars), rank, ActiveSuit);
                    Vector2 dir = ResolveZealDirection(activeHeld);
                    FieldOrders.SpawnDoctrineProjectile(Player, Player.Center + dir * 24f, dir * 15f,
                        ModContent.ProjectileType<DoctrineShockwaveProj>(), (int)(dmg * 0.72f), 5.5f,
                        (int)LegionId.BlackTemplars, rank + 10, dir.ToRotation());
                }
            }
        }
    }

    private bool TryFindActiveHeldWeaponProjectile(out Projectile activeHeld, out bool hasPendingHeld)
    {
        activeHeld = null;
        hasPendingHeld = false;
        Item item = Player.HeldItem;
        if (item == null || item.IsAir || item.damage <= 0)
            return false;

        int itemShoot = item.shoot;
        if (Player.heldProj >= 0 && Player.heldProj < Main.maxProjectiles)
        {
            Projectile hp = Main.projectile[Player.heldProj];
            if (IsHeldWeaponProjectile(hp, itemShoot))
            {
                if (hp.ModProjectile?.CanDamage() == false)
                {
                    hasPendingHeld = true;
                    return false;
                }
                activeHeld = hp;
                return true;
            }
        }

        bool isHeldMeleeWeapon = (item.noMelee && item.noUseGraphic && itemShoot > ProjectileID.None)
            || item.type == ModContent.ItemType<Content.Items.Weapons.Chainsword>()
            || item.type == ModContent.ItemType<Content.Items.Weapons.Eviscerator>()
            || item.type == ModContent.ItemType<Content.Items.Weapons.ThunderHammer>();
        if (!isHeldMeleeWeapon)
            return false;

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Player.whoAmI || !IsHeldWeaponProjectile(p, itemShoot))
                continue;
            if (p.ModProjectile?.CanDamage() == false)
            {
                hasPendingHeld = true;
                continue;
            }
            activeHeld = p;
            return true;
        }
        return false;
    }

    private bool IsHeldWeaponProjectile(Projectile p, int itemShoot)
    {
        if (p == null || !p.active || p.owner != Player.whoAmI || !p.friendly || p.hostile || p.damage <= 0)
            return false;
        if (p.minion || p.sentry || FieldOrders.IsAllowedDoctrineProjectile(p.type))
            return false;

        if (p.whoAmI == Player.heldProj)
            return true;

        if (p.ModProjectile is Content.Projectiles.HeldChain
            || p.type == ModContent.ProjectileType<Content.Projectiles.ChainswordSlash>()
            || p.type == ModContent.ProjectileType<Content.Projectiles.ThunderHammerSwing>())
        {
            return true;
        }

        if (itemShoot > ProjectileID.None && p.type == itemShoot
            && (p.ownerHitCheck || p.aiStyle is ProjAIStyleID.Spear or ProjAIStyleID.ShortSword or ProjAIStyleID.Drill)
            && Vector2.DistanceSquared(p.Center, Player.MountedCenter) <= 180f * 180f)
        {
            return true;
        }

        return false;
    }

    private Vector2 ResolveZealDirection(Projectile activeHeld)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);

        // On Dedicated Server, never read Main.MouseWorld (always 0,0).
        // Prefer synced aim velocity on active held weapon projectiles (Chainsword/Eviscerator/ThunderHammer/etc.).
        if (activeHeld != null && float.IsFinite(activeHeld.velocity.X) && float.IsFinite(activeHeld.velocity.Y)
            && activeHeld.velocity.LengthSquared() > 0.0001f)
        {
            return activeHeld.velocity.SafeNormalize(Vector2.UnitX * Player.direction);
        }

        // Use synced itemRotation for directional visible Shoot weapons; for melee swings aim toward
        // the nearest valid target in the facing hemisphere or straight along Player.direction.
        if (Player.HeldItem != null && Player.HeldItem.useStyle == ItemUseStyleID.Shoot && !Player.HeldItem.noUseGraphic
            && float.IsFinite(Player.itemRotation) && Math.Abs(Player.itemRotation) > 0.001f)
        {
            return (Player.itemRotation.ToRotationVector2() * Player.direction)
                .SafeNormalize(Vector2.UnitX * Player.direction);
        }

        Vector2 facing = Vector2.UnitX * Player.direction;
        int bestNpc = -1;
        float bestDistSq = 360f * 360f;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (!DoctrineTargetFilter.CanAffectNpc(npc, Player)) continue;
            Vector2 delta = npc.Center - Player.Center;
            float distSq = delta.LengthSquared();
            if (distSq >= bestDistSq || distSq < 1f) continue;
            if (Vector2.Dot(Vector2.Normalize(delta), facing) < 0.25f) continue;
            if (!Collision.CanHitLine(Player.Center, 2, 2, npc.position, npc.width, npc.height)) continue;
            bestDistSq = distSq;
            bestNpc = npc.whoAmI;
        }
        if (bestNpc >= 0)
            return (Main.npc[bestNpc].Center - Player.Center).SafeNormalize(facing);
        return facing;
    }

    private void UpdateSanguinaryDescent()
    {
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (DivePhase == 1)
        {
            if (--_diveTimer <= 0)
            {
                DivePhase = 2;
                _diveTimer = 28;
                _divePhaseTicks = 0;
                Vector2 diveDir = (_diveTarget - Player.Center).SafeNormalize(new Vector2(Player.direction * 0.5f, 1f));
                if (diveDir.Y < 0.35f) diveDir = new Vector2(diveDir.X, 0.75f).SafeNormalize(Vector2.UnitY);
                Player.velocity = diveDir * 22f;
                if (!Main.dedServ)
                    BattleEffects.Play("Rush", Player.Center, 0.75f, 0.1f);
            }
        }
        else if (DivePhase == 2)
        {
            _diveTimer--;
            _divePhaseTicks++;
            bool touchedGround = _divePhaseTicks >= 4 && (Math.Abs(Player.velocity.Y) < 0.05f
                || Collision.SolidCollision(Player.position + new Vector2(0f, 8f), Player.width, Player.height));
            bool nearTarget = _divePhaseTicks >= 3 && Vector2.DistanceSquared(Player.Center, _diveTarget) < 52f * 52f;
            if (touchedGround || nearTarget || _diveTimer <= 0)
            {
                DivePhase = 0;
                Player.velocity *= 0.25f;
                Vector2 impactPos = Player.Bottom - new Vector2(0f, 10f);
                if (Main.netMode == NetmodeID.SinglePlayer)
                {
                    FieldOrders.SpawnDoctrineProjectile(Player, impactPos, Vector2.Zero,
                        ModContent.ProjectileType<DoctrineShockwaveProj>(), _diveDamage, 8f,
                        (int)LegionId.BloodAngels, _diveRank, 0f);
                }
                else if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
                {
                    FieldOrders.SendDiveImpact(impactPos);
                }
            }
        }
    }

    private void UpdateBurstQueue()
    {
        if (--_burstTimer > 0) return;
        _burstTimer = _burstInterval;
        _burstRemaining--;
        int step = _burstStep++;

        Vector2 origin = Player.Center;
        Vector2 dir = (_burstAim - origin).SafeNormalize(Vector2.UnitX * Player.direction);
        int lanceType = ModContent.ProjectileType<DoctrineLanceProj>();
        int shockType = ModContent.ProjectileType<DoctrineShockwaveProj>();

        switch (_burstLegion)
        {
            case LegionId.WhiteScars:
            {
                // When dashing, lightning strikes trail the player; when mounted/stationary, sweep forward along aim.
                float advanceX = DashTicks > 0
                    ? origin.X
                    : _burstOrigin.X + (_burstAim.X >= _burstOrigin.X ? 1f : -1f) * (72f * (step + 1));
                Vector2 skyTop = new(advanceX, origin.Y - 260f);
                FieldOrders.SpawnDoctrineProjectile(Player, skyTop, Vector2.UnitY * 26f, lanceType,
                    _burstDamage, 4.5f, (int)LegionId.WhiteScars, _burstRank, 320f);
                break;
            }
            case LegionId.EmperorsChildren:
            {
                FieldOrders.SpawnDoctrineProjectile(Player, origin + dir * 22f, dir * (13f + step * 2.5f), lanceType,
                    (int)(_burstDamage * (0.9f + step * 0.18f)), 5f, (int)LegionId.EmperorsChildren, _burstRank + step * 10, 0f);
                break;
            }
            case LegionId.Deathwatch:
            {
                int ammo = step % 4; // 0=Hellfire, 1=Kraken, 2=Dragonfire, 3=Vengeance
                Vector2 spreadDir = dir.RotatedBy((step - 1.5f) * 0.035f);
                FieldOrders.SpawnDoctrineProjectile(Player, origin + spreadDir * 18f, spreadDir * (ammo == 1 ? 24f : 18f),
                    lanceType, (int)(_burstDamage * (ammo == 3 ? 1.2f : 0.95f)), 4.5f,
                    (int)LegionId.Deathwatch, _burstRank + ammo * 10, 0f);
                break;
            }
            case LegionId.WorldEaters:
            {
                Vector2 slashPos = origin + dir * (26f + step * 24f);
                FieldOrders.SpawnDoctrineProjectile(Player, slashPos, dir * 4f, shockType,
                    (int)(_burstDamage * (0.85f + step * 0.15f)), 6.5f,
                    (int)LegionId.WorldEaters, _burstRank + step * 10, dir.ToRotation());
                break;
            }
        }
    }

    private void UpdateIronHandsTurrets()
    {
        if (--_turretTimer > 0) return;
        int rank = GetRank(LegionId.IronHands);
        _turretTimer = rank >= 3 ? 18 : 22;

        int targetId = DoctrineTargetFilter.FindNearestValidNpc(Player.Center, 580f, Player, true);
        if (targetId < 0) return;

        NPC target = Main.npc[targetId];
        int dmg = DoctrineTargetFilter.ComputeScaledDamage(Player, LegionCatalog.Get(LegionId.IronHands), rank, ActiveSuit);
        int lanceType = ModContent.ProjectileType<DoctrineLanceProj>();

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 turretPos = Player.Center + new Vector2(side * 34f, -24f);
            Vector2 dir = (target.Center - turretPos).SafeNormalize(Vector2.UnitX * side);
            FieldOrders.SpawnDoctrineProjectile(Player, turretPos, dir * 21f, lanceType,
                (int)(dmg * 0.65f), 2.5f, (int)LegionId.IronHands, rank, 0f);
        }
    }
}
