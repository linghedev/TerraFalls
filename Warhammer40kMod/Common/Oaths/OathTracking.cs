using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Doctrines;

namespace Warhammer40kMod.Common.Oaths;

public sealed class OathSystem : ModSystem
{
    internal sealed class OathServerRecord
    {
        public uint HonoredMask;
        public readonly int[] Progress = new int[OathCatalog.Count];
    }

    private const int MaxCachedRecords = 256;
    private static readonly Dictionary<string, OathServerRecord> ServerRecords = new(StringComparer.Ordinal);

    private ushort _lastAwardedDefenseSerial;
    private ushort _trackedDefenseSerial;
    private bool _defenseTaintedByDebug;
    private bool _loadedDefenseTainted;

    // Gameplay-only tick counter (freezes while SinglePlayer is paused).
    internal static uint WorldTicks { get; private set; }

    // SinglePlayer debug night-skip guard (/wh40k night or O-panel ToNight).
    private static bool _debugSkippedNight;
    private bool _clockInitialized;
    private bool _prevDayTime;
    private double _prevTime;

    internal static bool IsDebugSkippedNight => Main.netMode == NetmodeID.SinglePlayer && _debugSkippedNight;

    public override void Load()
    {
        ServerRecords.Clear();
        ResetWorldTracking();
    }

    public override void Unload()
    {
        ServerRecords.Clear();
        ResetWorldTracking();
    }

    public override void ClearWorld()
    {
        ServerRecords.Clear();
        ResetWorldTracking();
    }

    private void ResetWorldTracking()
    {
        _lastAwardedDefenseSerial = 0;
        _trackedDefenseSerial = 0;
        _defenseTaintedByDebug = false;
        _loadedDefenseTainted = false;
        _debugSkippedNight = false;
        _clockInitialized = false;
        _prevDayTime = true;
        _prevTime = 0.0;
        WorldTicks = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        Crusade world = Crusade.World;
        if (world != null && world.Active && !world.Sandbox
            && (_loadedDefenseTainted || (_trackedDefenseSerial == world.Serial && _defenseTaintedByDebug)))
        {
            tag["oathDefenseTainted"] = true;
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _loadedDefenseTainted = tag.ContainsKey("oathDefenseTainted") && tag.GetBool("oathDefenseTainted");
    }

    internal static bool TryGetServerRecord(string playerName, out OathServerRecord record)
    {
        record = null;
        if (Main.netMode != NetmodeID.Server || string.IsNullOrWhiteSpace(playerName))
            return false;
        return ServerRecords.TryGetValue(playerName, out record);
    }

    internal static void SaveServerRecord(OathPlayer op)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || string.IsNullOrWhiteSpace(op.Player.name))
            return;

        string key = op.Player.name;
        if (!ServerRecords.TryGetValue(key, out OathServerRecord record))
        {
            if (ServerRecords.Count >= MaxCachedRecords)
                return;
            record = new OathServerRecord();
            ServerRecords[key] = record;
        }

        record.HonoredMask |= op.HonoredMask & LegionCatalog.AllMask;
        for (int i = 0; i < OathCatalog.Count; i++)
        {
            int target = OathCatalog.All[i].Target;
            if ((record.HonoredMask & (1u << i)) != 0)
                record.Progress[i] = target;
            else if (OathCatalog.All[i].ResetsOnHurt)
                record.Progress[i] = Math.Clamp(op.GetRawProgress((LegionId)i), 0, target - 1);
            else
                record.Progress[i] = Math.Clamp(Math.Max(record.Progress[i], op.GetRawProgress((LegionId)i)), 0, target - 1);
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;

        WorldTicks++;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (!_clockInitialized)
            {
                _clockInitialized = true;
                _prevDayTime = Main.dayTime;
                _prevTime = Main.time;
            }
            else
            {
                if (Main.dayTime)
                {
                    _debugSkippedNight = false;
                }
                else
                {
                    double midnight = Main.nightLength * 0.5;
                    bool jumpedToMidnight = Math.Abs(Main.time - midnight) <= 60.0
                        && (_prevDayTime || Math.Abs(Main.time - _prevTime) > 120.0);
                    if (jumpedToMidnight && !Main.fastForwardTimeToDawn && !Main.fastForwardTimeToDusk)
                        _debugSkippedNight = true;
                }
                _prevDayTime = Main.dayTime;
                _prevTime = Main.time;
            }
        }

