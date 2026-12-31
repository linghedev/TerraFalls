using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

internal enum ArmsControlMode : byte
{
    Neutral = 0,
    HoldLeft = 1,
    HoldRight = 2
}

internal sealed class ArmsWindowStats
{
    public string Name = "none";
    public bool UsedNormal;
    public bool UsedAlt;
    public int SpawnedCount;
    public int SpawnedMinions;
    public int SpawnedSentries;
    public readonly HashSet<string> SpawnedTypes = new(StringComparer.Ordinal);
    public readonly HashSet<string> SpawnedSignatures = new(StringComparer.Ordinal);
    public readonly List<int> SpawnedProjIds = new();

    public int HitCount;
    public int MeleeHits;
    public int ProjHits;
    public int TotalDamage;
    public readonly HashSet<string> HitSources = new(StringComparer.Ordinal);
    public readonly HashSet<string> TargetDebuffs = new(StringComparer.Ordinal);

    public void Reset(string name)
    {
        Name = name;
        UsedNormal = false;
        UsedAlt = false;
        SpawnedCount = 0;
        SpawnedMinions = 0;
        SpawnedSentries = 0;
        SpawnedTypes.Clear();
        SpawnedSignatures.Clear();
        SpawnedProjIds.Clear();
        HitCount = 0;
        MeleeHits = 0;
        ProjHits = 0;
        TotalDamage = 0;
        HitSources.Clear();
        TargetDebuffs.Clear();
    }
}

internal readonly struct ArmsProjSnapshot
{
    public readonly int Type;
    public readonly float Ai0;
    public readonly float Ai1;
    public readonly float Ai2;
    public readonly int TimeLeft;

    public ArmsProjSnapshot(Projectile p)
    {
        Type = p.type;
        Ai0 = p.ai[0];
        Ai1 = p.ai[1];
        Ai2 = p.ai[2];
        TimeLeft = p.timeLeft;
    }
}

/// <summary>
/// Isolated runtime bridge between Check.TestArms() and legal tML player/projectile/NPC hooks.
/// Strictly inactive unless Active == true so sibling AtlasCheck suites are untouched.
/// </summary>
internal static class ArmsLabRuntime
{
    public static bool Active;
    public static ArmsControlMode Control = ArmsControlMode.Neutral;
    public static Vector2 AimWorld;
    public static bool RightTriggerPending;
    public static int RightTriggerAttempts;
    public static bool RightEdgeTick;
    public static bool LeftEdgeTick;

    public static readonly Dictionary<int, Vector2> PinnedTargets = new();
    public static readonly ArmsWindowStats Window = new();
    public static readonly List<string> HookExceptions = new();

    public static void BeginSession()
    {
        Active = true;
        Control = ArmsControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
        PinnedTargets.Clear();
        Window.Reset("none");
        HookExceptions.Clear();
    }

    public static void EndSession()
    {
        Active = false;
        Control = ArmsControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
        PinnedTargets.Clear();
        Window.Reset("none");
    }

    public static void SetNeutral()
    {
        Control = ArmsControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
    }

    public static void SetHoldLeft(Vector2 aimWorld, bool edge)
    {
        Control = ArmsControlMode.HoldLeft;
        AimWorld = aimWorld;
        LeftEdgeTick = edge;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
    }

    public static void SetHoldRight(Vector2 aimWorld, bool edge, bool triggerAlt)
    {
        Control = ArmsControlMode.HoldRight;
        AimWorld = aimWorld;
        RightEdgeTick = edge;
        LeftEdgeTick = false;
        if (triggerAlt)
        {
            RightTriggerPending = true;
            RightTriggerAttempts = 0;
        }
    }

    public static void RecordHookException(string where, Exception ex)
    {
        if (HookExceptions.Count < 64)
            HookExceptions.Add($"{where}:{ex.GetType().Name}:{ex.Message}");
    }

    public static string DescribeProjectile(Projectile p)
    {
        if (p == null) return "null";
        if (p.ModProjectile != null) return p.ModProjectile.Name;
        if (p.type > 0 && p.type < ProjectileID.Count)
            return ProjectileID.Search.GetName(p.type);
        return "Proj" + p.type;
    }

    public static string DescribeBuff(int buffType)
    {
        if (buffType <= 0) return "None";
        var mb = BuffLoader.GetBuff(buffType);
        if (mb != null) return mb.Name;
        if (buffType < BuffID.Count) return BuffID.Search.GetName(buffType);
        return "Buff" + buffType;
    }

    public static void SampleTargetDebuffs(NPC npc)
    {
        if (npc == null || !npc.active || Window.Name == "none") return;
        for (int b = 0; b < npc.buffType.Length; b++)
        {
            int bt = npc.buffType[b];
            if (bt > 0 && npc.buffTime[b] > 0)
                Window.TargetDebuffs.Add(DescribeBuff(bt));
        }
    }
}

public sealed class ArmsLabPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        if (!ArmsLabRuntime.Active || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            Vector2 screenPos = ArmsLabRuntime.AimWorld - Main.screenPosition;
            int mx = Math.Clamp((int)screenPos.X, 16, Math.Max(32, Main.screenWidth - 17));
            int my = Math.Clamp((int)screenPos.Y, 16, Math.Max(32, Main.screenHeight - 17));
            Main.mouseX = mx;
            Main.mouseY = my;
            PlayerInput.MouseX = mx;
            PlayerInput.MouseY = my;

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlThrow = false;
            Player.controlMount = false;
            Player.controlHook = false;

            switch (ArmsLabRuntime.Control)
            {
                case ArmsControlMode.HoldLeft:
                    Main.mouseLeft = true;
                    Main.mouseRight = false;
                    Main.mouseLeftRelease = ArmsLabRuntime.LeftEdgeTick;
                    Main.mouseRightRelease = true;
                    Player.controlUseItem = true;
                    Player.controlUseTile = false;
                    if (ArmsLabRuntime.LeftEdgeTick)
                        Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                    ArmsLabRuntime.LeftEdgeTick = false;
                    break;

                case ArmsControlMode.HoldRight:
                {
                    // Legal alt-action trigger: always checks ItemLoader.AltFunctionUse before requesting altFunctionUse = 1,
                    // then holds Main.mouseRight + controlUseTile so hold-to-guard / focus-rail RMB projectiles charge & release naturally.
                    bool triggerNow = false;
                    if (ArmsLabRuntime.RightTriggerPending)
                    {
                        ArmsLabRuntime.RightTriggerAttempts++;
                        Item held = Player.HeldItem;
                        if (held != null && !held.IsAir && Player.itemAnimation == 0 && Player.itemTime == 0)
                        {
                            if (ItemLoader.AltFunctionUse(held, Player))
                            {
                                Player.altFunctionUse = 1;
                                triggerNow = true;
                            }
                        }
                        if (ArmsLabRuntime.RightTriggerAttempts >= 5)
                            ArmsLabRuntime.RightTriggerPending = false;
                    }

                    Main.mouseLeft = false;
                    Main.mouseLeftRelease = true;
                    Main.mouseRight = true;
                    Main.mouseRightRelease = ArmsLabRuntime.RightEdgeTick;
                    Player.controlUseTile = true;
                    Player.controlUseItem = triggerNow;
                    if (triggerNow)
                        Player.releaseUseItem = true;
                    if (ArmsLabRuntime.RightEdgeTick)
                        Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = true;
                    ArmsLabRuntime.RightEdgeTick = false;
                    break;
                }

                default:
                    Main.mouseLeft = false;
                    Main.mouseRight = false;
                    Main.mouseLeftRelease = true;
                    Main.mouseRightRelease = true;
                    Player.controlUseItem = false;
                    Player.controlUseTile = false;
                    Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                    break;
            }
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("SetControls", ex);
        }
    }

    public override void PostUpdate()
    {
        if (!ArmsLabRuntime.Active || Player.whoAmI != Main.myPlayer || ArmsLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (Player.itemAnimation > 0)
            {
                if (Player.altFunctionUse == 2)
                {
                    ArmsLabRuntime.Window.UsedAlt = true;
                    ArmsLabRuntime.RightTriggerPending = false;
                }
                else
                {
                    ArmsLabRuntime.Window.UsedNormal = true;
                }
            }
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("PostUpdate", ex);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!ArmsLabRuntime.Active || Player.whoAmI != Main.myPlayer || ArmsLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (damageDone <= 0) return;
            ArmsLabRuntime.Window.HitCount++;
            ArmsLabRuntime.Window.MeleeHits++;
            ArmsLabRuntime.Window.TotalDamage += damageDone;
            ArmsLabRuntime.Window.HitSources.Add(item?.ModItem?.Name ?? Lang.GetItemNameValue(item?.type ?? 0));
            ArmsLabRuntime.SampleTargetDebuffs(target);
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("OnHitNPCWithItem", ex);
        }
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!ArmsLabRuntime.Active || Player.whoAmI != Main.myPlayer || ArmsLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (damageDone <= 0) return;
            ArmsLabRuntime.Window.HitCount++;
            ArmsLabRuntime.Window.ProjHits++;
            ArmsLabRuntime.Window.TotalDamage += damageDone;
            ArmsLabRuntime.Window.HitSources.Add(ArmsLabRuntime.DescribeProjectile(proj));
            ArmsLabRuntime.SampleTargetDebuffs(target);
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("OnHitNPCWithProj", ex);
        }
    }
}

