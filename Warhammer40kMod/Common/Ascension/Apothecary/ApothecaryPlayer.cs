using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ApothecaryPlayer : ModPlayer
{
    private const int SaveVersion = 1;

    // Persistent character progression (4 independent combinable tracks)
    private readonly byte[] _tiers = new byte[ApothecaryCatalog.TrackCount];
    private readonly byte[] _modes = new byte[ApothecaryCatalog.TrackCount];
    private readonly int[] _cooldowns = new int[ApothecaryCatalog.TrackCount];
    public ApothecaryTrack SelectedSkill { get; internal set; } = ApothecaryTrack.Gene;

    // In-memory backup of local SinglePlayer character progression so joining an MP server
    // with different progression never overwrites or mixes with the player's local .plr save.
    private int _localBackupPacked;
    private ApothecaryTrack _localBackupSelectedSkill = ApothecaryTrack.Gene;
    private bool _hasLocalBackup;
    private bool _inMultiplayerSession;

    // Runtime combat / counterplay / sync trackers
    internal bool RestoredOnServer;
    private bool _skillKeyHeld;
    private bool _panelKeyHeld;
    private int _clottingIcd;
    private int _counterFollowTicks;
    private int _counterArcIcd;
    private int _meleeHitCounter;
    private int _primedExecutionTicks;
    private int _auspexPingTimer;
    private int _reactorVentTimer;
    private int _ritualPulseCooldown;
    private int _lastParries;
    private int _lastRipostes;
    private int _lastGrazes;
    private int _castFlashTicks;
    private ApothecaryTrack _castFlashTrack;

    // Public read-only accessors for HUD, Atlas, and Visuals
    public int GetTier(ApothecaryTrack track) => (uint)track < ApothecaryCatalog.TrackCount ? _tiers[(int)track] : 0;
    public int GetMode(ApothecaryTrack track) => (uint)track < ApothecaryCatalog.TrackCount ? _modes[(int)track] : 0;
    public int GetCooldown(ApothecaryTrack track) => (uint)track < ApothecaryCatalog.TrackCount ? _cooldowns[(int)track] : 0;
    public bool IsAwakened => GetTier(ApothecaryTrack.Psy) >= 1;
    public bool HasAnyTrack => _tiers[0] > 0 || _tiers[1] > 0 || _tiers[2] > 0 || _tiers[3] > 0;
    public int TotalTiers => _tiers[0] + _tiers[1] + _tiers[2] + _tiers[3];
    internal int CastFlashTicks => _castFlashTicks;
    internal ApothecaryTrack CastFlashTrack => _castFlashTrack;
    internal bool CounterFollowReady => _counterFollowTicks > 0;
    internal bool PrimedExecutionReady => _primedExecutionTicks > 0;

    public override void Initialize()
    {
        Array.Clear(_tiers);
        Array.Clear(_modes);
        Array.Clear(_cooldowns);
        SelectedSkill = ApothecaryTrack.Gene;
        _localBackupPacked = 0;
        _localBackupSelectedSkill = ApothecaryTrack.Gene;
        _hasLocalBackup = true;
        _inMultiplayerSession = false;
        RestoredOnServer = false;
        ResetTransient();
    }

    internal int PackState() => ApothecaryCatalog.PackState(_tiers, _modes);

    private void CaptureLocalBackup()
    {
        _localBackupPacked = PackState();
        _localBackupSelectedSkill = SelectedSkill;
        _hasLocalBackup = true;
    }

    private void ClearDormantTimers()
    {
        if (GetTier(ApothecaryTrack.Melee) <= 0 || GetMode(ApothecaryTrack.Melee) <= 0)
        {
            _primedExecutionTicks = 0;
            _counterFollowTicks = 0;
            _meleeHitCounter = 0;
        }
        if (GetTier(ApothecaryTrack.Implant) <= 0 || GetMode(ApothecaryTrack.Implant) <= 0)
        {
            _auspexPingTimer = 0;
            _reactorVentTimer = 0;
        }
    }

    internal void ApplyStateFromServer(int packed, ApothecaryTrack selected, int cd0, int cd1, int cd2, int cd3)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
        {
            if (!_hasLocalBackup)
                CaptureLocalBackup();
            _inMultiplayerSession = true;
        }

        ApothecaryCatalog.UnpackState(packed, _tiers, _modes);
        SelectedSkill = (uint)selected < ApothecaryCatalog.TrackCount ? selected : ApothecaryTrack.Gene;
        _cooldowns[0] = Math.Clamp(cd0, 0, ApothecaryCatalog.GeneSkillCooldown);
        _cooldowns[1] = Math.Clamp(cd1, 0, ApothecaryCatalog.MeleeSkillCooldown);
        _cooldowns[2] = Math.Clamp(cd2, 0, ApothecaryCatalog.ImplantSkillCooldown);
        _cooldowns[3] = Math.Clamp(cd3, 0, ApothecaryCatalog.PsySkillCooldown);
        EnsureValidSelectedSkill();
        ClearDormantTimers();

        if (Main.netMode == NetmodeID.SinglePlayer && !_inMultiplayerSession)
            CaptureLocalBackup();
    }

    internal void SetTierAndDefaultMode(ApothecaryTrack track, byte newTier)
    {
        int i = (int)track;
        if ((uint)i >= ApothecaryCatalog.TrackCount)
            return;
        newTier = (byte)Math.Clamp((int)newTier, 0, ApothecaryCatalog.MaxTier);
        if (newTier > _tiers[i])
        {
            bool wasZero = _tiers[i] == 0;
            _tiers[i] = newTier;
            if (wasZero && _modes[i] == 0)
                _modes[i] = 1;
            if (wasZero && GetTier(SelectedSkill) == 0)
                SelectedSkill = track;
            if (Main.netMode == NetmodeID.SinglePlayer && !_inMultiplayerSession)
                CaptureLocalBackup();
        }
    }

    internal bool SetModeAuthoritative(ApothecaryTrack track, byte mode)
    {
        int i = (int)track;
        if ((uint)i >= ApothecaryCatalog.TrackCount)
            return false;
        if (_tiers[i] == 0 && mode != 0)
            return false;
        byte clamped = (byte)Math.Clamp((int)mode, 0, ApothecaryCatalog.MaxMode(track));
        _modes[i] = clamped;
        ClearDormantTimers();
        if (Main.netMode == NetmodeID.SinglePlayer && !_inMultiplayerSession)
            CaptureLocalBackup();
        return true;
    }

    internal bool SelectSkillAuthoritative(ApothecaryTrack track)
    {
        int i = (int)track;
        if ((uint)i >= ApothecaryCatalog.TrackCount || _tiers[i] == 0)
            return false;
        SelectedSkill = track;
        if (Main.netMode == NetmodeID.SinglePlayer && !_inMultiplayerSession)
            CaptureLocalBackup();
        return true;
    }

    internal void SetCooldown(ApothecaryTrack track, int ticks)
    {
        int i = (int)track;
        if ((uint)i >= ApothecaryCatalog.TrackCount)
            return;
        _cooldowns[i] = Math.Clamp(ticks, 0, ApothecaryCatalog.SkillCooldown(track));
    }

    internal void TriggerCastVisual(ApothecaryTrack track, int manaSpent, bool armExecution)
    {
        _castFlashTrack = track;
        _castFlashTicks = 18;
        if (armExecution)
            _primedExecutionTicks = 180;
        if (manaSpent > 0 && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
        {
            Player.statMana = Math.Max(0, Player.statMana - manaSpent);
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
        }
    }

    internal bool CanUseRitualPulse() => _ritualPulseCooldown <= 0;
    internal void MarkRitualPulseUsed() => _ritualPulseCooldown = 120;

    internal void EnsureValidSelectedSkill()
    {
        if (GetTier(SelectedSkill) > 0)
            return;
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
        {
            if (_tiers[i] > 0)
            {
                SelectedSkill = (ApothecaryTrack)i;
                return;
            }
        }
    }

    // --- Character Save / Load ---

    public override void SaveData(TagCompound tag)
    {
        // While connected to (or disconnecting from) a multiplayer server, preserve the local SP character backup
        // so server-owned world progression never overwrites or mixes with the player's local .plr save.
        bool preserveLocalBackup = _hasLocalBackup && (_inMultiplayerSession || Main.netMode == NetmodeID.MultiplayerClient);
        int packedToSave = preserveLocalBackup ? _localBackupPacked : PackState();
        ApothecaryTrack skillToSave = preserveLocalBackup ? _localBackupSelectedSkill : SelectedSkill;
        if (!preserveLocalBackup)
            CaptureLocalBackup();

        tag["apothecaryVer"] = SaveVersion;
        tag["apothecaryPacked"] = packedToSave;
        tag["apothecarySkill"] = (int)skillToSave;
    }

    public override void LoadData(TagCompound tag)
    {
        Array.Clear(_tiers);
        Array.Clear(_modes);
        Array.Clear(_cooldowns);
        if (tag.ContainsKey("apothecaryPacked"))
            ApothecaryCatalog.UnpackState(tag.GetInt("apothecaryPacked"), _tiers, _modes);
        int sel = tag.GetInt("apothecarySkill");
        SelectedSkill = (uint)sel < ApothecaryCatalog.TrackCount ? (ApothecaryTrack)sel : ApothecaryTrack.Gene;
        EnsureValidSelectedSkill();
        CaptureLocalBackup();
        _inMultiplayerSession = false;
        ResetTransient();
    }

    private void ResetTransient()
    {
        _clottingIcd = 0;
        _counterFollowTicks = 0;
        _counterArcIcd = 0;
        _meleeHitCounter = 0;
        _primedExecutionTicks = 0;
        _auspexPingTimer = 0;
        _reactorVentTimer = 0;
        _ritualPulseCooldown = 0;
        _castFlashTicks = 0;
        _skillKeyHeld = false;
        _panelKeyHeld = false;
    }

    public override void OnEnterWorld()
    {
        ResetTransient();
        RestoredOnServer = false;
        SyncCounterplayBaselines();

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
        {
            // Keep local SP character progress backed up in memory and clear active runtime fields
            // until the server sends its authoritative world-owned progression for this character name.
            if (!_inMultiplayerSession)
            {
                if (!_hasLocalBackup)
                    CaptureLocalBackup();
                _inMultiplayerSession = true;
                Array.Clear(_tiers);
                Array.Clear(_modes);
                Array.Clear(_cooldowns);
                SelectedSkill = ApothecaryTrack.Gene;
            }
            // Request an authoritative state push from the server (read-only resync; value 0).
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SyncRestore, 0);
        }
        else if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (_inMultiplayerSession && _hasLocalBackup)
            {
                ApothecaryCatalog.UnpackState(_localBackupPacked, _tiers, _modes);
                SelectedSkill = _localBackupSelectedSkill;
                Array.Clear(_cooldowns);
                EnsureValidSelectedSkill();
            }
            _inMultiplayerSession = false;
            ModContent.GetInstance<ApothecarySystem>().RestoreSinglePlayerRecord(Player);
            CaptureLocalBackup();
        }
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server && Player is { active: true })
        {
            var sys = ModContent.GetInstance<ApothecarySystem>();
            if (!RestoredOnServer)
                sys.RestoreWorldRecordForServerPlayer(Player);
            sys.BroadcastPlayerState(Player, toWho);
        }
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if (RestoredOnServer)
                ModContent.GetInstance<ApothecarySystem>().RememberPlayerRecord(Player);
            Array.Clear(_tiers);
            Array.Clear(_modes);
            Array.Clear(_cooldowns);
            SelectedSkill = ApothecaryTrack.Gene;
        }
        RestoredOnServer = false;
        ResetTransient();
    }

    public override void OnRespawn()
    {
        ResetTransient();
        SyncCounterplayBaselines();
    }

    public override void UpdateDead()
    {
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
        {
            if (_cooldowns[i] > 0)
                _cooldowns[i]--;
        }
        if (_clottingIcd > 0) _clottingIcd--;
        if (_counterArcIcd > 0) _counterArcIcd--;
        if (_ritualPulseCooldown > 0) _ritualPulseCooldown--;
        _counterFollowTicks = 0;
        _primedExecutionTicks = 0;
        _castFlashTicks = 0;
        _auspexPingTimer = 0;
        _reactorVentTimer = 0;
    }

    private void SyncCounterplayBaselines()
    {
        var cp = Player.GetModPlayer<CounterplayPlayer>();
        _lastParries = cp.TotalParriesSucceeded;
        _lastRipostes = cp.TotalRipostesLanded;
        _lastGrazes = cp.TotalEvadeGrazes;
    }

    // --- Input Triggers ([C] Active Skill / Ritual Surge, [N] Apothecarion Console) ---

    private static bool IsUiInputBlocked(Player p)
    {
        if (Main.dedServ || !Main.hasFocus || Main.gameMenu || Main.drawingPlayerChat
            || Main.editSign || Main.editChest || Main.ingameOptionsWindow
            || Main.inFancyUI || PlayerInput.WritingText || Main.blockInput
            || Main.mapFullscreen || PlayerInput.CurrentlyRebinding)
            return true;
        if (p.talkNPC >= 0 || p.sign >= 0 || p.chest != -1)
            return true;
        return false;
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        if (IsUiInputBlocked(Player))
        {
            _skillKeyHeld = false;
            _panelKeyHeld = false;
            return;
        }

        bool panelDown = KeyLabels.IsDown(ApothecarySystem.PanelKeyName, Keys.N);
        bool panelPressed = panelDown && !_panelKeyHeld;
        _panelKeyHeld = panelDown;

        if (panelPressed)
        {
            ApothecaryHudSystem.TogglePanel();
            return;
        }

        bool skillDown = KeyLabels.IsDown(ApothecarySystem.SkillKeyName, Keys.C);
        bool skillPressed = skillDown && !_skillKeyHeld;
        _skillKeyHeld = skillDown;

        if (!skillPressed || Player.dead || Player.ghost || Player.CCed || Player.noItems)
            return;
        if (Main.playerInventory || Player.mouseInterface || ApothecaryHudSystem.PanelOpen)
            return;

        // During an active Psychic Awakening Rite, [C] triggers Harmonic Resonance Surge if near the ritual!
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (sys.AwakeningActive && Player.DistanceSQ(sys.AwakeningAnchor) <= ApothecarySystem.ArenaRadius * ApothecarySystem.ArenaRadius
            && sys.HasNearbyResonanceOrConduit(Player))
        {
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.RitualPulse, 0);
            return;
        }

        // Otherwise cast currently selected active Apothecary skill.
        if (HasAnyTrack)
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, 4);
    }

    // --- Tangible Progression Stats (Combinable Across All 4 Tracks, Zero Movement Conflict) ---

    public override void PostUpdateEquips()
    {
        if (Player.dead || Player.ghost)
            return;

        bool suited = Conquest.Suited(Player);

        // 1. Heavy Gene Therapy
        int geneTier = GetTier(ApothecaryTrack.Gene);
        int geneMode = GetMode(ApothecaryTrack.Gene);
        if (geneTier > 0 && geneMode > 0)
        {
            Player.statLifeMax2 += geneTier switch { 1 => 20, 2 => 45, _ => 75 };
            Player.statDefense += geneTier switch { 1 => 4, 2 => 9, _ => 15 };
            if (suited)
                Player.endurance += geneTier switch { 1 => 0.04f, 2 => 0.07f, _ => 0.10f };
            if (geneTier >= 2 && suited && Player.velocity.Y == 0f)
                Player.noKnockback = true;

            if (geneMode == 1) // Bulwark Carapace
            {
                Player.statDefense += geneTier * 2;
                Player.endurance += geneTier switch { 1 => 0.03f, 2 => 0.05f, _ => 0.08f };
            }
            else if (geneMode == 2) // Stimulant Gland (pure additive moveSpeed, never conflicts with PowerArmor)
            {
                int crit = geneTier switch { 1 => 6, 2 => 10, _ => 15 };
                Player.GetCritChance(DamageClass.Melee) += crit;
                Player.GetCritChance(DamageClass.Ranged) += crit;
                Player.moveSpeed += geneTier switch { 1 => 0.05f, 2 => 0.08f, _ => 0.12f };
            }
        }

        // 2. Melee Action Augments
        int meleeTier = GetTier(ApothecaryTrack.Melee);
        int meleeMode = GetMode(ApothecaryTrack.Melee);
        if (meleeTier > 0 && meleeMode > 0)
        {
            Player.GetDamage(DamageClass.Melee) += meleeTier switch { 1 => 0.08f, 2 => 0.14f, _ => 0.20f };
            Player.GetAttackSpeed(DamageClass.Melee) += meleeTier switch { 1 => 0.08f, 2 => 0.13f, _ => 0.18f };
            Player.GetArmorPenetration(DamageClass.Melee) += meleeTier * 6;

            if (meleeMode == 1) // Reflex Tempo
            {
                Player.GetAttackSpeed(DamageClass.Melee) += meleeTier switch { 1 => 0.06f, 2 => 0.10f, _ => 0.14f };
                Player.GetCritChance(DamageClass.Melee) += meleeTier switch { 1 => 6, 2 => 9, _ => 12 };
            }
            else if (meleeMode == 2) // Execution Rend
            {
                Player.GetArmorPenetration(DamageClass.Melee) += meleeTier switch { 1 => 5, 2 => 9, _ => 14 };
            }
        }

        // 3. Mechanical Pilot Implants
        int impTier = GetTier(ApothecaryTrack.Implant);
        int impMode = GetMode(ApothecaryTrack.Implant);
        if (impTier > 0 && impMode > 0)
        {
            float dmg = impTier switch { 1 => 0.06f, 2 => 0.11f, _ => 0.16f };
            int crit = impTier switch { 1 => 6, 2 => 10, _ => 14 };
            Player.GetDamage(DamageClass.Ranged) += dmg;
            Player.GetDamage(DamageClass.Summon) += dmg;
            Player.GetCritChance(DamageClass.Ranged) += crit;
            if (impTier >= 2)
                Player.statDefense += impTier == 2 ? 4 : 8;

            if (impMode == 1) // Auspex Gyro
            {
                Player.GetCritChance(DamageClass.Generic) += impTier switch { 1 => 4, 2 => 7, _ => 10 };
            }
            else if (impMode == 2) // Reactor Overlink
            {
                Player.GetDamage(DamageClass.Ranged) += impTier * 0.04f;
                Player.GetDamage(DamageClass.Summon) += impTier * 0.04f;
                Player.GetArmorPenetration(DamageClass.Generic) += impTier * 4;
            }

            // Direct Dreadnought / Imperial Knight synergy while piloting
            var pilot = Player.GetModPlayer<WalkerPilot>();
            if (pilot.Driving)
            {
                Player.statDefense += impTier switch { 1 => 6, 2 => 10, _ => 14 };
                if (impTier >= 2)
                    Player.endurance += impTier == 2 ? 0.06f : 0.10f;
            }
        }

        // 4. Psychic Discipline (Awakened)
        int psyTier = GetTier(ApothecaryTrack.Psy);
        int psyMode = GetMode(ApothecaryTrack.Psy);
        if (psyTier > 0 && psyMode > 0)
        {
            Player.statManaMax2 += psyTier * 40;
            Player.GetDamage(DamageClass.Magic) += psyTier switch { 1 => 0.10f, 2 => 0.17f, _ => 0.24f };
            Player.GetCritChance(DamageClass.Magic) += psyTier switch { 1 => 6, 2 => 11, _ => 16 };
            Player.manaRegenBonus += psyTier * 4;
            if (psyTier >= 2 && Player.statMana >= Player.statManaMax2 * 0.4f)
                Player.endurance += 0.06f;
            if (psyTier >= 3)
                Player.GetArmorPenetration(DamageClass.Magic) += 10;

            if (psyMode == 1 && Player.statMana >= Player.statManaMax2 * 0.2f) // Telekinesis
            {
                Player.statDefense += 2 + psyTier * 4;
                Player.noKnockback = true;
            }
            else if (psyMode == 2) // Pyromancy
            {
                Player.GetDamage(DamageClass.Magic) += psyTier switch { 1 => 0.05f, 2 => 0.09f, _ => 0.14f };
            }
            else if (psyMode == 3) // Divination
            {
                Player.GetCritChance(DamageClass.Generic) += psyTier switch { 1 => 6, 2 => 10, _ => 15 };
                Player.detectCreature = true;
            }
        }
    }

    public override void UpdateLifeRegen()
    {
        int geneTier = GetTier(ApothecaryTrack.Gene);
        if (geneTier > 0 && GetMode(ApothecaryTrack.Gene) > 0)
        {
            Player.lifeRegen += geneTier switch { 1 => 2, 2 => 4, _ => 7 };
        }
    }

    // --- Counterplay & Combat Hooks ---

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (modifiers.PvP || !modifiers.Dodgeable)
            return;

        // Gene Bulwark synergy: halves the extra damage taken if caught in CounterplayPlayer parry whiff recovery!
        int geneTier = GetTier(ApothecaryTrack.Gene);
        if (geneTier >= 1 && GetMode(ApothecaryTrack.Gene) == 1
            && Player.GetModPlayer<CounterplayPlayer>().IsParryWhiffRecovering)
        {
            modifiers.IncomingDamageMultiplier *= 0.90f;
        }
    }

    public override void PostHurt(Player.HurtInfo info)
    {
        if (Player.dead || Player.ghost || info.PvP)
            return;

        // Belisarian Furnace (Gene Tier 3): emergency bio-surge once every 75s when knocked below 30% HP!
        if (GetTier(ApothecaryTrack.Gene) >= 3 && GetMode(ApothecaryTrack.Gene) > 0
            && Player.statLife > 0 && Player.statLife <= Player.statLifeMax2 * 0.30f
            && !Player.HasBuff<ApothecaryFurnaceCooldownBuff>())
        {
            Player.AddBuff(ModContent.BuffType<ApothecaryFurnaceCooldownBuff>(), ApothecaryCatalog.FurnaceCooldownTicks);
            Player.AddBuff(ModContent.BuffType<ApothecaryGeneSurgeBuff>(), 300);
            Player.ClearBuff(BuffID.Bleeding);
            Player.ClearBuff(BuffID.Poisoned);
            Player.ClearBuff(BuffID.OnFire);
            Player.ClearBuff(BuffID.OnFire3);

            int heal = Math.Max(30, Player.statLifeMax2 / 4);
            Player.Heal(heal);

            if (Player.whoAmI == Main.myPlayer)
            {
                int dmg = Math.Max(20, (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(90));
                Projectile.NewProjectile(
                    Player.GetSource_FromThis("wh40k_apothecary"),
                    Player.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<ApothecaryBioPulse>(),
                    dmg,
                    9f,
                    Player.whoAmI);
            }
            if (!Main.dedServ)
                BattleEffects.Kick(Player.Center, 4.2f, 800f);
        }
    }

    private void ApplyMeleeAugmentModifiers(NPC target, ref NPC.HitModifiers modifiers)
    {
        int meleeTier = GetTier(ApothecaryTrack.Melee);
        int meleeMode = GetMode(ApothecaryTrack.Melee);
        if (meleeTier <= 0 || meleeMode <= 0)
            return;

        if (meleeMode == 2 && target.life <= target.lifeMax * 0.5f)
            modifiers.SourceDamage *= 1f + (meleeTier switch { 1 => 0.08f, 2 => 0.14f, _ => 0.20f });

        if (_counterFollowTicks > 0 && meleeTier >= 2)
            modifiers.ArmorPenetration += 10f;

        if (_primedExecutionTicks > 0)
        {
            modifiers.SetCrit();
            modifiers.SourceDamage *= 1.35f;
        }
    }

    private void TriggerMeleeAugmentOnHit(NPC target, bool fromApothecaryProj)
    {
        if (fromApothecaryProj || target == null || !target.active)
            return;

        bool isDummy = target.type == NPCID.TargetDummy;
        int meleeTier = GetTier(ApothecaryTrack.Melee);
        int meleeMode = GetMode(ApothecaryTrack.Melee);
        if (meleeTier <= 0 || meleeMode <= 0)
            return;

        if (_primedExecutionTicks > 0)
            _primedExecutionTicks = 0;

        if (meleeMode == 2 && !isDummy)
            target.AddBuff(ModContent.BuffType<ApothecarySunderedDebuff>(), 240);

        bool spawnArc = false;
        if (_counterFollowTicks > 0 && meleeTier >= 2 && _counterArcIcd <= 0)
        {
            spawnArc = true;
            _counterFollowTicks = 0;
            _counterArcIcd = 28;
            if (meleeTier >= 3 && !isDummy && Main.netMode != NetmodeID.MultiplayerClient)
                _cooldowns[(int)ApothecaryTrack.Melee] = Math.Max(0, _cooldowns[(int)ApothecaryTrack.Melee] - 84);
        }
        else if (meleeTier >= 3 && _counterArcIcd <= 0)
        {
            _meleeHitCounter++;
            if (_meleeHitCounter >= 4)
            {
                _meleeHitCounter = 0;
                spawnArc = true;
                _counterArcIcd = 28;
            }
        }

        if (spawnArc && Player.whoAmI == Main.myPlayer)
        {
            Vector2 dir = (target.Center - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);
            int baseDmg = 34 + meleeTier * 20;
            int dmg = Math.Max(1, (int)Player.GetTotalDamage(DamageClass.Melee).ApplyTo(baseDmg));
            Projectile.NewProjectile(
                Player.GetSource_FromThis("wh40k_apothecary"),
                Player.Center + dir * 16f,
                dir * 13.5f,
                ModContent.ProjectileType<ApothecaryCleaveArc>(),
                dmg,
                5f,
                Player.whoAmI);
        }
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (item != null && item.DamageType.CountsAsClass(DamageClass.Melee))
            ApplyMeleeAugmentModifiers(target, ref modifiers);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (item != null && item.DamageType.CountsAsClass(DamageClass.Melee))
            TriggerMeleeAugmentOnHit(target, fromApothecaryProj: false);
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (proj == null)
            return;
        if (proj.DamageType.CountsAsClass(DamageClass.Melee) && proj.type != ModContent.ProjectileType<ApothecaryCleaveArc>())
            ApplyMeleeAugmentModifiers(target, ref modifiers);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj == null || target == null || !target.active)
            return;

        bool isDummy = target.type == NPCID.TargetDummy;
        if (proj.DamageType.CountsAsClass(DamageClass.Melee))
            TriggerMeleeAugmentOnHit(target, fromApothecaryProj: proj.type == ModContent.ProjectileType<ApothecaryCleaveArc>());

        // Psy Pyromancy passive burn on magic projectile hits
        if (GetTier(ApothecaryTrack.Psy) > 0 && GetMode(ApothecaryTrack.Psy) == 2
            && proj.DamageType.CountsAsClass(DamageClass.Magic) && !isDummy)
        {
            target.AddBuff(BuffID.OnFire3, 180);
        }

        // Pilot Implant Tier 3: Walker hits automatically apply Auspex Lock
        if (GetTier(ApothecaryTrack.Implant) >= 3 && GetMode(ApothecaryTrack.Implant) > 0
            && Player.GetModPlayer<WalkerPilot>().Driving && !isDummy)
        {
            target.AddBuff(ModContent.BuffType<ApothecaryAuspexDebuff>(), 240);
        }
    }

    // --- Per-Tick Maintenance: Cooldowns, Counterplay Transitions, Plasma Cooling & Walker Synergy ---

    public override void PostUpdate()
    {
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
        {
            if (_cooldowns[i] > 0)
                _cooldowns[i]--;
        }
        if (_clottingIcd > 0) _clottingIcd--;
        if (_counterFollowTicks > 0) _counterFollowTicks--;
        if (_counterArcIcd > 0) _counterArcIcd--;
        if (_primedExecutionTicks > 0) _primedExecutionTicks--;
        if (_ritualPulseCooldown > 0) _ritualPulseCooldown--;
        if (_castFlashTicks > 0) _castFlashTicks--;

        if (Player.dead || Player.ghost)
            return;

        // 1. Observe CounterplayPlayer events (Parry / Riposte / Evade Graze) cleanly without modifying CounterplayPlayer.cs
        var cp = Player.GetModPlayer<CounterplayPlayer>();
        bool parriedNow = cp.TotalParriesSucceeded > _lastParries;
        bool ripostedNow = cp.TotalRipostesLanded > _lastRipostes;
        bool grazedNow = cp.TotalEvadeGrazes > _lastGrazes;
        _lastParries = cp.TotalParriesSucceeded;
        _lastRipostes = cp.TotalRipostesLanded;
        _lastGrazes = cp.TotalEvadeGrazes;

        if (parriedNow || ripostedNow || grazedNow)
        {
            // Gene Tier 2+ Larraman Clotting on Parry/Riposte
            int geneTier = GetTier(ApothecaryTrack.Gene);
            if ((parriedNow || ripostedNow) && geneTier >= 2 && GetMode(ApothecaryTrack.Gene) > 0 && _clottingIcd <= 0)
            {
                _clottingIcd = 240;
                Player.Heal(geneTier >= 3 ? 22 : 12);
            }

            // Melee Tier 2+ Counterplay Follow-Through + Reflex Tempo buff
            int meleeTier = GetTier(ApothecaryTrack.Melee);
            if (meleeTier >= 1 && GetMode(ApothecaryTrack.Melee) > 0)
            {
                if (meleeTier >= 2)
                    _counterFollowTicks = 150;
                if (GetMode(ApothecaryTrack.Melee) == 1)
                    Player.AddBuff(ModContent.BuffType<ApothecaryReflexBuff>(), 150);
            }

            // Psy Tier 3 Counterplay Mana & Cooldown refund
            if ((parriedNow || grazedNow) && GetTier(ApothecaryTrack.Psy) >= 3 && GetMode(ApothecaryTrack.Psy) > 0)
            {
                int restore = Math.Min(35, Player.statManaMax2 - Player.statMana);
                if (restore > 0)
                {
                    Player.statMana += restore;
                    if (Player.whoAmI == Main.myPlayer)
                        Player.ManaEffect(restore);
                }
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    _cooldowns[(int)ApothecaryTrack.Psy] = Math.Max(0, _cooldowns[(int)ApothecaryTrack.Psy] - 120);
                    if (Main.netMode == NetmodeID.Server)
                        ModContent.GetInstance<ApothecarySystem>().BroadcastPlayerState(Player, Player.whoAmI);
                }
            }
        }

        // 2. Mechanical Pilot Implant ongoing systems (Plasma cooling, Walker battery/heat/sortie/refit, Auspex Servo-Skull)
        int impTier = GetTier(ApothecaryTrack.Implant);
        int impMode = GetMode(ApothecaryTrack.Implant);
        if (impTier > 0 && impMode > 0)
        {
            // Faster Plasma cooling on foot
            var wp = Player.GetModPlayer<WarhammerPlayer>();
            if (wp.PlasmaHeat > 0f && wp.HeatDecayDelay == 0)
            {
                float extraCool = impTier switch { 1 => 0.08f, 2 => 0.14f, _ => 0.22f };
                wp.PlasmaHeat = Math.Max(0f, wp.PlasmaHeat - extraCool);
            }

            var pilot = Player.GetModPlayer<WalkerPilot>();
            if (pilot.Driving)
            {
                // Extra Walker battery charge (every 2 ticks to avoid exceeding FullCharge smoothly)
                if (Main.GameUpdateCount % 2 == 0)
                {
                    int extraBatt = impTier + (impMode == 1 ? 1 : 0);
                    pilot.Battery = Math.Min(WalkerPilot.FullCharge, pilot.Battery + extraBatt);
                }
                // Extra heat dissipation
                if (pilot.Heat > 0 && Main.GameUpdateCount % (impMode == 1 ? 10 : 16) == 0)
                    pilot.Heat = Math.Max(0, pilot.Heat - 1);

                // Sortie endurance extension (Tier 2: +15%, Tier 3: +25%)
                if (impTier >= 2 && Main.GameUpdateCount % (impTier == 2 ? 7 : 4) == 0)
                    pilot.Timer++;

                // Reactor Overlink Mode (2): periodic shock discharge when Walker Heat >= 50
                if (impMode == 2 && pilot.Heat >= 50)
                {
                    _reactorVentTimer++;
                    if (_reactorVentTimer >= 150)
                    {
                        _reactorVentTimer = 0;
                        if (Player.whoAmI == Main.myPlayer)
                        {
                            int dmg = Math.Max(20, (int)Player.GetTotalDamage(DamageClass.Ranged).ApplyTo(45 + impTier * 18));
                            Projectile.NewProjectile(
                                Player.GetSource_FromThis("wh40k_apothecary"),
                                Player.Center,
                                Vector2.Zero,
                                ModContent.ProjectileType<ApothecaryBioPulse>(),
                                dmg,
                                5f,
                                Player.whoAmI);
                        }
                    }
                }
                else
                {
                    _reactorVentTimer = 0;
                }
            }
            else
            {
                _reactorVentTimer = 0;
                // Faster Walker Refit & RadioDelay recharge between deployments
                int shavePeriod = impTier switch { 1 => 7, 2 => 4, _ => 3 };
                if (Main.GameUpdateCount % (uint)shavePeriod == 0)
                {
                    if (pilot.Refit > 1) pilot.Refit--;
                    if (pilot.RadioDelay > 1) pilot.RadioDelay--;
                }
            }

            // Tier 3 Servo-Skull Auspex periodic target-lock ping (server/SP authoritative)
            if (impTier >= 3 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _auspexPingTimer++;
                if (_auspexPingTimer >= 90)
                {
                    _auspexPingTimer = 0;
                    NPC best = null;
                    float bestDistSq = 480f * 480f;
                    foreach (NPC n in Main.ActiveNPCs)
                    {
                        if (!n.CanBeChasedBy() || n.friendly || n.type == NPCID.TargetDummy)
                            continue;
                        float d = Vector2.DistanceSquared(Player.Center, n.Center);
                        if (d < bestDistSq)
                        {
                            bestDistSq = d;
                            best = n;
                        }
                    }
                    if (best != null)
                        best.AddBuff(ModContent.BuffType<ApothecaryAuspexDebuff>(), 180);
                }
            }
            else
            {
                _auspexPingTimer = 0;
            }
        }
        else
        {
            _reactorVentTimer = 0;
            _auspexPingTimer = 0;
        }
    }
}