        Crusade world = Crusade.World;
        if (world == null)
            return;

        if (world.Active)
        {
            if (_trackedDefenseSerial != world.Serial)
            {
                _trackedDefenseSerial = world.Serial;
                _defenseTaintedByDebug = world.Sandbox || _loadedDefenseTainted;
                _loadedDefenseTainted = false;
            }
            if (Main.netMode == NetmodeID.SinglePlayer && !_defenseTaintedByDebug)
            {
                Player local = Main.LocalPlayer;
                if (local != null && local.active && OathValidator.IsDebugOrTrialBlocked(local))
                    _defenseTaintedByDebug = true;
            }
            return;
        }

        if (!world.Ending)
            _loadedDefenseTainted = false;

        if (world.Stage == AssaultPhase.Won && world.Serial != 0 && world.Serial != _lastAwardedDefenseSerial)
        {
            _lastAwardedDefenseSerial = world.Serial;
            bool tainted = world.Sandbox || _loadedDefenseTainted
                || (_trackedDefenseSerial == world.Serial && _defenseTaintedByDebug);
            _loadedDefenseTainted = false;
            if (tainted)
                return;

            float radiusSq = Crusade.Radius * Crusade.Radius;
            foreach (Player p in Main.ActivePlayers)
            {
                if (p.ghost || p.DistanceSQ(world.Beacon) > radiusSq)
                    continue;

                var op = p.GetModPlayer<OathPlayer>();
                // Award Front Defense victory to Ultramarines or Black Legion if currently selected & armored
                // (including armored defenders piloting a real non-practice walker).
                op.ServerAdvanceOath(LegionId.Ultramarines, 1, allowDead: true, allowRealWalker: true);
                op.ServerAdvanceOath(LegionId.BlackLegion, 1, allowDead: true, allowRealWalker: true);
            }
        }
    }
}