public sealed class ArmsLabProjectileHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!ArmsLabRuntime.Active || ArmsLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (projectile == null || projectile.owner != Main.myPlayer)
                return;

            string name = ArmsLabRuntime.DescribeProjectile(projectile);
            string sig = $"{name}:{(int)MathF.Round(projectile.ai[0])}:{(int)MathF.Round(projectile.ai[1])}";

            ArmsLabRuntime.Window.SpawnedCount++;
            ArmsLabRuntime.Window.SpawnedTypes.Add(name);
            ArmsLabRuntime.Window.SpawnedSignatures.Add(sig);
            if (ArmsLabRuntime.Window.SpawnedProjIds.Count < 128)
                ArmsLabRuntime.Window.SpawnedProjIds.Add(projectile.whoAmI);
            if (projectile.minion)
                ArmsLabRuntime.Window.SpawnedMinions++;
            if (projectile.sentry)
                ArmsLabRuntime.Window.SpawnedSentries++;
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("ProjOnSpawn", ex);
        }
    }
}

public sealed class ArmsLabNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (!ArmsLabRuntime.Active || npc == null)
            return true;

        try
        {
            if (ArmsLabRuntime.PinnedTargets.TryGetValue(npc.whoAmI, out Vector2 anchor))
            {
                npc.Center = anchor;
                npc.velocity = Vector2.Zero;
                npc.noGravity = true;
                npc.damage = 0;
                npc.timeLeft = 600;
                npc.direction = -1;
                npc.spriteDirection = -1;
                return false;
            }
        }
        catch (Exception ex)
        {
            ArmsLabRuntime.RecordHookException("NpcPreAI", ex);
        }

        return true;
    }
}

public sealed partial class Check : ModSystem
{
    // Curated exciting armor poses & weapon action stills (safe English filenames).
    private static readonly Dictionary<int, string> Arms_ArmorStills = new()
    {
        [0] = "arms_armor_00_dark_angels",
        [14] = "arms_armor_14_thousand_sons",
        [25] = "arms_armor_25_custodes",
        [30] = "arms_armor_30_tyranid_hive",
        [33] = "arms_armor_33_tau_battlesuit"
    };

    // CaptureTick is measured from start of the chosen phase (LMB hold+release, or RMB hold+release).
    private static readonly Dictionary<int, (bool OnRmb, int CaptureTick, string Name)> Arms_WeaponStills = new()
    {
        [0] = (true, 10, "arms_w00_insignia_plasma_rmb"),
        [14] = (true, 12, "arms_w14_insignia_khopesh_rmb"),
        [28] = (true, 38, "arms_w28_insignia_volcano_rmb"),
        [33] = (true, 12, "arms_w33_insignia_drones_rmb"),
        [37] = (true, 10, "arms_w37_edge_halberd_rmb"),
        [42] = (false, 20, "arms_w42_edge_flail_lmb"),
        [45] = (true, 28, "arms_w45_edge_void_rmb"),
        [48] = (false, 18, "arms_w48_fusillade_flamer_lmb"),
        [53] = (true, 10, "arms_w53_fusillade_rotary_rmb"),
        [57] = (true, 10, "arms_w57_fusillade_rail_rmb"),
        [63] = (true, 12, "arms_w63_canticles_hexagram_rmb"),
        [69] = (true, 14, "arms_w69_canticles_choir_rmb"),
        [76] = (true, 20, "arms_w76_cohort_kopter_order"),
        [80] = (true, 22, "arms_w80_cohort_strider_order"),
        [81] = (true, 16, "arms_w81_cohort_monolith_order"),
        [85] = (true, 28, "arms_w85_ordnance_lascannon_rmb"),
        [89] = (true, 12, "arms_w89_ordnance_grav_rmb"),
        [92] = (true, 34, "arms_w92_ordnance_lance_rmb"),
        [93] = (true, 26, "arms_w93_ordnance_cyclonic_rmb")
    };

    private bool Arms_InBounds(int index)
    {
        int start = Math.Max(0, Offset);
        if (index < start) return false;
        if (Limit > 0 && index >= start + Limit) return false;
        return true;
    }

    private static string Arms_FamilyName(int weaponIndex) => weaponIndex switch
    {
        < 34 => "insignia",
        < 46 => "edge",
        < 58 => "fusillade",
        < 70 => "canticles",
        < 82 => "cohort",
        _ => "ordnance"
    };

    private static int Arms_RecommendedArmorForWeapon(int weaponIndex) => weaponIndex switch
    {
        < 34 => weaponIndex, // Matching faction signature regalia
        < 46 => 18,          // Black Templars melee plate
        < 58 => 6,           // Ultramarines tactical plate
        < 70 => 14,          // Thousand Sons arcana plate
        < 82 => 27,          // Mechanicus (+3 minions, +2 sentries legally via armor)
        _ => 28              // Titan Legion heavy ordnance plate
    };

