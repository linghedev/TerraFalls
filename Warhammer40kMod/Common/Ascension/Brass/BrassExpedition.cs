using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 14 Expedition: Brass/Blood Domain Final Avatar ("Crucible of Brass" under the Murdered Sun).
/// Win bit 8, requires Conquest.Won(2).
/// Server/SP authoritative lifecycle, 4-phase arena choreography, Phase IV real annihilation timer &amp;
/// visible Allied Gunline reinforcement, full late-join NetSend/NetReceive, and zero tile mutation.
/// </summary>
public sealed class BrassExpedition : Expedition
{
    public const int AssignedChannel = 14;
    public const int WinBit = 8;
    public const int GateBit = 2;

    public const int ArenaRadius = 1760;
    public const int VisualRadius = 2480;
    public const int WithdrawalLimit = 420;       // 7s fail-safe withdrawal when arena empty
    public const int IntroDuration = 540;         // 9.0s staged playable entrance
    public const int DefeatDuration = 210;        // 3.5s staged shatter/collapse
    public const int RestoreDuration = 150;       // 2.5s restoration fade to natural sky
    public const int AnnihilationBaseTicks = 2700;// 45.0s real Phase IV annihilation countdown
    public const int BroadsidePushbackTicks = 480;// +8.0s pushed back per Allied Gunline broadside
    public const float RefugeHalfWidth = 84f;
    public const float GunlineFlankOffset = 376f;

    public static BrassExpedition Instance => ModContent.GetInstance<BrassExpedition>();

    public override int Channel => AssignedChannel;
    public override bool IsBattle => State.Active;

    internal BrassBattleState State;
    private int _syncCooldown;
    private int _slagCooldown;
    private int _skySwordCooldown;
    private int _gunlineShotCooldown;
    private int _broadsideCooldown;
    private int _host = -1;
    private int _localSlagHurtCooldown;
    private int _skyBellowsCooldown;

    internal bool Active => State.Active;

    internal bool InVisualRange => !Main.dedServ && !Main.gameMenu && Main.LocalPlayer is { active: true } lp
        && Active && lp.DistanceSQ(State.Center) < VisualRadius * VisualRadius;

    internal NPC Boss => (uint)State.BossIndex < Main.maxNPCs
        && Main.npc[State.BossIndex] is { active: true } n
        && n.type == ModContent.NPCType<BrassAvatar>()
        ? n : null;

    internal bool IsInsideRefuge(Vector2 worldPos)
    {
        if (State.Phase is not (BrassPhase.Phase2Shatter or BrassPhase.Phase3SkyEngine or BrassPhase.Phase4FinalStand))
            return false;
        return MathF.Abs(worldPos.X - State.RefugeLeftX) <= RefugeHalfWidth
            || MathF.Abs(worldPos.X - State.RefugeRightX) <= RefugeHalfWidth;
    }

    internal bool IsInsideBannerZone(Vector2 worldPos)
    {
        if (State.Phase != BrassPhase.Phase4FinalStand || State.GunlineDeploy < 0.7f)
            return false;
        float lx = State.Center.X - GunlineFlankOffset;
        float rx = State.Center.X + GunlineFlankOffset;
        return (MathF.Abs(worldPos.X - lx) <= 104f || MathF.Abs(worldPos.X - rx) <= 104f)
            && MathF.Abs(worldPos.Y - State.Center.Y) <= 180f;
    }

    private void ResetState()
    {
        State = default;
        _host = -1;
        State.BossIndex = -1;
        _syncCooldown = 0;
        _slagCooldown = 0;
        _skySwordCooldown = 0;
        _gunlineShotCooldown = 0;
        _broadsideCooldown = 0;
        _localSlagHurtCooldown = 0;
        _skyBellowsCooldown = 0;
    }

    public override void ClearWorld() => ResetState();
    public override void OnWorldUnload() => ResetState();

    public override string Status(Player p, int value)
    {
        if (!Conquest.Won(GateBit))
            return Words.Text("Ascension.Brass.StatusLocked");

        if (!Active)
            return Words.Text(Conquest.Won(WinBit) ? "Ascension.Brass.StatusCleared" : "Ascension.Brass.StatusReady");

        return State.Phase switch
        {
            BrassPhase.Intro => Words.Text(Conquest.Won(WinBit) ? "Ascension.Brass.StatusIntroSkip" : "Ascension.Brass.StatusIntro"),
            BrassPhase.Phase1Duel => Words.Text("Ascension.Brass.StatusP1"),
            BrassPhase.Phase2Shatter => State.SlagTideTick > 0
                ? Words.Text("Ascension.Brass.StatusP2Tide")
                : Words.Text("Ascension.Brass.StatusP2"),
            BrassPhase.Phase3SkyEngine => State.SkySwordTick is > 0 and <= 115
                ? Words.Text("Ascension.Brass.StatusP3Sword")
                : Words.Text("Ascension.Brass.StatusP3"),
            BrassPhase.Phase4FinalStand => State.GunlineCharge >= 50f
                ? Words.Text("Ascension.Brass.StatusP4Ready", Math.Max(0, (State.AnnihilationTicks + 59) / 60))
                : Words.Text("Ascension.Brass.StatusP4", Math.Max(0, (State.AnnihilationTicks + 59) / 60)),
            BrassPhase.Defeat or BrassPhase.Restoring => Words.Text(State.VictoryOutcome ? "Ascension.Brass.StatusWon" : "Ascension.Brass.StatusRetreat"),
            _ => Words.Text("Ascension.Brass.StatusReady")
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p is not { active: true, dead: false, ghost: false })
            return;

        if (action == 3)
        {
            if (!Active || State.Ending || !Nearby(p)) return;
            if (p.whoAmI != _host && _host >= 0 && Nearby(Main.player[_host])) return;
            FailEncounter(annihilation: false);
            return;
        }
        if (action == 0)
        {
            HandleStartOrSkip(p, value);
            return;
        }

        if (action == 1)
        {
            HandleManualClashFocus(p);
            return;
        }

        if (action == 2)
        {
            HandleGunlineOrder(p);
        }
    }

