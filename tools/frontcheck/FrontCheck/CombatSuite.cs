using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Doctrines;

namespace FrontCheck;

// A separate smoke test for playability, with a fresh player/world copy per chapter.
// Only the arena and loadout are set up. After the bell the controller sends the same
// mouse/movement inputs as a local player and can consume ordinary healing potions.
// No ApplyDamageToNPC, scripted invincibility, NPC mutations or progress writes.
public sealed partial class SingleFrontLab
{
    private bool _shoot, _salvo, _alternate, _liveBoarded, _liveBreach;
    private int _minHp = int.MaxValue, _damageTaken, _bossHits, _actualDamage, _heals;
    private int _defenseTicks, _bossTicks, _gazeEscape, _sweepDir = 1, _liveTrophy;
    private Act _lastAct;
    private TrophyBaseline _liveRewardBase;
    private readonly Dictionary<string, int> _sources = new();
    private readonly Dictionary<string, int> _shots = new();
    private int _lastFire, _lastHit, _retaps;
    private bool _fireGapRecorded;
    private bool HoldTrigger => Guard.Mode == "sustained";
    private int _lastDuelShot, _duelShotCount, _longestGap, _liveHoldTicks;
    private bool Eye => Guard.Mode == "combat_a" || HoldTrigger;
    private string BossName => Eye ? "LordOfChange" : "HiveTyrant";

    private static int Resolve(string name) => ModContent.Find<ModItem>("Warhammer40kMod/" + name).Type;

    private void SetUpFighter()
    {
        Guard.RegisterTestAid("Flat arena, normal surface daylight, late-game 500 HP character and supplied equipment. Aim and movement are scripted.");
        _arenaX = Main.spawnTileX + 140;
        _arenaY = (int)Main.worldSurface - 32;
        _origin = new Vector2(_arenaX * 16 + 8, _arenaY * 16);
        _cameraTarget = _origin - Vector2.UnitY * 40;
        FrontHelpers.FlattenArena(_arenaX, _arenaY);
        FrontHelpers.SetDaytime();
        Main.mapStyle = 0;
        Main.GameZoomTarget = 1f;
        Main.hideUI = false;
        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        ResetPlayerToOrigin();
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedLifeFruit = 20;
        Pilot.statLife = Pilot.statLifeMax = 500;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statMana = Pilot.statManaMax = 200;
        int[] gear = {
            Resolve("TerminatorHelmet"), Resolve("TerminatorBreastplate"), Resolve("TerminatorGreaves"),
            ItemID.LightningBoots, ItemID.RangerEmblem, ItemID.AvengerEmblem, ItemID.DestroyerEmblem, ItemID.CharmofMyths
        };
        for (int slot = 0; slot < gear.Length; slot++) Pilot.armor[slot] = new Item(gear[slot]);
        Pilot.inventory[0] = new Item(Resolve(Eye ? "ShiftingEye" : "BroodFang"));
        Pilot.inventory[1] = new Item(Resolve("GaussFlayer"));
        Pilot.inventory[2] = new Item(ItemID.GreaterHealingPotion, 5);
        Pilot.selectedItem = 0;
        _liveTrophy = Resolve(Eye ? "VigilPrism" : "BroodMortar");
        _liveRewardBase = FrontHelpers.CaptureTrophyBaseline(_liveTrophy, Pilot, false);
        if (!PublicLookup.TryMountType("ImperialKnight", out _imperialKnightMountType))
            throw new InvalidOperationException("Missing ImperialKnight");
        if (ChapterApi.Victories != 0 || ChapterApi.Scene.Story != Chapter.None || _liveRewardBase.PreTotal != 0)
            throw new InvalidOperationException("Combat must start from a clean copy");
        SetStage("combat_ready");
        Guard.Log("loadout", new { gear, weapon = Pilot.inventory[1].ModItem.Name, startingHp = Pilot.statLife, potions = 5 });
    }