    private IEnumerable<int> TestArms()
    {
        var runExceptions = new List<string>();
        int savedManaCrystals = P.ConsumedManaCrystals;
        ArmsLabRuntime.BeginSession();

        try
        {
            // -----------------------------------------------------------------
            // 0. Environment & World Site Integrity
            // -----------------------------------------------------------------
            var missingSites = new List<int>();
            var siteCoords = new List<object>();
            for (int s = 0; s < Conquest.Sites; s++)
            {
                Vector2 pos = Conquest.Site(s);
                siteCoords.Add(new { site = s, x = (int)pos.X, y = (int)pos.Y });
                if (pos == Vector2.Zero)
                    missingSites.Add(s);
            }

            bool sitesOk = missingSites.Count == 0;
            Checkpoint("arms_sites_present", sitesOk,
                sitesOk ? "all 5 Ascension sites generated" : $"missing sites=[{string.Join(",", missingSites)}]");
            if (!sitesOk)
            {
                Log("arms_abort", new { reason = "missing_sites", missingSites, siteCoords });
                yield break;
            }

            Vector2 arenaFeet = OpenField();
            if (arenaFeet == Vector2.Zero)
            {
                Checkpoint("arms_arena_ready", false, "OpenField() returned Vector2.Zero");
                yield break;
            }

            ClearFoes();
            Move(arenaFeet);
            P.ChangeDir(1);
            yield return 1;
            yield return 1;

            bool cleanPlayer = Conquest.Clean(P);
            Checkpoint("arms_environment_clean", cleanPlayer && P.active && !P.dead,
                $"clean={cleanPlayer}, arena=({(int)arenaFeet.X},{(int)arenaFeet.Y}), offset={Offset}, limit={Limit}");

            Log("arms_test_aids", new
            {
                scope = "isolated_qa_save_only",
                mode = Mode ?? "",
                offset = Offset,
                limit = Limit,
                arena = new { x = (int)arenaFeet.X, y = (int)arenaFeet.Y },
                aids = new[]
                {
                    "OpenField() disposable flat arena",
                    "Gear()/Equip() isolated inventory & armor swaps (not claiming natural playthrough unlock)",
                    "Ammo stocked in inventory slots 44..47 (+ slot 48 dynamic match) for ammo-consuming weapons",
                    "ConsumedManaCrystals = 9 (vanilla 200 base max mana) applied for weapon phase after armor baseline so endgame magic weapons (>20 mana cost, e.g. W90/W92/W93) are not starved by a fresh 20-mana character",
                    "Mechanicus armor Equip(27) used during summon tests to provide legal +3 minion / +2 sentry capacity",
                    "2 pinned vanilla hostile NPCID.Zombie combat targets (25000 HP, 0 contact damage) for deterministic impact & targeting tests"
                },
                assumptions = new[]
                {
                    "Legal local player input driven in ArmsLabPlayerHooks.SetControls() before Player.ItemCheck()",
                    "RMB strictly honors ItemLoader.AltFunctionUse(item, P) and waits for shared family cooldowns",
                    "Fresh world has Rank(P, f) == 0 and Conquest.Won(bit) == false; progression-gated recipes should evaluate conditions to false without throwing"
                }
            });

            // -----------------------------------------------------------------
            // 1. Collection Recipes Verification (Weapons 00..93 & Armor Refits)
            // -----------------------------------------------------------------
            Arms_RunRecipeAudit(runExceptions);
            yield return 1;

            // -----------------------------------------------------------------
            // 2. 34 Wearable Armor Sets (00..33, respecting Offset / Limit)
            // -----------------------------------------------------------------
            int armorTested = 0;
            int armorPassed = 0;
            var armorFailed = new List<string>();
            bool partialGuardTested = false;
            bool partialGuardOk = true;
            string partialGuardDetail = "not_in_slice";

            // Capture unarmored baseline
            Arms_ClearArmorSlots();
            for (int t = 0; t < 3; t++) yield return 1;

            int baseDef = P.statDefense;
            int baseSuit = Conquest.Suit(P);
            string baseBonus = P.setBonus ?? "";
            int baseLifeMax = P.statLifeMax2;
            int baseManaMax = P.statManaMax2;
            int baseMinions = P.maxMinions;
            int baseTurrets = P.maxTurrets;

            Log("arms_armor_baseline", new
            {
                baseDef,
                baseSuit,
                baseSuited = Conquest.Suited(P),
                baseBonusEmpty = string.IsNullOrEmpty(baseBonus),
                baseLifeMax,
                baseManaMax,
                baseMinions,
                baseTurrets
            });

            bool anyArmorStillTaken = false;
            for (int f = 0; f < Conquest.Factions; f++)
            {
                if (!Arms_InBounds(f))
                    continue;

                armorTested++;
                int helmType = 0, bodyType = 0, legsType = 0;
                bool lookupOk = false;
                bool slotsOk = false;
                bool pieceMapOk = false;
                bool namesOk = false;
                string factionName = "";
                string helmName = "", bodyName = "", legsName = "";
                int itemDefSum = 0;
                string armorEx = null;

                try
                {
                    factionName = Conquest.Faction(f) ?? "";
                    helmType = Conquest.Armor(f, 0);
                    bodyType = Conquest.Armor(f, 1);
                    legsType = Conquest.Armor(f, 2);

                    lookupOk = helmType > 0 && helmType < ItemLoader.ItemCount
                        && bodyType > 0 && bodyType < ItemLoader.ItemCount
                        && legsType > 0 && legsType < ItemLoader.ItemCount;

                    if (lookupOk)
                    {
                        var h = new Item(helmType);
                        var b = new Item(bodyType);
                        var l = new Item(legsType);
                        slotsOk = h.headSlot >= 0 && b.bodySlot >= 0 && l.legSlot >= 0;
                        itemDefSum = h.defense + b.defense + l.defense;
                        pieceMapOk = Conquest.Piece(helmType) == f
                            && Conquest.Piece(bodyType) == f
                            && Conquest.Piece(legsType) == f;
                        helmName = Lang.GetItemNameValue(helmType);
                        bodyName = Lang.GetItemNameValue(bodyType);
                        legsName = Lang.GetItemNameValue(legsType);
                        namesOk = !Arms_IsRawLoc(factionName)
                            && !Arms_IsRawLoc(helmName)
                            && !Arms_IsRawLoc(bodyName)
                            && !Arms_IsRawLoc(legsName);
                    }

                    Equip(f);
                }
                catch (Exception ex)
                {
                    armorEx = $"{ex.GetType().Name}: {ex.Message}";
                    runExceptions.Add($"armor_{f:00}:{armorEx}");
                }

                // Wait 3 ticks so UpdateEquips / UpdateArmorSets / PostUpdateEquips settle cleanly
                for (int t = 0; t < 3; t++) yield return 1;

                int suit = -1;
                bool suited = false;
                bool equippedMatch = false;
                int def = 0;
                string setBonus = "";
                int lifeDelta = 0, manaDelta = 0, minionDelta = 0, turretDelta = 0;
                float moveSpeed = 0f, endurance = 0f;
                bool noFall = false, noKb = false;
                bool fireImm = false, poisonImm = false, chaosImm = false, waterFree = false;

                try
                {
                    suit = Conquest.Suit(P);
                    suited = Conquest.Suited(P);
                    equippedMatch = P.armor[0].type == helmType
                        && P.armor[1].type == bodyType
                        && P.armor[2].type == legsType;
                    def = P.statDefense;
                    setBonus = P.setBonus ?? "";
                    lifeDelta = P.statLifeMax2 - baseLifeMax;
                    manaDelta = P.statManaMax2 - baseManaMax;
                    minionDelta = P.maxMinions - baseMinions;
                    turretDelta = P.maxTurrets - baseTurrets;
                    moveSpeed = P.moveSpeed;
                    endurance = P.endurance;
                    noFall = P.noFallDmg;
                    noKb = P.noKnockback;
                    fireImm = P.buffImmune[BuffID.OnFire] || P.buffImmune[BuffID.OnFire3];
                    poisonImm = P.buffImmune[BuffID.Poisoned] || P.buffImmune[BuffID.Venom];
                    chaosImm = P.buffImmune[BuffID.Confused] || P.buffImmune[BuffID.ShadowFlame];
                    waterFree = P.ignoreWater;
                }
                catch (Exception ex)
                {
                    armorEx = (armorEx == null ? "" : armorEx + "; ") + $"{ex.GetType().Name}: {ex.Message}";
                    runExceptions.Add($"armor_read_{f:00}:{ex.Message}");
                }

                bool bonusOk = !Arms_IsRawLoc(setBonus);
                bool defOk = def > baseDef && itemDefSum > 0;
                bool pass = armorEx == null && lookupOk && slotsOk && pieceMapOk && namesOk
                    && equippedMatch && suit == f && suited && defOk && bonusOk;

                if (pass) armorPassed++;
                else armorFailed.Add($"F{f:00}(suit={suit},def={def}/{baseDef},slots={slotsOk},bonus={bonusOk},ex={armorEx ?? "none"})");

                Log("arms_armor_set", new
                {
                    faction = f,
                    name = factionName,
                    pass,
                    helm = helmName,
                    body = bodyName,
                    legs = legsName,
                    suitDetected = suit,
                    suited,
                    slotsOk,
                    pieceMapOk,
                    namesOk,
                    itemDefSum,
                    statDefense = def,
                    defDelta = def - baseDef,
                    lifeDelta,
                    manaDelta,
                    minionDelta,
                    turretDelta,
                    moveSpeed = MathF.Round(moveSpeed, 2),
                    endurance = MathF.Round(endurance, 2),
                    noFall,
                    noKb,
                    immunities = new { fire = fireImm, poison = poisonImm, chaos = chaosImm, water = waterFree },
                    setBonusPreview = setBonus.Length > 90 ? setBonus[..90] : setBonus,
                    exception = armorEx
                });

                if (Arms_ArmorStills.TryGetValue(f, out string stillName))
                {
                    Still(stillName);
                    anyArmorStillTaken = true;
                    yield return 1;
                }

                // Partial-set guard check on first tested armor in this slice
                if (!partialGuardTested && lookupOk)
                {
                    partialGuardTested = true;
                    P.armor[2].TurnToAir();
                    for (int t = 0; t < 3; t++) yield return 1;
                    int partialSuit = Conquest.Suit(P);
                    string partialBonus = P.setBonus ?? "";
                    partialGuardOk = partialSuit == -1 && string.IsNullOrEmpty(partialBonus);
                    partialGuardDetail = $"f={f:00}, partialSuit={partialSuit}, bonusEmpty={string.IsNullOrEmpty(partialBonus)}";
                    Equip(f);
                    yield return 1;
                }
            }

            if (armorTested > 0)
            {
                if (!anyArmorStillTaken)
                {
                    Still("arms_armor_slice_sample");
                    yield return 1;
                }
                Checkpoint("arms_wearable_sets", armorPassed == armorTested && baseSuit == -1 && partialGuardOk,
                    $"passed={armorPassed}/{armorTested}, unarmoredSuit={baseSuit}, partialGuard=({partialGuardOk}: {partialGuardDetail})"
                    + (armorFailed.Count > 0 ? $", failed=[{string.Join("; ", armorFailed.Take(6))}]" : ""));
            }

            // -----------------------------------------------------------------
            // 3. All 94 Weapons Dual Actions (SealWeapon00..93, respecting Offset / Limit)
            // -----------------------------------------------------------------
            // Grant standard vanilla 9 Mana Crystals (200 base max mana) for weapon verification.
            // Check.PreUpdatePlayers() writes statManaMax = 200, but tML 1.4.4 ResetEffects()
            // recomputes statManaMax from ConsumedManaCrystals (leaving a fresh character at 20 mana
            // under 0-mana-bonus armor like Titan Legion Equip(28), starving W90/W92/W93).
            P.ConsumedManaCrystals = Math.Max(P.ConsumedManaCrystals, 9);
            P.statManaMax = 200;
            P.statMana = 200;
            Arms_StockStandardAmmo();
            yield return 1;
            yield return 1;

            int nearTargetId = -1;
            int midTargetId = -1;
            Vector2 nearAnchor = arenaFeet + new Vector2(84f, -24f);
            Vector2 midAnchor = arenaFeet + new Vector2(208f, -28f);

            int currentArmor = -1;
            int weaponsTested = 0;
            int weaponsPassed = 0;
            int lmbProvedCount = 0;
            int rmbProvedCount = 0;
            int dualDistinctCount = 0;
            int summonTested = 0;
            int summonOrdersProved = 0;
            int modeChangesObserved = 0;
            bool anyWeaponStillTaken = false;

            var failedWeapons = new List<string>();
            var familyStats = new Dictionary<string, (int Tested, int Passed, int LmbOk, int RmbOk, int Distinct, int Impacts)>(StringComparer.Ordinal);

            for (int w = 0; w < Conquest.Weapons; w++)
            {
                if (!Arms_InBounds(w))
                    continue;

                weaponsTested++;
                string family = Arms_FamilyName(w);
                string weaponEx = null;

                // Ensure appropriate armor (matches faction for 0..33, Mechanicus +3 minions / +2 sentries for 70..81)
                int desiredArmor = Arms_RecommendedArmorForWeapon(w);
                if (currentArmor != desiredArmor)
                {
                    try { Equip(desiredArmor); }
                    catch (Exception ex)
                    {
                        weaponEx = $"Equip({desiredArmor}): {ex.Message}";
                        runExceptions.Add($"w{w:00}_equip:{ex.Message}");
                    }
                    currentArmor = desiredArmor;
                    yield return 1;
                    yield return 1;
                }

                // Clean previous weapon projectiles, summon buffs, and reset arena + pinned targets
                Arms_ClearOwnedProjectilesAndSummonBuffs();
                ArmsLabRuntime.SetNeutral();
                Move(arenaFeet);
                P.ChangeDir(1);
                P.itemAnimation = 0;
                P.itemTime = 0;
                P.altFunctionUse = 0;
                P.MinionAttackTargetNPC = -1;

                Arms_EnsurePinnedTargets(ref nearTargetId, nearAnchor, ref midTargetId, midAnchor);
                Arms_RefreshTarget(nearTargetId, nearAnchor);
                Arms_RefreshTarget(midTargetId, midAnchor);

                int weaponType = 0;
                string weaponName = "";
                string damageClassName = "";
                int baseDamage = 0;
                int itemMana = 0;
                int itemUseAmmo = 0;
                bool isMelee = false;
                bool isSummon = false;
                bool hasAmmoOk = true;
                bool altReadyBeforeLmb = false;
                string[] preLmbTooltips = Array.Empty<string>();

                try
                {
                    weaponType = Conquest.Weapon(w);
                    if (weaponType <= 0 || weaponType >= ItemLoader.ItemCount)
                        throw new InvalidOperationException($"Conquest.Weapon({w}) returned invalid type {weaponType}");

                    Gear(0, weaponType, 1);
                    P.selectedItem = 0;
                    Item held = P.inventory[0];

                    weaponName = Lang.GetItemNameValue(weaponType);
                    damageClassName = held.DamageType?.Name ?? "Generic";
                    baseDamage = held.damage;
                    itemMana = held.mana;
                    itemUseAmmo = held.useAmmo;
                    isMelee = held.DamageType != null &&
                        (held.DamageType.CountsAsClass(DamageClass.Melee) || held.DamageType == DamageClass.SummonMeleeSpeed);
                    isSummon = (held.DamageType != null && held.DamageType.CountsAsClass(DamageClass.Summon)) || (w >= 70 && w <= 81);

                    if (itemUseAmmo > 0)
                        hasAmmoOk = Arms_EnsureAmmoForWeapon(held);
                }
                catch (Exception ex)
                {
                    weaponEx = $"{ex.GetType().Name}: {ex.Message}";
                    runExceptions.Add($"w{w:00}_setup:{weaponEx}");
                }

                yield return 1;
                yield return 1;

                if (weaponEx != null)
                {
                    failedWeapons.Add($"W{w:00}(setup_ex:{weaponEx})");
                    Arms_AccumulateFamily(familyStats, family, false, false, false, false, false);
                    Log("arms_weapon_dual", new { index = w, family, pass = false, exception = weaponEx });
                    continue;
                }

                Item weaponItem = P.inventory[0];
                try
                {
                    preLmbTooltips = Arms_ReadTooltips(weaponItem);
                    altReadyBeforeLmb = ItemLoader.AltFunctionUse(weaponItem, P);
                }
                catch (Exception ex)
                {
                    weaponEx = $"PreCheck:{ex.GetType().Name}:{ex.Message}";
                    runExceptions.Add($"w{w:00}_pre:{ex.Message}");
                }

                // Aim selection: melee aims at near target (+84px), ranged/psy/summon/heavy aim at mid target (+208px)
                Vector2 aimPoint = isMelee ? nearAnchor : midAnchor;
                Vector2 lmbStartPos = P.Bottom;
                var lmbBeforeBuffs = Arms_SnapshotPlayerBuffs();
                int lmbBeforeAmmo = Arms_CountMatchingAmmo(itemUseAmmo);
                int hookExStart = ArmsLabRuntime.HookExceptions.Count;

                // -------------------------------------------------------------
                // PHASE 1: PRIMARY ACTION (LMB) via legal local player input
                // -------------------------------------------------------------
                ArmsLabRuntime.Window.Reset("lmb");

                bool wantLmbStill = Arms_WeaponStills.TryGetValue(w, out var stillSpec) && !stillSpec.OnRmb;
                bool lmbStillDone = false;

                if (isSummon)
                {
                    // Two distinct LMB taps (Cohort weapons have autoReuse = false) to deploy multiple units when slots allow
                    for (int tap = 0; tap < 2; tap++)
                    {
                        ArmsLabRuntime.SetHoldLeft(aimPoint, edge: true);
                        for (int t = 0; t < 4; t++) yield return 1;
                        ArmsLabRuntime.SetNeutral();
                        for (int t = 0; t < 4; t++) yield return 1;
                        for (int wait = 0; wait < 32 && (P.itemAnimation > 0 || P.itemTime > 0); wait++)
                            yield return 1;
                    }
                    // Allow deployed minions/sentries to acquire & fire on pinned combat targets
                    for (int t = 0; t < 32; t++) yield return 1;
                }
                else
                {
                    // Sustained LMB hold (38 ticks): exercises combos, multi-shot bursts, stack/heat/mark builders, and hold-to-charge weapons
                    int lmbPhaseTick = 0;
                    ArmsLabRuntime.SetHoldLeft(aimPoint, edge: true);
                    for (int t = 0; t < 38; t++)
                    {
                        if (wantLmbStill && !lmbStillDone && lmbPhaseTick == stillSpec.CaptureTick)
                        {
                            Still(stillSpec.Name);
                            lmbStillDone = true;
                            anyWeaponStillTaken = true;
                        }
                        lmbPhaseTick++;
                        yield return 1;
                    }
                    // Release LMB (24 ticks): releases charged projectiles and lets lobbed/delayed shots land
                    ArmsLabRuntime.SetNeutral();
                    for (int t = 0; t < 24; t++)
                    {
                        if (wantLmbStill && !lmbStillDone && lmbPhaseTick == stillSpec.CaptureTick)
                        {
                            Still(stillSpec.Name);
                            lmbStillDone = true;
                            anyWeaponStillTaken = true;
                        }
                        lmbPhaseTick++;
                        yield return 1;
                    }
                    // Extra early-exit settling if LMB projectiles are still in flight with 0 hits so far
                    for (int extra = 0; extra < 28 && ArmsLabRuntime.Window.HitCount == 0 && Arms_AnyProjActive(ArmsLabRuntime.Window.SpawnedProjIds); extra++)
                        yield return 1;
                }

                // Snapshot LMB telemetry
                bool lmbUsed = ArmsLabRuntime.Window.UsedNormal;
                int lmbSpawnCount = ArmsLabRuntime.Window.SpawnedCount;
                string[] lmbProjTypes = ArmsLabRuntime.Window.SpawnedTypes.OrderBy(x => x).ToArray();
                string[] lmbProjSigs = ArmsLabRuntime.Window.SpawnedSignatures.OrderBy(x => x).ToArray();
                int lmbHits = ArmsLabRuntime.Window.HitCount;
                int lmbDamage = ArmsLabRuntime.Window.TotalDamage;
                string[] lmbDebuffs = ArmsLabRuntime.Window.TargetDebuffs.OrderBy(x => x).ToArray();
                int lmbAmmoSpent = Math.Max(0, lmbBeforeAmmo - Arms_CountMatchingAmmo(itemUseAmmo));
                float lmbMovedPx = Vector2.Distance(lmbStartPos, P.Bottom);
                var lmbAfterBuffs = Arms_SnapshotPlayerBuffs();
                string[] lmbNewBuffs = lmbAfterBuffs.Except(lmbBeforeBuffs).Select(ArmsLabRuntime.DescribeBuff).OrderBy(x => x).ToArray();

                Arms_CountActiveUnits(out int lmbActiveMinions, out int lmbActiveSentries, out float lmbMinionSlotsUsed);
                string[] lmbTooltipsAfter = Arms_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, w, "lmb_tip");

                // -------------------------------------------------------------
                // PHASE 2: WAIT FOR ALT READINESS (shared family cooldowns / decaying heat)
                // -------------------------------------------------------------
                ArmsLabRuntime.SetNeutral();
                ArmsLabRuntime.Window.Reset("none");

                // Re-anchor player if LMB dash/vault moved far away, keeping deployed units untouched
                if (Vector2.Distance(P.Bottom, arenaFeet) > 120f || MathF.Abs(P.velocity.Y) > 0.5f)
                {
                    Move(arenaFeet);
                    P.ChangeDir(1);
                    yield return 1;
                }
                Arms_RefreshTarget(nearTargetId, nearAnchor);
                Arms_RefreshTarget(midTargetId, midAnchor);

                int altWaitTicks = 0;
                bool altReady = false;
                for (int wait = 0; wait < 320; wait++)
                {
                    bool itemFree = P.itemAnimation == 0 && P.itemTime == 0;
                    if (itemFree)
                    {
                        try { altReady = ItemLoader.AltFunctionUse(weaponItem, P); }
                        catch (Exception ex)
                        {
                            weaponEx = (weaponEx == null ? "" : weaponEx + "; ") + $"AltCheck:{ex.Message}";
                            runExceptions.Add($"w{w:00}_altcheck:{ex.Message}");
                            break;
                        }
                        if (altReady) break;
                    }
                    altWaitTicks++;
                    yield return 1;
                }

                // If AltFunctionUse is still false after waiting out any sibling cooldown, a weapon-local charge
                // (such as RotaryHeat >= 20 or decaying hovering blades/marks) may have cooled while waiting.
                // Perform one short legal LMB top-up burst and immediately recheck AltFunctionUse.
                bool didTopUp = false;
                if (!altReady && weaponEx == null && !isSummon)
                {
                    didTopUp = true;
                    ArmsLabRuntime.SetHoldLeft(aimPoint, edge: true);
                    for (int t = 0; t < 34; t++) yield return 1;
                    ArmsLabRuntime.SetNeutral();
                    for (int t = 0; t < 20 && (P.itemAnimation > 0 || P.itemTime > 0); t++) yield return 1;
                    try { altReady = ItemLoader.AltFunctionUse(weaponItem, P); }
                    catch (Exception ex)
                    {
                        weaponEx = (weaponEx == null ? "" : weaponEx + "; ") + $"AltTopUpCheck:{ex.Message}";
                        runExceptions.Add($"w{w:00}_alttopup:{ex.Message}");
                    }
                }

                // -------------------------------------------------------------
                // PHASE 3: ALT ACTION (RMB) via legal local player input
                // -------------------------------------------------------------
                Vector2 rmbStartPos = P.Bottom;
                var rmbBeforeBuffs = Arms_SnapshotPlayerBuffs();
                var rmbBeforeOwned = Arms_SnapshotOwnedProjectiles();
                int rmbBeforeMinionTarget = P.MinionAttackTargetNPC;
                int rmbBeforeAmmo = Arms_CountMatchingAmmo(itemUseAmmo);
                string[] rmbBeforeTooltips = Arms_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, w, "rmb_pre_tip");

                ArmsLabRuntime.Window.Reset("rmb");

                bool wantRmbStill = Arms_WeaponStills.TryGetValue(w, out stillSpec) && stillSpec.OnRmb;
                bool rmbStillDone = false;

                bool altWentOnCooldown = false;
                if (altReady)
                {
                    int rmbPhaseTick = 0;
                    // Hold RMB for 22 ticks (triggers single-click RMB once cleanly via RightTriggerPending,
                    // while holding Main.mouseRight + controlUseTile for hold-to-guard / focus-rail weapons).
                    ArmsLabRuntime.SetHoldRight(aimPoint, edge: true, triggerAlt: true);
                    for (int t = 0; t < 22; t++)
                    {
                        if (t == 6)
                        {
                            try { altWentOnCooldown = !ItemLoader.AltFunctionUse(weaponItem, P); }
                            catch (Exception ex) { runExceptions.Add($"w{w:00}_altcd:{ex.Message}"); }
                        }
                        if (wantRmbStill && !rmbStillDone && rmbPhaseTick == stillSpec.CaptureTick)
                        {
                            Still(stillSpec.Name);
                            rmbStillDone = true;
                            anyWeaponStillTaken = true;
                        }
                        rmbPhaseTick++;
                        yield return 1;
                    }

                    // Release RMB: fires charged focus beams / guard rams / Iai flashes, lets barrages & orbital strikes descend
                    ArmsLabRuntime.SetNeutral();
                    for (int t = 0; t < 36; t++)
                    {
                        if (t == 4 && !altWentOnCooldown)
                        {
                            try { altWentOnCooldown = !ItemLoader.AltFunctionUse(weaponItem, P); }
                            catch (Exception ex) { runExceptions.Add($"w{w:00}_altcd2:{ex.Message}"); }
                        }
                        if (wantRmbStill && !rmbStillDone && rmbPhaseTick == stillSpec.CaptureTick)
                        {
                            Still(stillSpec.Name);
                            rmbStillDone = true;
                            anyWeaponStillTaken = true;
                        }
                        rmbPhaseTick++;
                        yield return 1;
                    }

                    // Extend settling up to 50 extra ticks ONLY if delayed RMB projectiles (orbital/mortar/flare/lances)
                    // are still active and haven't registered an impact yet.
                    for (int extra = 0; extra < 50 && ArmsLabRuntime.Window.HitCount == 0 && Arms_AnyProjActive(ArmsLabRuntime.Window.SpawnedProjIds); extra++)
                        yield return 1;

                    // Fallback slice still so narrow Offset/Limit runs always capture at least 1 action pose
                    if (!anyWeaponStillTaken)
                    {
                        Still($"arms_w{w:00}_slice_action");
                        anyWeaponStillTaken = true;
                        yield return 1;
                    }
                }

                // Snapshot RMB telemetry & compare active owned units before/after RMB
                bool rmbUsed = ArmsLabRuntime.Window.UsedAlt;
                int rmbSpawnCount = ArmsLabRuntime.Window.SpawnedCount;
                string[] rmbProjTypes = ArmsLabRuntime.Window.SpawnedTypes.OrderBy(x => x).ToArray();
                string[] rmbProjSigs = ArmsLabRuntime.Window.SpawnedSignatures.OrderBy(x => x).ToArray();
                int rmbHits = ArmsLabRuntime.Window.HitCount;
                int rmbDamage = ArmsLabRuntime.Window.TotalDamage;
                string[] rmbDebuffs = ArmsLabRuntime.Window.TargetDebuffs.OrderBy(x => x).ToArray();
                int rmbAmmoSpent = Math.Max(0, rmbBeforeAmmo - Arms_CountMatchingAmmo(itemUseAmmo));
                float rmbMovedPx = Vector2.Distance(rmbStartPos, P.Bottom);
                var rmbAfterBuffs = Arms_SnapshotPlayerBuffs();
                string[] rmbNewBuffs = rmbAfterBuffs.Except(rmbBeforeBuffs).Select(ArmsLabRuntime.DescribeBuff).OrderBy(x => x).ToArray();
                bool rmbMinionTargetChanged = P.MinionAttackTargetNPC != rmbBeforeMinionTarget && P.MinionAttackTargetNPC >= 0;
                string[] rmbAfterTooltips = Arms_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, w, "rmb_post_tip");

