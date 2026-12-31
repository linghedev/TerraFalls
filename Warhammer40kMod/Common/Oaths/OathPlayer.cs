using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Doctrines;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Oaths;

public sealed class OathPlayer : ModPlayer
{
    private const int SaveVersion = 1;
    private const int ServerProjBufferSize = 32;

    internal struct ServerProjRecord
    {
        public short Identity;
        public int Type;
        public int SubKind;
        public byte DamageKind; // 0=Generic, 1=Melee, 2=Ranged, 3=Magic
        public LegionId DoctrineLegion;
        public bool IsTestShot;
        public Vector2 Center;
        public uint StampTick;
    }

    // Persistent character honor & oath progress (1.1.0 safe defaults: 0 / empty).
    internal uint HonoredMask { get; private set; }
    private readonly int[] _progress = new int[OathCatalog.Count];

    // MP sync & server lifecycle
    private bool _restoredOnServer;
    private bool _clientSyncedFromServer;
    private int _clientRestoreRetryTicks;

    // Server-side hit report validation & rate limiting
    private readonly ServerProjRecord[] _serverProjs = new ServerProjRecord[ServerProjBufferSize];
    private int _serverProjCursor;
    private int _hitReportWindowTicks;
    private int _hitReportWindowCount;

    // Client-side lightweight hit report throttle & zero-allocation pre-StrikeNPC hit resolver
    private short _lastReportedNpc = -1;
    private short _lastReportedProj = -2;
    private uint _lastReportTick;
    private NPC _pendingTarget;
    private Item _pendingItem;
    private Projectile _pendingProj;
    private readonly NPC.HitModifiers.HitInfoModifier _onHitInfoResolved;

    public OathPlayer()
    {
        _onHitInfoResolved = HandleResolvedHitInfo;
    }

    // Switching clarity & transient per-legion passive state (cleared immediately on switch/armor loss/death)
    private LegionId _lastObservedLegion = LegionId.Ultramarines;
    private bool _hasObservedLegion;
    private int _switchNoticeGrace;
    private int _cdShaveCounter;
    private int _killHealCooldown;
    private int _bloodRegenTicks;
    private int _wordSurgeTicks;

    // Authoritative damage watch for Emperor's Children unscathed streak (init grace covers server join where OnEnterWorld does not run)
    private int _lastObservedLife;
    private int _lastObservedLifeMax;
    private int _lifeWatchGrace = 45;

    // SinglePlayer debug-assist detection (cooldown reset / O-panel heal)
    private int _debugAssistBlockTicks;

    internal bool IsDebugAssistBlocked => Main.netMode == NetmodeID.SinglePlayer && _debugAssistBlockTicks > 0;

    internal int AssistSeconds => (_debugAssistBlockTicks + 59) / 60;