public sealed class OathCombatNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private struct HitSlot
    {
        public byte PlayerWhoAmI;
        public bool Active;
        public int RemainingTicks;
        public OathHitFlags Flags;
        public LegionId ArtLegion;
        public float LastDistance;
    }

    private const int MaxSlots = 8;
    private const int CreditWindowTicks = 480; // 8 seconds of gameplay ticks (pause-safe)
    private const float MaxCreditRangeSq = 1800f * 1800f;

    private readonly HitSlot[] _slots = new HitSlot[MaxSlots];
    private int _cursor;

    internal bool TaintedByDebug;
    internal bool SawBelowHalfHp;

    internal void RecordValidatedHit(int playerWhoAmI, OathHitFlags flags, LegionId artLegion, float distance)
    {
        if ((uint)playerWhoAmI >= Main.maxPlayers)
            return;

        int freeSlot = -1;
        for (int i = 0; i < MaxSlots; i++)
        {
            if (_slots[i].Active && _slots[i].PlayerWhoAmI == playerWhoAmI)
            {
                bool stale = _slots[i].RemainingTicks <= 0;
                _slots[i].RemainingTicks = CreditWindowTicks;
                // Keep sticky combat facts (wounded, art hit) within the same combat window,
                // while refreshing killing-blow states (airborne, fast, crit, HP threshold).
                OathHitFlags carry = stale
                    ? OathHitFlags.None
                    : _slots[i].Flags & (OathHitFlags.TargetWounded | OathHitFlags.DoctrineArt | OathHitFlags.PlasmaWeapon | OathHitFlags.ImperialMelee | OathHitFlags.SiegeWeapon | OathHitFlags.ThrusterAttack | OathHitFlags.DiveAttack);
                _slots[i].Flags = carry | flags;
                if ((byte)artLegion < LegionCatalog.Count)
                    _slots[i].ArtLegion = artLegion;
                else if (stale)
                    _slots[i].ArtLegion = (LegionId)255;
                _slots[i].LastDistance = distance;
                return;
            }
            if (freeSlot < 0 && (!_slots[i].Active || _slots[i].RemainingTicks <= 0))
                freeSlot = i;
        }

        int slotIndex = freeSlot >= 0 ? freeSlot : _cursor;
        _slots[slotIndex] = new HitSlot
        {
            PlayerWhoAmI = (byte)playerWhoAmI,
            Active = true,
            RemainingTicks = CreditWindowTicks,
            Flags = flags,
            ArtLegion = artLegion,
            LastDistance = distance
        };
        if (freeSlot < 0)
            _cursor = (_cursor + 1) % MaxSlots;
    }

    public override void PostAI(NPC npc)
    {
        for (int i = 0; i < MaxSlots; i++)
        {
            if (_slots[i].Active)
            {
                if (_slots[i].RemainingTicks > 0)
                    _slots[i].RemainingTicks--;
                if (_slots[i].RemainingTicks <= 0)
                    _slots[i].Active = false;
            }
        }

        if (npc.life > 0 && npc.lifeMax > 0 && npc.life <= npc.lifeMax * 0.50f)
            SawBelowHalfHp = true;
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (TaintedByDebug || !OathValidator.CanCountNpc(npc, allowDead: true))
            return;

        var docNpc = npc.GetGlobalNPC<DoctrineCombatNpc>();
        ulong processedPlayers = 0; // Dedup bitmask for player indices 0..63; fallback array check above 63.
        bool[] processedHigh = null;

        // 1. Evaluate every player with a validated combat hit stamp on this NPC.
        for (int i = 0; i < MaxSlots; i++)
        {
            if (!_slots[i].Active || _slots[i].RemainingTicks <= 0)
                continue;

            int who = _slots[i].PlayerWhoAmI;
            MarkProcessed(who, ref processedPlayers, ref processedHigh);
            EvaluatePlayerKill(who, npc, _slots[i].Flags, _slots[i].ArtLegion, _slots[i].LastDistance, docNpc);
        }

        // 2. Fallback for server-known Doctrine Art / Litany kills (DoTs, passive zones, ritual detonations)
        //    in case no explicit HitReport arrived for the player on this NPC.
        if (docNpc.LastArtStampTicks > 0 && (uint)docNpc.LastArtOwner < Main.maxPlayers
            && !IsProcessed(docNpc.LastArtOwner, processedPlayers, processedHigh))
        {
            int who = docNpc.LastArtOwner;
            MarkProcessed(who, ref processedPlayers, ref processedHigh);
            Player owner = Main.player[who];
            if (owner != null && owner.active)
            {
                OathHitFlags artFlags = OathHitFlags.DoctrineArt;
                LegionProfile prof = LegionCatalog.Get(docNpc.LastArtLegion);
                if (prof.DamageKind == DoctrineDamageKind.Melee) artFlags |= OathHitFlags.Melee;
                else if (prof.DamageKind == DoctrineDamageKind.Ranged) artFlags |= OathHitFlags.Ranged;
                else if (prof.DamageKind == DoctrineDamageKind.Magic) artFlags |= OathHitFlags.Magic;
                if (docNpc.LastArtLegion == LegionId.BloodAngels) artFlags |= OathHitFlags.DiveAttack;
                if (docNpc.LastArtLegion == LegionId.WhiteScars) artFlags |= OathHitFlags.PlayerFast;
                if (docNpc.LastArtLegion == LegionId.RavenGuard) artFlags |= OathHitFlags.Crit;

                float dist = Vector2.Distance(owner.Center, npc.Hitbox.ClosestPointInRect(owner.Center));
                EvaluatePlayerKill(who, npc, artFlags, docNpc.LastArtLegion, dist, docNpc);
            }
        }

        // 3. Dedicated fallback for Word Bearers Dark Litany (270t duration outlives 240t LastArtStampTicks,
        //    or another player's Art overwrote LastArtOwner).
        if (docNpc.LitanyTicks > 0 && (uint)docNpc.LitanyOwner < Main.maxPlayers
            && !IsProcessed(docNpc.LitanyOwner, processedPlayers, processedHigh))
        {
            int who = docNpc.LitanyOwner;
            MarkProcessed(who, ref processedPlayers, ref processedHigh);
            Player owner = Main.player[who];
            if (owner != null && owner.active)
            {
                float dist = Vector2.Distance(owner.Center, npc.Hitbox.ClosestPointInRect(owner.Center));
                EvaluatePlayerKill(who, npc, OathHitFlags.DoctrineArt | OathHitFlags.Magic, LegionId.WordBearers, dist, docNpc);
            }
        }
    }

    private static void MarkProcessed(int who, ref ulong lowMask, ref bool[] high)
    {
        if ((uint)who < 64)
            lowMask |= 1UL << who;
        else if ((uint)who < Main.maxPlayers)
        {
            high ??= new bool[Main.maxPlayers];
            high[who] = true;
        }
    }

    private static bool IsProcessed(int who, ulong lowMask, bool[] high)
    {
        if ((uint)who < 64)
            return (lowMask & (1UL << who)) != 0;
        return high != null && (uint)who < high.Length && high[who];
    }

    private void EvaluatePlayerKill(
        int who,
        NPC npc,
        OathHitFlags flags,
        LegionId artLegion,
        float lastHitDist,
        DoctrineCombatNpc docNpc)
    {
        if ((uint)who >= Main.maxPlayers)
            return;
        Player player = Main.player[who];
        if (player == null || !player.active || player.dead || player.ghost)
            return;
        if (Vector2.DistanceSquared(player.Center, npc.Center) > MaxCreditRangeSq)
            return;

        var op = player.GetModPlayer<OathPlayer>();
        var dp = player.GetModPlayer<DoctrinePlayer>();

        // 1. Apply kill-triggered exclusive Oath Passive rewards (only if player's selected legion is Honored).
        LegionId? bonusLegion = op.ActiveOathBonusLegion;
        if (bonusLegion != null)
        {
            float distNow = Vector2.Distance(player.Center, npc.Hitbox.ClosestPointInRect(player.Center));
            float effectiveDist = Math.Min(lastHitDist, distNow);
            switch (bonusLegion.Value)
            {
                case LegionId.SpaceWolves when effectiveDist <= 176f:
                    op.ServerGrantOathHeal(4);
                    break;
                case LegionId.WorldEaters when (flags & OathHitFlags.Melee) != 0 || artLegion == LegionId.WorldEaters:
                    op.ServerGrantOathHeal(3);
                    break;
                case LegionId.BloodAngels when (flags & (OathHitFlags.Melee | OathHitFlags.DiveAttack)) != 0 || artLegion == LegionId.BloodAngels:
                    op.ServerTriggerKillBonus(1);
                    break;
                case LegionId.WordBearers when OathTargets.HasAnyCombatDebuff(npc):
                    op.ServerTriggerKillBonus(2);
                    break;
            }
        }

        // 2. Evaluate Oath completion progress for the player's currently selected Legion.
        LegionId selected = dp.SelectedLegion;
        if (!OathValidator.CanAdvanceOath(player, selected))
            return;

        bool artActive = dp.ActiveTicks > 0 && dp.ActiveArtLegion == selected;
        bool artHit = ((flags & OathHitFlags.DoctrineArt) != 0 && artLegion == selected)
            || (docNpc.LastArtStampTicks > 0 && docNpc.LastArtOwner == who && docNpc.LastArtLegion == selected)
            || (selected == LegionId.WordBearers && docNpc.LitanyTicks > 0 && docNpc.LitanyOwner == who);
        float killDist = Math.Min(lastHitDist, Vector2.Distance(player.Center, npc.Hitbox.ClosestPointInRect(player.Center)));
        float maxDist = Math.Max(lastHitDist, Vector2.Distance(player.Center, npc.Hitbox.ClosestPointInRect(player.Center)));

        int credit = EvaluateKillCondition(selected, player, npc, flags, artActive, artHit, killDist, maxDist, docNpc);
        if (credit > 0)
            op.ServerAdvanceOath(selected, credit);
    }

    private int EvaluateKillCondition(
        LegionId legion,
        Player player,
        NPC npc,
        OathHitFlags flags,
        bool artActive,
        bool artHit,
        float minDist,
        float maxDist,
        DoctrineCombatNpc docNpc)
    {
        switch (OathCatalog.Get(legion).Kind)
        {
            case OathGoalKind.PlasmaOrArtKill:
                return ((flags & OathHitFlags.PlasmaWeapon) != 0 || artHit) ? 1 : 0;

            case OathGoalKind.HighSpeedOrDashKill:
            {
                bool fastNow = player.velocity.LengthSquared() >= 6.5f * 6.5f
                    || player.GetModPlayer<PowerArmor>().IsDashing
                    || player.GetModPlayer<DoctrinePlayer>().DashTicks > 0;
                return ((flags & (OathHitFlags.PlayerFast | OathHitFlags.ThrusterAttack)) != 0
                    || fastNow || artHit || artActive) ? 1 : 0;
            }

            case OathGoalKind.CloseFrostBleedKill:
                return (minDist <= 176f && (OathTargets.IsFrostOrBleeding(npc) || artHit)) ? 1 : 0;

            case OathGoalKind.AirborneOrDiveKill:
            {
                bool airNow = !OathValidator.IsPlayerGrounded(player);
                return ((flags & (OathHitFlags.PlayerAirborne | OathHitFlags.DiveAttack)) != 0
                    || airNow || artHit) ? 1 : 0;
            }

            case OathGoalKind.ToughHealthyKill:
            {
                if (!OathTargets.IsToughOrArmored(npc))
                    return 0;
                bool healthy = player.statLife >= Math.Max(1, player.statLifeMax2) * 0.50f
                    || (flags & OathHitFlags.PlayerHighHp) != 0;
                return (healthy || artActive || artHit) ? 1 : 0;
            }

            case OathGoalKind.BurningFoeKill:
                return (OathTargets.IsBurningOrOiled(npc) || artHit) ? 1 : 0;

            case OathGoalKind.CritOrBlitzKill:
                return ((flags & OathHitFlags.Crit) != 0 || artHit || artActive) ? 1 : 0;

            case OathGoalKind.UnscathedStreak:
                return 1;

            case OathGoalKind.SiegeOrIchorKill:
                return (npc.HasBuff(BuffID.Ichor) || (flags & OathHitFlags.SiegeWeapon) != 0 || artHit) ? 1 : 0;

            case OathGoalKind.NightOrTerrorKill:
            {
                bool naturalNight = !Main.dayTime && !OathSystem.IsDebugSkippedNight;
                return (naturalNight || docNpc.TerrorTicks > 0 || OathTargets.HasTerrorMark(npc) || artHit) ? 1 : 0;
            }

            case OathGoalKind.BerserkMeleeKill:
            {
                bool meleeOrArt = (flags & OathHitFlags.Melee) != 0 || artHit;
                bool lowHp = player.statLife <= Math.Max(1, player.statLifeMax2) * 0.75f
                    || (flags & OathHitFlags.PlayerLowHp) != 0;
                return (meleeOrArt && (lowHp || artActive || artHit)) ? 1 : 0;
            }

            case OathGoalKind.ToxicBlightKill:
                return (OathTargets.IsToxicOrBlighted(npc) || artHit) ? 1 : 0;

            case OathGoalKind.MagicOrKinesisKill:
                return ((flags & OathHitFlags.Magic) != 0 || artHit) ? 1 : 0;

            case OathGoalKind.SpeartipPoints:
                if (npc.boss) return 4;
                if (npc.lifeMax >= 300) return 1;
                return 0;

            case OathGoalKind.LitanyOrCurseKill:
                return (OathTargets.IsCursedOrLitany(npc) || artHit) ? 1 : 0;

            case OathGoalKind.LongRangeOrDecoyKill:
                return (maxDist >= 352f || artHit) ? 1 : 0;

            case OathGoalKind.CrusaderMeleeKill:
                return ((flags & OathHitFlags.ImperialMelee) != 0
                    || ((flags & OathHitFlags.Melee) != 0 && artActive)
                    || artHit) ? 1 : 0;

            case OathGoalKind.ChaosDaemonBanish:
                return OathTargets.IsChaosOrDaemon(npc) ? 1 : 0;

            case OathGoalKind.XenosPurge:
                return OathTargets.IsXenos(npc) ? 1 : 0;

            case OathGoalKind.WarbandTriumph:
                return npc.boss ? 1 : 0;

            case OathGoalKind.PrescienceOrCritKill:
            {
                bool magicOrRangedCrit = (flags & OathHitFlags.Crit) != 0
                    && (flags & (OathHitFlags.Magic | OathHitFlags.Ranged)) != 0;
                return (docNpc.PrescienceTicks > 0 || OathTargets.HasPrescienceMark(npc) || artHit || magicOrRangedCrit) ? 1 : 0;
            }

            case OathGoalKind.WoundedExecutionKill:
            {
                bool meleeOrArt = (flags & OathHitFlags.Melee) != 0 || artHit;
                bool wounded = SawBelowHalfHp
                    || (flags & OathHitFlags.TargetWounded) != 0
                    || npc.HasBuff(ModContent.BuffType<ChainsawBleed>());
                return (meleeOrArt && (wounded || artHit)) ? 1 : 0;
            }

            default:
                return 0;
        }
    }
}