                Arms_CompareOwnedProjectiles(rmbBeforeOwned, out int orderUnitsMutated, out int collapsedExistingProjs);

                string tooltipDiff = Arms_TooltipDelta(rmbBeforeTooltips, rmbAfterTooltips);
                string lmbTooltipDiff = Arms_TooltipDelta(preLmbTooltips, lmbTooltipsAfter);
                bool rmbTooltipChanged = !string.IsNullOrEmpty(tooltipDiff);

                // -------------------------------------------------------------
                // PHASE 4: POST-RMB MODE PROBE (detects stance/polarity/ammo/movement changes)
                // -------------------------------------------------------------
                bool postModeChanged = false;
                string[] postModeSigs = Array.Empty<string>();
                if (altReady && !isSummon && (rmbTooltipChanged || !string.IsNullOrEmpty(lmbTooltipDiff) || rmbSpawnCount == 0))
                {
                    if (Vector2.Distance(P.Bottom, arenaFeet) > 120f)
                    {
                        Move(arenaFeet);
                        P.ChangeDir(1);
                    }
                    for (int wait = 0; wait < 20 && (P.itemAnimation > 0 || P.itemTime > 0); wait++)
                        yield return 1;

                    ArmsLabRuntime.Window.Reset("post_mode");
                    ArmsLabRuntime.SetHoldLeft(aimPoint, edge: true);
                    for (int t = 0; t < 10; t++) yield return 1;
                    ArmsLabRuntime.SetNeutral();
                    for (int t = 0; t < 8; t++) yield return 1;

                    postModeSigs = ArmsLabRuntime.Window.SpawnedSignatures.OrderBy(x => x).ToArray();
                    if (postModeSigs.Length > 0 && !postModeSigs.SequenceEqual(lmbProjSigs))
                        postModeChanged = true;
                }