    private void HandleStartOrSkip(Player p, int value)
    {
        if (!Conquest.Won(GateBit))
        {
            Words.Tell(p, "Ascension.Brass.NeedBlood", Color.Orange);
            return;
        }

        if (Active)
        {
            if (State.Phase == BrassPhase.Intro && Nearby(p))
            {
                if (!Conquest.Won(WinBit))
                {
                    Words.Tell(p, "Ascension.Brass.IntroNoSkipFirst", BrassPalette.BrassLight);
                    return;
                }
                if (State.PhaseTick < IntroDuration - 72)
                {
                    State.PhaseTick = IntroDuration - 72;
                    Words.Announce("Ascension.Brass.IntroSkipped", BrassPalette.BrassLight);
                    BroadcastSnapshot();
                }
                return;
            }
            Words.Tell(p, "Ascension.Brass.Busy", Color.Orange);
            return;
        }

        if (Conquest.Busy || !Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Brass.Busy", Color.Orange);
            return;
        }

        if (!p.ZoneOverworldHeight || !Crusade.Ground(p.Bottom, out Vector2 center, 44, 72)
            || !WorldGen.InWorld((int)(center.X / 16f), (int)(center.Y / 16f), 70))
        {
            Words.Tell(p, "Ascension.Brass.NeedSurface", Color.Orange);
            return;
        }

        BeginEncounter(p, center, skipIntro: value == 1 && Conquest.Won(WinBit));
    }

    private void BeginEncounter(Player caller, Vector2 center, bool skipIntro)
    {
        ushort nextSerial = (ushort)(State.Serial + 1);
        if (nextSerial == 0) nextSerial = 1;

        ResetState();
        State.Phase = BrassPhase.Intro;
        State.PhaseTick = skipIntro ? IntroDuration - 72 : 0;
        State.Age = skipIntro ? IntroDuration - 72 : 0;
        State.Center = center;
        _host = caller.whoAmI;
        State.Serial = nextSerial;
        State.Fade = skipIntro ? 0.85f : 0.02f;
        State.RefugeLeftX = center.X - 310f;
        State.RefugeRightX = center.X + 310f;
        State.AnnihilationMaxTicks = AnnihilationBaseTicks;
        State.AnnihilationTicks = AnnihilationBaseTicks;

        Vector2 spawnPos = center + new Vector2(0f, -240f);
        int idx = NPC.NewNPC(new EntitySource_WorldEvent("TerraFalls.Brass"),
            (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<BrassAvatar>(), Target: caller.whoAmI);
        if ((uint)idx >= Main.maxNPCs)
        {
            ResetState();
            Words.Tell(caller, "Ascension.Brass.Busy", Color.Orange);
            return;
        }

        NPC boss = Main.npc[idx];
        boss.netUpdate = true;
        State.BossIndex = idx;

        Words.Announce("Ascension.Brass.Awaken", BrassPalette.BloodBright);
        if (Conquest.Won(WinBit) && !skipIntro)
            Words.Tell(caller, "Ascension.Brass.SkipHint", BrassPalette.BrassLight);

        BroadcastPhaseCue(BrassPhase.Intro);
        BroadcastSnapshot();
        Conquest.SyncWorld();
    }

    private void HandleManualClashFocus(Player p)
    {
        if (!Active || State.Ending || !Nearby(p))
        {
            Words.Tell(p, "Ascension.Brass.FocusOutOfBattle", Color.Orange);
            return;
        }

        var bp = p.GetModPlayer<BrassPlayer>();
        if (!bp.TryActivateClashFocusServer())
        {
            Words.Tell(p, "Ascension.Brass.FocusCooling", BrassPalette.BrassLight,
                Math.Max(1, (bp.ClashFocusCooldown + 59) / 60));
            return;
        }

        BroadcastFocusState(p.whoAmI, bp.ClashFocusTicks, bp.ClashFocusCooldown);
        if (Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ)
            PlayFocusLocalFx(p);
    }

    private void HandleGunlineOrder(Player p)
    {
        if (!Active || State.Phase != BrassPhase.Phase4FinalStand || !Nearby(p))
        {
            Words.Tell(p, "Ascension.Brass.GunlineUnavailable", Color.Orange);
            return;
        }

        if (State.GunlineDeploy < 0.8f)
        {
            Words.Tell(p, "Ascension.Brass.GunlineDeploying", BrassPalette.AllyCyan);
            return;
        }

        if (State.GunlineCharge < 50f || _broadsideCooldown > 0)
        {
            Words.Tell(p, "Ascension.Brass.GunlineCharging", BrassPalette.AllyCyan, (int)MathF.Floor(State.GunlineCharge));
            return;
        }

        TriggerAlliedBroadside(p);
    }

    private bool Nearby(Player p) => p is { active: true, dead: false, ghost: false }
        && p.DistanceSQ(State.Center) <= ArenaRadius * ArenaRadius;

    private Player FindClosestDefender(out int count)
    {
        Player best = null;
        float bestDist = float.MaxValue;
        count = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            count++;
            float d = p.DistanceSQ(State.Center);
            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        return best;
    }

    internal void OnBossPhaseReached(BrassPhase nextPhase)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Ending) return;
        if (nextPhase <= State.Phase) return;