    // Only explicit debug actions pause progress. A potion, legitimate UFO
    // mount or naturally spent cooldown must never be inferred as a cheat.
    internal void RecordDebugAssist(int ticks)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Player.whoAmI != Main.myPlayer || ticks <= 0) return;
        _debugAssistBlockTicks = Math.Max(_debugAssistBlockTicks, ticks);
        ServerBreakUnscathedStreak(silent: true);
    }

    // --- Required Public UI API for K Panel Integration ---

    public int CompletedCount => System.Numerics.BitOperations.PopCount(HonoredMask & LegionCatalog.AllMask);

    public bool Honored(LegionId id)
        => OathCatalog.IsValid(id) && (HonoredMask & (1u << (int)id)) != 0;

    public string Objective(LegionId id)
    {
        if (!OathCatalog.IsValid(id))
            return string.Empty;
        OathDefinition def = OathCatalog.Get(id);
        int current = Honored(id) ? def.Target : Math.Clamp(_progress[(int)id], 0, def.Target);
        return OathText.ObjectiveText(id, current, def.Target);
    }

    public string Reward(LegionId id)
        => OathCatalog.IsValid(id) ? OathText.RewardText(id) : string.Empty;

    // --- Additional Read-Only Helpers ---

    public int Progress(LegionId id)
    {
        if (!OathCatalog.IsValid(id))
            return 0;
        OathDefinition def = OathCatalog.Get(id);
        return Honored(id) ? def.Target : Math.Clamp(_progress[(int)id], 0, def.Target);
    }

    public int Target(LegionId id)
        => OathCatalog.IsValid(id) ? OathCatalog.Get(id).Target : 0;

    public bool IsActiveBonus(LegionId id)
        => ActiveOathBonusLegion == id;

    /// <summary>
    /// Plasma heat gain multiplier for external callers (e.g. WarhammerPlayer.AddPlasmaHeat).
    /// Returns 0.80f when Dark Angels Oath trait is active, else 1f.
    /// </summary>
    public float PlasmaHeatGainMultiplier
        => IsActiveBonus(LegionId.DarkAngels) ? 0.80f : 1f;

    /// <summary>
    /// Plasma passive cooling multiplier when Dark Angels Oath trait is active (1.35f), else 1f.
    /// </summary>
    public float PlasmaCoolRateMultiplier
        => IsActiveBonus(LegionId.DarkAngels) ? 1.35f : 1f;

    /// <summary>
    /// Scale gains exactly once before the overheat check.
    /// </summary>
    public float ApplyPlasmaHeatModifier(float amount)
    {
        if (amount <= 0f)
            return amount;
        return amount * PlasmaHeatGainMultiplier;
    }

    // Only the single currently selected, permanently honored legion grants its passive while wearing Power Armor.
    internal LegionId? ActiveOathBonusLegion
    {
        get
        {
            if (Player == null || !Player.active || Player.dead || Player.ghost)
                return null;
            if (!OathValidator.HasActiveArmorForOath(Player))
                return null;

            var dp = Player.GetModPlayer<DoctrinePlayer>();
            LegionId selected = dp.SelectedLegion;
            if (dp.DebugUnlockAll && !dp.IsPermanentlyUnlocked(selected))
                return null;
            return Honored(selected) ? selected : null;
        }
    }

    internal int GetRawProgress(LegionId id)
        => OathCatalog.IsValid(id) ? _progress[(int)id] : 0;

    // --- Persistence (1.1.0 Backward Compatible) ---

    public override void SaveData(TagCompound tag)
    {
        tag["oathVersion"] = SaveVersion;
        tag["oathHonoredMask"] = (int)(HonoredMask & LegionCatalog.AllMask);
        int[] copy = new int[OathCatalog.Count];
        for (int i = 0; i < OathCatalog.Count; i++)
        {
            OathDefinition def = OathCatalog.All[i];
            copy[i] = Honored((LegionId)i) ? def.Target : Math.Clamp(_progress[i], 0, def.Target);
        }
        tag["oathProgress"] = copy;
    }

    public override void LoadData(TagCompound tag)
    {
        HonoredMask = tag.ContainsKey("oathHonoredMask")
            ? (uint)tag.GetInt("oathHonoredMask") & LegionCatalog.AllMask
            : 0u;

        Array.Clear(_progress);
        if (tag.ContainsKey("oathProgress"))
        {
            int[] loaded = tag.GetIntArray("oathProgress");
            int len = Math.Min(loaded.Length, _progress.Length);
            for (int i = 0; i < len; i++)
                _progress[i] = Math.Clamp(loaded[i], 0, OathCatalog.All[i].Target);
        }

        for (int i = 0; i < OathCatalog.Count; i++)
        {
            if ((HonoredMask & (1u << i)) != 0)
                _progress[i] = OathCatalog.All[i].Target;
        }

        ResetTransientCombatState();
    }

    // --- Lifecycle & Sync ---

    public override void Initialize()
    {
        ResetTransientCombatState();
        _restoredOnServer = false;
        _clientSyncedFromServer = false;
        _clientRestoreRetryTicks = 0;
        _hasObservedLegion = false;
        _lifeWatchGrace = 45;
        _lastObservedLife = 0;
        _lastObservedLifeMax = 0;
        _debugAssistBlockTicks = 0;
    }

    public override void OnEnterWorld()
    {
        ResetTransientCombatState();
        _restoredOnServer = false;
        _clientSyncedFromServer = false;
        _clientRestoreRetryTicks = 0;
        _hasObservedLegion = false;
        _switchNoticeGrace = 45;
        _lifeWatchGrace = 45;
        _lastObservedLife = Player.statLife;
        _lastObservedLifeMax = Player.statLifeMax2;
        _debugAssistBlockTicks = 0;

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
        {
            FieldOrders.SendOathRestore(HonoredMask, _progress);
            _clientRestoreRetryTicks = 120;
        }
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode == NetmodeID.Server)
            OathSystem.SaveServerRecord(this);

        ResetTransientCombatState();
        _restoredOnServer = false;
        _clientSyncedFromServer = false;
        _lifeWatchGrace = 45;
        _lastObservedLife = 0;
        _lastObservedLifeMax = 0;
        _debugAssistBlockTicks = 0;
    }

    public override void UpdateDead()
    {
        ResetTransientCombatState();
        _lifeWatchGrace = 35;

        if (Main.netMode != NetmodeID.MultiplayerClient)
            ServerBreakUnscathedStreak(silent: true);
    }

    public override void OnRespawn()
    {
        ResetTransientCombatState();
        _lifeWatchGrace = 35;
        _lastObservedLife = Player.statLife;
        _lastObservedLifeMax = Player.statLifeMax2;

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer && !_clientSyncedFromServer)
            FieldOrders.SendOathRestore(HonoredMask, _progress);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.BroadcastOathPeerHonors(this, toWho);
    }

    private void ResetTransientCombatState()
    {
        _cdShaveCounter = 0;
        _killHealCooldown = 0;
        _bloodRegenTicks = 0;
        _wordSurgeTicks = 0;
        _lastReportedNpc = -1;
        _lastReportedProj = -2;
        _lastReportTick = 0;
        _pendingTarget = null;
        _pendingItem = null;
        _pendingProj = null;
    }

    private void ClearPerLegionTransientTimers()
    {
        _cdShaveCounter = 0;
        _killHealCooldown = 0;
        _bloodRegenTicks = 0;
        _wordSurgeTicks = 0;
    }

    // --- Authoritative Server / SP Progress Mutation ---

    internal void ServerHandleRestore(uint savedMask, ushort[] savedProgress)
    {
        if (_restoredOnServer)
            return;
        _restoredOnServer = true;

        uint cleanedMask = savedMask & LegionCatalog.AllMask;
        HonoredMask |= cleanedMask;

        if (savedProgress != null)
        {
            int len = Math.Min(savedProgress.Length, OathCatalog.Count);
            for (int i = 0; i < len; i++)
            {
                int target = OathCatalog.All[i].Target;
                if ((HonoredMask & (1u << i)) != 0)
                    _progress[i] = target;
                else
                    _progress[i] = Math.Clamp(Math.Max(_progress[i], (int)savedProgress[i]), 0, target - 1);
            }
        }

        if (OathSystem.TryGetServerRecord(Player.name, out var cached))
        {
            HonoredMask |= cached.HonoredMask & LegionCatalog.AllMask;
            for (int i = 0; i < OathCatalog.Count; i++)
            {
                int target = OathCatalog.All[i].Target;
                if ((HonoredMask & (1u << i)) != 0)
                {
                    _progress[i] = target;
                }
                else if (OathCatalog.All[i].ResetsOnHurt)
                {
                    // Preserve authoritative server streak during same-session reconnect.
                    _progress[i] = Math.Clamp(cached.Progress[i], 0, target - 1);
                }
                else
                {
                    _progress[i] = Math.Clamp(Math.Max(_progress[i], cached.Progress[i]), 0, target - 1);
                }
            }
        }

        for (int i = 0; i < OathCatalog.Count; i++)
        {
            if ((HonoredMask & (1u << i)) != 0)
                _progress[i] = OathCatalog.All[i].Target;
        }

        // Dedicated server does not run OnEnterWorld; anchor life watch to post-join sync
        // so reconnecting at <100 HP cannot falsely break Emperor's Children unscathed streak.
        _lifeWatchGrace = 45;
        _lastObservedLife = Player.statLife;
        _lastObservedLifeMax = Player.statLifeMax2;

        OathSystem.SaveServerRecord(this);
        FieldOrders.SendOathFullSync(this);
        FieldOrders.BroadcastOathPeerHonors(this);
    }

    internal void ServerAdvanceOath(LegionId id, int delta, bool allowDead = false, bool allowRealWalker = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || delta <= 0)
            return;
        if (!OathValidator.CanAdvanceOath(Player, id, allowDead, allowRealWalker))
            return;

        OathDefinition def = OathCatalog.Get(id);
        int idx = (int)id;
        int prev = _progress[idx];
        int next = Math.Min(def.Target, prev + delta);
        if (next == prev)
            return;

        _progress[idx] = next;
        bool completedNow = next >= def.Target;
        if (completedNow)
            HonoredMask |= 1u << idx;

        if (Main.netMode == NetmodeID.Server)
        {
            OathSystem.SaveServerRecord(this);
            if (completedNow)
            {
                FieldOrders.SendOathCompleted(this, id);
                FieldOrders.BroadcastOathPeerHonors(this);
            }
            else
            {
                FieldOrders.SendOathProgress(this, id, next);
            }
        }
        else if (completedNow && Player.whoAmI == Main.myPlayer)
        {
            PlayCompletionFeedback(id);
        }
    }

    internal void ServerBreakUnscathedStreak(bool silent = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        const int idx = (int)LegionId.EmperorsChildren;
        if (Honored(LegionId.EmperorsChildren))
            return;

        int prev = _progress[idx];
        if (prev <= 0)
            return;

        _progress[idx] = 0;
        bool notify = !silent && prev >= 3;

        if (Main.netMode == NetmodeID.Server)
        {
            OathSystem.SaveServerRecord(this);
            FieldOrders.SendOathStreakReset(this, notify);
        }
        else if (notify && Player.whoAmI == Main.myPlayer)
        {
            Main.NewText(OathText.Get("Msg.StreakReset"), new Color(240, 146, 178));
        }
    }

    internal void ServerGrantOathHeal(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0 || _killHealCooldown > 0)
            return;
        if (!Player.active || Player.dead || Player.ghost)
            return;

        int clamped = Math.Clamp(amount, 1, 10);
        _killHealCooldown = 120;

        if (Main.netMode == NetmodeID.Server)
            FieldOrders.SendOathHeal(Player, (byte)clamped);
        else if (Player.whoAmI == Main.myPlayer)
            Player.Heal(clamped);
    }

    internal void ServerTriggerKillBonus(byte bonusKind)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Player.active || Player.dead || Player.ghost)
            return;

        ApplyKillBonusLocal(bonusKind);
        if (Main.netMode == NetmodeID.Server)
            FieldOrders.SendOathBonusTrigger(Player, bonusKind);
    }

    internal void ApplyKillBonusLocal(byte bonusKind)
    {
        if (bonusKind == 1 && ActiveOathBonusLegion == LegionId.BloodAngels)
            _bloodRegenTicks = 180;
        else if (bonusKind == 2 && ActiveOathBonusLegion == LegionId.WordBearers)
            _wordSurgeTicks = 180;
    }

    // --- Server-Side Projectile Registry & Hit Report Validation ---

    internal void RecordServerProjectile(Projectile p)
    {
        if (Main.netMode != NetmodeID.Server || p == null || !p.friendly || p.hostile || p.trap || p.damage <= 0 || p.owner != Player.whoAmI)
            return;

        uint now = OathSystem.WorldTicks;
        int subKind = GetProjectileSubKind(p);
        LegionId docLegion = FieldOrders.IsAllowedDoctrineProjectile(p.type)
            ? DoctrineProjUtil.GetLegion(p)
            : (LegionId)255;
        byte dmgKind = ResolveProjectileDamageKind(p, docLegion, subKind);
        bool isTestShot = OathValidator.IsTrapOrTestProjectile(p);

        for (int i = 0; i < _serverProjs.Length; i++)
        {
            if (_serverProjs[i].Identity == p.identity && _serverProjs[i].Type == p.type)
            {
                _serverProjs[i].Center = p.Center;
                _serverProjs[i].StampTick = now;
                _serverProjs[i].SubKind = subKind;
                _serverProjs[i].DamageKind = dmgKind;
                _serverProjs[i].DoctrineLegion = docLegion;
                _serverProjs[i].IsTestShot = isTestShot;
                return;
            }
        }

        _serverProjs[_serverProjCursor] = new ServerProjRecord
        {
            Identity = (short)p.identity,
            Type = p.type,
            SubKind = subKind,
            DamageKind = dmgKind,
            DoctrineLegion = docLegion,
            IsTestShot = isTestShot,
            Center = p.Center,
            StampTick = now
        };
        _serverProjCursor = (_serverProjCursor + 1) % _serverProjs.Length;
    }

    internal void InvalidateServerProjectile(Projectile p)
    {
        if (Main.netMode != NetmodeID.Server || p == null)
            return;

        for (int i = 0; i < _serverProjs.Length; i++)
        {
            if (_serverProjs[i].Identity == (short)p.identity && _serverProjs[i].Type == p.type)
            {
                _serverProjs[i].Identity = -1;
                _serverProjs[i].Type = 0;
                _serverProjs[i].IsTestShot = true;
            }
        }
    }

    internal void ServerHandleHitReport(short npcIndex, short projIdentity, bool isCrit)
    {
        if (Main.netMode != NetmodeID.Server || !Player.active || Player.dead || Player.ghost)
            return;
        if (!OathValidator.HasActiveArmorForOath(Player))
            return;
        if ((uint)npcIndex >= Main.maxNPCs)
            return;

        // Per-player packet flood guard (max 24 hit reports per 10 ticks).
        if (_hitReportWindowTicks <= 0)
        {
            _hitReportWindowTicks = 10;
            _hitReportWindowCount = 0;
        }
        if (++_hitReportWindowCount > 24)
            return;

        NPC npc = Main.npc[npcIndex];
        if (!OathValidator.CanCountNpc(npc, allowDead: false))
            return;

        OathHitFlags flags = OathHitFlags.None;
        LegionId artLegion = (LegionId)255;

        if (projIdentity >= 0)
        {
            // Verify against live or recently observed server projectile owned by this player.
            bool found = false;
            int projType = 0;
            int projSubKind = -1;
            byte dmgKind = 0;
            bool isTestShot = false;
            Vector2 projCenter = Vector2.Zero;

            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Player.whoAmI || p.identity != projIdentity)
                    continue;
                // If the live projectile is hostile, non-friendly, a trap, or zero-damage, reject immediately
                // rather than falling back to an older cached snapshot.
                if (!p.friendly || p.hostile || p.trap || p.damage <= 0)
                    return;
                found = true;
                projType = p.type;
                projSubKind = GetProjectileSubKind(p);
                if (FieldOrders.IsAllowedDoctrineProjectile(p.type))
                    artLegion = DoctrineProjUtil.GetLegion(p);
                dmgKind = ResolveProjectileDamageKind(p, artLegion, projSubKind);
                isTestShot = OathValidator.IsTrapOrTestProjectile(p);
                projCenter = p.Center;
                break;
            }

            if (!found)
            {
                uint now = OathSystem.WorldTicks;
                for (int i = 0; i < _serverProjs.Length; i++)
                {
                    if (_serverProjs[i].Identity == projIdentity && _serverProjs[i].Type > 0
                        && now - _serverProjs[i].StampTick <= 24)
                    {
                        found = true;
                        projType = _serverProjs[i].Type;
                        projSubKind = _serverProjs[i].SubKind;
                        dmgKind = _serverProjs[i].DamageKind;
                        projCenter = _serverProjs[i].Center;
                        artLegion = _serverProjs[i].DoctrineLegion;
                        isTestShot = _serverProjs[i].IsTestShot;
                        break;
                    }
                }
            }

            if (!found || isTestShot)
                return;

            float maxDist = GetMaxHitValidationDistance(projType, projSubKind);
            Vector2 closest = npc.Hitbox.ClosestPointInRect(projCenter);
            if (Vector2.DistanceSquared(projCenter, closest) > maxDist * maxDist)
                return;

            flags |= BuildProjectileFlags(projType, dmgKind, artLegion, Player.GetModPlayer<DoctrinePlayer>().SelectedLegion, projSubKind);
        }
        else if (projIdentity == -1)
        {
            // Direct melee item swing validation (rejects noMelee projectile-only weapons so a client
            // cannot spoof PlasmaGun / Bolter / SealWeapon## via projIdentity == -1 without firing).
            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0 || held.noMelee)
                return;
            Vector2 closest = npc.Hitbox.ClosestPointInRect(Player.Center);
            if (Vector2.DistanceSquared(Player.Center, closest) > 280f * 280f)
                return;

            flags |= BuildItemFlags(held);
        }
        else
        {
            return;
        }

        if (isCrit || artLegion == LegionId.RavenGuard)
            flags |= OathHitFlags.Crit;

        flags |= BuildPlayerStateFlags(Player, npc.life, npc.lifeMax);

        float playerDist = Vector2.Distance(Player.Center, npc.Hitbox.ClosestPointInRect(Player.Center));
        npc.GetGlobalNPC<OathCombatNpc>().RecordValidatedHit(Player.whoAmI, flags, artLegion, playerDist);
    }

    // --- Client Sync Handlers ---

    internal void ClientReceiveFullSync(uint honoredMask, ushort[] progress)
    {
        HonoredMask = honoredMask & LegionCatalog.AllMask;
        if (progress != null)
        {
            int len = Math.Min(progress.Length, OathCatalog.Count);
            for (int i = 0; i < len; i++)
            {
                int target = OathCatalog.All[i].Target;
                _progress[i] = Honored((LegionId)i) ? target : Math.Clamp((int)progress[i], 0, target);
            }
        }
        _clientSyncedFromServer = true;
        _clientRestoreRetryTicks = 0;
    }

    internal void ClientReceiveProgress(LegionId id, int progress)
    {
        if (!OathCatalog.IsValid(id))
            return;
        OathDefinition def = OathCatalog.Get(id);
        if (!Honored(id))
            _progress[(int)id] = Math.Clamp(progress, 0, def.Target);
    }

    internal void ClientReceiveComplete(LegionId id)
    {
        if (!OathCatalog.IsValid(id))
            return;
        bool already = Honored(id);
        OathDefinition def = OathCatalog.Get(id);
        HonoredMask |= 1u << (int)id;
        _progress[(int)id] = def.Target;
        if (!already && Player.whoAmI == Main.myPlayer)
            PlayCompletionFeedback(id);
    }

    internal void ClientReceivePeerHonors(uint honoredMask)
    {
        HonoredMask = honoredMask & LegionCatalog.AllMask;
        for (int i = 0; i < OathCatalog.Count; i++)
        {
            if (Honored((LegionId)i))
                _progress[i] = OathCatalog.All[i].Target;
        }
    }

    internal void ClientReceiveHeal(byte amount)
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead || Player.ghost)
            return;
        int clamped = Math.Clamp((int)amount, 1, 10);
        Player.Heal(clamped);
    }

    internal void ClientReceiveStreakReset(bool notify)
    {
        if (!Honored(LegionId.EmperorsChildren))
            _progress[(int)LegionId.EmperorsChildren] = 0;
        if (notify && Player.whoAmI == Main.myPlayer)
            Main.NewText(OathText.Get("Msg.StreakReset"), new Color(240, 146, 178));
    }

    private void PlayCompletionFeedback(LegionId id)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        LegionProfile profile = LegionCatalog.Get(id);
        string legionName = DoctrineText.LegionName(id);
        Main.NewText(OathText.Get("Msg.Completed", legionName, OathText.RewardText(id)), Color.Gold);
        CombatText.NewText(Player.Hitbox, Color.Gold, OathText.Get("Msg.Popup", legionName), dramatic: true);
        BattleEffects.Play("Honours", Player.Center, 0.78f);
        BattleEffects.Burst(Player.Center, profile.Accent, BattleEffects.Reduced ? 10 : 20, 6f);
    }

    // --- Combat Observation Hooks (Pre-StrikeNPC so one-shot & crit kills always register before OnKill / SendStrikeNPC) ---

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Player.whoAmI == Main.myPlayer && target != null)
        {
            _pendingTarget = target;
            _pendingItem = item;
            _pendingProj = null;
            modifiers.ModifyHitInfo += _onHitInfoResolved;
        }
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Player.whoAmI == Main.myPlayer && target != null)
        {
            _pendingTarget = target;
            _pendingItem = null;
            _pendingProj = proj;
            modifiers.ModifyHitInfo += _onHitInfoResolved;
        }
    }

    private void HandleResolvedHitInfo(ref NPC.HitInfo info)
    {
        NPC target = _pendingTarget;
        Item item = _pendingItem;
        Projectile proj = _pendingProj;
        _pendingTarget = null;
        _pendingItem = null;
        _pendingProj = null;

        if (target == null || Player.whoAmI != Main.myPlayer)
            return;

        // Taint NPCs damaged during SinglePlayer god/trial/practice mode or by test-support ordnance
        // so toggling off right before the killing blow can never farm oath progress.
        if (proj != null)
        {
            bool isTestShot = proj.TryGetGlobalProjectile<ShotOrigin>(out var shotOrigin)
                && (shotOrigin.Test || shotOrigin.Trial != 0);
            if (isTestShot)
            {
                if (Main.netMode == NetmodeID.SinglePlayer)
                    target.GetGlobalNPC<OathCombatNpc>().TaintedByDebug = true;
                return;
            }
            if (OathValidator.IsTrapOrTestProjectile(proj)
                || !proj.friendly || proj.hostile || proj.owner != Player.whoAmI || proj.damage <= 0)
            {
                return;
            }
        }
        else if (item == null || item.IsAir || item.damage <= 0 || item.noMelee)
        {
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer && OathValidator.IsDebugOrTrialBlocked(Player))
        {
            target.GetGlobalNPC<OathCombatNpc>().TaintedByDebug = true;
            return;
        }

        if (!OathValidator.HasActiveArmorForOath(Player))
            return;
        if (!OathValidator.CanCountNpc(target, allowDead: false))
            return;

        bool isCrit = info.Crit;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            // ModifyHitInfo runs before StrikeNPC subtracts HP, so target.life is exact pre-hit HP.
            int lifeBefore = target.life;
            LegionId artLegion = proj != null && FieldOrders.IsAllowedDoctrineProjectile(proj.type)
                ? DoctrineProjUtil.GetLegion(proj)
                : (LegionId)255;

            int projSubKind = proj != null ? GetProjectileSubKind(proj) : -1;
            OathHitFlags flags = proj != null
                ? BuildProjectileFlags(proj.type, ResolveProjectileDamageKind(proj, artLegion, projSubKind), artLegion, Player.GetModPlayer<DoctrinePlayer>().SelectedLegion, projSubKind)
                : BuildItemFlags(item);

            if (isCrit || artLegion == LegionId.RavenGuard)
                flags |= OathHitFlags.Crit;
            flags |= BuildPlayerStateFlags(Player, lifeBefore, target.lifeMax);

            float dist = Vector2.Distance(Player.Center, target.Hitbox.ClosestPointInRect(Player.Center));
            target.GetGlobalNPC<OathCombatNpc>().RecordValidatedHit(Player.whoAmI, flags, artLegion, dist);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            short projId = proj != null && proj.identity >= 0 && proj.identity <= short.MaxValue
                ? (short)proj.identity
                : (short)-1;
            bool likelyKill = info.Damage >= target.life;
            uint now = OathSystem.WorldTicks;

            if (!likelyKill && !isCrit && _lastReportedNpc == target.whoAmI
                && _lastReportedProj == projId && now - _lastReportTick < 10)
            {
                return;
            }

            _lastReportedNpc = (short)target.whoAmI;
            _lastReportedProj = projId;
            _lastReportTick = now;
            FieldOrders.SendOathHitReport(target.whoAmI, projId, isCrit);
        }
    }

    // Registers valid AoE splash targets hit via direct NPC.StrikeNPC (e.g. InsigniaBoltProj.ExplodeAoE
    // and InsigniaFieldProj Dark Litany climax), which bypass Player.ModifyHitNPCWithProj.
    internal void RecordDirectSplashHit(NPC target, Projectile proj)
    {
        if (target == null || proj == null || Player.whoAmI != Main.myPlayer)
            return;
        if (proj.owner != Player.whoAmI || !proj.friendly || proj.hostile || proj.damage <= 0)
            return;

        bool isTestShot = proj.TryGetGlobalProjectile<ShotOrigin>(out var shotOrigin)
            && (shotOrigin.Test || shotOrigin.Trial != 0);
        if (isTestShot)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                target.GetGlobalNPC<OathCombatNpc>().TaintedByDebug = true;
            return;
        }
        if (OathValidator.IsTrapOrTestProjectile(proj))
            return;

        if (Main.netMode == NetmodeID.SinglePlayer && OathValidator.IsDebugOrTrialBlocked(Player))
        {
            target.GetGlobalNPC<OathCombatNpc>().TaintedByDebug = true;
            return;
        }

        if (!OathValidator.HasActiveArmorForOath(Player))
            return;
        if (!OathValidator.CanCountNpc(target, allowDead: false))
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            LegionId artLegion = FieldOrders.IsAllowedDoctrineProjectile(proj.type)
                ? DoctrineProjUtil.GetLegion(proj)
                : (LegionId)255;
            int projSubKind = GetProjectileSubKind(proj);
            OathHitFlags flags = BuildProjectileFlags(
                proj.type,
                ResolveProjectileDamageKind(proj, artLegion, projSubKind),
                artLegion,
                Player.GetModPlayer<DoctrinePlayer>().SelectedLegion,
                projSubKind);
            flags |= BuildPlayerStateFlags(Player, target.life, target.lifeMax);

            float dist = Vector2.Distance(Player.Center, target.Hitbox.ClosestPointInRect(Player.Center));
            target.GetGlobalNPC<OathCombatNpc>().RecordValidatedHit(Player.whoAmI, flags, artLegion, dist);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (proj.identity < 0 || proj.identity > short.MaxValue)
                return;
            FieldOrders.SendOathHitReport(target.whoAmI, (short)proj.identity, isCrit: false);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ApplyOnHitOathBonus(target, isMelee: item.CountsAsClass(DamageClass.Melee));
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ApplyOnHitOathBonus(target, isMelee: proj.CountsAsClass(DamageClass.Melee));
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (info.Damage <= 0)
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Player.whoAmI == Main.myPlayer && !Honored(LegionId.EmperorsChildren))
                FieldOrders.SendOathHurtNotice();
        }
        else
        {
            ServerBreakUnscathedStreak();
        }
    }

    // --- Exclusive Oath Passive Rewards (Active ONLY for Selected Honored Legion in Power Armor) ---

    public override void PostUpdateEquips()
    {
        LegionId? active = ActiveOathBonusLegion;
        if (active == null)
            return;

        switch (active.Value)
        {
            case LegionId.DarkAngels:
                Player.GetArmorPenetration(DamageClass.Ranged) += 8;
                Player.GetCritChance(DamageClass.Ranged) += 8f;
                break;

            case LegionId.WhiteScars:
                Player.moveSpeed += 0.14f;
                Player.runAcceleration *= 1.18f;
                Player.jumpSpeedBoost += 0.8f;
                if (Player.velocity.LengthSquared() >= 36f)
                    Player.GetDamage(DamageClass.Generic) += 0.10f;
                break;

            case LegionId.SpaceWolves:
                Player.GetAttackSpeed(DamageClass.Melee) += 0.12f;
                break;

            case LegionId.ImperialFists:
                Player.statDefense += 10;
                Player.endurance += 0.06f;
                Player.noKnockback = true;
                if (OathValidator.IsPlayerGrounded(Player))
                    Player.GetDamage(DamageClass.Generic) += 0.10f;
                break;

            case LegionId.BloodAngels:
                Player.GetDamage(DamageClass.Melee) += 0.12f;
                Player.jumpSpeedBoost += 1.6f;
                if (!OathValidator.IsPlayerGrounded(Player))
                    Player.GetCritChance(DamageClass.Melee) += 8f;
                break;

            case LegionId.IronHands:
                Player.statDefense += 8;
                Player.endurance += 0.06f;
                if (Player.statLife >= Player.statLifeMax2 * 0.60f)
                {
                    Player.GetDamage(DamageClass.Generic) += 0.10f;
                    Player.GetArmorPenetration(DamageClass.Generic) += 12;
                }
                break;

            case LegionId.Ultramarines:
                Player.GetDamage(DamageClass.Generic) += 0.07f;
                Player.GetCritChance(DamageClass.Generic) += 6f;
                Player.moveSpeed += 0.08f;
                break;

            case LegionId.Salamanders:
                Player.statDefense += 6;
                Player.buffImmune[BuffID.OnFire] = true;
                Player.buffImmune[BuffID.OnFire3] = true;
                Player.buffImmune[BuffID.Burning] = true;
                break;

            case LegionId.RavenGuard:
                Player.aggro -= 350;
                Player.GetCritChance(DamageClass.Generic) += 10f;
                Player.moveSpeed += 0.10f;
                break;

            case LegionId.EmperorsChildren:
                Player.GetAttackSpeed(DamageClass.Generic) += 0.12f;
                Player.moveSpeed += 0.08f;
                if (Player.statLife >= Player.statLifeMax2 * 0.90f)
                {
                    Player.GetDamage(DamageClass.Generic) += 0.12f;
                    Player.GetCritChance(DamageClass.Generic) += 6f;
                }
                break;

            case LegionId.IronWarriors:
                Player.GetArmorPenetration(DamageClass.Generic) += 14;
                Player.GetDamage(DamageClass.Ranged) += 0.10f;
                Player.statDefense += 6;
                break;

            case LegionId.NightLords:
                if (!Main.dayTime || (!Player.ZoneOverworldHeight && !Player.ZoneSkyHeight))
                {
                    Player.GetDamage(DamageClass.Generic) += 0.10f;
                    Player.GetCritChance(DamageClass.Generic) += 8f;
                }
                break;

            case LegionId.WorldEaters:
            {
                float missing = 1f - MathHelper.Clamp(Player.statLife / (float)Math.Max(1, Player.statLifeMax2), 0f, 1f);
                Player.GetDamage(DamageClass.Melee) += 0.10f + 0.14f * missing;
                Player.GetAttackSpeed(DamageClass.Melee) += 0.10f;
                break;
            }

            case LegionId.DeathGuard:
                Player.buffImmune[BuffID.Poisoned] = true;
                Player.buffImmune[BuffID.Venom] = true;
                Player.endurance += 0.08f;
                break;

            case LegionId.ThousandSons:
                Player.GetDamage(DamageClass.Magic) += 0.12f;
                Player.statManaMax2 += 40;
                Player.manaCost -= 0.12f;
                Player.manaRegenBonus += 4;
                break;

            case LegionId.SonsOfHorus:
                Player.GetArmorPenetration(DamageClass.Generic) += 12;
                Player.GetCritChance(DamageClass.Generic) += 8f;
                break;

            case LegionId.WordBearers:
                Player.GetDamage(DamageClass.Magic) += 0.10f;
                Player.GetDamage(DamageClass.Generic) += 0.05f;
                if (_wordSurgeTicks > 0)
                {
                    Player.GetCritChance(DamageClass.Generic) += 8f;
                    Player.moveSpeed += 0.12f;
                }
                break;

            case LegionId.AlphaLegion:
                Player.aggro -= 400;
                Player.GetDamage(DamageClass.Ranged) += 0.08f;
                Player.GetCritChance(DamageClass.Ranged) += 8f;
                break;

            case LegionId.BlackTemplars:
                Player.GetDamage(DamageClass.Melee) += 0.12f;
                Player.GetAttackSpeed(DamageClass.Melee) += 0.08f;
                Player.noKnockback = true;
                Player.buffImmune[BuffID.Confused] = true;
                if (Player.HeldItem != null && !Player.HeldItem.IsAir && Player.HeldItem.CountsAsClass(DamageClass.Melee))
                    Player.statDefense += 8;
                break;

            case LegionId.GreyKnights:
                Player.endurance += 0.08f;
                Player.buffImmune[BuffID.Confused] = true;
                Player.buffImmune[BuffID.CursedInferno] = true;
                Player.buffImmune[BuffID.ShadowFlame] = true;
                break;

            case LegionId.Deathwatch:
                Player.GetArmorPenetration(DamageClass.Generic) += 10;
                Player.GetCritChance(DamageClass.Ranged) += 8f;
                break;

            case LegionId.BlackLegion:
                Player.GetDamage(DamageClass.Generic) += 0.10f;
                Player.GetArmorPenetration(DamageClass.Generic) += 12;
                Player.GetCritChance(DamageClass.Generic) += 6f;
                Player.endurance += 0.05f;
                break;

            case LegionId.BloodRavens:
                Player.GetCritChance(DamageClass.Generic) += 10f;
                Player.GetDamage(DamageClass.Magic) += 0.08f;
                Player.GetDamage(DamageClass.Ranged) += 0.08f;
                break;

            case LegionId.Carcharodons:
                Player.GetArmorPenetration(DamageClass.Generic) += 10;
                break;
        }
    }

    public override void UpdateLifeRegen()
    {
        LegionId? active = ActiveOathBonusLegion;
        if (active == LegionId.DeathGuard)
            Player.lifeRegen += 3;
        else if (active == LegionId.BloodAngels && _bloodRegenTicks > 0)
            Player.lifeRegen += 4;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        LegionId? active = ActiveOathBonusLegion;
        if (active == null || !DoctrineTargetFilter.CanAffectNpc(target, Player))
            return;

        switch (active.Value)
        {
            case LegionId.Salamanders:
                if (OathTargets.IsBurningOrOiled(target))
                    modifiers.SourceDamage *= 1.10f;
                break;

            case LegionId.RavenGuard:
                modifiers.ArmorPenetration += 12;
                modifiers.CritDamage += 0.08f;
                break;

            case LegionId.IronWarriors:
                if (target.boss || target.defense >= 18)
                    modifiers.SourceDamage *= 1.12f;
                break;

            case LegionId.NightLords:
            {
                bool terror = (target.TryGetGlobalNPC<DoctrineCombatNpc>(out var d) && d.TerrorTicks > 0)
                    || OathTargets.HasTerrorMark(target);
                if (terror || target.HasBuff(BuffID.Confused) || target.HasBuff(ModContent.BuffType<ChainsawBleed>()))
                    modifiers.SourceDamage *= 1.12f;
                break;
            }

            case LegionId.DeathGuard:
                if (OathTargets.IsToxicOrBlighted(target))
                    modifiers.SourceDamage *= 1.10f;
                break;

            case LegionId.SonsOfHorus:
                if (target.boss || target.lifeMax >= 300)
                    modifiers.SourceDamage *= 1.12f;
                break;

            case LegionId.AlphaLegion:
                if (Vector2.DistanceSquared(Player.Center, target.Hitbox.ClosestPointInRect(Player.Center)) >= 320f * 320f)
                    modifiers.SourceDamage *= 1.12f;
                break;

            case LegionId.GreyKnights:
                if (target.boss || OathTargets.IsChaosOrDaemon(target))
                    modifiers.SourceDamage *= 1.12f;
                break;

            case LegionId.Deathwatch:
                if (target.boss || OathTargets.IsXenos(target))
                    modifiers.SourceDamage *= 1.14f;
                break;

            case LegionId.BloodRavens:
                if (OathTargets.HasAnyCombatDebuff(target))
                    modifiers.SourceDamage *= 1.10f;
                break;

            case LegionId.Carcharodons:
                if (target.life <= target.lifeMax * 0.50f)
                    modifiers.SourceDamage *= 1.15f;
                break;
        }
    }

    private void ApplyOnHitOathBonus(NPC target, bool isMelee)
    {
        LegionId? active = ActiveOathBonusLegion;
        if (active == null || !DoctrineTargetFilter.CanAffectNpc(target, Player))
            return;

        switch (active.Value)
        {
            case LegionId.SpaceWolves when isMelee:
                target.AddBuff(BuffID.Frostburn, 180);
                break;

            case LegionId.Salamanders:
                target.AddBuff(BuffID.OnFire3, 150);
                break;

            case LegionId.Carcharodons when isMelee:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180);
                break;
        }
    }

    public override void PostUpdate()
    {
        if (_hitReportWindowTicks > 0) _hitReportWindowTicks--;
        if (_killHealCooldown > 0) _killHealCooldown--;
        if (_bloodRegenTicks > 0) _bloodRegenTicks--;
        if (_wordSurgeTicks > 0) _wordSurgeTicks--;
        if (_switchNoticeGrace > 0) _switchNoticeGrace--;
        if (_lifeWatchGrace > 0) _lifeWatchGrace--;
        if (_debugAssistBlockTicks > 0) _debugAssistBlockTicks--;

        // Retry MP restore once if initial join packet arrived during a restricted tick.
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer && !_clientSyncedFromServer)
        {
            if (_clientRestoreRetryTicks > 0 && --_clientRestoreRetryTicks == 0 && !Player.dead && !Player.ghost)
                FieldOrders.SendOathRestore(HonoredMask, _progress);
        }

        // Detect Legion switch cleanly on both Server and Client: wipe transient timers immediately
        // and display clear 1-line switch feedback on the local client.
        var dp = Player.GetModPlayer<DoctrinePlayer>();
        LegionId currentLegion = dp.SelectedLegion;
        if (!_hasObservedLegion)
        {
            _hasObservedLegion = true;
            _lastObservedLegion = currentLegion;
        }
        else if (currentLegion != _lastObservedLegion)
        {
            _lastObservedLegion = currentLegion;
            ClearPerLegionTransientTimers();
            NotifyLocalLegionSwitch(currentLegion);
        }

        // Continuous assists interrupt the damage-free streak.
        if (Main.netMode == NetmodeID.SinglePlayer && Player.whoAmI == Main.myPlayer && !Player.dead && !Player.ghost)
        {
            bool godOrDebugMobility = Player.GetModPlayer<DebugProtection>().Active
                || OathValidator.IsDebugFlightActive(Player)
                || Player.GetModPlayer<WalkerPilot>() is { Model: not Order.None, Practice: true };
            if (godOrDebugMobility)
                ServerBreakUnscathedStreak(silent: true);
        }

        // Authoritative HP drop watch (catches DoT / MP life sync fallback for Emperor's Children streak).
        if (Main.netMode != NetmodeID.MultiplayerClient && !Player.dead && !Player.ghost)
        {
            bool ready = Main.netMode == NetmodeID.SinglePlayer || _restoredOnServer;
            if (ready && _lifeWatchGrace == 0 && Player.statLife < _lastObservedLife && Player.statLifeMax2 >= _lastObservedLifeMax)
                ServerBreakUnscathedStreak();
            _lastObservedLife = Player.statLife;
            _lastObservedLifeMax = Player.statLifeMax2;
        }

        // Plasma gain and cooling are scaled at the source in WarhammerPlayer.
        LegionId? active = ActiveOathBonusLegion;
        if (active == LegionId.Ultramarines && dp.CooldownTicks > 1)
        {
            if (++_cdShaveCounter >= 12)
            {
                _cdShaveCounter = 0;
                dp.CooldownTicks--;
            }
        }
        else
        {
            _cdShaveCounter = 0;
        }
    }

    private void NotifyLocalLegionSwitch(LegionId selected)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || _switchNoticeGrace > 0)
            return;
        if (!OathValidator.HasActiveArmorForOath(Player))
            return;

        LegionProfile profile = LegionCatalog.Get(selected);
        string legionName = DoctrineText.LegionName(selected);
        if (ActiveOathBonusLegion == selected)
        {
            Main.NewText(OathText.Get("Msg.Activated", legionName, OathText.RewardText(selected)), profile.Accent);
        }
        else if (OathValidator.CanAdvanceOath(Player, selected))
        {
            Main.NewText(OathText.Get("Msg.Tracking", legionName, Objective(selected)), new Color(204, 218, 236));
        }
    }

    // --- Flag Helpers ---

    internal static byte ClassifyDamageClass(DamageClass dc)
    {
        if (dc == null) return 0;
        if (dc.CountsAsClass(DamageClass.Melee)) return 1;
        if (dc.CountsAsClass(DamageClass.Ranged)) return 2;
        if (dc.CountsAsClass(DamageClass.Magic)) return 3;
        return 0;
    }

    private static int GetProjectileSubKind(Projectile p)
    {
        if (p == null)
            return -1;
        if (p.type == ModContent.ProjectileType<FieldRay>())
            return (int)p.ai[0];
        return ArmoryOaths.GetProjectileSubKind(p);
    }

    // Resolves authoritative damage class even on tick 0 before FieldRay.Ignite(), Doctrine*Proj.AI(),
    // Insignia*Proj.AI(), or OrdnanceBlastProj.AI() runs on server.
    private static byte ResolveProjectileDamageKind(Projectile p, LegionId artLegion, int projSubKind)
    {
        if (p == null)
            return 0;

        if (p.type == ModContent.ProjectileType<FieldRay>())
            return projSubKind >= (int)RayKind.Sonic ? (byte)3 : (byte)2;

        if (FieldOrders.IsAllowedDoctrineProjectile(p.type) && OathCatalog.IsValid(artLegion))
        {
            return LegionCatalog.Get(artLegion).DamageKind switch
            {
                DoctrineDamageKind.Melee => 1,
                DoctrineDamageKind.Ranged => 2,
                DoctrineDamageKind.Magic => 3,
                _ => ClassifyDamageClass(p.DamageType)
            };
        }

        if (ArmoryOaths.TryResolveDamageKind(p.type, projSubKind, out byte armoryKind))
            return armoryKind;

        return ClassifyDamageClass(p.DamageType);
    }

    private static float GetMaxHitValidationDistance(int projType, int projSubKind)
    {
        if (projType == ModContent.ProjectileType<FieldRay>())
        {
            return projSubKind switch
            {
                (int)RayKind.Gauss => 1180f, // 1100px beam + width/latency slack
                (int)RayKind.Las => 960f,    // 870px beam + width/latency slack
                _ => 440f
            };
        }
        if (projType == ModContent.ProjectileType<VigilBeamProj>())
            return 860f; // 640-720px stationary prism beam + latency slack
        if (projType == ModContent.ProjectileType<DoctrineLanceProj>())
            return 920f; // up to 760px instant beam + latency slack
        if (ArmoryOaths.TryGetMaxHitValidationDistance(projType, projSubKind, out float armoryMaxDist))
            return armoryMaxDist;
        return 440f;
    }

    private static OathHitFlags BuildProjectileFlags(int projType, byte dmgKind, LegionId artLegion, LegionId selectedLegion, int projSubKind = -1)
    {
        OathHitFlags flags = dmgKind switch
        {
            1 => OathHitFlags.Melee,
            2 => OathHitFlags.Ranged,
            3 => OathHitFlags.Magic,
            _ => OathHitFlags.None
        };

        if (OathTargets.IsPlasmaProjectile(projType, projSubKind))
            flags |= OathHitFlags.PlasmaWeapon;

        if (OathTargets.IsImperialMeleeProjectile(projType, projSubKind))
            flags |= OathHitFlags.ImperialMelee | OathHitFlags.Melee;

        if (OathTargets.IsSiegeProjectile(projType, projSubKind))
            flags |= OathHitFlags.SiegeWeapon;

        if (OathTargets.IsThrusterProjectile(projType))
            flags |= OathHitFlags.ThrusterAttack | OathHitFlags.Melee;

        if (OathTargets.IsDiveProjectile(projType, projSubKind))
            flags |= OathHitFlags.DiveAttack;

        if (FieldOrders.IsAllowedDoctrineProjectile(projType))
        {
            flags |= OathHitFlags.DoctrineArt;
            if (artLegion == LegionId.BloodAngels)
                flags |= OathHitFlags.DiveAttack;
            else if (artLegion == LegionId.WhiteScars)
                flags |= OathHitFlags.PlayerFast;
        }

        return flags;
    }

    private static OathHitFlags BuildItemFlags(Item item)
    {
        if (item == null || item.IsAir)
            return OathHitFlags.None;

        OathHitFlags flags = OathHitFlags.None;
        if (item.CountsAsClass(DamageClass.Melee)) flags |= OathHitFlags.Melee;
        if (item.CountsAsClass(DamageClass.Ranged)) flags |= OathHitFlags.Ranged;
        if (item.CountsAsClass(DamageClass.Magic)) flags |= OathHitFlags.Magic;
        if (OathTargets.IsPlasmaItem(item)) flags |= OathHitFlags.PlasmaWeapon;
        if (OathTargets.IsImperialMeleeItem(item)) flags |= OathHitFlags.ImperialMelee | OathHitFlags.Melee;
        if (OathTargets.IsSiegeItem(item)) flags |= OathHitFlags.SiegeWeapon;
        return flags;
    }

    private static OathHitFlags BuildPlayerStateFlags(Player player, int targetLifeBefore, int targetLifeMax)
    {
        OathHitFlags flags = OathHitFlags.None;
        if (targetLifeMax > 0 && targetLifeBefore <= targetLifeMax * 0.50f)
            flags |= OathHitFlags.TargetWounded;
        if (!OathValidator.IsPlayerGrounded(player) || player.velocity.Y < -0.5f || player.velocity.Y > 1.2f)
            flags |= OathHitFlags.PlayerAirborne;

        var armor = player.GetModPlayer<PowerArmor>();
        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (player.velocity.LengthSquared() >= 6.5f * 6.5f || armor.IsDashing || dp.DashTicks > 0)
            flags |= OathHitFlags.PlayerFast;
        if (armor.IsDiving || dp.DivePhase > 0)
            flags |= OathHitFlags.DiveAttack | OathHitFlags.PlayerAirborne;

        int maxHp = Math.Max(1, player.statLifeMax2);
        if (player.statLife <= maxHp * 0.75f)
            flags |= OathHitFlags.PlayerLowHp;
        if (player.statLife >= maxHp * 0.50f)
            flags |= OathHitFlags.PlayerHighHp;

        return flags;
    }
}