                // -------------------------------------------------------------
                // EVALUATE HONEST PROOF & MEANINGFUL DIFFERENCES
                // -------------------------------------------------------------
                bool newHookEx = ArmsLabRuntime.HookExceptions.Count > hookExStart;
                if (newHookEx)
                {
                    for (int e = hookExStart; e < ArmsLabRuntime.HookExceptions.Count; e++)
                        runExceptions.Add($"w{w:00}_hook:{ArmsLabRuntime.HookExceptions[e]}");
                }

                bool projTypeDiff = !lmbProjTypes.SequenceEqual(rmbProjTypes);
                bool projSigDiff = !lmbProjSigs.SequenceEqual(rmbProjSigs);
                bool countDiff = lmbSpawnCount != rmbSpawnCount;
                bool buffDiff = rmbNewBuffs.Length > 0 || !lmbNewBuffs.SequenceEqual(rmbNewBuffs);
                bool mobilityDiff = MathF.Abs(rmbMovedPx - lmbMovedPx) >= 24f;

                bool lmbProved = lmbUsed && (lmbSpawnCount > 0 || lmbHits > 0 || lmbNewBuffs.Length > 0 || lmbMovedPx >= 16f);
                bool rmbProved = altReady && rmbUsed && (
                    rmbSpawnCount > 0
                    || rmbHits > 0
                    || orderUnitsMutated > 0
                    || collapsedExistingProjs > 0
                    || rmbNewBuffs.Length > 0
                    || rmbMovedPx >= 16f
                    || rmbTooltipChanged
                    || rmbMinionTargetChanged
                    || altWentOnCooldown);