        State.Phase = nextPhase;
        State.PhaseTick = 0;
        State.SlagTideTick = 0;
        State.SkySwordTick = 0;

        switch (nextPhase)
        {
            case BrassPhase.Phase2Shatter:
                _slagCooldown = 260;
                Words.Announce("Ascension.Brass.Phase2Call", BrassPalette.SlagOrange);
                break;
            case BrassPhase.Phase3SkyEngine:
                _skySwordCooldown = 210;
                _skyBellowsCooldown = 140;
                Words.Announce("Ascension.Brass.Phase3Call", BrassPalette.BloodBright);
                break;
            case BrassPhase.Phase4FinalStand:
                State.AnnihilationMaxTicks = AnnihilationBaseTicks;
                State.AnnihilationTicks = AnnihilationBaseTicks;
                State.GunlineDeploy = 0f;
                State.GunlineCharge = 28f;
                _gunlineShotCooldown = 165;
                _broadsideCooldown = 90;
                _skySwordCooldown = 290;
                Words.Announce("Ascension.Brass.Phase4Call", BrassPalette.ParryGold);
                break;
        }

        BroadcastPhaseCue(nextPhase);
        BroadcastSnapshot();
    }

    internal void OnBossDefeatStarted()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Ending) return;

        State.Phase = BrassPhase.Defeat;
        State.PhaseTick = 0;
        State.VictoryOutcome = true;
        State.SlagTideTick = 0;
        State.SkySwordTick = 0;
        State.GoldenSignTicks = 0;
        State.StaggerTicks = 0;
        RetireBrassProjectiles(includeFriendly: false);
        Words.Announce("Ascension.Brass.CollapseCall", BrassPalette.ParryGold);
        BroadcastPhaseCue(BrassPhase.Defeat);
        BroadcastSnapshot();
    }

    internal void OnBossDefeatFinished(Vector2 deathPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active) return;

        RetireBrassProjectiles(includeFriendly: true);

        bool anyClean = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.ghost || p.DistanceSQ(State.Center) > ArenaRadius * ArenaRadius) continue;
            if (!Conquest.Clean(p)) continue;
            anyClean = true;
            Conquest.Give(p, ModContent.ItemType<BrassAnvilHeart>(), 1);
        }

        if (anyClean)
        {
            Conquest.Win(WinBit, State.Center);
            var src = new EntitySource_WorldEvent("TerraFalls.BrassReward");
            Item.NewItem(src, (int)deathPos.X - 12, (int)deathPos.Y - 12, 24, 24,
                ModContent.ItemType<BloodEmber>(), Main.rand.Next(4, 8));
            Item.NewItem(src, (int)deathPos.X - 12, (int)deathPos.Y - 12, 24, 24,
                ModContent.ItemType<CeramiteBar>(), Main.rand.Next(4, 7));
            Words.Announce("Ascension.Brass.VictoryCall", Color.Gold);
        }
        else
        {
            Words.Announce("Ascension.Brass.VictoryNoReward", Color.LightGray);
        }

        State.Phase = BrassPhase.Restoring;
        State.PhaseTick = 0;
        State.BossIndex = -1;
        State.VictoryOutcome = true;

        BroadcastSimpleOp(BrassPacketOp.VictorySalute, deathPos);
        BroadcastSnapshot();
    }

    internal void NotifyClashDeflected(Player deflectingPlayer, Vector2 clashPos, int bonusGunlineCharge = 35, bool staggerBoss = true)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Ending) return;

        if (deflectingPlayer is { active: true, dead: false })
        {
            int buffType = ModContent.BuffType<BrassTemperedBuff>();
            deflectingPlayer.AddBuff(buffType, 300);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.AddPlayerBuff, number: deflectingPlayer.whoAmI, number2: buffType, number3: 300);
            var bp = deflectingPlayer.GetModPlayer<BrassPlayer>();
            if (bp.ClashFocusTicks > 0)
            {
                bp.ApplyClashFocusSuccess();
                BroadcastFocusState(deflectingPlayer.whoAmI, 0, bp.ClashFocusCooldown);
            }
        }

        if (staggerBoss && Boss is { ModNPC: BrassAvatar avatar })
            avatar.TriggerClashStagger();

        if (State.Phase == BrassPhase.Phase4FinalStand && State.GunlineDeploy >= 0.7f)
        {
            State.GunlineCharge = Math.Min(100f, State.GunlineCharge + bonusGunlineCharge);
            if (State.GunlineCharge >= 100f && _broadsideCooldown == 0)
                TriggerAlliedBroadside(deflectingPlayer);
        }

        BroadcastSimpleOp(BrassPacketOp.ClashFx, clashPos);
        BroadcastSnapshot();
    }

    internal void NotifyChainShattered(Vector2 chainPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Ending) return;

        if (State.Phase == BrassPhase.Phase4FinalStand && State.GunlineDeploy >= 0.7f)
        {
            State.GunlineCharge = Math.Min(100f, State.GunlineCharge + 18f);
            if (State.GunlineCharge >= 100f && _broadsideCooldown == 0)
                TriggerAlliedBroadside(null);
        }

        BroadcastSimpleOp(BrassPacketOp.ClashFx, chainPos);
    }

    internal void NotifySkySwordCracked(Vector2 crackPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Ending) return;

        State.SkyRecoilTicks = 48;
        if (Boss is { ModNPC: BrassAvatar avatar, dontTakeDamage: false })
        {
            // The returning disk has already hit the boss. Cracking the sword
            // opens a punish window without applying that same impact a second time.
            avatar.TriggerClashStagger(shortStagger: false);
        }

        BroadcastSimpleOp(BrassPacketOp.ClashFx, crackPos);
        BroadcastSnapshot();
    }

    private void TriggerAlliedBroadside(Player caller)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || State.Phase != BrassPhase.Phase4FinalStand)
            return;

        float powerRatio = Math.Clamp(State.GunlineCharge / 100f, 0.5f, 1f);
        int pushback = (int)MathF.Round(BroadsidePushbackTicks * powerRatio);
        State.AnnihilationTicks = Math.Min(State.AnnihilationMaxTicks, State.AnnihilationTicks + pushback);
        State.GunlineCharge = 0f;
        State.BroadsideFlashTick = 42;
        State.GuardBrokenTicks = 240; // 4 seconds of broken armor & lifted DPS cap
        State.SkyRecoilTicks = 56;
        _broadsideCooldown = 135;

        if (Boss is { active: true } boss)
        {
            if (boss.ModNPC is BrassAvatar avatar)
                avatar.TriggerClashStagger(shortStagger: true);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 gunPos = new(State.Center.X + side * GunlineFlankOffset, State.Center.Y - 38f);
                for (int shot = 0; shot < 3; shot++)
                {
                    Vector2 origin = gunPos + new Vector2(side * (shot * 24f - 24f), -shot * 12f);
                    Vector2 vel = (boss.Center - origin).SafeNormalize(Vector2.UnitX * -side) * (20f + shot * 2f);
                    Projectile.NewProjectile(
                        new EntitySource_WorldEvent("TerraFalls.BrassGunline"),
                        origin,
                        vel,
                        ModContent.ProjectileType<BrassGunlineSalvoProj>(),
                        260,
                        0f,
                        Main.myPlayer,
                        1f, // heavy broadside beam/shell
                        boss.whoAmI
                    );
                }
            }
        }

        Words.Announce("Ascension.Brass.BroadsideFired", BrassPalette.AllyCyan, (pushback + 30) / 60);
        BroadcastSimpleOp(BrassPacketOp.GunlineBroadsideFx, State.Center);
        BroadcastSnapshot();
    }

    private void FailEncounter(bool annihilation)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Phase == BrassPhase.Restoring)
            return;

        if (Boss is { active: true } boss)
            BattleOrigin.Remove(boss);

        RetireBrassProjectiles(includeFriendly: true);

        if (annihilation)
        {
            Words.Announce("Ascension.Brass.AnnihilationWipe", BrassPalette.BloodBright);
            BroadcastSimpleOp(BrassPacketOp.AnnihilationDetonate, State.Center);
            if (Main.netMode == NetmodeID.SinglePlayer)
                ApplyLocalAnnihilationBlast();
        }
        else
        {
            Words.Announce("Ascension.Brass.WithdrawCall", Color.LightSalmon);
        }

        State.Phase = BrassPhase.Restoring;
        State.PhaseTick = 0;
        State.BossIndex = -1;
        State.VictoryOutcome = false;
        State.SlagTideTick = 0;
        State.SkySwordTick = 0;
        State.GoldenSignTicks = 0;
        State.StaggerTicks = 0;
        BroadcastSnapshot();
    }

    /// <summary>
    /// Scoped cleanup: retires ONLY Brass module projectiles. Never kills unrelated player or world projectiles.
    /// </summary>
    internal static void RetireBrassProjectiles(bool includeFriendly)
    {
        int tDeflect = ModContent.ProjectileType<BrassDeflectableProj>();
        int tChain = ModContent.ProjectileType<BrassChainProj>();
        int tSword = ModContent.ProjectileType<BrassSkySwordProj>();
        int tSlag = ModContent.ProjectileType<BrassSlagProj>();
        int tGun = ModContent.ProjectileType<BrassGunlineSalvoProj>();

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            bool match = p.type == tDeflect || p.type == tChain || p.type == tSword || p.type == tSlag
                || (includeFriendly && p.type == tGun);
            if (!match) continue;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
            p.active = false;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        // Client-side local environmental hazard check (Slag Tide) and smooth interpolation
        if (!Main.dedServ)
            UpdateClientLocalEffects();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            AdvanceClientVisualClocks();
            return;
        }

        // Server / Singleplayer authoritative update
        State.Age++;
        State.PhaseTick++;
        if (State.SkyRecoilTicks > 0) State.SkyRecoilTicks--;
        if (State.GunlineSalvoTick > 0) State.GunlineSalvoTick--;
        if (State.BroadsideFlashTick > 0) State.BroadsideFlashTick--;
        if (State.GuardBrokenTicks > 0) State.GuardBrokenTicks--;
        if (_broadsideCooldown > 0) _broadsideCooldown--;

        if (State.Phase == BrassPhase.Restoring)
        {
            State.Fade = MathHelper.Clamp(1f - State.PhaseTick / (float)RestoreDuration, 0f, 1f);
            State.FissureSplit = MathF.Max(0f, State.FissureSplit - 0.015f);
            State.SkyEngineRise = MathF.Max(0f, State.SkyEngineRise - 0.014f);
            State.GunlineDeploy = MathF.Max(0f, State.GunlineDeploy - 0.016f);
            if (State.PhaseTick >= RestoreDuration)
            {
                ResetState();
                BroadcastSnapshot();
                Conquest.SyncWorld();
            }
            return;
        }

        State.Fade = MathHelper.Clamp(State.Age / 75f, 0f, 1f);

        if (State.Phase == BrassPhase.Defeat)
        {
            State.FissureSplit = MathF.Max(0f, State.FissureSplit - 0.008f);
            State.SkyEngineRise = MathF.Max(0f, State.SkyEngineRise - 0.009f);
            if (State.PhaseTick > 110)
                State.GunlineDeploy = MathF.Max(0f, State.GunlineDeploy - 0.012f);
            if (Boss == null)
                OnBossDefeatFinished(State.Center);
            return;
        }

        // Verify boss is still present
        NPC boss = Boss;
        if (boss == null)
        {
            FailEncounter(annihilation: false);
            return;
        }

        // Mirror boss stagger/golden-sign telemetry into shared state for HUD & Sky
        if (boss.ModNPC is BrassAvatar avatar)
        {
            State.GoldenSignTicks = avatar.GoldenSignActive ? 12 : 0;
            State.StaggerTicks = avatar.StaggerTicks;
        }

        // Fail-safe withdrawal if all players leave or die
        Player defender = FindClosestDefender(out int defenderCount);
        if (defender == null)
        {
            if (++State.AwayTicks >= WithdrawalLimit)
            {
                FailEncounter(annihilation: false);
                return;
            }
            if (State.AwayTicks % 20 == 1)
                BroadcastSnapshot();
            return;
        }
        State.AwayTicks = 0;

        // Phase-specific choreography
        switch (State.Phase)
        {
            case BrassPhase.Intro:
                if (State.PhaseTick >= IntroDuration)
                {
                    State.Phase = BrassPhase.Phase1Duel;
                    State.PhaseTick = 0;
                    Words.Announce("Ascension.Brass.Phase1Call", BrassPalette.ParryGold);
                    BroadcastPhaseCue(BrassPhase.Phase1Duel);
                    BroadcastSnapshot();
                }
                break;

            case BrassPhase.Phase2Shatter:
                State.FissureSplit = MathHelper.Clamp(State.FissureSplit + 0.014f, 0f, 1f);
                UpdateSlagTideCycle();
                break;

            case BrassPhase.Phase3SkyEngine:
                State.FissureSplit = 1f;
                State.SkyEngineRise = MathHelper.Clamp(State.SkyEngineRise + 0.012f, 0f, 1f);
                UpdateSlagTideCycle(slower: true);
                UpdateSkyEngineInterventions(defender);
                break;

            case BrassPhase.Phase4FinalStand:
                State.FissureSplit = 1f;
                State.SkyEngineRise = 1f;
                UpdatePhase4FinalStand(defender, boss);
                break;
        }

        if (++_syncCooldown >= 15)
        {
            _syncCooldown = 0;
            BroadcastSnapshot();
        }
    }

    private void UpdateSlagTideCycle(bool slower = false)
    {
        if (State.SlagTideTick > 0)
        {
            State.SlagTideTick++;
            if (State.SlagTideTick == 151)
                BroadcastSimpleOp(BrassPacketOp.SkySwordFx, new Vector2(State.Center.X, State.Center.Y - 24f));
            if (State.SlagTideTick > 215)
            {
                State.SlagTideTick = 0;
                _slagCooldown = slower ? 660 : 480;
            }
            return;
        }

        if (--_slagCooldown <= 0)
        {
            State.SlagTideTick = 1;
            Words.Announce("Ascension.Brass.SlagTideWarn", BrassPalette.SlagOrange);
            BroadcastSnapshot();
        }
    }

    private void UpdateSkyEngineInterventions(Player target)
    {
        if (State.SkySwordTick > 0)
        {
            State.SkySwordTick++;
            if (State.SkySwordTick >= 220)
            {
                State.SkySwordTick = 0;
                _skySwordCooldown = Main.expertMode ? 330 : 400;
            }
        }
        else if (State.SkyEngineRise >= 0.75f && --_skySwordCooldown <= 0)
        {
            float clampedX = MathHelper.Clamp(target.Center.X, State.Center.X - 540f, State.Center.X + 540f);
            State.SkySwordTargetX = clampedX;
            State.SkySwordTick = 1;

            int swordDmg = Main.expertMode ? 46 : 36;
            Projectile.NewProjectile(
                new EntitySource_WorldEvent("TerraFalls.BrassSkySword"),
                new Vector2(clampedX, State.Center.Y),
                Vector2.Zero,
                ModContent.ProjectileType<BrassSkySwordProj>(),
                swordDmg,
                0f,
                Main.myPlayer,
                State.Center.Y
            );
            Words.Announce("Ascension.Brass.SkySwordWarn", BrassPalette.ParryGold);
            BroadcastSnapshot();
        }

        // Distant sky bellows volley (includes 1 deflectable golden furnace core!)
        if (State.SkyEngineRise >= 0.8f && --_skyBellowsCooldown <= 0)
        {
            _skyBellowsCooldown = Main.expertMode ? 270 : 320;
            int count = Main.expertMode ? 5 : 4;
            for (int i = 0; i < count; i++)
            {
                float frac = (i / (float)(count - 1)) * 2f - 1f;
                Vector2 start = new(State.Center.X + frac * 520f, State.Center.Y - 560f);
                Vector2 aim = (target.Center - start).SafeNormalize(Vector2.UnitY);
                if (i == count / 2)
                {
                    // Center core is a Golden-Sign Deflectable Furnace Core!
                    Projectile.NewProjectile(
                        new EntitySource_WorldEvent("TerraFalls.BrassSkyVolley"),
                        start,
                        aim * 9.5f,
                        ModContent.ProjectileType<BrassDeflectableProj>(),
                        Main.expertMode ? 36 : 28,
                        0f,
                        Main.myPlayer,
                        1f, // 1 = furnace core style
                        State.BossIndex
                    );
                }
                else
                {
                    Projectile.NewProjectile(
                        new EntitySource_WorldEvent("TerraFalls.BrassSkyVolley"),
                        start,
                        aim * 8.2f,
                        ModContent.ProjectileType<BrassSlagProj>(),
                        Main.expertMode ? 32 : 26,
                        0f,
                        Main.myPlayer,
                        1f // sky ember
                    );
                }
            }
        }
    }

    private void UpdatePhase4FinalStand(Player defender, NPC boss)
    {
        // Visible Allied Gunline breaks in at 2.0s into Phase IV
        if (State.PhaseTick == 120)
        {
            Words.Announce("Ascension.Brass.GunlineArrive", BrassPalette.AllyCyan);
            BroadcastPhaseCue(BrassPhase.Phase4FinalStand);
        }

        if (State.PhaseTick >= 120)
            State.GunlineDeploy = MathHelper.Clamp(State.GunlineDeploy + 0.018f, 0f, 1f);

        // Real annihilation countdown!
        if (State.PhaseTick > 90 && State.StaggerTicks == 0)
        {
            State.AnnihilationTicks = Math.Max(0, State.AnnihilationTicks - 1);
            if (State.AnnihilationTicks == 0)
            {
                FailEncounter(annihilation: true);
                return;
            }
        }

        // Interactive Allied Gunline charging & autonomous fire support
        if (State.GunlineDeploy >= 0.75f)
        {
            float chargeRate = 0.055f; // gentle baseline charge
            foreach (Player p in Main.ActivePlayers)
            {
                if (!Nearby(p)) continue;
                if (IsInsideBannerZone(p.Center))
                    chargeRate += 0.36f; // rallying at the Allied Banner charges rapidly!
            }
            State.GunlineCharge = Math.Min(100f, State.GunlineCharge + chargeRate);

            // Auto-fire Full Broadside at 100% charge so pure spatial/attack players never miss the payoff!
            if (State.GunlineCharge >= 100f && _broadsideCooldown == 0)
            {
                TriggerAlliedBroadside(defender);
            }

            // Regular visible allied tracer fire from both flanks every ~2.2s
            if (--_gunlineShotCooldown <= 0)
            {
                _gunlineShotCooldown = 132;
                State.GunlineSalvoTick = 20;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 origin = new(State.Center.X + side * GunlineFlankOffset, State.Center.Y - 34f);
                    Vector2 vel = (boss.Center - origin).SafeNormalize(Vector2.UnitX * -side) * 22f;
                    Projectile.NewProjectile(
                        new EntitySource_WorldEvent("TerraFalls.BrassGunline"),
                        origin,
                        vel,
                        ModContent.ProjectileType<BrassGunlineSalvoProj>(),
                        115,
                        0f,
                        Main.myPlayer,
                        0f, // standard las-tracer salvo
                        boss.whoAmI
                    );
                }
            }
        }

        // Periodic Giant Sky Sword threat in Phase IV too
        if (State.SkySwordTick > 0)
        {
            State.SkySwordTick++;
            if (State.SkySwordTick >= 220)
            {
                State.SkySwordTick = 0;
                _skySwordCooldown = 420;
            }
        }
        else if (--_skySwordCooldown <= 0)
        {
            float clampedX = MathHelper.Clamp(defender.Center.X, State.Center.X - 500f, State.Center.X + 500f);
            State.SkySwordTargetX = clampedX;
            State.SkySwordTick = 1;
            Projectile.NewProjectile(
                new EntitySource_WorldEvent("TerraFalls.BrassSkySword"),
                new Vector2(clampedX, State.Center.Y),
                Vector2.Zero,
                ModContent.ProjectileType<BrassSkySwordProj>(),
                Main.expertMode ? 48 : 38,
                0f,
                Main.myPlayer,
                State.Center.Y
            );
            BroadcastSnapshot();
        }
    }

    private void AdvanceClientVisualClocks()
    {
        State.Age++;
        State.PhaseTick++;
        if (State.SkyRecoilTicks > 0) State.SkyRecoilTicks--;
        if (State.GunlineSalvoTick > 0) State.GunlineSalvoTick--;
        if (State.BroadsideFlashTick > 0) State.BroadsideFlashTick--;
        if (State.GuardBrokenTicks > 0) State.GuardBrokenTicks--;
        if (State.SlagTideTick > 0 && State.SlagTideTick < 215) State.SlagTideTick++;
        if (State.SkySwordTick > 0 && State.SkySwordTick < 220) State.SkySwordTick++;
        if (State.Phase == BrassPhase.Phase4FinalStand && State.PhaseTick > 90 && State.StaggerTicks == 0 && State.AnnihilationTicks > 0)
            State.AnnihilationTicks--;
    }

    private void UpdateClientLocalEffects()
    {
        if (_localSlagHurtCooldown > 0) _localSlagHurtCooldown--;

        Player lp = Main.LocalPlayer;
        if (!InVisualRange || lp.dead || lp.ghost) return;

        // Ambient domain lighting around the arena center
        if (BattleEffects.Options.ShowBattleSky)
        {
            float glow = State.Fade * (BattleEffects.Reduced ? 0.35f : 0.65f);
            Lighting.AddLight(State.Center - Vector2.UnitY * 48f, 0.95f * glow, 0.30f * glow, 0.14f * glow);
        }

        // Phase II+ Slag Tide eruption damage (strictly outside Refuge Wards and near split ground!)
        if (State.SlagTideTick is >= 152 and <= 208 && _localSlagHurtCooldown == 0)
        {
            bool withinArenaX = MathF.Abs(lp.Center.X - State.Center.X) <= 820f;
            bool nearCrackedFloor = lp.Bottom.Y >= State.Center.Y - 120f && lp.Top.Y <= State.Center.Y + 140f;
            if (withinArenaX && nearCrackedFloor && !IsInsideRefuge(lp.Center))
            {
                _localSlagHurtCooldown = 26;
                var reason = PlayerDeathReason.ByCustomReason(
                    NetworkText.FromKey(Words.Root + "Ascension.Brass.DeathSlagTide", lp.name));
                int dmg = Main.masterMode ? 88 : Main.expertMode ? 72 : 52;
                lp.Hurt(reason, dmg, 0);
            }
        }
    }

    private void ApplyLocalAnnihilationBlast()
    {
        if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true, dead: false, ghost: false } lp)
            return;
        if (lp.DistanceSQ(State.Center) > ArenaRadius * ArenaRadius) return;

        BattleEffects.Play("Overload", State.Center, 1f, -0.35f, 1);
        BattleEffects.Play("Strike", State.Center, 1f, -0.45f, 1);
        BattleEffects.Kick(State.Center, 10f, 2200f);
        var reason = PlayerDeathReason.ByCustomReason(
            NetworkText.FromKey(Words.Root + "Ascension.Brass.DeathAnnihilation", lp.name));
        lp.Hurt(reason, 9999, 0, dodgeable: false);
    }

    // --- Full late-join & real-time multiplayer sync ---

    public override void NetSend(BinaryWriter writer) => State.Write(writer);

    public override void NetReceive(BinaryReader reader) => State = BrassBattleState.Read(reader);

    private void BroadcastSnapshot()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(AssignedChannel);
        pkt.Write((byte)BrassPacketOp.Snapshot);
        State.Write(pkt);
        pkt.Send();
    }

    private void BroadcastPhaseCue(BrassPhase phase)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayPhaseAudio(phase);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(AssignedChannel);
        pkt.Write((byte)BrassPacketOp.PhaseTransitionFx);
        pkt.Write((byte)phase);
        pkt.Send();
    }

    private void BroadcastSimpleOp(BrassPacketOp op, Vector2 pos)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlaySimpleFx(op, pos);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(AssignedChannel);
        pkt.Write((byte)op);
        pkt.Write(pos.X);
        pkt.Write(pos.Y);
        pkt.Send();
    }

    private void BroadcastFocusState(int whoAmI, int focusTicks, int focusCooldown)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(AssignedChannel);
        pkt.Write((byte)BrassPacketOp.FocusState);
        pkt.Write((byte)whoAmI);
        pkt.Write((ushort)Math.Clamp(focusTicks, 0, ushort.MaxValue));
        pkt.Write((ushort)Math.Clamp(focusCooldown, 0, ushort.MaxValue));
        pkt.Send();
    }

    public override void Read(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        var op = (BrassPacketOp)reader.ReadByte();
        switch (op)
        {
            case BrassPacketOp.Snapshot:
                State = BrassBattleState.Read(reader);
                break;

            case BrassPacketOp.PhaseTransitionFx:
                PlayPhaseAudio((BrassPhase)reader.ReadByte());
                break;

            case BrassPacketOp.FocusState:
            {
                int who = reader.ReadByte();
                int ticks = reader.ReadUInt16();
                int cd = reader.ReadUInt16();
                if ((uint)who < Main.maxPlayers && Main.player[who] is { active: true } p)
                {
                    var bp = p.GetModPlayer<BrassPlayer>();
                    bp.ClashFocusTicks = ticks;
                    bp.ClashFocusCooldown = cd;
                    if (ticks > 0) PlayFocusLocalFx(p);
                }
                break;
            }

            case BrassPacketOp.ClashFx:
            case BrassPacketOp.GunlineBroadsideFx:
            case BrassPacketOp.SkySwordFx:
            case BrassPacketOp.AnnihilationDetonate:
            case BrassPacketOp.VictorySalute:
            {
                Vector2 pos = new(reader.ReadSingle(), reader.ReadSingle());
                PlaySimpleFx(op, pos);
                break;
            }
        }
    }

    private static void PlayFocusLocalFx(Player p)
    {
        if (Main.dedServ) return;
        BattleEffects.Play("Lock", p.Center, 0.62f, 0.25f, 2);
        BattleEffects.Burst(p.Center, BrassPalette.ParryGold, 10, 4.2f);
    }

    private void PlayPhaseAudio(BrassPhase phase)
    {
        if (Main.dedServ || Main.gameMenu || !InVisualRange) return;
        Vector2 c = State.Center;
        switch (phase)
        {
            case BrassPhase.Intro:
                BattleEffects.Play("Toll", c, 0.90f, -0.35f, 2);
                BattleEffects.Play("Rift", c, 0.72f, -0.28f, 2);
                BattleEffects.Kick(c, 5.5f, 1800f);
                break;
            case BrassPhase.Phase1Duel:
                BattleEffects.Play("Hammer", c, 0.92f, -0.15f, 2);
                BattleEffects.Play("Roar", c, 0.85f, -0.12f, 2);
                BattleEffects.Kick(c, 7f, 1800f);
                break;
            case BrassPhase.Phase2Shatter:
                BattleEffects.Play("Hammer", c, 1f, -0.30f, 2);
                BattleEffects.Play("Burst", c, 0.88f, -0.25f, 2);
                BattleEffects.Kick(c, 9f, 1900f);
                EngineEffects.SpawnShockwave(c, 24f, 340f, BrassPalette.SlagOrange, BrassPalette.ParryGold, 28, grounded: true);
                break;
            case BrassPhase.Phase3SkyEngine:
                BattleEffects.Play("Toll", c, 0.95f, -0.45f, 2);
                BattleEffects.Play("Overload", c, 0.85f, -0.28f, 2);
                BattleEffects.Kick(c, 8f, 2000f);
                break;
            case BrassPhase.Phase4FinalStand:
                BattleEffects.Play("Alarm", c, 0.82f, -0.05f, 2);
                BattleEffects.Play("Honours", c, 0.80f, 0.08f, 2);
                BattleEffects.Kick(c, 7f, 1900f);
                break;
            case BrassPhase.Defeat:
                BattleEffects.Play("Split", c, 0.95f, -0.22f, 2);
                BattleEffects.Play("Hammer", c, 0.88f, -0.35f, 2);
                BattleEffects.Kick(c, 8.5f, 1900f);
                break;
        }
    }

    private void PlaySimpleFx(BrassPacketOp op, Vector2 pos)
    {
        if (Main.dedServ || Main.gameMenu) return;
        switch (op)
        {
            case BrassPacketOp.ClashFx:
                BattleEffects.Play("Shield", pos, 0.88f, 0.14f, 3);
                BattleEffects.Play("Hammer", pos, 0.78f, 0.22f, 3);
                BattleEffects.Burst(pos, BrassPalette.ParryGold, 22, 7.5f);
                BattleEffects.Kick(pos, 5.5f, 1400f);
                EngineEffects.SpawnShockwave(pos, 12f, 130f, BrassPalette.ParryGold, BrassPalette.ParryCore, 16, grounded: false);
                break;

            case BrassPacketOp.GunlineBroadsideFx:
                BattleEffects.Play("Honours", pos, 0.86f, 0.14f, 2);
                BattleEffects.Play("Las", pos, 0.88f, -0.18f, 3);
                BattleEffects.Play("Missile", pos, 0.78f, -0.10f, 2);
                BattleEffects.Kick(pos, 7f, 1800f);
                break;

            case BrassPacketOp.SkySwordFx:
                BattleEffects.Play("Burst", pos, 0.86f, -0.28f, 2);
                BattleEffects.Kick(pos, 6.5f, 1800f);
                EngineEffects.SpawnDebris(pos, 18, 4f, 10f, BrassPalette.IronMid, BrassPalette.SlagOrange, -6f);
                break;

            case BrassPacketOp.AnnihilationDetonate:
                ApplyLocalAnnihilationBlast();
                break;

            case BrassPacketOp.VictorySalute:
                BattleEffects.Play("Victory", pos, 0.92f, 0.04f, 2);
                BattleEffects.Play("Honours", pos, 0.82f, 0.12f, 2);
                BattleEffects.Burst(pos, BrassPalette.ParryGold, 36, 9.5f);
                BattleEffects.Kick(pos, 7.5f, 1800f);
                break;
        }
    }
}