    internal void CountShot(Projectile p)
    {
        if (!Running || !Guard.IsCombat || p.owner != Pilot.whoAmI || !p.friendly || p.damage <= 0 ||
            p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        _shots[name] = _shots.GetValueOrDefault(name) + 1;
        _lastFire = _tick;
        if (HoldTrigger && _lastAct == Act.Duel && name == "FieldRay")
        {
            if (_duelShotCount != 0) _longestGap = Math.Max(_longestGap, _tick - _lastDuelShot);
            _lastDuelShot = _tick;
            _duelShotCount++;
        }
    }

    internal void CountAttack(Projectile projectile, NPC npc, int actual)
    {
        if (!Running || !Guard.IsCombat || projectile.owner != Pilot.whoAmI ||
            npc.ModNPC?.Mod.Name != "Warhammer40kMod" || actual <= 0) return;
        _lastHit = _tick;
        string name = projectile.ModProjectile?.Name ?? "vanilla";
        _sources[name] = _sources.GetValueOrDefault(name) + actual;
        if (npc.ModNPC.Name != BossName) return;
        _actualDamage += actual;
        _bossHits++;
        if (_bossHits == 1 || _bossHits % 30 == 0)
            Guard.Log("boss_hit", new { source = name, actual, npc.life, npc.lifeMax, hits = _bossHits, total = _actualDamage });
    }

    internal void CountHurt(int amount)
    {
        if (!Running || !Guard.IsCombat) return;
        _damageTaken += amount;
        if (amount > 12) Guard.Log("hurt", new { amount, hp = Pilot.statLife, phase = ChapterApi.Scene.Phase.ToString() });
    }

    private NPC SelectEnemy()
    {
        NPC target = null;
        float score = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC?.Mod.Name != "Warhammer40kMod" || n.ModNPC.Name == "MirrorShard" ||
                !n.CanBeChasedBy(Pilot) || !Collision.CanHitLine(Pilot.Center, 1, 1, n.Center, 1, 1)) continue;
            float d = n.Distance(Pilot.Center);
            float cost = n.boss ? d * .42f : d;
            if (cost < score) { target = n; score = cost; }
        }
        return target;
    }

    private void WalkTo(float x)
    {
        float dx = x - Pilot.Center.X - Pilot.velocity.X * 3.3f;
        _ctrlMoveLeft = dx < -8;
        _ctrlMoveRight = dx > 8;
    }

    private void CombatMovement(ChapterScene s)
    {
        if (Eye && s.Phase == Act.Duel)
        {
            if (s.Breach > 0 && !_liveBreach)
            {
                _liveBreach = true;
                Guard.RequestStill("combat_a_reflection");
            }
            if (s.GazeTick is >= 73 and < 119)
            {
                if (s.GazeTick == 73) _gazeEscape = Pilot.Center.X < s.Center.X ? 1 : -1;
                DriveRapidStrafe(_gazeEscape, s.GazeTick - 73);
                return;
            }
            NPC shard = PickBestMirrorShard(Pilot.Center);
            if (shard != null && s.GazeTick < 73)
            {
                WalkTo(shard.Center.X);
                return;
            }
        }
        if (!Eye && s.Phase == Act.Siege)
        {
            if (s.LeftLife is > 0 and < 75) { WalkTo(s.Left.X); return; }
            if (s.RightLife is > 0 and < 75) { WalkTo(s.Right.X); return; }
        }
        float span = s.Phase == Act.Siege ? 235 : 310;
        if (Pilot.Center.X > s.Center.X + span) _sweepDir = -1;
        if (Pilot.Center.X < s.Center.X - span) _sweepDir = 1;
        WalkTo(s.Center.X + (span + 54) * _sweepDir);
        if (s.Phase == Act.Duel && s.Tick % 102 < 15) _ctrlJump = true;
    }

    private void TickCombat()
    {
        ResetControls();
        _shoot = _salvo = _alternate = false;
        if (_tick == 1) { SetUpFighter(); return; }
        if (_tick > 18500 || Pilot.dead)
        {
            FinishCombat(false, Pilot.dead ? "player_defeated" : "time_limit");
            return;
        }

        var s = ChapterApi.Scene;
        _minHp = Math.Min(_minHp, Pilot.statLife);
        if (_tick is 89 or 91 or 93 or 100 or 130)
            Guard.Log("combat_use", new
            {
                frame = _tick, item = Pilot.HeldItem.ModItem?.Name, Pilot.selectedItem,
                Pilot.itemAnimation, Pilot.itemTime, Pilot.controlUseItem, Pilot.altFunctionUse,
                Pilot.ZoneOverworldHeight, Pilot.noItems, Pilot.CCed, Pilot.mouseInterface, y = (int)Pilot.Bottom.Y
            });
        if (_tick is >= 90 and <= 92 && s.Story == Chapter.None)
        {
            // Alt-use goes through Terraria's ordinary item check, including use time.
            _aimWorld = Pilot.Center + new Vector2(105, -35);
            _shoot = _alternate = true;
        }
        if (_tick > 170 && s.Story == Chapter.None)
        {
            FinishCombat(false, "chapter_not_started");
            return;
        }
        if (s.Story == Chapter.None) return;
        if (s.Practice || s.Story != (Eye ? Chapter.Vigil : Chapter.Brood))
        {
            FinishCombat(false, "unexpected_chapter_mode");
            return;
        }
        if (s.Phase != _lastAct)
        {
            _stage = "combat_" + s.Phase;
            _lastAct = s.Phase;
            Guard.Log("combat_phase", new { story = s.Story.ToString(), phase = s.Phase.ToString(), s.Age, Pilot.statLife,
                Pilot.statLifeMax2, Pilot.statDefense, _actualDamage, _damageTaken, s.Kills, s.Quota });
        }
        if (s.Phase == Act.Lost) { FinishCombat(false, "objective_lost"); return; }
        if (s.Phase == Act.Won)
        {
            if (s.Tick == 10) Guard.RequestStill(Guard.Mode + "_victory");
            if (s.Tick >= 45 && !Guard.HasPendingStills) FinishCombat(true, "victory");
            return;
        }
        if (_tick % 120 == 0) WriteDiagnosticHeartbeat();
        if (Pilot.itemAnimation == 0 && Pilot.itemTime == 0) Pilot.selectedItem = 1;
        if (Pilot.statLife < Pilot.statLifeMax2 - 160 && Pilot.potionDelay == 0 && Pilot.inventory[2].stack > 0)
        {
            int before = Pilot.statLife;
            Pilot.QuickHeal();
            if (Pilot.statLife > before) _heals++;
        }
        if (!Eye)
        {
            FrontHelpers.KnightKey(s.Phase == Act.Descent && s.Tick == 155);
            if (FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType)) _liveBoarded = true;
        }
        if (s.Phase is not (Act.Siege or Act.Duel)) return;
        if (s.Phase == Act.Siege) _defenseTicks++;
        else _bossTicks++;
        CombatMovement(s);
        var target = SelectEnemy();
        if (target != null)
        {
            // Field Ray fires instantly. Lead moving targets only with the Knight cannon.
            bool riding = FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType);
            float lead = riding ? Math.Min(13, Pilot.Distance(target.Center) / 19f) : 0;
            _aimWorld = target.Center + target.velocity * lead;
            // Aim along the line to the target, away from the clickable inventory
            // and Codex. Re-press fire if the game interrupts a sustained burst.
            Vector2 offset = _aimWorld - Pilot.Center;
            if (!riding && offset.Length() > 210)
                _aimWorld = Pilot.Center + offset.SafeNormalize(Vector2.UnitX) * 210;
            bool retap = !HoldTrigger && !riding && _tick - _lastFire > 42 && _tick % 20 == 0;
            if (retap) _retaps++;
            _shoot = !retap;
            if (!riding && _tick - _lastHit > 180 && s.Tick > 235 && !_fireGapRecorded)
            {
                _fireGapRecorded = true;
                Guard.RequestStill(Guard.Mode + "_aim_gap");
                Guard.Log("combat_aim_gap", new { shots = _shots, pilot = Pilot.Center.ToString(),
                    target = target.Center.ToString(), cursor = _aimWorld.ToString(),
                    Pilot.itemTime, Pilot.itemAnimation, Pilot.CCed, Pilot.noItems, Pilot.mouseInterface,
                    Pilot.releaseUseItem, Pilot.altFunctionUse, codex = ModContent.GetInstance<DoctrineUISystem>().Open });
            }
            _salvo = riding && (s.Tick % 34) < 4;
        }
        if (HoldTrigger)
        {
            // Keep the cursor in the field of play. The normal camera follows
            // the pilot, so aiming up never hits a HUD control in the corner.
            if (target == null) _aimWorld = Pilot.Center + new Vector2(146 * Pilot.direction, -42);
            _shoot = true;
            if (s.Phase == Act.Duel)
            {
                _liveHoldTicks++;
                if (_duelShotCount > 0) _longestGap = Math.Max(_longestGap, _tick - _lastDuelShot);
                if (_longestGap > 240 || (_duelShotCount == 0 && _liveHoldTicks > 240))
                {
                    Guard.Log("held_trigger_stalled", new { _liveHoldTicks, _longestGap,
                        Pilot.itemAnimation, Pilot.itemTime, Pilot.controlUseItem, Pilot.releaseUseItem,
                        Pilot.altFunctionUse, Pilot.noItems, Pilot.CCed, Pilot.mouseInterface,
                        Pilot.silence, Pilot.cursed, Pilot.stoned, Main.mouseX, Main.mouseY });
                    FinishCombat(false, "continuous_fire_interrupted");
                    return;
                }
            }
        }
        if (HoldTrigger || FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType))
        {
            // WalkerPilot samples mouse buttons before the lab's SetControls callback.
            Main.mouseLeft = Pilot.controlUseItem = _shoot;
            Main.mouseRight = Pilot.controlUseTile = _salvo;
            PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = _shoot;
            PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = _salvo;
        }
        if (_tick % 300 == 0)
            Guard.Log("combat_state", new { s.Age, s.Kills, s.Quota, hp = Pilot.statLife,
                Pilot.itemAnimation, Pilot.itemTime, Pilot.mouseInterface, Pilot.releaseUseItem,
                codex = ModContent.GetInstance<DoctrineUISystem>().Open,
                lastFire = _lastFire, lastHit = _lastHit, fired = _shots, retaps = _retaps,
                pilotX = (int)(Pilot.Center.X - s.Center.X), aim = target?.ModNPC?.Name, gun = Pilot.HeldItem.ModItem?.Name,
                enemyHp = target?.life, bossHits = _bossHits, actual = _actualDamage,
                inflicted = _sources, mounted = _liveBoarded, healing = _heals, s.LeftLife, s.RightLife, s.Threat });
        if (s.Phase == Act.Siege && s.Tick == 380) Guard.RequestStill(Guard.Mode + "_defense");
        if (s.Phase == Act.Duel && s.Tick == 240) Guard.RequestStill(Guard.Mode + "_duel");
    }

    private void FinishCombat(bool victory, string reason)
    {
        var reward = FrontHelpers.AuditTrophy(_liveRewardBase, Pilot, _origin, false);
        bool awarded = ChapterApi.Victories == (Eye ? 1 : 2) && reward.ExactOneNew;
        int gauss = _sources.GetValueOrDefault("FieldRay");
        int shells = _sources.GetValueOrDefault("CannonShell");
        Guard.RecordCheck("combat_formal_victory", victory && !Pilot.dead,
            $"{reason} life={Pilot.statLife}, minimum={_minHp}, incoming={_damageTaken}, heals={_heals}");
        ChapterScene final = ChapterApi.Scene;
        Guard.RecordCheck("combat_quota", final.Quota == (Eye ? 10 : 15) && final.Kills == final.Quota,
            $"credited={final.Kills}, required={final.Quota}");
        Guard.RecordCheck("combat_wave_fire", _defenseTicks > 0 && gauss > 0,
            $"defenseTicks={_defenseTicks}, fieldRayDamage={gauss}");
        Guard.RecordCheck("combat_boss_projectiles", _bossTicks > 0 && _actualDamage > 0 && _bossHits > 0,
            $"duelTicks={_bossTicks}, projectileDamage={_actualDamage}, bossHits={_bossHits}");
        Guard.RecordCheck(Eye ? "combat_shatter_mirror" : "combat_knight_cannon",
            Eye ? _liveBreach : _liveBoarded && shells > 0,
            $"mirrorBroken={_liveBreach}, mounted={_liveBoarded}, cannonDamage={shells}");
        Guard.RecordCheck("combat_single_trophy", awarded, $"wins={ChapterApi.Victories}, {reward.Format()}");
        if (HoldTrigger)
            Guard.RecordCheck("continuous_fire", _liveHoldTicks == _bossTicks && _retaps == 0 &&
                _duelShotCount > 40 && _longestGap <= 34 && _duelShotCount * 20 >= _liveHoldTicks,
                $"held={_liveHoldTicks}, rays={_duelShotCount}, max gap={_longestGap}, retaps={_retaps}");
        Guard.WriteResult(victory, reason, new
        {
            phase = _lastAct.ToString(), ticks = _tick, defenseTicks = _defenseTicks, duelTicks = _bossTicks,
            credited = final.Kills, quota = final.Quota,
            incoming = _damageTaken, minimumLife = _minHp, finalLife = Pilot.statLife, potions = _heals,
            bossHits = _bossHits, bossProjectileDamage = _actualDamage, sources = _sources, fired = _shots, retaps = _retaps,
            holdTicks = _liveHoldTicks, duelShots = _duelShotCount, longestGap = _longestGap,
            mirrorBroken = _liveBreach, knightPiloted = _liveBoarded, newRewards = reward.TotalNew
        });
        Main.instance.Exit();
    }
}

public sealed class CombatFireTrace : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
        => SingleFrontLab.Current?.CountShot(projectile);
}

public sealed class CombatObservations : ModPlayer
{
    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        => SingleFrontLab.Current?.CountAttack(proj, target, damageDone);

    public override void OnHurt(Player.HurtInfo info)
    {
        if (Player.whoAmI == Main.myPlayer) SingleFrontLab.Current?.CountHurt(info.Damage);
    }
}