                bool dualDistinct = projTypeDiff || projSigDiff || countDiff
                    || orderUnitsMutated > 0 || collapsedExistingProjs > 0
                    || buffDiff || mobilityDiff || rmbTooltipChanged || postModeChanged
                    || rmbMinionTargetChanged || altWentOnCooldown;

                // Summon-specific proof tracking
                bool isSummonObserved = isSummon || lmbActiveMinions > 0 || lmbActiveSentries > 0;
                bool activeOrderProved = isSummonObserved && rmbProved && (
                    orderUnitsMutated > 0 || rmbSpawnCount > 0 || rmbHits > 0
                    || rmbMinionTargetChanged || rmbNewBuffs.Length > 0
                    || rmbTooltipChanged || altWentOnCooldown);
                if (isSummonObserved)
                {
                    summonTested++;
                    if (activeOrderProved) summonOrdersProved++;
                }

                bool modeObserved = rmbTooltipChanged || !string.IsNullOrEmpty(lmbTooltipDiff) || postModeChanged;
                if (modeObserved) modeChangesObserved++;

                bool weaponPass = weaponEx == null && !newHookEx && hasAmmoOk
                    && !Arms_IsRawLoc(weaponName) && lmbProved && rmbProved && dualDistinct;

                if (weaponPass) weaponsPassed++;
                else
                {
                    failedWeapons.Add(
                        $"W{w:00}({weaponName}:lmb={lmbProved},rmb={rmbProved},altReady={altReady},distinct={dualDistinct},ammo={hasAmmoOk},ex={weaponEx ?? (newHookEx ? "hook" : "none")})");
                }

                if (lmbProved) lmbProvedCount++;
                if (rmbProved) rmbProvedCount++;
                if (dualDistinct) dualDistinctCount++;
                Arms_AccumulateFamily(familyStats, family, weaponPass, lmbProved, rmbProved, dualDistinct, (lmbHits + rmbHits) > 0);