public sealed class OathProjectileTracker : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private int _lastInterceptCount;
    private int _pendingValidIntercepts;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        TrackOnServer(projectile);
    }

    public override bool PreAI(Projectile projectile)
    {
        // Pre-stamp direct SyncedStrike AoE blasts that trigger inside ModProjectile.AI()
        // (Basilisk falling shell & Word Bearers Dark Litany climax) before NPC.StrikeNPC runs.
        if (Main.netMode != NetmodeID.Server
            && projectile.owner == Main.myPlayer
            && ArmoryOaths.TryGetPreAiSplashRadius(projectile, out float aiSplashRadius))
        {
            StampDirectSplashTargets(projectile, aiSplashRadius);
        }

        // Snapshot non-trap, non-test hostile projectiles within Phalanx Bastion's interception radius
        // right before DoctrineZoneProj.AI() neutralizes them, so player-wired trap rooms cannot farm the Oath.
        if (Main.netMode != NetmodeID.MultiplayerClient
            && projectile.ModProjectile is DoctrineZoneProj
            && DoctrineProjUtil.GetLegion(projectile) == LegionId.ImperialFists)
        {
            Player owner = DoctrineProjUtil.OwnerOrNull(projectile);
            Vector2 nextCenter = owner != null
                ? Vector2.Lerp(projectile.Center, owner.Center + projectile.ai[2].ToRotationVector2() * 54f, 0.25f)
                : projectile.Center;
            float shieldRadius = DoctrineProjUtil.GetRank(projectile) >= 3 ? 76f : 64f;
            float rSq = shieldRadius * shieldRadius;
            int valid = 0;

            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (!p.active || p.whoAmI == projectile.whoAmI || !p.hostile || p.friendly || p.damage <= 0)
                    continue;
                if (p.width > 64 || p.height > 64)
                    continue;
                if (p.type is ProjectileID.PhantasmalDeathray or ProjectileID.SaucerDeathray or ProjectileID.CultistBossLightningOrbArc)
                    continue;
                if (Vector2.DistanceSquared(nextCenter, p.Center) > rSq)
                    continue;
                if (OathValidator.IsTrapOrTestProjectile(p))
                    continue;
                valid++;
            }

            _pendingValidIntercepts = valid;
        }
        return true;
    }

    public override void PostAI(Projectile projectile)
    {
        TrackOnServer(projectile);

        // Imperial Fists Oath: track authoritative Phalanx Bastion projectile interceptions.
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (projectile.ModProjectile is not DoctrineZoneProj zone)
            return;
        if (DoctrineProjUtil.GetLegion(projectile) != LegionId.ImperialFists)
            return;

        int current = zone.InterceptCount;
        int allowed = _pendingValidIntercepts;
        _pendingValidIntercepts = 0;

        if (current <= _lastInterceptCount)
            return;

        int delta = Math.Clamp(current - _lastInterceptCount, 0, 16);
        _lastInterceptCount = current;

        int credit = Math.Min(delta, allowed);
        if (credit <= 0)
            return;

        Player owner = DoctrineProjUtil.OwnerOrNull(projectile);
        if (owner == null || !OathValidator.CanAdvanceOath(owner, LegionId.ImperialFists))
            return;
        if (OathValidator.HasNearbyTestNpc(owner.Center, 1800f))
            return;
        if (!OathValidator.HasNearbyValidCombatNpc(owner.Center, 1800f))
            return;

        owner.GetModPlayer<OathPlayer>().ServerAdvanceOath(LegionId.ImperialFists, credit);
    }

    public override bool PreKill(Projectile projectile, int timeLeft)
    {
        TrackOnServer(projectile);

        // Pre-stamp direct SyncedStrike AoE splashes fired inside InsigniaBoltProj.OnKill()
        // (e.g. Iron Warriors Olympia Siege-Mortar, Titan Sunfury, Ultramarines volley) before StrikeNPC runs.
        if (Main.netMode != NetmodeID.Server
            && projectile.owner == Main.myPlayer
            && !(projectile.TryGetGlobalProjectile<ShotOrigin>(out var shot) && (shot.Canceled || shot.Test || shot.Trial != 0))
            && ArmoryOaths.TryGetPreKillSplashRadius(projectile, out float killSplashRadius))
        {
            StampDirectSplashTargets(projectile, killSplashRadius);
        }

        return true;
    }

    public override void OnKill(Projectile projectile, int timeLeft)
    {
        TrackOnServer(projectile);
    }

    private static void StampDirectSplashTargets(Projectile projectile, float radius)
    {
        if (projectile == null || (uint)projectile.owner >= Main.maxPlayers)
            return;
        Player owner = Main.player[projectile.owner];
        if (owner == null || !owner.active || owner.dead || owner.ghost)
            return;

        var op = owner.GetModPlayer<OathPlayer>();
        float rSq = radius * radius;
        int reported = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!OathValidator.CanCountNpc(npc, allowDead: false))
                continue;
            if (npc.Hitbox.ClosestPointInRect(projectile.Center).DistanceSQ(projectile.Center) > rSq)
                continue;
            op.RecordDirectSplashHit(npc, projectile);
            if (++reported >= 16)
                break;
        }
    }

    private static void TrackOnServer(Projectile projectile)
    {
        if (Main.netMode != NetmodeID.Server || projectile == null)
            return;
        if ((uint)projectile.owner >= Main.maxPlayers)
            return;
        Player owner = Main.player[projectile.owner];
        if (owner == null || !owner.active)
            return;

        var op = owner.GetModPlayer<OathPlayer>();
        if (!projectile.friendly || projectile.hostile || projectile.trap || projectile.damage <= 0)
        {
            op.InvalidateServerProjectile(projectile);
            return;
        }

        op.RecordServerProjectile(projectile);
    }
}