                Log("arms_weapon_dual", new
                {
                    index = w,
                    family,
                    name = weaponName,
                    damageClass = damageClassName,
                    baseDamage,
                    mana = itemMana,
                    playerManaMax = P.statManaMax2,
                    useAmmo = itemUseAmmo,
                    pass = weaponPass,
                    lmb = new
                    {
                        proved = lmbProved,
                        used = lmbUsed,
                        spawns = lmbSpawnCount,
                        types = lmbProjTypes,
                        signatures = lmbProjSigs.Take(8).ToArray(),
                        hits = lmbHits,
                        damage = lmbDamage,
                        debuffs = lmbDebuffs,
                        ammoSpent = lmbAmmoSpent,
                        movedPx = (int)MathF.Round(lmbMovedPx),
                        buffsAdded = lmbNewBuffs
                    },
                    rmb = new
                    {
                        proved = rmbProved,
                        used = rmbUsed,
                        altReadyBeforeLmb,
                        altReady,
                        altWaitTicks,
                        didTopUp,
                        altWentOnCooldown,
                        spawns = rmbSpawnCount,
                        types = rmbProjTypes,
                        signatures = rmbProjSigs.Take(8).ToArray(),
                        hits = rmbHits,
                        damage = rmbDamage,
                        debuffs = rmbDebuffs,
                        ammoSpent = rmbAmmoSpent,
                        movedPx = (int)MathF.Round(rmbMovedPx),
                        buffsAdded = rmbNewBuffs,
                        collapsedExistingProjs
                    },
                    differences = new
                    {
                        dualDistinct,
                        projTypeDiff,
                        projSigDiff,
                        countDiff,
                        buffDiff,
                        mobilityDiff,
                        summon = isSummonObserved ? new
                        {
                            altBlockedBeforeSummon = !altReadyBeforeLmb,
                            activeMinions = lmbActiveMinions,
                            activeSentries = lmbActiveSentries,
                            minionSlotsUsed = MathF.Round(lmbMinionSlotsUsed, 2),
                            orderUnitsMutated,
                            minionTargetUpdated = rmbMinionTargetChanged,
                            activeOrderProved
                        } : null,
                        modes = modeObserved ? new
                        {
                            lmbTooltipDiff,
                            rmbTooltipDiff = tooltipDiff,
                            postModeChanged,
                            postModeSigs = postModeSigs.Take(6).ToArray()
                        } : null
                    },
                    exception = weaponEx
                });
            }

            // Emit per-family checkpoints & overall weapon/exception checkpoints
            foreach (var kv in familyStats)
            {
                var st = kv.Value;
                Checkpoint($"arms_family_{kv.Key}", st.Passed == st.Tested,
                    $"passed={st.Passed}/{st.Tested}, lmb={st.LmbOk}, rmb={st.RmbOk}, distinct={st.Distinct}, withImpacts={st.Impacts}");
            }

            if (weaponsTested > 0)
            {
                Checkpoint("arms_weapons_dual", weaponsPassed == weaponsTested,
                    $"passed={weaponsPassed}/{weaponsTested}, lmb={lmbProvedCount}, rmb={rmbProvedCount}, distinct={dualDistinctCount}, summonOrders={summonOrdersProved}/{summonTested}, modeTransitions={modeChangesObserved}"
                    + (failedWeapons.Count > 0 ? $", failed=[{string.Join("; ", failedWeapons.Take(8))}]" : ""));
            }

            bool noExceptions = runExceptions.Count == 0 && ArmsLabRuntime.HookExceptions.Count == 0;
            Checkpoint("arms_no_exceptions", noExceptions,
                noExceptions ? "0 runtime exceptions" : $"exceptions={runExceptions.Count}: [{string.Join(" | ", runExceptions.Take(6))}]");

            Log("arms_summary", new
            {
                offset = Offset,
                limit = Limit,
                armorTested,
                armorPassed,
                weaponsTested,
                weaponsPassed,
                lmbProvedCount,
                rmbProvedCount,
                dualDistinctCount,
                summonTested,
                summonOrdersProved,
                modeChangesObserved,
                exceptionCount = runExceptions.Count
            });
        }
        finally
        {
            P.ConsumedManaCrystals = savedManaCrystals;
            Arms_CleanupArena();
            ArmsLabRuntime.EndSession();
        }
    }

    // =========================================================================
    // Recipe Audit Helpers
    // =========================================================================

    private void Arms_RunRecipeAudit(List<string> runExceptions)
    {
        var recipesByResult = new Dictionary<int, List<Recipe>>();
        int totalRecipes = Math.Min(Recipe.numRecipes, Main.recipe.Length);
        for (int r = 0; r < totalRecipes; r++)
        {
            Recipe rec = Main.recipe[r];
            if (rec == null || rec.Disabled || rec.createItem == null || rec.createItem.IsAir)
                continue;
            int outType = rec.createItem.type;
            if (!recipesByResult.TryGetValue(outType, out var list))
                recipesByResult[outType] = list = new List<Recipe>();
            list.Add(rec);
        }

        int armorRefitsChecked = 0;
        int armorRefitsOk = 0;
        var armorRefitIssues = new List<string>();

        int sigRefitsChecked = 0;
        int sigRefitsOk = 0;
        int sigUngatedBypasses = 0;
        var sigIssues = new List<string>();

        int craftChecked = 0;
        int craftOk = 0;
        int craftGatedEndgame = 0;
        int craftAffordableEntry = 0;
        var craftIssues = new List<string>();
        var sampledRecipes = new List<object>();

        // 1. Check armor refit recipes (00..33 in bounds) — must exist, have valid ingredients/tiles, and be condition-gated at rank 0
        for (int f = 0; f < Conquest.Factions; f++)
        {
            if (!Arms_InBounds(f)) continue;
            for (int slot = 0; slot < 3; slot++)
            {
                armorRefitsChecked++;
                int pieceType = Conquest.Armor(f, slot);
                if (pieceType <= 0 || !recipesByResult.TryGetValue(pieceType, out var list) || list.Count == 0)
                {
                    armorRefitIssues.Add($"A{f:00}s{slot}:missing_refit");
                    continue;
                }

                bool allValid = true;
                bool anyUngated = false;
                foreach (Recipe rec in list)
                {
                    if (!Arms_ValidateRecipeStructure(rec, out bool allCondsMet, out string err, runExceptions, $"armor_{f:00}_{slot}"))
                    {
                        allValid = false;
                        armorRefitIssues.Add($"A{f:00}s{slot}:{err}");
                    }
                    if (rec.Conditions.Count == 0 || (Conquest.Rank(P, f) < 3 && allCondsMet))
                        anyUngated = true;
                }

                if (allValid && !anyUngated) armorRefitsOk++;
                else if (anyUngated) armorRefitIssues.Add($"A{f:00}s{slot}:ungated_bypass");
            }
        }

        // 2. Check weapon recipes (00..93 in bounds)
        for (int w = 0; w < Conquest.Weapons; w++)
        {
            if (!Arms_InBounds(w)) continue;
            int wType = Conquest.Weapon(w);
            string wName = wType > 0 && wType < ItemLoader.ItemCount ? Lang.GetItemNameValue(wType) : $"Invalid({wType})";

            if (w < 34)
            {
                sigRefitsChecked++;
                if (wType <= 0 || !recipesByResult.TryGetValue(wType, out var list) || list.Count == 0)
                {
                    sigIssues.Add($"W{w:00}:missing_refit");
                    continue;
                }

                bool allValid = true;
                bool anyUngated = false;
                foreach (Recipe rec in list)
                {
                    if (!Arms_ValidateRecipeStructure(rec, out bool allCondsMet, out string err, runExceptions, $"sig_{w:00}"))
                    {
                        allValid = false;
                        sigIssues.Add($"W{w:00}:{err}");
                    }
                    if (rec.Conditions.Count == 0 || (Conquest.Rank(P, w) < 3 && allCondsMet))
                        anyUngated = true;
                }

                if (anyUngated)
                {
                    sigUngatedBypasses++;
                    sigIssues.Add($"W{w:00}:ungated_bypass");
                }
                else if (allValid)
                {
                    sigRefitsOk++;
                }
            }
            else
            {
                craftChecked++;
                if (wType <= 0 || !recipesByResult.TryGetValue(wType, out var list) || list.Count == 0)
                {
                    craftIssues.Add($"W{w:00}({wName}):no_recipe");
                    continue;
                }

                bool anyValidRecipe = false;
                bool anyUngated = false;
                bool anyGatedUnmet = false;

                foreach (Recipe rec in list)
                {
                    if (!Arms_ValidateRecipeStructure(rec, out bool allCondsMet, out string err, runExceptions, $"craft_{w:00}"))
                    {
                        craftIssues.Add($"W{w:00}:{err}");
                        continue;
                    }
                    anyValidRecipe = true;
                    if (rec.Conditions.Count == 0) anyUngated = true;
                    else if (!allCondsMet) anyGatedUnmet = true;

                    // Live ingredient resolution & sample logging on family entry weapons + endgame gated weapons
                    if (w is 34 or 46 or 58 or 70 or 82 or 88 or 91 or 93)
                    {
                        bool liveStockOk = Arms_CheckRecipeIngredientsResolvable(rec, out string[] ingSummary, out string[] tileSummary);
                        if (!liveStockOk)
                            craftIssues.Add($"W{w:00}:unresolvable_group_or_item");
                        sampledRecipes.Add(new
                        {
                            weapon = w,
                            name = wName,
                            ingredients = ingSummary,
                            tiles = tileSummary,
                            conditions = rec.Conditions.Select(c => c.Description?.Value ?? "cond").ToArray(),
                            conditionsMetNow = allCondsMet,
                            resolvable = liveStockOk
                        });
                    }
                }

                if (anyValidRecipe)
                {
                    craftOk++;
                    if (anyUngated && w is 34 or 46 or 58 or 70 or 82)
                        craftAffordableEntry++;
                    if (anyGatedUnmet)
                        craftGatedEndgame++;
                }
            }
        }

        // Also perform a live Recipe.FindRecipes() inventory match test on the first ungated craftable entry weapon in bounds
        bool liveFindOk = true;
        string liveFindDetail = "no_entry_weapon_in_slice";
        int[] entryCandidates = [34, 46, 58, 70, 82];
        foreach (int ew in entryCandidates)
        {
            if (!Arms_InBounds(ew)) continue;
            int wType = Conquest.Weapon(ew);
            if (!recipesByResult.TryGetValue(wType, out var rlist)) continue;
            Recipe rec = rlist.FirstOrDefault(r => r.Conditions.Count == 0);
            if (rec == null) continue;

            try
            {
                // Stock exact required items in slots 10..39 and verify every required item & group resolves cleanly
                int slot = 10;
                foreach (Item req in rec.requiredItem)
                {
                    if (slot >= 40) break;
                    int giveType = Arms_ResolveGroupOrItem(rec, req.type);
                    Gear(slot++, giveType, req.stack);
                }
                Recipe.FindRecipes();
                liveFindOk = true;
                liveFindDetail = $"W{ew:00}({Lang.GetItemNameValue(wType)}) stocked {rec.requiredItem.Count} ingredients, FindRecipes ok";
                for (int s = 10; s < slot; s++)
                    P.inventory[s].TurnToAir();
            }
            catch (Exception ex)
            {
                liveFindOk = false;
                liveFindDetail = $"W{ew:00} exception: {ex.Message}";
                runExceptions.Add($"recipe_live_W{ew:00}:{ex.Message}");
            }
            break;
        }

        Log("arms_recipes_summary", new
        {
            armorRefitsChecked,
            armorRefitsOk,
            sigRefitsChecked,
            sigRefitsOk,
            sigUngatedBypasses,
            craftChecked,
            craftOk,
            craftAffordableEntry,
            craftGatedEndgame,
            liveFindOk,
            liveFindDetail,
            sampledRecipes,
            armorRefitIssues = armorRefitIssues.Take(8).ToArray(),
            sigIssues = sigIssues.Take(8).ToArray(),
            craftIssues = craftIssues.Take(10).ToArray()
        });

        bool recipesPass = armorRefitsOk == armorRefitsChecked
            && sigRefitsOk == sigRefitsChecked
            && sigUngatedBypasses == 0
            && craftOk == craftChecked
            && liveFindOk;

        Checkpoint("arms_collection_recipes", recipesPass,
            $"armorRefits={armorRefitsOk}/{armorRefitsChecked}, sigRefits={sigRefitsOk}/{sigRefitsChecked} (bypasses={sigUngatedBypasses}), craft={craftOk}/{craftChecked} (gated={craftGatedEndgame}, entry={craftAffordableEntry}), live={liveFindDetail}");
    }

    private static bool Arms_ValidateRecipeStructure(
        Recipe rec, out bool allConditionsMet, out string error, List<string> runExceptions, string tag)
    {
        allConditionsMet = true;
        error = null;

        if (rec.createItem == null || rec.createItem.type <= 0 || rec.createItem.stack <= 0)
        {
            error = "invalid_output";
            return false;
        }

        if (rec.requiredItem == null || rec.requiredItem.Count == 0)
        {
            error = "no_ingredients";
            return false;
        }

        foreach (Item req in rec.requiredItem)
        {
            if (req == null || req.type <= 0 || req.type >= ItemLoader.ItemCount || req.stack <= 0)
            {
                error = $"bad_ingredient({req?.type ?? -1}x{req?.stack ?? 0})";
                return false;
            }
        }

        foreach (int tileId in rec.requiredTile)
        {
            if (tileId < 0 || tileId >= TileLoader.TileCount)
            {
                error = $"bad_tile({tileId})";
                return false;
            }
        }

        foreach (Condition cond in rec.Conditions)
        {
            try
            {
                if (!cond.IsMet())
                    allConditionsMet = false;
            }
            catch (Exception ex)
            {
                error = $"cond_exception({ex.GetType().Name})";
                runExceptions.Add($"recipe_cond_{tag}:{ex.Message}");
                return false;
            }
        }

        return true;
    }

    private static int Arms_ResolveGroupOrItem(Recipe rec, int itemType)
    {
        foreach (var kv in RecipeGroup.recipeGroups)
        {
            if (rec.AcceptsGroup(kv.Key) && kv.Value.ContainsItem(itemType) && kv.Value.ValidItems.Count > 0)
                return kv.Value.ValidItems.First();
        }
        return itemType;
    }

    private static bool Arms_CheckRecipeIngredientsResolvable(Recipe rec, out string[] ingredients, out string[] tiles)
    {
        var ingList = new List<string>();
        bool ok = true;
        foreach (Item req in rec.requiredItem)
        {
            int resolved = Arms_ResolveGroupOrItem(rec, req.type);
            if (resolved <= 0 || resolved >= ItemLoader.ItemCount)
                ok = false;
            ingList.Add($"{Lang.GetItemNameValue(resolved)}x{req.stack}");
        }

        var tileList = new List<string>();
        foreach (int t in rec.requiredTile)
        {
            var mt = TileLoader.GetTile(t);
            tileList.Add(mt != null ? mt.Name : (t < TileID.Count ? TileID.Search.GetName(t) : $"Tile{t}"));
        }

        ingredients = ingList.ToArray();
        tiles = tileList.ToArray();
        return ok;
    }

    // =========================================================================
    // Armor, Inventory, Ammo, Target & Observation Helpers
    // =========================================================================

    private static bool Arms_IsRawLoc(string text) =>
        string.IsNullOrWhiteSpace(text) || text.StartsWith("Mods.", StringComparison.Ordinal);

    private void Arms_ClearArmorSlots()
    {
        for (int i = 0; i < 3; i++)
            P.armor[i].TurnToAir();
    }

    private void Arms_StockStandardAmmo()
    {
        // Keep ammo inside main inventory slots 44..47 so Gear(slot, ...) stays within 0..49 on any harness.
        Gear(44, ItemID.MusketBall, 999);
        Gear(45, ItemID.Gel, 999);
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/BoltRound", out var boltRound))
            Gear(46, boltRound.Type, 999);
        else
            Gear(46, ItemID.SilverBullet, 999);
        Gear(47, ItemID.WoodenArrow, 999);
    }

    private bool Arms_EnsureAmmoForWeapon(Item weapon)
    {
        int need = weapon.useAmmo;
        if (need <= 0) return true;

        if (Arms_CountMatchingAmmo(need) > 50)
            return true;

        // Top up standard ammo slots if depleted
        Arms_StockStandardAmmo();
        if (Arms_CountMatchingAmmo(need) > 50)
            return true;

        // Dynamic fallback for any custom ammo type registered by other modules
        if (need < ItemLoader.ItemCount)
        {
            var direct = new Item(need);
            if (direct.ammo == need)
            {
                Gear(48, need, 999);
                return true;
            }
        }

        for (int id = 1; id < ItemLoader.ItemCount; id++)
        {
            var sample = new Item(id);
            if (sample.ammo == need)
            {
                Gear(48, id, 999);
                return true;
            }
        }

        return false;
    }

    private int Arms_CountMatchingAmmo(int ammoId)
    {
        if (ammoId <= 0) return 0;
        int total = 0;
        for (int i = 0; i < 58; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.ammo == ammoId)
                total += it.stack;
        }
        return total;
    }

    private void Arms_EnsurePinnedTargets(ref int nearId, Vector2 nearAnchor, ref int midId, Vector2 midAnchor)
    {
        if (!Arms_IsTargetAlive(nearId))
            nearId = Arms_SpawnPinnedTarget(nearAnchor);
        if (!Arms_IsTargetAlive(midId))
            midId = Arms_SpawnPinnedTarget(midAnchor);
    }

    private static bool Arms_IsTargetAlive(int npcIdx) =>
        npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active && Main.npc[npcIdx].life > 0;

    private static int Arms_SpawnPinnedTarget(Vector2 anchor)
    {
        int idx = NPC.NewNPC(new EntitySource_Misc("AtlasCheck.ArmsLab"), (int)anchor.X, (int)anchor.Y, NPCID.Zombie);
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC n = Main.npc[idx];
            n.Center = anchor;
            n.velocity = Vector2.Zero;
            n.lifeMax = 25000;
            n.life = 25000;
            n.defense = 10;
            n.damage = 0;
            n.knockBackResist = 0f;
            n.noGravity = true;
            n.timeLeft = 600;
            n.direction = -1;
            n.spriteDirection = -1;
            ArmsLabRuntime.PinnedTargets[idx] = anchor;
        }
        return idx;
    }

    private static void Arms_RefreshTarget(int npcIdx, Vector2 anchor)
    {
        if (!Arms_IsTargetAlive(npcIdx)) return;
        NPC n = Main.npc[npcIdx];
        n.Center = anchor;
        n.velocity = Vector2.Zero;
        n.life = n.lifeMax;
        n.damage = 0;
        n.timeLeft = 600;
        for (int b = n.buffType.Length - 1; b >= 0; b--)
        {
            if (n.buffType[b] > 0)
                n.DelBuff(b);
        }
    }

    private void Arms_ClearOwnedProjectilesAndSummonBuffs()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj.active && proj.owner == P.whoAmI)
                proj.Kill();
        }

        // Clear summon/transient buffs from previous weapon so minion/sentry slots start clean
        for (int b = P.buffType.Length - 1; b >= 0; b--)
        {
            int bt = P.buffType[b];
            if (bt > 0 && (Main.buffNoTimeDisplay[bt] || BuffLoader.GetBuff(bt)?.Mod?.Name == "Warhammer40kMod"))
                P.DelBuff(b);
        }
    }

    private void Arms_CleanupArena()
    {
        ArmsLabRuntime.SetNeutral();
        Arms_ClearOwnedProjectilesAndSummonBuffs();

        foreach (int npcIdx in ArmsLabRuntime.PinnedTargets.Keys.ToArray())
        {
            if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
                Main.npc[npcIdx].active = false;
        }
        ArmsLabRuntime.PinnedTargets.Clear();
        ClearFoes();
    }

    private HashSet<int> Arms_SnapshotPlayerBuffs()
    {
        var set = new HashSet<int>();
        for (int b = 0; b < P.buffType.Length; b++)
        {
            if (P.buffType[b] > 0 && P.buffTime[b] > 0)
                set.Add(P.buffType[b]);
        }
        return set;
    }

    private Dictionary<int, ArmsProjSnapshot> Arms_SnapshotOwnedProjectiles()
    {
        var map = new Dictionary<int, ArmsProjSnapshot>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == P.whoAmI)
                map[i] = new ArmsProjSnapshot(p);
        }
        return map;
    }

    private void Arms_CompareOwnedProjectiles(
        Dictionary<int, ArmsProjSnapshot> before, out int mutatedUnits, out int collapsedExisting)
    {
        mutatedUnits = 0;
        collapsedExisting = 0;
        foreach (var kv in before)
        {
            int id = kv.Key;
            ArmsProjSnapshot old = kv.Value;
            Projectile cur = Main.projectile[id];
            if (!cur.active || cur.type != old.Type || cur.owner != P.whoAmI)
            {
                collapsedExisting++;
                continue;
            }

            bool aiChanged = MathF.Abs(cur.ai[0] - old.Ai0) > 0.01f
                || MathF.Abs(cur.ai[1] - old.Ai1) > 0.01f
                || MathF.Abs(cur.ai[2] - old.Ai2) > 0.01f;
            bool timerCut = cur.timeLeft < old.TimeLeft - 60;

            if (aiChanged || timerCut)
                mutatedUnits++;
        }
    }

    private void Arms_CountActiveUnits(out int minions, out int sentries, out float minionSlots)
    {
        minions = 0;
        sentries = 0;
        minionSlots = 0f;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != P.whoAmI) continue;
            if (p.minion)
            {
                minions++;
                minionSlots += p.minionSlots;
            }
            if (p.sentry)
                sentries++;
        }
    }

    private static bool Arms_AnyProjActive(List<int> projIds)
    {
        for (int i = 0; i < projIds.Count; i++)
        {
            int id = projIds[i];
            if (id >= 0 && id < Main.maxProjectiles && Main.projectile[id].active)
                return true;
        }
        return false;
    }

    private string[] Arms_ReadTooltips(Item item)
    {
        if (Main.dedServ || item?.ModItem == null)
            return Array.Empty<string>();
        var lines = new List<TooltipLine> { new(Mod, "ItemName", item.Name ?? "") };
        item.ModItem.ModifyTooltips(lines);
        return lines.Skip(1).Select(l => $"{l.Name}={l.Text}").ToArray();
    }

    private string[] Arms_SafeReadTooltips(Item item, ref string weaponEx, List<string> runExceptions, int w, string tag)
    {
        try
        {
            return Arms_ReadTooltips(item);
        }
        catch (Exception ex)
        {
            weaponEx = (weaponEx == null ? "" : weaponEx + "; ") + $"Tooltip({tag}):{ex.Message}";
            runExceptions.Add($"w{w:00}_{tag}:{ex.Message}");
            return Array.Empty<string>();
        }
    }

    private static string Arms_TooltipDelta(string[] before, string[] after)
    {
        if (before.SequenceEqual(after)) return "";
        string b = string.Join(" | ", before);
        string a = string.Join(" | ", after);
        if (b.Length > 100) b = b[..100];
        if (a.Length > 100) a = a[..100];
        return $"{b} => {a}";
    }

    private static void Arms_AccumulateFamily(
        Dictionary<string, (int Tested, int Passed, int LmbOk, int RmbOk, int Distinct, int Impacts)> stats,
        string family, bool pass, bool lmbOk, bool rmbOk, bool distinct, bool hadImpact)
    {
        stats.TryGetValue(family, out var cur);
        stats[family] = (
            cur.Tested + 1,
            cur.Passed + (pass ? 1 : 0),
            cur.LmbOk + (lmbOk ? 1 : 0),
            cur.RmbOk + (rmbOk ? 1 : 0),
            cur.Distinct + (distinct ? 1 : 0),
            cur.Impacts + (hadImpact ? 1 : 0)
        );
    }
}
