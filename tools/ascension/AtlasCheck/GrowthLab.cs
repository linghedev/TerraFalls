using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.Items.Materials;

namespace AtlasCheck;

/// <summary>
/// Isolated input/aim bridge for GrowthLab (strictly inert when Active == false so sibling suites are unaffected).
/// Drives legal player controls (walking, jumping, mouse aim) and forwards public Channel 8 pilot input
/// after Player.Update so Colossus weapon verification works reliably even when the QA window is unfocused.
/// </summary>
internal static class GrowthLabInput
{
    public static bool Active;
    public static bool MoveLeft;
    public static bool MoveRight;
    public static bool Jump;
    public static bool HoldLeftMouse;
    public static bool HoldRightMouse;
    public static bool HasAim;
    public static Vector2 AimWorld;
    public static int PilotInputMask;

    public static void BeginSession()
    {
        Active = true;
        ResetControls();
    }

    public static void ResetControls()
    {
        MoveLeft = false;
        MoveRight = false;
        Jump = false;
        HoldLeftMouse = false;
        HoldRightMouse = false;
        HasAim = false;
        AimWorld = Vector2.Zero;
        PilotInputMask = 0;
    }

    public static void EndSession()
    {
        ResetControls();
        Active = false;
    }

    public static void ApplyAim(Vector2 worldPos)
    {
        if (!float.IsFinite(worldPos.X) || !float.IsFinite(worldPos.Y))
            return;
        Vector2 screenPos = worldPos - Main.screenPosition;
        int mx = Math.Clamp((int)MathF.Round(screenPos.X), 16, Math.Max(32, Main.screenWidth - 17));
        int my = Math.Clamp((int)MathF.Round(screenPos.Y), 16, Math.Max(32, Main.screenHeight - 17));
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
    }
}

public sealed class GrowthShots : GlobalProjectile
{
    // SP recycles both the slot and identity between salvos. Count actual creation
    // events, including shells whose impact lands within their first update.
    internal static int Normal, Overclock;
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!GrowthLabInput.Active || projectile.owner!=Main.myPlayer ||
            projectile.ModProjectile is not ColossusPlasmaShell || projectile.ai[0]>=1.5f) return;
        if (projectile.ai[0]>=0.5f) Overclock++; else Normal++;
    }
}

public sealed class GrowthLabInputPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (!GrowthLabInput.Active || Player.whoAmI != Main.myPlayer)
            return;

        if (GrowthLabInput.HasAim)
            GrowthLabInput.ApplyAim(GrowthLabInput.AimWorld);

        if (GrowthLabInput.MoveLeft)
        {
            Player.controlLeft = true;
            Player.controlRight = false;
        }
        else if (GrowthLabInput.MoveRight)
        {
            Player.controlRight = true;
            Player.controlLeft = false;
        }

        if (GrowthLabInput.Jump)
            Player.controlJump = true;

        if (GrowthLabInput.HoldLeftMouse)
        {
            Main.mouseLeft = true;
            Player.controlUseItem = true;
        }

        if (GrowthLabInput.HoldRightMouse)
        {
            Main.mouseRight = true;
            Player.controlUseTile = true;
        }
    }
}

public sealed class GrowthLabInputSystem : ModSystem
{
    public override void OnWorldUnload() => GrowthLabInput.EndSession();

    public override void ClearWorld() => GrowthLabInput.EndSession();

    public override void PostUpdatePlayers()
    {
        if (!GrowthLabInput.Active || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer)
            return;

        if (GrowthLabInput.HasAim)
            GrowthLabInput.ApplyAim(GrowthLabInput.AimWorld);

        // In SP, ColossusPilot.PostUpdate runs inside Player.Update and sends mask=0 if !Main.hasFocus.
        // Re-sending the public Channel 8 Action 8 (PilotInput) in PostUpdatePlayers ensures firing
        // reaches ColossusSystem.PostUpdateWorld reliably in both focused and unfocused QA windows.
        if (GrowthLabInput.PilotInputMask != 0 && ColossusSystem.Instance is { State: ColossusState.Piloted } sys && sys.IsPilotedBy(Main.LocalPlayer))
            Conquest.Send(8, 8, GrowthLabInput.PilotInputMask);
    }
}

public sealed partial class Check : ModSystem
{
    private const int GrowthLab_TotalProbes = 2; // 0 = Apothecary, 1 = Colossus Titan
    private const int GrowthLab_TestSlotBase = 20;
    private const int GrowthLab_TestSlotCount = 16;

    // Public Channel 8 action constants (ColossusData is internal in Warhammer40kMod)
    private const int GrowthLab_ColossusChannel = 8;
    private const int GrowthLab_ColossusBit = 22;
    private const int GrowthLab_ColossusActionStatus = 0;
    private const int GrowthLab_ColossusActionInvest = 1;
    private const int GrowthLab_ColossusActionFabricate = 2;
    private const int GrowthLab_ColossusActionClaimRelay = 3;
    private const int GrowthLab_ColossusActionDeployOrBoard = 4;
    private const int GrowthLab_ColossusActionStation = 5;
    private const int GrowthLab_ColossusActionWithdraw = 6;
    private const int GrowthLab_ColossusActionFieldRefit = 7;
    private const int GrowthLab_ColossusActionPilotInput = 8;
    private const int GrowthLab_ColossusMaxHull = 1000;
    private const int GrowthLab_ColossusMaxFuel = 1000;
    private const int GrowthLab_ColossusSiegeChargeCost = 420;
    private const int GrowthLab_ColossusOverclockHeat = 60;

    private readonly struct GrowthLab_MatReq
    {
        public readonly int ItemType;
        public readonly int AltItemType;
        public readonly int Stack;

        public GrowthLab_MatReq(int itemType, int stack, int altItemType = 0)
        {
            ItemType = itemType;
            AltItemType = altItemType;
            Stack = stack;
        }
    }

    private IEnumerable<int> TestGrowth()
    {
        int start = Math.Max(0, Offset);
        int end = Limit > 0 ? Math.Min(GrowthLab_TotalProbes, start + Limit) : GrowthLab_TotalProbes;
        bool runApothecary = start <= 0 && end > 0;
        bool runColossus = start <= 1 && end > 1;

        var missingSites = new List<int>();
        var siteCoords = new List<object>();
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 pos = Conquest.Site(s);
            if (pos == Vector2.Zero)
                missingSites.Add(s);
            siteCoords.Add(new { site = s, x = (int)pos.X, y = (int)pos.Y });
        }

        Log("growth_start", new
        {
            mode = Mode ?? "",
            offset = Offset,
            limit = Limit,
            start,
            end,
            runApothecary,
            runColossus,
            tick = Tick,
            netMode = Main.netMode,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            sites = siteCoords,
            missingSites,
            harnessAids = new[]
            {
                "Parent probe HP/mana restore & death prevention",
                "Natural hostile spawn suppression",
                "Move(Vector2), Gear(slot,type,stack), Equip(f), Strike(npc,4000), OpenField(), ClearFoes()"
            },
            fixtureAids = new[]
            {
                "Index 0: Gear() loads exact upgrade/offering materials into inventory slots 20..35 per step (negative insufficient-material gates checked first); disposable vanilla Paladin/BlueSlime targets spawned via NPC.NewNPC on OpenField() for live active-skill hit/debuff verification; Equip(0) tests suited Gene synergy",
                "Index 1: Gear() loads exact Colossus Stage 0..3 materials and 2 CeramiteBar refit bars into slots 20..35 per step (negative gates checked first); disposable vanilla BlueSlime/Paladin targets spawned via NPC.NewNPC for Stage 1 combat-charge check and piloted Plasma/Siege/Sentry live fire; GrowthLabInputPlayer/GrowthLabInputSystem drives legal movement/jump controls, mouse aim, and public Channel 8 Action 8 pilot input"
            }
        });

        bool cleanOk = Conquest.Clean(P);
        Checkpoint("growth_env_clean", cleanOk,
            cleanOk ? "Conquest.Clean(P) == true" : "Conquest.Clean(P) is false; aborting.");

        bool sitesOk = missingSites.Count == 0;
        Checkpoint("growth_env_sites", sitesOk,
            sitesOk ? "All 5 Ascension world sites present" : $"Missing world sites: [{string.Join(",", missingSites)}]; aborting.");

        ApothecarySystem apSys = Conquest.Module(ApothecaryCatalog.ChannelId) as ApothecarySystem;
        ColossusSystem colSys = ColossusSystem.Instance;
        bool modulesOk = apSys != null
            && colSys != null
            && ReferenceEquals(Conquest.Module(GrowthLab_ColossusChannel), colSys);
        Checkpoint("growth_env_modules", modulesOk,
            modulesOk
                ? "Channel 7 (ApothecarySystem) and Channel 8 (ColossusSystem) resolved"
                : $"Missing module: apSys={apSys != null}, colSys={colSys != null}");

        if (!cleanOk || !sitesOk || !modulesOk)
        {
            Log("growth_abort", new { cleanOk, sitesOk, modulesOk });
            yield break;
        }

        if (!runApothecary && !runColossus)
        {
            Log("growth_empty_slice", new { offset = Offset, limit = Limit, start, end });
            yield break;
        }

        Vector2 field = OpenField();
        bool fieldOk = field != Vector2.Zero;
        Checkpoint("growth_env_open_field", fieldOk,
            fieldOk ? $"OpenField at ({(int)field.X},{(int)field.Y})" : "OpenField() returned Vector2.Zero");
        if (!fieldOk)
            yield break;

        // Wait briefly for world/gantry initialization and clear any leftover busy state.
        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;
        yield return 1;
        yield return 1;

        GrowthLabInput.BeginSession();
        try
        {
            if (runApothecary)
            {
                foreach (int w in GrowthLab_RunApothecary(apSys, field))
                    yield return w;
            }

            if (runColossus)
            {
                foreach (int w in GrowthLab_RunColossus(colSys, field))
                    yield return w;
            }
        }
        finally
        {
            GrowthLabInput.EndSession();
            GrowthLab_ClearTestSlots();
            ClearFoes();
        }

        ApothecaryPlayer apFinal = P.GetModPlayer<ApothecaryPlayer>();
        Log("growth_complete", new
        {
            tick = Tick,
            runApothecary,
            runColossus,
            apothecary = new
            {
                geneTier = apFinal.GetTier(ApothecaryTrack.Gene),
                meleeTier = apFinal.GetTier(ApothecaryTrack.Melee),
                implantTier = apFinal.GetTier(ApothecaryTrack.Implant),
                psyTier = apFinal.GetTier(ApothecaryTrack.Psy),
                totalTiers = apFinal.TotalTiers,
                awakeningBit21 = Conquest.Won(ApothecaryCatalog.AwakeningBit),
                awakeningActive = apSys.AwakeningActive
            },
            colossus = new
            {
                stage = colSys.Stage,
                isBuilt = colSys.IsBuilt,
                titanBit22 = Conquest.Won(GrowthLab_ColossusBit),
                state = colSys.State.ToString(),
                hull = colSys.Hull,
                fuel = colSys.Fuel,
                refitCooldown = colSys.RefitCooldown
            },
            busy = Conquest.Busy,
            newBattle = Conquest.NewBattle,
            clean = Conquest.Clean(P)
        });
    }

    // =========================================================================
    // Index 0: Module Apothecary (Channel 7) — All 4 Tracks, Legit Material
    // Upgrades, Interactive Awakening Rite (Bit 21), Modes & Active Skills
    // =========================================================================

    private IEnumerable<int> GrowthLab_RunApothecary(ApothecarySystem sys, Vector2 field)
    {
        ApothecaryPlayer ap = P.GetModPlayer<ApothecaryPlayer>();
        Vector2 site0 = Conquest.Site(0);
        Vector2 site1 = Conquest.Site(1); // Cathedral / Chapel
        Vector2 site2 = Conquest.Site(2); // Works / Factory

        Vector2 chapelSpot = GrowthLab_SnapFloor(site1, 44, 74, 16, 28);
        Vector2 factorySpot = GrowthLab_SnapFloor(site2, 44, 74, 16, 28);

        GrowthLab_ClearTestSlots();
        ClearFoes();
        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        // Exercise Action 0 (StatusReport) and Status(p, 0..5) endpoints
        string statusSummaryStart = Conquest.Status(ApothecaryCatalog.ChannelId, P, 0);
        string statusRiteStart = Conquest.Status(ApothecaryCatalog.ChannelId, P, 5);
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StatusReport, 0);
        yield return 1;
        yield return 1;

        Log("apothecary_start", new
        {
            tick = Tick,
            initialTiers = new[]
            {
                ap.GetTier(ApothecaryTrack.Gene),
                ap.GetTier(ApothecaryTrack.Melee),
                ap.GetTier(ApothecaryTrack.Implant),
                ap.GetTier(ApothecaryTrack.Psy)
            },
            wonBit21 = Conquest.Won(ApothecaryCatalog.AwakeningBit),
            statusSummaryStart,
            statusRiteStart,
            chapelSpot = new { x = (int)chapelSpot.X, y = (int)chapelSpot.Y },
            factorySpot = new { x = (int)factorySpot.X, y = (int)factorySpot.Y }
        });

        // Capture initial Apothecarion Console still near Chapel (then immediately close)
        Move(chapelSpot);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.ToggleConsole, 0);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        Still("growth_apothecary_console_initial");
        yield return 1;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.ToggleConsole, 0);
        foreach (int w in GrowthLab_WaitTicks(2)) yield return w;

        // ---------------------------------------------------------------------
        // 0A. Negative Gates (No-Lab, Missing/Partial Mats, Wrong-Lab, Locked Mode/Skill, Psy Bit 21 Gate)
        // ---------------------------------------------------------------------
        bool gateNoLabOk = true;
        bool gateMissingMatOk = true;
        bool gatePartialMatOk = true;
        bool gateLockedControlsOk = true;
        bool gateWrongLabImplantOk = true;
        bool gateWrongLabAwakeningOk = true;
        bool gatePsyNeedsBit21Ok = true;

        // Pick a spot genuinely outside both Chapel & Factory labs (OpenField or City site 0)
        Vector2 noLabPos = field;
        Move(noLabPos);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        if (ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Either, out _))
        {
            Move(GrowthLab_SnapFloor(site0, 32, 52, 14, 24));
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        }

        if (!ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Either, out _) && ap.GetTier(ApothecaryTrack.Gene) == 0)
        {
            ApothecaryCost[] geneT1 = ApothecaryCatalog.UpgradeCost(ApothecaryTrack.Gene, 1);
            int[] before = GrowthLab_LoadApothecaryCosts(geneT1, surplusFirst: 0);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)ApothecaryTrack.Gene);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gateNoLabOk = ap.GetTier(ApothecaryTrack.Gene) == 0 && GrowthLab_VerifyApothecaryUnchanged(geneT1, before);
            GrowthLab_ClearTestSlots();
        }

        // Factory gates: missing mats, partial mats, locked mode/skill, wrong lab for Awakening
        Move(factorySpot);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
        bool factoryLandmark = ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Factory, out bool fLand) && fLand;

        if (ap.GetTier(ApothecaryTrack.Gene) == 0)
        {
            ApothecaryCost[] geneT1 = ApothecaryCatalog.UpgradeCost(ApothecaryTrack.Gene, 1);
            GrowthLab_RemoveItemTypes(geneT1);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)ApothecaryTrack.Gene);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gateMissingMatOk = ap.GetTier(ApothecaryTrack.Gene) == 0;

            // Partial materials: -1 on first required item must fail and consume nothing
            int[] beforePartial = GrowthLab_LoadApothecaryCosts(geneT1, surplusFirst: -1);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)ApothecaryTrack.Gene);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gatePartialMatOk = ap.GetTier(ApothecaryTrack.Gene) == 0 && GrowthLab_VerifyApothecaryUnchanged(geneT1, beforePartial);
            GrowthLab_ClearTestSlots();

            // Locked track mode/skill/cast attempts must be rejected
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Gene << 2) | 1);
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CycleMode, (int)ApothecaryTrack.Gene);
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)ApothecaryTrack.Gene);
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, (int)ApothecaryTrack.Gene);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gateLockedControlsOk = ap.GetMode(ApothecaryTrack.Gene) == 0 && ap.GetCooldown(ApothecaryTrack.Gene) == 0;
        }

        if (!ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Chapel, out _))
        {
            ApothecaryCost[] offering = ApothecaryCatalog.AwakeningOffering();
            int[] beforeOffer = GrowthLab_LoadApothecaryCosts(offering, surplusFirst: 0);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StartAwakening, 0);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gateWrongLabAwakeningOk = !sys.AwakeningActive && GrowthLab_VerifyApothecaryUnchanged(offering, beforeOffer);
            GrowthLab_ClearTestSlots();
        }

        // Chapel gates: wrong lab for Implant + Psy requires Bit 21 before Tier 1 upgrade
        Move(chapelSpot);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
        bool chapelLandmark = ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Chapel, out bool cLand) && cLand;

        if (!ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Factory, out _) && ap.GetTier(ApothecaryTrack.Implant) == 0)
        {
            ApothecaryCost[] impT1 = ApothecaryCatalog.UpgradeCost(ApothecaryTrack.Implant, 1);
            int[] beforeImp = GrowthLab_LoadApothecaryCosts(impT1, surplusFirst: 0);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)ApothecaryTrack.Implant);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gateWrongLabImplantOk = ap.GetTier(ApothecaryTrack.Implant) == 0 && GrowthLab_VerifyApothecaryUnchanged(impT1, beforeImp);
            GrowthLab_ClearTestSlots();
        }

        if (!Conquest.Won(ApothecaryCatalog.AwakeningBit) && ap.GetTier(ApothecaryTrack.Psy) == 0)
        {
            ApothecaryCost[] psyT1 = ApothecaryCatalog.UpgradeCost(ApothecaryTrack.Psy, 1);
            int[] beforePsy = GrowthLab_LoadApothecaryCosts(psyT1, surplusFirst: 0);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)ApothecaryTrack.Psy);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gatePsyNeedsBit21Ok = ap.GetTier(ApothecaryTrack.Psy) == 0 && GrowthLab_VerifyApothecaryUnchanged(psyT1, beforePsy);
            GrowthLab_ClearTestSlots();
        }

        bool allNegGatesOk = factoryLandmark && chapelLandmark && gateNoLabOk && gateMissingMatOk
            && gatePartialMatOk && gateLockedControlsOk && gateWrongLabImplantOk
            && gateWrongLabAwakeningOk && gatePsyNeedsBit21Ok;
        Checkpoint("apothecary_negative_gates", allNegGatesOk,
            $"FactoryLand={factoryLandmark} ChapelLand={chapelLandmark} NoLab={gateNoLabOk} MissingMat={gateMissingMatOk} PartialMat={gatePartialMatOk} Locked={gateLockedControlsOk} WrongLabImp={gateWrongLabImplantOk} WrongLabRite={gateWrongLabAwakeningOk} PsyBit21Gate={gatePsyNeedsBit21Ok}");

        // ---------------------------------------------------------------------
        // 0B. Legit Material Upgrades: Tracks 0 (Gene), 1 (Melee), 2 (Implant) T0 -> T1 -> T2 -> T3
        // ---------------------------------------------------------------------
        bool geneUpOk = true;
        int geneLifeBefore = P.statLifeMax2;
        int geneDefBefore = P.statDefense;
        for (int tier = ap.GetTier(ApothecaryTrack.Gene) + 1; tier <= ApothecaryCatalog.MaxTier; tier++)
        {
            bool stepOk = false;
            foreach (int w in GrowthLab_DoApothecaryUpgrade(ApothecaryTrack.Gene, tier, chapelSpot, ok => stepOk = ok))
                yield return w;
            geneUpOk &= stepOk;
        }
        bool geneStatsOk = P.statLifeMax2 > geneLifeBefore && P.statDefense > geneDefBefore;
        Checkpoint("apothecary_track_gene_t1_t3", geneUpOk && geneStatsOk && ap.GetTier(ApothecaryTrack.Gene) == 3,
            $"Tier={ap.GetTier(ApothecaryTrack.Gene)} Mode={ap.GetMode(ApothecaryTrack.Gene)} LifeMax={geneLifeBefore}->{P.statLifeMax2} Def={geneDefBefore}->{P.statDefense}");

        bool meleeUpOk = true;
        float meleeDmgBefore = P.GetDamage(DamageClass.Melee).Additive;
        float meleeSpdBefore = P.GetAttackSpeed(DamageClass.Melee);
        for (int tier = ap.GetTier(ApothecaryTrack.Melee) + 1; tier <= ApothecaryCatalog.MaxTier; tier++)
        {
            bool stepOk = false;
            foreach (int w in GrowthLab_DoApothecaryUpgrade(ApothecaryTrack.Melee, tier, factorySpot, ok => stepOk = ok))
                yield return w;
            meleeUpOk &= stepOk;
        }
        bool meleeStatsOk = P.GetDamage(DamageClass.Melee).Additive > meleeDmgBefore && P.GetAttackSpeed(DamageClass.Melee) > meleeSpdBefore;
        Checkpoint("apothecary_track_melee_t1_t3", meleeUpOk && meleeStatsOk && ap.GetTier(ApothecaryTrack.Melee) == 3,
            $"Tier={ap.GetTier(ApothecaryTrack.Melee)} Mode={ap.GetMode(ApothecaryTrack.Melee)} MeleeDmgAdd={meleeDmgBefore:F2}->{P.GetDamage(DamageClass.Melee).Additive:F2} Spd={meleeSpdBefore:F2}->{P.GetAttackSpeed(DamageClass.Melee):F2}");

        bool impUpOk = true;
        float rangedDmgBefore = P.GetDamage(DamageClass.Ranged).Additive;
        for (int tier = ap.GetTier(ApothecaryTrack.Implant) + 1; tier <= ApothecaryCatalog.MaxTier; tier++)
        {
            bool stepOk = false;
            foreach (int w in GrowthLab_DoApothecaryUpgrade(ApothecaryTrack.Implant, tier, factorySpot, ok => stepOk = ok))
                yield return w;
            impUpOk &= stepOk;
        }
        bool impStatsOk = P.GetDamage(DamageClass.Ranged).Additive > rangedDmgBefore;
        Checkpoint("apothecary_track_implant_t1_t3", impUpOk && impStatsOk && ap.GetTier(ApothecaryTrack.Implant) == 3,
            $"Tier={ap.GetTier(ApothecaryTrack.Implant)} Mode={ap.GetMode(ApothecaryTrack.Implant)} RangedDmgAdd={rangedDmgBefore:F2}->{P.GetDamage(DamageClass.Ranged).Additive:F2}");

        // ---------------------------------------------------------------------
        // 0C. Interactive Psychic Awakening Rite (Bit 21) -> Unlocks Psy Tier 1
        // ---------------------------------------------------------------------
        Vector2 riteSpot = GrowthLab_FindAwakeningSurfaceSpot(site1);
        Move(riteSpot);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;

        // Negative gate: StartAwakening with missing offering at valid Chapel surface must fail
        ApothecaryCost[] riteOffering = ApothecaryCatalog.AwakeningOffering();
        GrowthLab_RemoveItemTypes(riteOffering);
        yield return 1;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StartAwakening, 0);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        bool riteMissingOfferRejected = !sys.AwakeningActive;

        // Start Awakening Rite with exact offering (trying alternate nearby Chapel surface spots if tile clearance blocks)
        bool riteStarted = false;
        bool offeringConsumed = false;
        float[] riteOffsets = [0f, 180f, -180f, 340f, -340f, 520f, -520f];
        for (int oi = 0; oi < riteOffsets.Length && !riteStarted; oi++)
        {
            Vector2 probe = GrowthLab_SnapFloor(site1 + new Vector2(riteOffsets[oi], 0f), 48, 80, 18, 32);
            Move(probe);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            if ((!P.ZoneOverworldHeight && !P.ZoneSkyHeight) || !ApothecaryCatalog.HasLabAccess(P, ApothecaryLab.Chapel, out _))
                continue;

            int[] beforeOffer = GrowthLab_LoadApothecaryCosts(riteOffering, surplusFirst: 1);
            yield return 1;
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StartAwakening, 0);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

            if (sys.AwakeningActive)
            {
                riteStarted = true;
                riteSpot = probe;
                offeringConsumed = GrowthLab_VerifyApothecaryConsumed(riteOffering, beforeOffer);
            }
            GrowthLab_ClearTestSlots();
        }

        int anchorProjType = ModContent.ProjectileType<ApothecaryRitualAnchor>();
        int echoNpcType = ModContent.NPCType<ApothecaryWarpEcho>();
        int conduitNpcType = ModContent.NPCType<ApothecaryWarpConduit>();
        int wardenNpcType = ModContent.NPCType<ApothecaryAstralWarden>();
        int warpBoltType = ModContent.ProjectileType<ApothecaryWarpBolt>();
        int warpShearType = ModContent.ProjectileType<ApothecaryWarpShear>();
        int psyAegisBuff = ModContent.BuffType<ApothecaryPsyAegisBuff>();

        bool hasAnchorProj = GrowthLab_HasProjectileType(anchorProjType);
        Checkpoint("apothecary_awakening_start",
            riteMissingOfferRejected && riteStarted && offeringConsumed && sys.IsBattle && Conquest.Busy && hasAnchorProj,
            $"MissingOfferBlocked={riteMissingOfferRejected} Started={riteStarted} OfferingConsumed={offeringConsumed} IsBattle={sys.IsBattle} AnchorProj={hasAnchorProj} Phase={sys.AwakeningPhase}");

        if (riteStarted)
        {
            int riftSealType = ModContent.ItemType<RiftSeal>();
            int riftSealsBefore = ApothecaryCatalog.CountInInventory(P, riftSealType);

            bool sawPhase1 = sys.AwakeningPhase == 1;
            bool sawPhase2 = false;
            bool sawPhase3 = false;
            bool sawNodeAttuned = false;
            bool usedRitualPulse = false;
            bool sawConduit = false;
            bool disruptedConduit = false;
            bool killedConduit = false;
            bool sawShear = false;
            bool sawWarden = false;
            bool killedWarden = false;
            bool sawNodeAegisBuff = false;

            bool stillP1 = false;
            bool stillConduit = false;
            bool stillWarden = false;

            int lastProgress = sys.AwakeningProgress;
            int lastPulseTick = -1000;
            int maxPhaseSeen = sys.AwakeningPhase;

            const int maxRiteTicks = 6400;
            for (int t = 0; t < maxRiteTicks && sys.AwakeningActive; t++)
            {
                if (sys.AwakeningPhase == 1) sawPhase1 = true;
                if (sys.AwakeningPhase == 2) sawPhase2 = true;
                if (sys.AwakeningPhase == 3) sawPhase3 = true;
                if (sys.AwakeningPhase > maxPhaseSeen)
                {
                    maxPhaseSeen = sys.AwakeningPhase;
                    Log("apothecary_awakening_phase", new
                    {
                        tick = Tick,
                        step = t,
                        phase = sys.AwakeningPhase,
                        progress = sys.AwakeningProgress,
                        stability = sys.AwakeningStability,
                        wardenAlive = sys.WardenAlive
                    });
                }

                if (P.HasBuff(psyAegisBuff))
                    sawNodeAegisBuff = true;
                if (GrowthLab_HasProjectileType(warpShearType))
                    sawShear = true;

                // Capture Phase 1 action still once obelisk + node (and ideally an echo) are active
                if (!stillP1 && t >= 100 && sys.AwakeningPhase == 1)
                {
                    Still("growth_apothecary_awakening_p1");
                    stillP1 = true;
                    yield return 1;
                }

                // Step aside horizontally if an Astral Shear column is directly over the player
                Projectile dangerShear = GrowthLab_FindNearestProjectile(warpShearType, P.Center, 72f);
                if (dangerShear != null)
                {
                    float dodgeDir = P.Center.X >= dangerShear.Center.X ? 1f : -1f;
                    Vector2 dodgePos = GrowthLab_SnapFloor(new Vector2(dangerShear.Center.X + dodgeDir * 96f, sys.AwakeningAnchor.Y), 32, 52, 16, 24);
                    Move(dodgePos);
                    yield return 1;
                    continue;
                }

                // Priority 1: Interactive Perils Conduit (disrupt with RitualPulse, capture still, then shatter via Strike)
                NPC conduit = GrowthLab_FindNpcByType(conduitNpcType, sys.AwakeningAnchor, ApothecarySystem.ArenaRadius);
                if (conduit != null)
                {
                    sawConduit = true;
                    Vector2 standNear = GrowthLab_SnapFloor(new Vector2(conduit.Center.X - 56f, sys.AwakeningAnchor.Y), 32, 52, 16, 28);
                    Move(standNear);
                    yield return 1;

                    if (!stillConduit)
                    {
                        Still("growth_apothecary_awakening_conduit");
                        stillConduit = true;
                        yield return 1;
                    }

                    // Test RitualPulse disruption on Perils Conduit (-90t charge + 65 dmg)
                    if (!disruptedConduit && Tick - lastPulseTick >= 125 && Vector2.Distance(P.Center, conduit.Center) <= 320f)
                    {
                        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.RitualPulse, 0);
                        lastPulseTick = Tick;
                        usedRitualPulse = true;
                        disruptedConduit = true;
                        yield return 1;
                    }

                    foreach (int w in GrowthLab_EngageTarget(conduit, sys.AwakeningAnchor, maxTicks: 50))
                        yield return w;
                    if (!conduit.active || conduit.life <= 0)
                        killedConduit = true;
                    lastProgress = sys.AwakeningProgress;
                    continue;
                }

                // Priority 2: Phase 3 Astral Warden mini-boss
                NPC warden = GrowthLab_FindNpcByType(wardenNpcType, sys.AwakeningAnchor, ApothecarySystem.ArenaRadius);
                if (warden != null)
                {
                    sawWarden = true;
                    if (!stillWarden)
                    {
                        Vector2 viewPos = GrowthLab_SnapFloor(new Vector2(warden.Center.X - 80f, sys.AwakeningAnchor.Y), 32, 52, 16, 28);
                        Move(viewPos);
                        yield return 1;
                        Still("growth_apothecary_awakening_warden");
                        stillWarden = true;
                        yield return 1;
                    }

                    foreach (int w in GrowthLab_EngageTarget(warden, sys.AwakeningAnchor, maxTicks: 70))
                        yield return w;
                    if (!warden.active || warden.life <= 0)
                        killedWarden = true;
                    continue;
                }

                // In Phase 2, once progress >= 55 and before tick 480, hold briefly until the first Perils Conduit spawns
                // (initial conduit timer is 420 ticks) so the Perils Conduit mechanic is always exercised before Phase 3.
                bool holdForConduit = sys.AwakeningPhase == 2 && sys.AwakeningProgress >= 55 && !sawConduit && t < 480;
                if (holdForConduit && sys.AwakeningProgress >= 65)
                {
                    Move(sys.AwakeningAnchor);
                    yield return 1;
                    continue;
                }

                // Priority 3: Interactive Harmonic Resonance Node (stand-in capture + RitualPulse surge)
                if (!holdForConduit && GrowthLab_TryFindActiveNode(sys, out Vector2 nodePos))
                {
                    Vector2 standNode = new(nodePos.X, nodePos.Y + 22f);
                    if (Vector2.Distance(P.Center, nodePos) > 48f)
                        Move(standNode);

                    // Let stand-in attunement tick up naturally, then fire RitualPulse (+55% surge) once off cooldown
                    if (Tick - lastPulseTick >= 125 && Vector2.Distance(P.Center, nodePos) <= 170f)
                    {
                        int progBefore = sys.AwakeningProgress;
                        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.RitualPulse, 0);
                        lastPulseTick = Tick;
                        usedRitualPulse = true;
                        if (sys.AwakeningProgress > progBefore)
                            sawNodeAttuned = true;
                    }

                    yield return 1;
                    if (sys.AwakeningProgress > lastProgress)
                    {
                        if (sys.AwakeningProgress - lastProgress >= 15)
                            sawNodeAttuned = true;
                        lastProgress = sys.AwakeningProgress;
                    }
                    continue;
                }

                // Priority 4: Clear active Warp Echoes
                NPC echo = GrowthLab_FindNpcByType(echoNpcType, sys.AwakeningAnchor, ApothecarySystem.ArenaRadius);
                if (echo != null)
                {
                    foreach (int w in GrowthLab_EngageTarget(echo, sys.AwakeningAnchor, maxTicks: 40))
                        yield return w;
                    lastProgress = sys.AwakeningProgress;
                    continue;
                }

                Move(sys.AwakeningAnchor);
                yield return 1;
            }

            // Collect first-awakening RiftSeal reward if dropped nearby
            foreach (int w in GrowthLab_CollectDroppedItem(riftSealType, riteSpot, waitTicks: 24))
                yield return w;

            bool won21 = Conquest.Won(ApothecaryCatalog.AwakeningBit);
            bool psyUnlocked = ap.GetTier(ApothecaryTrack.Psy) >= 1 && ap.IsAwakened;
            int riftSealsAfter = ApothecaryCatalog.CountInInventory(P, riftSealType);
            bool gotRiftSeal = riftSealsAfter > riftSealsBefore || GrowthLab_HasOrNearbyItem(riftSealType, riteSpot);

            Checkpoint("apothecary_awakening_victory", won21 && psyUnlocked,
                $"WonBit21={won21} PsyTier={ap.GetTier(ApothecaryTrack.Psy)} IsAwakened={ap.IsAwakened} RiftSealBonus={gotRiftSeal}");

            bool riteMechOk = sawPhase1 && sawPhase2 && sawPhase3 && sawNodeAttuned && usedRitualPulse
                && sawConduit && killedConduit && sawWarden && killedWarden;
            Checkpoint("apothecary_awakening_mechanics", riteMechOk,
                $"P1={sawPhase1} P2={sawPhase2} P3={sawPhase3} Node={sawNodeAttuned} Pulse={usedRitualPulse} NodeAegis={sawNodeAegisBuff} Conduit={sawConduit}/{killedConduit} Disrupt={disruptedConduit} Shear={sawShear} Warden={sawWarden}/{killedWarden}");

            // Fail-safe abort if rite timed out
            if (sys.AwakeningActive)
            {
                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.AbortAwakening, 0);
                foreach (int w in GrowthLab_WaitTicks(5)) yield return w;
            }

            int remRiteNpcs = GrowthLab_CountAwakeningNpcs(echoNpcType, conduitNpcType, wardenNpcType);
            int remRiteProjs = GrowthLab_CountAwakeningProjectiles(warpBoltType, warpShearType, anchorProjType);
            Checkpoint("apothecary_awakening_cleanup",
                !sys.AwakeningActive && !sys.IsBattle && !Conquest.Busy && remRiteNpcs == 0 && remRiteProjs == 0,
                $"Active={sys.AwakeningActive} Busy={Conquest.Busy} RemNpcs={remRiteNpcs} RemProjs={remRiteProjs}");

            // -----------------------------------------------------------------
            // 0D. Replay + Clean Tactical Abort Verification (Action 22)
            // -----------------------------------------------------------------
            if (!sys.AwakeningActive && !Conquest.Busy)
            {
                Move(riteSpot);
                foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
                GrowthLab_LoadApothecaryCosts(riteOffering, surplusFirst: 0);
                yield return 1;
                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StartAwakening, 0);
                foreach (int w in GrowthLab_WaitTicks(20)) yield return w;
                bool replayStarted = sys.AwakeningActive && GrowthLab_HasProjectileType(anchorProjType);

                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.AbortAwakening, 0);
                foreach (int w in GrowthLab_WaitTicks(5)) yield return w;
                GrowthLab_ClearTestSlots();

                int abortRemNpcs = GrowthLab_CountAwakeningNpcs(echoNpcType, conduitNpcType, wardenNpcType);
                int abortRemProjs = GrowthLab_CountAwakeningProjectiles(warpBoltType, warpShearType, anchorProjType);
                Checkpoint("apothecary_awakening_abort",
                    replayStarted && !sys.AwakeningActive && !Conquest.Busy && abortRemNpcs == 0 && abortRemProjs == 0,
                    $"ReplayStarted={replayStarted} ActiveAfterAbort={sys.AwakeningActive} RemNpcs={abortRemNpcs} RemProjs={abortRemProjs}");
            }
        }

        // ---------------------------------------------------------------------
        // 0E. Track 3 (Psychic Discipline) Legit Material Upgrades (T1 -> T2 -> T3)
        // ---------------------------------------------------------------------
        bool psyUpOk = true;
        int psyManaBefore = P.statManaMax2;
        float psyMagicBefore = P.GetDamage(DamageClass.Magic).Additive;
        for (int tier = ap.GetTier(ApothecaryTrack.Psy) + 1; tier <= ApothecaryCatalog.MaxTier; tier++)
        {
            bool stepOk = false;
            foreach (int w in GrowthLab_DoApothecaryUpgrade(ApothecaryTrack.Psy, tier, chapelSpot, ok => stepOk = ok))
                yield return w;
            psyUpOk &= stepOk;
        }
        bool psyStatsOk = P.statManaMax2 > psyManaBefore && P.GetDamage(DamageClass.Magic).Additive > psyMagicBefore;
        Checkpoint("apothecary_track_psy_t1_t3", psyUpOk && psyStatsOk && ap.GetTier(ApothecaryTrack.Psy) == 3 && ap.TotalTiers == 12,
            $"PsyTier={ap.GetTier(ApothecaryTrack.Psy)} TotalTiers={ap.TotalTiers}/12 ManaMax={psyManaBefore}->{P.statManaMax2} MagicDmgAdd={psyMagicBefore:F2}->{P.GetDamage(DamageClass.Magic).Additive:F2}");

        // Capture maxed Apothecarion Console still at Chapel (all 4 tracks T3/3 + Awakened)
        Move(chapelSpot);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.ToggleConsole, 0);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        Still("growth_apothecary_console_maxed");
        yield return 1;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.ToggleConsole, 0);
        foreach (int w in GrowthLab_WaitTicks(2)) yield return w;

        // ---------------------------------------------------------------------
        // 0F. Free Mode Switching & Cycling Across All 4 Tracks + Stat Verification
        // ---------------------------------------------------------------------
        Move(field);
        ClearFoes();
        Equip(0); // Verify Conquest.Suited(P) compatibility with Apothecary tracks
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;

        bool cycleAllOk = true;
        bool dormantBlocksCastOk = true;
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
        {
            var track = (ApothecaryTrack)i;
            int maxMode = ApothecaryCatalog.MaxMode(track);

            // Start from mode 1 and cycle through 2 .. (3) .. 0 .. 1
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, (i << 2) | 1);
            yield return 1;
            cycleAllOk &= ap.GetMode(track) == 1;

            for (int step = 1; step <= maxMode; step++)
            {
                int expected = (step + 1) > maxMode ? 0 : (step + 1);
                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CycleMode, i);
                yield return 1;
                cycleAllOk &= ap.GetMode(track) == expected;

                if (expected == 0)
                {
                    // Dormant mode must reject CastSkill without starting cooldown
                    int cdBefore = ap.GetCooldown(track);
                    Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, i);
                    yield return 1;
                    dormantBlocksCastOk &= ap.GetCooldown(track) == cdBefore;
                }
            }

            // One more cycle returns 0 -> 1
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CycleMode, i);
            yield return 1;
            cycleAllOk &= ap.GetMode(track) == 1;
        }

        // Verify distinct tangible stat differences between modes
        // Gene: Mode 1 (Bulwark: +Def) vs Mode 2 (Stimulant: +Crit / +MoveSpeed)
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Gene << 2) | 1);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        int defBulwark = P.statDefense;
        float speedBulwark = P.moveSpeed;

        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Gene << 2) | 2);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        int defStimulant = P.statDefense;
        float speedStimulant = P.moveSpeed;
        bool geneModeDiffOk = defBulwark > defStimulant && speedStimulant > speedBulwark;

        // Psy: Mode 1 (Telekinesis: +Def) vs Mode 2 (Pyromancy: +MagicDmg) vs Mode 3 (Divination: detectCreature)
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 1);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        int defTelek = P.statDefense;
        float dmgTelek = P.GetDamage(DamageClass.Magic).Additive;

        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 2);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        float dmgPyro = P.GetDamage(DamageClass.Magic).Additive;

        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 3);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        bool detectDiv = P.detectCreature;
        bool psyModeDiffOk = defTelek > P.statDefense && dmgPyro > dmgTelek && detectDiv;

        // Restore all tracks to mode 1 for active skill testing
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, (i << 2) | 1);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

        Checkpoint("apothecary_modes_switch",
            cycleAllOk && dormantBlocksCastOk && geneModeDiffOk && psyModeDiffOk,
            $"CycleAll={cycleAllOk} DormantBlocksCast={dormantBlocksCastOk} GeneDef={defBulwark}>{defStimulant} GeneSpd={speedStimulant:F2}>{speedBulwark:F2} PsyDmg={dmgPyro:F2}>{dmgTelek:F2} DivDetect={detectDiv} Suited={Conquest.Suited(P)}");

        // ---------------------------------------------------------------------
        // 0G. Skill Binding (Action 4) & Live Active Skill Casts (Action 10)
        //     Covering Gene, Melee, Implant, and all 3 Psy Disciplines!
        // ---------------------------------------------------------------------
        Move(field);
        ClearFoes();
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

        NPC target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, field + new Vector2(180f, -12f));
        Vector2 aimTarget = target != null ? target.Center : field + new Vector2(220f, -24f);
        GrowthLabInput.HasAim = true;
        GrowthLabInput.AimWorld = aimTarget;
        GrowthLabInput.ApplyAim(aimTarget);
        yield return 1;

        // 1) Gene Active Skill (bound via Action 4, cast via Action 10 value=4)
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)ApothecaryTrack.Gene);
        yield return 1;
        bool bindGeneOk = ap.SelectedSkill == ApothecaryTrack.Gene;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, 4);
        bool geneProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryBioPulse>());
        bool geneBuffOk = P.HasBuff(ModContent.BuffType<ApothecaryGeneSurgeBuff>());
        int geneCd1 = ap.GetCooldown(ApothecaryTrack.Gene);
        yield return 1;
        Still("growth_apothecary_skill_gene");
        yield return 1;
        // Cooldown gate: immediate re-cast must be ignored
        int cdBeforeReject = ap.GetCooldown(ApothecaryTrack.Gene);
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, 4);
        bool cdGateOk = ap.GetCooldown(ApothecaryTrack.Gene) <= cdBeforeReject;
        bool geneSkillOk = bindGeneOk && geneProjOk && geneBuffOk && geneCd1 > 0 && cdGateOk;

        // 2) Melee Active Skill (cast via explicit track index 1)
        if (target == null || !target.active || Vector2.Distance(P.Center, target.Center) > 240f)
        {
            if (target is { active: true }) target.active = false;
            target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, field + new Vector2(180f, -12f));
        }
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)ApothecaryTrack.Melee);
        yield return 1;
        bool bindMeleeOk = ap.SelectedSkill == ApothecaryTrack.Melee;
        aimTarget = target != null && target.active ? target.Center : field + new Vector2(220f, -24f);
        GrowthLabInput.AimWorld = aimTarget;
        GrowthLabInput.ApplyAim(aimTarget);
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, (int)ApothecaryTrack.Melee);
        bool meleeProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryCleaveArc>());
        bool meleeBuffOk = P.HasBuff(ModContent.BuffType<ApothecaryReflexBuff>());
        int meleeCd = ap.GetCooldown(ApothecaryTrack.Melee);
        yield return 1;
        Still("growth_apothecary_skill_melee");
        bool sawSundered = false;
        for (int w = 0; w < 22; w++)
        {
            if (GrowthLab_NpcHasBuff(target, ModContent.BuffType<ApothecarySunderedDebuff>()))
                sawSundered = true;
            yield return 1;
        }
        bool meleeSkillOk = bindMeleeOk && meleeProjOk && meleeBuffOk && meleeCd > 0;

        // 3) Implant Active Skill (cast via explicit track index 2)
        if (target == null || !target.active || Vector2.Distance(P.Center, target.Center) > 240f)
        {
            if (target is { active: true }) target.active = false;
            target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, field + new Vector2(180f, -12f));
        }
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)ApothecaryTrack.Implant);
        yield return 1;
        bool bindImpOk = ap.SelectedSkill == ApothecaryTrack.Implant;
        aimTarget = target != null && target.active ? target.Center : field + new Vector2(220f, -24f);
        GrowthLabInput.AimWorld = aimTarget;
        GrowthLabInput.ApplyAim(aimTarget);
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, (int)ApothecaryTrack.Implant);
        bool impProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryArcBolt>());
        bool impBuffOk = P.HasBuff(ModContent.BuffType<ApothecaryOverdriveBuff>());
        int impCd = ap.GetCooldown(ApothecaryTrack.Implant);
        yield return 1;
        Still("growth_apothecary_skill_implant");
        bool sawAuspex = false;
        for (int w = 0; w < 24; w++)
        {
            if (GrowthLab_NpcHasBuff(target, ModContent.BuffType<ApothecaryAuspexDebuff>()))
                sawAuspex = true;
            yield return 1;
        }
        bool impSkillOk = bindImpOk && impProjOk && impBuffOk && impCd > 0;

        // 4) Psy Active Skills — ALL THREE Disciplines (Telekinesis, Pyromancy, Divination)
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)ApothecaryTrack.Psy);
        yield return 1;
        bool bindPsyOk = ap.SelectedSkill == ApothecaryTrack.Psy;

        // 4a. Psy Mode 1: Telekinesis Aegis Pulse
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 1);
        foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
        int manaBeforePsy1 = P.statMana;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, 4);
        int manaAfterPsy1 = P.statMana;
        bool psy1ManaOk = manaBeforePsy1 - manaAfterPsy1 == ApothecaryCatalog.PsySkillManaCost;
        bool psy1ProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryPsyWave>(), ai0Expected: 1f);
        bool psy1BuffOk = P.HasBuff(ModContent.BuffType<ApothecaryPsyAegisBuff>());
        int psy1Cd = ap.GetCooldown(ApothecaryTrack.Psy);
        yield return 1;
        Still("growth_apothecary_skill_psy_telekinesis");
        yield return 1;

        // Wait naturally for Psy cooldown (12s = 720 ticks)
        for (int w = 0; w < 740 && ap.GetCooldown(ApothecaryTrack.Psy) > 0; w++)
            yield return 1;

        // 4b. Psy Mode 2: Pyromancy Soulfire Lance
        if (target == null || !target.active || Vector2.Distance(P.Center, target.Center) > 240f)
        {
            if (target is { active: true }) target.active = false;
            target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, field + new Vector2(180f, -12f));
        }
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 2);
        foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
        aimTarget = target != null && target.active ? target.Center : field + new Vector2(220f, -24f);
        GrowthLabInput.AimWorld = aimTarget;
        GrowthLabInput.ApplyAim(aimTarget);
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, (int)ApothecaryTrack.Psy);
        bool psy2ProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryPsyLance>());
        int psy2Cd = ap.GetCooldown(ApothecaryTrack.Psy);
        yield return 1;
        Still("growth_apothecary_skill_psy_pyromancy");
        bool sawPyroIgnite = false;
        for (int w = 0; w < 24; w++)
        {
            if (GrowthLab_NpcHasBuff(target, BuffID.OnFire3))
                sawPyroIgnite = true;
            yield return 1;
        }

        // Wait naturally for Psy cooldown (12s = 720 ticks)
        for (int w = 0; w < 740 && ap.GetCooldown(ApothecaryTrack.Psy) > 0; w++)
            yield return 1;

        // 4c. Psy Mode 3: Divination Prescient Ward
        if (target == null || !target.active || Vector2.Distance(P.Center, target.Center) > 240f)
        {
            if (target is { active: true }) target.active = false;
            target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, field + new Vector2(180f, -12f));
        }
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SetMode, ((int)ApothecaryTrack.Psy << 2) | 3);
        foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CastSkill, (int)ApothecaryTrack.Psy);
        bool psy3ProjOk = GrowthLab_HasOwnedProjectile(ModContent.ProjectileType<ApothecaryPsyWave>(), ai0Expected: 3f);
        bool psy3BuffOk = P.HasBuff(ModContent.BuffType<ApothecaryReflexBuff>());
        int psy3Cd = ap.GetCooldown(ApothecaryTrack.Psy);
        yield return 1;
        Still("growth_apothecary_skill_psy_divination");
        bool sawPrescience = false;
        for (int w = 0; w < 26; w++)
        {
            if (GrowthLab_NpcHasBuff(target, ModContent.BuffType<ApothecaryPrescienceDebuff>()))
                sawPrescience = true;
            yield return 1;
        }

        bool psyAllSkillsOk = bindPsyOk && psy1ManaOk && psy1ProjOk && psy1BuffOk && psy1Cd > 0
            && psy2ProjOk && psy2Cd > 0 && psy3ProjOk && psy3BuffOk && psy3Cd > 0;

        Checkpoint("apothecary_skills_all", geneSkillOk && meleeSkillOk && impSkillOk && psyAllSkillsOk,
            $"Gene={geneSkillOk} Melee={meleeSkillOk}(sunder={sawSundered}) Implant={impSkillOk}(auspex={sawAuspex}) Psy1={psy1ProjOk}/{psy1BuffOk}/mana={psy1ManaOk} Psy2={psy2ProjOk}(ignite={sawPyroIgnite}) Psy3={psy3ProjOk}/{psy3BuffOk}(mark={sawPrescience})");

        GrowthLabInput.ResetControls();
        ClearFoes();
        GrowthLab_ClearTestSlots();
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
    }

    // =========================================================================
    // Index 1: Module Colossus (Channel 8) — Titan Gantry Inputs/Cycles (Bit 22),
    // Actual Orbital Drop, Piloting, Two Weapon Modes, Station & Withdrawal
    // =========================================================================

    private IEnumerable<int> GrowthLab_RunColossus(ColossusSystem col, Vector2 field)
    {
        Vector2 site0 = Conquest.Site(0);
        Vector2 site2 = Conquest.Site(2); // Works / Factory Drydock
        GrowthLab_ClearTestSlots();
        ClearFoes();
        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        // Wait briefly so ColossusSystem.PostUpdateWorld resolves GantryPos
        Move(GrowthLab_SnapFloor(site2, 40, 64, 16, 28));
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;

        Vector2 gantryPos = col.GantryPos != Vector2.Zero ? col.GantryPos : site2;
        Vector2 factoryStand = GrowthLab_SnapFloor(gantryPos + new Vector2(-120f, 0f), 40, 64, 18, 28);
        if (Vector2.Distance(factoryStand, site2) > 1300f)
            factoryStand = GrowthLab_SnapFloor(site2, 40, 64, 18, 28);

        // Exercise Action 0 (Status) & verify IsBattle == false (boss-compatible)
        string initialStatus = Conquest.Status(GrowthLab_ColossusChannel, P, 0);
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionStatus, 0);
        yield return 1;

        Log("colossus_start", new
        {
            tick = Tick,
            stage = col.Stage,
            materialsMask = col.MaterialsMask,
            taskProgress = col.TaskProgress,
            isBuilt = col.IsBuilt,
            wonBit22 = Conquest.Won(GrowthLab_ColossusBit),
            state = col.State.ToString(),
            isBattle = col.IsBattle,
            gantryPos = new { x = (int)gantryPos.X, y = (int)gantryPos.Y },
            factoryStand = new { x = (int)factoryStand.X, y = (int)factoryStand.Y },
            initialStatus
        });

        // ---------------------------------------------------------------------
        // 1A. Pre-Built Negative Gates (Far-from-Factory, Missing Mats, Fabricate-Before-Invest, Pre-Built Deploy/Claim)
        // ---------------------------------------------------------------------
        bool gateFarInvestOk = true;
        bool gatePreBuiltDeployOk = true;
        bool gatePreBuiltClaimOk = true;
        bool gateMissingMatOk = true;
        bool gateFabricateBeforeInvestOk = true;

        int relayItemType = ModContent.ItemType<ColossusControlRelay>();

        if (!col.IsBuilt)
        {
            // Move away from Factory (use City site 0 or OpenField if far enough)
            Vector2 farPos = Vector2.Distance(site0, site2) > 1500f && Vector2.Distance(site0, gantryPos) > 1500f
                ? GrowthLab_SnapFloor(site0, 32, 52, 14, 24)
                : field;
            Move(farPos);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

            if (!Conquest.Near(P, 2, 1350f) && Vector2.Distance(P.Center, gantryPos) > 1360f && !col.IsCurrentStageInvested)
            {
                GrowthLab_MatReq[] stage0Reqs = GrowthLab_GetColossusStageCosts(col.Stage);
                int[] beforeFar = GrowthLab_LoadColossusCosts(stage0Reqs, useMixedIronLead: false, surplusFirst: 0);
                yield return 1;
                Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionInvest, 0);
                foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
                gateFarInvestOk = !col.IsCurrentStageInvested && GrowthLab_VerifyColossusUnchanged(stage0Reqs, beforeFar);
                GrowthLab_ClearTestSlots();
            }

            // Deploy & ClaimRelay must be rejected before commissioning
            bool hadRelayBefore = P.HasItem(relayItemType);
            Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionDeployOrBoard, 0);
            Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionClaimRelay, 0);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
            gatePreBuiltDeployOk = col.State == ColossusState.Docked;
            gatePreBuiltClaimOk = hadRelayBefore || !P.HasItem(relayItemType);

            // At Factory with empty inventory: Invest and Fabricate must fail cleanly
            Move(factoryStand);
            foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
            if (!col.IsCurrentStageInvested)
            {
                GrowthLab_MatReq[] stageReqs = GrowthLab_GetColossusStageCosts(col.Stage);
                GrowthLab_RemoveColossusItemTypes(stageReqs);
                yield return 1;
                Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionInvest, 0);
                foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
                gateMissingMatOk = !col.IsCurrentStageInvested && !col.TaskActive;

                Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionFabricate, 0);
                foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
                gateFabricateBeforeInvestOk = !col.TaskActive;
            }

            Still("growth_colossus_gantry_stage0");
            yield return 1;
        }

        Checkpoint("colossus_negative_gates",
            !col.IsBattle && gateFarInvestOk && gatePreBuiltDeployOk && gatePreBuiltClaimOk && gateMissingMatOk && gateFabricateBeforeInvestOk,
            $"IsBattle={col.IsBattle} FarInvest={gateFarInvestOk} PreDeploy={gatePreBuiltDeployOk} PreClaim={gatePreBuiltClaimOk} MissingMat={gateMissingMatOk} FabBeforeInvest={gateFabricateBeforeInvestOk}");

        // ---------------------------------------------------------------------
        // 1B. Industrial Production Line: All 4 Gantry Stages (0 -> 1 -> 2 -> 3 -> 4, Bit 22)
        // ---------------------------------------------------------------------
        bool allStagesMatsConsumed = true;
        bool sawPauseAndResume = false;
        bool sawForgeBoost = false;
        bool sawCombatCharge = false;
        var stageLog = new List<object>();

        Move(factoryStand);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

        while (!col.IsBuilt && col.Stage < 4)
        {
            int curStage = col.Stage;
            Move(factoryStand);
            foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

            // On Stage 1 (which accepts combat calibration), test 1 real hostile kill before investing
            if (curStage == 1 && !col.IsCurrentStageInvested && col.TaskProgress < 90)
            {
                int progBeforeKill = col.TaskProgress;
                NPC slime = GrowthLab_SpawnDisposableTarget(NPCID.BlueSlime, factoryStand + new Vector2(72f, -10f));
                if (slime != null)
                {
                    foreach (int w in GrowthLab_EngageTarget(slime, factoryStand, maxTicks: 30))
                        yield return w;
                    yield return 1;
                    if (col.TaskProgress > progBeforeKill)
                        sawCombatCharge = true;
                }
                Move(factoryStand);
                foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
            }

            // Invest exact materials for current stage (testing mixed Iron+Lead bars on Stage 0!)
            bool matsOk = true;
            if (!col.IsCurrentStageInvested)
            {
                GrowthLab_MatReq[] reqs = GrowthLab_GetColossusStageCosts(curStage);
                int[] before = GrowthLab_LoadColossusCosts(reqs, useMixedIronLead: curStage == 0, surplusFirst: 1);
                yield return 1;
                Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionInvest, 0);
                foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

                bool advancedOrInvested = col.Stage > curStage || col.IsCurrentStageInvested;
                bool exactDeducted = GrowthLab_VerifyColossusConsumed(reqs, before);
                matsOk = advancedOrInvested && exactDeducted;
                allStagesMatsConsumed &= matsOk;
                GrowthLab_ClearTestSlots();
            }

            // Capture mid-assembly stills for Stages 1, 2, 3 while welding is active
            if (col.Stage == curStage && !col.IsBuilt)
            {
                if (curStage == 1)
                {
                    foreach (int w in GrowthLab_WaitTicks(16)) yield return w;
                    Still("growth_colossus_gantry_stage1_legs");
                    yield return 1;
                }
                else if (curStage == 2)
                {
                    foreach (int w in GrowthLab_WaitTicks(16)) yield return w;
                    Still("growth_colossus_gantry_stage2_torso");
                    yield return 1;
                }
                else if (curStage == 3)
                {
                    foreach (int w in GrowthLab_WaitTicks(16)) yield return w;
                    Still("growth_colossus_gantry_stage3_ordnance");
                    yield return 1;
                }
            }

            // On Stage 0, verify leaving Factory pauses TaskActive and ActionFabricate resumes it!
            if (curStage == 0 && col.Stage == 0 && col.TaskActive)
            {
                Vector2 farAway = Vector2.Distance(site0, site2) > 1500f && Vector2.Distance(site0, gantryPos) > 1500f
                    ? GrowthLab_SnapFloor(site0, 32, 52, 14, 24)
                    : field;
                if (Vector2.Distance(farAway, site2) > 1400f && Vector2.Distance(farAway, gantryPos) > 1400f)
                {
                    Move(farAway);
                    foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
                    bool paused = !col.TaskActive;

                    Move(factoryStand);
                    foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
                    Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionFabricate, 0);
                    foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
                    sawPauseAndResume = paused && col.TaskActive;
                }
            }

            // Run live gantry fabrication cycle with periodic forge-press boosts (+6% on 120t cooldown)
            int ticksWaited = 0;
            int lastBoostTick = -1000;
            int boostsApplied = 0;
            const int maxStageTicks = 1400;
            while (col.Stage == curStage && !col.IsBuilt && ticksWaited < maxStageTicks)
            {
                if (!col.TaskActive)
                    Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionFabricate, 0);
                else if (Tick - lastBoostTick >= 125)
                {
                    int progBefore = col.TaskProgress;
                    Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionFabricate, 0);
                    lastBoostTick = Tick;
                    if (col.TaskProgress >= progBefore + 5 || col.Stage > curStage)
                    {
                        boostsApplied++;
                        sawForgeBoost = true;
                    }
                }
                yield return 1;
                ticksWaited++;
            }

            stageLog.Add(new
            {
                stage = curStage,
                matsOk,
                ticksWaited,
                boostsApplied,
                nextStage = col.Stage,
                isBuilt = col.IsBuilt
            });

            if (col.Stage == curStage && !col.IsBuilt)
                break; // Guard against infinite loop on unexpected failure
        }

        // Collect granted ColossusControlRelay & capture commissioned Colossus in Drydock
        foreach (int w in GrowthLab_CollectDroppedItem(relayItemType, factoryStand, waitTicks: 24))
            yield return w;
        if (!P.HasItem(relayItemType) && col.IsBuilt)
        {
            Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionClaimRelay, 0);
            foreach (int w in GrowthLab_CollectDroppedItem(relayItemType, factoryStand, waitTicks: 16))
                yield return w;
        }

        Move(factoryStand);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
        Still("growth_colossus_gantry_commissioned");
        yield return 1;

        bool won22 = Conquest.Won(GrowthLab_ColossusBit);
        bool hasRelay = P.HasItem(relayItemType);
        string builtStatus = Conquest.Status(GrowthLab_ColossusChannel, P, 0);

        Log("colossus_gantry_summary", new
        {
            stages = stageLog,
            sawPauseAndResume,
            sawForgeBoost,
            sawCombatCharge,
            won22,
            hasRelay,
            builtStatus
        });

        Checkpoint("colossus_gantry_all_stages",
            allStagesMatsConsumed && col.IsBuilt && col.Stage == 4 && sawForgeBoost,
            $"Stage={col.Stage}/4 Built={col.IsBuilt} MatsExact={allStagesMatsConsumed} Boost={sawForgeBoost} PauseResume={sawPauseAndResume} CombatCharge={sawCombatCharge}");
        Checkpoint("colossus_commissioned_bit22",
            won22 && hasRelay && col.State == ColossusState.Docked,
            $"WonBit22={won22} HasRelay={hasRelay} State={col.State} Status='{builtStatus}'");

        if (!col.IsBuilt)
            yield break;

        // ---------------------------------------------------------------------
        // 1C. Actual Orbital Drop & Piloting (Touchdown Shockwave, Gait & Jump)
        // ---------------------------------------------------------------------
        Vector2 deployPos = GrowthLab_FindClearColossusDropSpot(field);
        Move(deployPos);
        ClearFoes();
        foreach (int w in GrowthLab_WaitTicks(6)) yield return w;

        // Deploy via public Action 4 (same path used by ColossusControlRelay LMB)
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionDeployOrBoard, 0);
        yield return 1;

        bool enteredDescent = col.State == ColossusState.Descending && col.PilotWhoAmI == P.whoAmI && col.Descent > 0;
        bool sawDescentHeight = col.DescentHeight > 10f;
        bool stillDropTaken = false;
        bool sawTouchdownShockwave = false;
        int shockwaveType = ModContent.ProjectileType<ColossusShockwave>();

        for (int t = 0; t < 120 && col.State == ColossusState.Descending; t++)
        {
            if (col.DescentHeight > 10f)
                sawDescentHeight = true;
            if (!stillDropTaken && col.Descent <= Math.Max(12, col.DescentTotal / 2))
            {
                Still("growth_colossus_orbital_drop");
                stillDropTaken = true;
            }
            yield return 1;
        }

        // Check touchdown transition and shockwave
        for (int t = 0; t < 10; t++)
        {
            if (GrowthLab_HasOwnedProjectile(shockwaveType, ai0Expected: 2f))
                sawTouchdownShockwave = true;
            yield return 1;
        }

        int mountId = ModContent.MountType<ColossusMount>();
        int linkBuffId = ModContent.BuffType<ColossusLink>();
        bool pilotedOk = col.State == ColossusState.Piloted
            && col.IsPilotedBy(P)
            && P.mount.Active && P.mount.Type == mountId
            && P.HasBuff(linkBuffId)
            && !col.IsBattle && !Conquest.Busy;

        Checkpoint("colossus_orbital_drop",
            enteredDescent && sawDescentHeight && pilotedOk,
            $"Descent={enteredDescent} DescentHeight={sawDescentHeight} TouchdownShock={sawTouchdownShockwave} State={col.State} Mounted={P.mount.Active && P.mount.Type == mountId} LinkBuff={P.HasBuff(linkBuffId)} Busy={Conquest.Busy}");

        if (!pilotedOk)
            yield break;

        // Exercise real piloting controls: walk right (gait + WalkPhase) and jump
        float startX = P.Center.X;
        float startWalkPhase = col.WalkPhase;
        GrowthLabInput.HasAim = true;
        GrowthLabInput.AimWorld = P.Center + new Vector2(280f, -20f);
        GrowthLabInput.MoveRight = true;
        bool stillStrideTaken = false;
        for (int t = 0; t < 44; t++)
        {
            GrowthLabInput.AimWorld = P.Center + new Vector2(280f, -20f);
            if (!stillStrideTaken && t == 22)
            {
                Still("growth_colossus_piloted_stride");
                stillStrideTaken = true;
            }
            yield return 1;
        }
        float movedDeltaX = P.Center.X - startX;
        float walkPhaseDelta = col.WalkPhase - startWalkPhase;
        GrowthLabInput.MoveRight = false;

        // Jump + return left
        bool sawAirborne = false;
        GrowthLabInput.MoveLeft = true;
        GrowthLabInput.Jump = true;
        for (int t = 0; t < 16; t++)
        {
            if (P.velocity.Y < -0.5f)
                sawAirborne = true;
            yield return 1;
        }
        GrowthLabInput.Jump = false;
        for (int t = 0; t < 38; t++)
        {
            if (P.velocity.Y != 0f)
                sawAirborne = true;
            if (t > 24)
                GrowthLabInput.MoveLeft = false;
            yield return 1;
        }
        GrowthLabInput.ResetControls();
        foreach (int w in GrowthLab_WaitTicks(6)) yield return w;

        Checkpoint("colossus_piloting_movement",
            movedDeltaX > 30f && walkPhaseDelta > 0.2f && sawAirborne && col.State == ColossusState.Piloted,
            $"DeltaX={movedDeltaX:F1}px WalkPhaseDelta={walkPhaseDelta:F2} SawAirborne={sawAirborne} LandSquash={col.LandSquash}");

        // ---------------------------------------------------------------------
        // 1D. Weapon Mode 1: Twin Plasma-Rail Destructor (LMB, bitmask 1) + Overclock
        // ---------------------------------------------------------------------
        Vector2 combatOrigin = P.Bottom;
        NPC target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, combatOrigin + new Vector2(280f, -12f));
        int targetInitialLife = target?.life ?? 0;

        int plasmaShellType = ModContent.ProjectileType<ColossusPlasmaShell>();
        int siegeBeamType = ModContent.ProjectileType<ColossusSiegeBeam>();

        GrowthShots.Normal=GrowthShots.Overclock=0;
        var seenPlasmaIds = new HashSet<int>();
        bool sawNormalPlasma = false;
        bool sawOverclockPlasma = false;
        bool sawPlasmaSplash = false;
        bool sawArmRecoil = false;
        bool plasmaDamagedTarget = false;
        bool stillPlasmaTaken = false;
        int peakHeat = col.Heat;

        GrowthLabInput.HasAim = true;
        GrowthLabInput.HoldLeftMouse = true;
        GrowthLabInput.PilotInputMask = 1;

        for (int t = 0; t < 210 && col.State == ColossusState.Piloted; t++)
        {
            Vector2 aim = target != null && target.active ? target.Center : P.Center + new Vector2(300f, -20f);
            GrowthLabInput.AimWorld = aim;

            if (col.Heat > peakHeat) peakHeat = col.Heat;
            if (col.ArmRecoil > 0.1f) sawArmRecoil = true;

            foreach (Projectile proj in Main.ActiveProjectiles)
            {
                if (proj.owner != P.whoAmI) continue;
                if (proj.type == plasmaShellType && proj.ai[0] < 1.5f)
                {
                    seenPlasmaIds.Add(proj.identity);
                    if (proj.ai[0] >= 0.5f) sawOverclockPlasma = true;
                    else sawNormalPlasma = true;
                }
                else if (proj.type == shockwaveType && proj.ai[0] < 0.5f)
                {
                    sawPlasmaSplash = true;
                }
            }

            if (target != null && (!target.active || target.life < targetInitialLife))
                plasmaDamagedTarget = true;

            if (!stillPlasmaTaken && (sawOverclockPlasma || (seenPlasmaIds.Count >= 2 && t >= 45)))
            {
                Still("growth_colossus_weapon_plasma");
                stillPlasmaTaken = true;
            }

            if (sawNormalPlasma && sawOverclockPlasma && plasmaDamagedTarget && stillPlasmaTaken &&
                GrowthShots.Normal>=2 && GrowthShots.Overclock>=2 && sawPlasmaSplash)
                break;

            yield return 1;
        }

        GrowthLabInput.ResetControls();

        Checkpoint("colossus_weapon_plasma_mode",
            GrowthShots.Normal>=2 && GrowthShots.Overclock>=2 && sawPlasmaSplash && sawNormalPlasma && sawOverclockPlasma && sawArmRecoil && plasmaDamagedTarget && peakHeat >= GrowthLab_ColossusOverclockHeat,
            $"Shells={GrowthShots.Normal+GrowthShots.Overclock} Identities={seenPlasmaIds.Count} Normal={sawNormalPlasma} Overclock={sawOverclockPlasma} Splash={sawPlasmaSplash} PeakHeat={peakHeat} ArmRecoil={sawArmRecoil} TargetHit={plasmaDamagedTarget}");

        // ---------------------------------------------------------------------
        // 1E. Weapon Mode 2: Quake-Lance Siege Strike (RMB, bitmask 2)
        //     Charging Corridor -> Firing Beam + Crater + Shoulder Recoil -> Venting
        // ---------------------------------------------------------------------
        // Wait for Charge >= 420, SecondaryCooldown == 0, OverheatTicks == 0
        for (int w = 0; w < 180 && col.State == ColossusState.Piloted; w++)
        {
            if (col.OverheatTicks == 0 && col.SecondaryCooldown == 0 && col.Charge >= GrowthLab_ColossusSiegeChargeCost && col.SiegePhase == ColossusSiegePhase.None)
                break;
            yield return 1;
        }

        if (target == null || !target.active || target.life < 600)
        {
            ClearFoes();
            yield return 1;
            target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, P.Bottom + new Vector2(320f, -12f));
        }
        int siegeTargetStartLife = target?.life ?? 0;

        bool sawSiegeCharge = false;
        bool sawSiegeFire = false;
        bool sawSiegeVentOrOverheat = false;
        bool sawSiegeBeamProj = false;
        bool sawSiegeCraterProj = false;
        bool sawShoulderRecoil = false;
        bool siegeDamagedTarget = false;
        bool stillSiegeChargeTaken = false;
        bool stillSiegeFireTaken = false;

        Vector2 siegeAim = target != null && target.active ? target.Center : P.Center + new Vector2(340f, -20f);
        GrowthLabInput.HasAim = true;
        GrowthLabInput.AimWorld = siegeAim;
        GrowthLabInput.HoldRightMouse = true;
        GrowthLabInput.PilotInputMask = 2;

        // Hold RMB briefly until Charging starts, then release so the 3-phase sequence plays out
        for (int t = 0; t < 24 && col.State == ColossusState.Piloted; t++)
        {
            if (col.SiegePhase == ColossusSiegePhase.Charging)
            {
                sawSiegeCharge = true;
                break;
            }
            yield return 1;
        }
        GrowthLabInput.HoldRightMouse = false;
        GrowthLabInput.PilotInputMask = 0;

        for (int t = 0; t < 150 && col.State == ColossusState.Piloted; t++)
        {
            if (target != null && target.active)
                GrowthLabInput.AimWorld = target.Center;

            if (col.SiegePhase == ColossusSiegePhase.Charging)
            {
                sawSiegeCharge = true;
                if (!stillSiegeChargeTaken && col.SiegeTicks <= 18)
                {
                    Still("growth_colossus_weapon_siege_charge");
                    stillSiegeChargeTaken = true;
                }
            }
            else if (col.SiegePhase == ColossusSiegePhase.Firing)
            {
                sawSiegeFire = true;
                if (col.ShoulderRecoil > 0.2f)
                    sawShoulderRecoil = true;
                if (GrowthLab_HasOwnedProjectile(siegeBeamType))
                    sawSiegeBeamProj = true;
                if (GrowthLab_HasOwnedProjectile(shockwaveType, ai0Expected: 1f))
                    sawSiegeCraterProj = true;

                if (!stillSiegeFireTaken && sawSiegeBeamProj)
                {
                    Still("growth_colossus_weapon_siege_fire");
                    stillSiegeFireTaken = true;
                }
            }
            else if (col.SiegePhase == ColossusSiegePhase.Venting || col.OverheatTicks > 0)
            {
                sawSiegeVentOrOverheat = true;
            }

            if (GrowthLab_HasOwnedProjectile(siegeBeamType))
                sawSiegeBeamProj = true;
            if (GrowthLab_HasOwnedProjectile(shockwaveType, ai0Expected: 1f))
                sawSiegeCraterProj = true;
            if (col.ShoulderRecoil > 0.2f)
                sawShoulderRecoil = true;
            if (target != null && (!target.active || target.life < siegeTargetStartLife))
                siegeDamagedTarget = true;

            if (sawSiegeFire && col.SiegePhase == ColossusSiegePhase.None && col.OverheatTicks == 0)
                break;

            yield return 1;
        }
        GrowthLabInput.ResetControls();

        Checkpoint("colossus_weapon_siege_mode",
            sawSiegeCharge && sawSiegeFire && sawSiegeBeamProj && sawSiegeCraterProj && sawShoulderRecoil && siegeDamagedTarget,
            $"Charge={sawSiegeCharge} Fire={sawSiegeFire} Vent/Overheat={sawSiegeVentOrOverheat} BeamProj={sawSiegeBeamProj} CraterProj={sawSiegeCraterProj} ShoulderRecoil={sawShoulderRecoil} TargetHit={siegeDamagedTarget}");

        // ---------------------------------------------------------------------
        // 1F. Station (Action 5), Autonomous Sentry Overwatch, Nearby Re-Board (Action 4)
        // ---------------------------------------------------------------------
        for (int w = 0; w < 60 && col.SiegePhase != ColossusSiegePhase.None; w++)
            yield return 1;

        int hullBeforeStation = col.Hull;
        int fuelBeforeStation = col.Fuel;
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionStation, 0);
        foreach (int w in GrowthLab_WaitTicks(5)) yield return w;

        bool stationedOk = col.State == ColossusState.Stationed
            && col.PilotWhoAmI == -1
            && col.StationedPos != Vector2.Zero
            && !P.mount.Active
            && !P.HasBuff(linkBuffId);

        // Ensure a valid hostile target is in Sentry overwatch range and observe autonomous sentry fire
        bool sawSentryShot = false;
        if (stationedOk)
        {
            Vector2 standBeside = GrowthLab_SnapFloor(col.StationedPos + new Vector2(-84f, 0f), 32, 52, 16, 24);
            Move(standBeside);

            if (target == null || !target.active || Vector2.Distance(target.Center, col.StationedPos) > 700f)
                target = GrowthLab_SpawnDisposableTarget(NPCID.Paladin, col.StationedPos + new Vector2(260f, -12f));

            bool stillStationTaken = false;
            for (int t = 0; t < 110 && col.State == ColossusState.Stationed; t++)
            {
                if (col.SentryRecoil > 0.1f || GrowthLab_HasOwnedProjectile(plasmaShellType, ai0Min: 1.5f))
                {
                    sawSentryShot = true;
                    if (!stillStationTaken)
                    {
                        Still("growth_colossus_stationed_sentry");
                        stillStationTaken = true;
                    }
                    break;
                }
                yield return 1;
            }
            if (!stillStationTaken)
            {
                Still("growth_colossus_stationed_sentry");
                yield return 1;
            }
        }

        // Re-board stationed Colossus within 540px: immediate cockpit board preserving Hull & Fuel
        int hullBeforeBoard = col.Hull;
        int fuelBeforeBoard = col.Fuel;
        bool reboardedOk = false;
        bool preservedReserves = false;
        if (col.State == ColossusState.Stationed)
        {
            Move(GrowthLab_SnapFloor(col.StationedPos + new Vector2(-48f, 0f), 32, 52, 16, 24));
            foreach (int w in GrowthLab_WaitTicks(2)) yield return w;
            Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionDeployOrBoard, 0);
            foreach (int w in GrowthLab_WaitTicks(4)) yield return w;

            reboardedOk = col.State == ColossusState.Piloted
                && col.IsPilotedBy(P)
                && P.mount.Active && P.mount.Type == mountId;
            preservedReserves = Math.Abs(col.Hull - hullBeforeBoard) <= 10
                && col.Fuel <= fuelBeforeBoard && col.Fuel >= Math.Max(0, fuelBeforeBoard - 15);
        }

        Checkpoint("colossus_station_sentry_reboard",
            stationedOk && sawSentryShot && reboardedOk && preservedReserves,
            $"Stationed={stationedOk} SentryShot={sawSentryShot} Reboarded={reboardedOk} ReservesPreserved={preservedReserves} Hull={hullBeforeStation}->{hullBeforeBoard}->{col.Hull} Fuel={fuelBeforeStation}->{fuelBeforeBoard}->{col.Fuel}");

        // ---------------------------------------------------------------------
        // 1G. Withdrawal (Action 6), Refit Cooldown Gate, & Drydock Field Refit (Action 7)
        // ---------------------------------------------------------------------
        ClearFoes();
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionWithdraw, 0);
        foreach (int w in GrowthLab_WaitTicks(5)) yield return w;

        bool withdrawnOk = col.State == ColossusState.Docked
            && col.PilotWhoAmI == -1
            && !P.mount.Active
            && col.RefitCooldown > 0;

        // Verify RefitCooldown rejects immediate re-deploy
        Move(factoryStand);
        foreach (int w in GrowthLab_WaitTicks(4)) yield return w;
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionDeployOrBoard, 0);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        bool refitBlocksDeployOk = col.State == ColossusState.Docked;

        // Verify Drydock Field Refit (Action 7): consumes exact 2 CeramiteBar -> 100% Hull/Fuel & 0 RefitCooldown
        int ceramiteType = ModContent.ItemType<CeramiteBar>();
        GrowthLab_ClearTestSlots();
        Gear(GrowthLab_TestSlotBase, ceramiteType, 3);
        yield return 1;
        int ceramiteBeforeRefit = ApothecaryCatalog.CountInInventory(P, ceramiteType);
        Conquest.Send(GrowthLab_ColossusChannel, GrowthLab_ColossusActionFieldRefit, 0);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
        int ceramiteAfterRefit = ApothecaryCatalog.CountInInventory(P, ceramiteType);

        bool fieldRefitOk = col.RefitCooldown == 0
            && col.Hull == GrowthLab_ColossusMaxHull
            && col.Fuel == GrowthLab_ColossusMaxFuel
            && (ceramiteBeforeRefit - ceramiteAfterRefit) == 2;

        Still("growth_colossus_withdrawn_drydock");
        yield return 1;

        Checkpoint("colossus_withdraw_and_refit",
            withdrawnOk && refitBlocksDeployOk && fieldRefitOk && !Conquest.Busy,
            $"Withdrawn={withdrawnOk} RefitBlocksDeploy={refitBlocksDeployOk} FieldRefit={fieldRefitOk} CeramiteSpent={ceramiteBeforeRefit - ceramiteAfterRefit} Hull={col.Hull} Fuel={col.Fuel} RefitCd={col.RefitCooldown}");

        GrowthLab_ClearTestSlots();
        ClearFoes();
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;
    }

    // =========================================================================
    // Helpers — Apothecary & Colossus Material Verification, Movement, Combat
    // =========================================================================

    private IEnumerable<int> GrowthLab_DoApothecaryUpgrade(
        ApothecaryTrack track, int expectedTier, Vector2 labSpot, Action<bool> setResult)
    {
        ApothecaryPlayer ap = P.GetModPlayer<ApothecaryPlayer>();
        Move(labSpot);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

        ApothecaryCost[] costs = ApothecaryCatalog.UpgradeCost(track, expectedTier);
        int[] before = GrowthLab_LoadApothecaryCosts(costs, surplusFirst: 1);
        yield return 1;

        Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)track);
        foreach (int w in GrowthLab_WaitTicks(3)) yield return w;

        bool tierOk = ap.GetTier(track) == expectedTier;
        bool modeOk = ap.GetMode(track) >= 1;
        bool consumedOk = GrowthLab_VerifyApothecaryConsumed(costs, before);
        GrowthLab_ClearTestSlots();
        yield return 1;

        Log("apothecary_upgrade_step", new
        {
            track = track.ToString(),
            expectedTier,
            actualTier = ap.GetTier(track),
            mode = ap.GetMode(track),
            consumedOk
        });

        setResult(tierOk && modeOk && consumedOk);
    }

    private int[] GrowthLab_LoadApothecaryCosts(ApothecaryCost[] costs, int surplusFirst)
    {
        GrowthLab_ClearTestSlots();
        for (int i = 0; i < costs.Length && i < GrowthLab_TestSlotCount; i++)
        {
            int stack = costs[i].Stack + (i == 0 ? surplusFirst : 0);
            if (stack > 0)
                Gear(GrowthLab_TestSlotBase + i, costs[i].ItemType, stack);
        }

        int[] counts = new int[costs.Length];
        for (int i = 0; i < costs.Length; i++)
            counts[i] = ApothecaryCatalog.CountInInventory(P, costs[i].ItemType);
        return counts;
    }

    private bool GrowthLab_VerifyApothecaryConsumed(ApothecaryCost[] costs, int[] before)
    {
        for (int i = 0; i < costs.Length; i++)
        {
            int after = ApothecaryCatalog.CountInInventory(P, costs[i].ItemType);
            if (before[i] - after != costs[i].Stack)
                return false;
        }
        return true;
    }

    private bool GrowthLab_VerifyApothecaryUnchanged(ApothecaryCost[] costs, int[] before)
    {
        for (int i = 0; i < costs.Length; i++)
        {
            int after = ApothecaryCatalog.CountInInventory(P, costs[i].ItemType);
            if (after != before[i])
                return false;
        }
        return true;
    }

    private void GrowthLab_RemoveItemTypes(ApothecaryCost[] costs)
    {
        for (int i = 0; i < costs.Length; i++)
            GrowthLab_RemoveItemType(costs[i].ItemType);
    }

    private void GrowthLab_RemoveColossusItemTypes(GrowthLab_MatReq[] reqs)
    {
        for (int i = 0; i < reqs.Length; i++)
        {
            GrowthLab_RemoveItemType(reqs[i].ItemType);
            if (reqs[i].AltItemType > 0)
                GrowthLab_RemoveItemType(reqs[i].AltItemType);
        }
    }

    private void GrowthLab_RemoveItemType(int itemType)
    {
        if (itemType <= 0 || P?.inventory == null) return;
        int limit = Math.Min(58, P.inventory.Length);
        for (int s = 0; s < limit; s++)
        {
            Item it = P.inventory[s];
            if (it != null && !it.IsAir && it.type == itemType)
                it.TurnToAir();
        }
    }

    private static GrowthLab_MatReq[] GrowthLab_GetColossusStageCosts(int stage) => stage switch
    {
        0 =>
        [
            new(ModContent.ItemType<CeramiteBar>(), 14),
            new(ItemID.IronBar, 20, ItemID.LeadBar),
            new(ItemID.Wire, 30)
        ],
        1 =>
        [
            new(ModContent.ItemType<CeramiteBar>(), 18),
            new(ModContent.ItemType<NecrodermisShard>(), 10),
            new(ItemID.HallowedBar, 12),
            new(ModContent.ItemType<RiftSeal>(), 1)
        ],
        2 =>
        [
            new(ModContent.ItemType<CeramiteBar>(), 22),
            new(ModContent.ItemType<TyranidChitin>(), 12),
            new(ModContent.ItemType<HiveSynapse>(), 2),
            new(ModContent.ItemType<DynastySigil>(), 2),
            new(ItemID.Cog, 30)
        ],
        3 =>
        [
            new(ModContent.ItemType<CeramiteBar>(), 26),
            new(ModContent.ItemType<WarpEssence>(), 10),
            new(ModContent.ItemType<TyrantFang>(), 1),
            new(ModContent.ItemType<CrownShard>(), 1),
            new(ItemID.ChlorophyteBar, 14)
        ],
        _ => Array.Empty<GrowthLab_MatReq>()
    };

    private int[] GrowthLab_LoadColossusCosts(GrowthLab_MatReq[] reqs, bool useMixedIronLead, int surplusFirst)
    {
        GrowthLab_ClearTestSlots();
        int slot = GrowthLab_TestSlotBase;
        for (int i = 0; i < reqs.Length && slot < GrowthLab_TestSlotBase + GrowthLab_TestSlotCount; i++)
        {
            int stack = reqs[i].Stack + (i == 0 ? surplusFirst : 0);
            if (useMixedIronLead && reqs[i].AltItemType > 0 && stack >= 2 && slot + 1 < GrowthLab_TestSlotBase + GrowthLab_TestSlotCount)
            {
                int half = stack / 2;
                Gear(slot++, reqs[i].ItemType, half);
                Gear(slot++, reqs[i].AltItemType, stack - half);
            }
            else if (stack > 0)
            {
                Gear(slot++, reqs[i].ItemType, stack);
            }
        }

        int[] counts = new int[reqs.Length];
        for (int i = 0; i < reqs.Length; i++)
            counts[i] = GrowthLab_CountColossusReq(reqs[i]);
        return counts;
    }

    private int GrowthLab_CountColossusReq(in GrowthLab_MatReq req)
    {
        int total = ApothecaryCatalog.CountInInventory(P, req.ItemType);
        if (req.AltItemType > 0)
            total += ApothecaryCatalog.CountInInventory(P, req.AltItemType);
        return total;
    }

    private bool GrowthLab_VerifyColossusConsumed(GrowthLab_MatReq[] reqs, int[] before)
    {
        for (int i = 0; i < reqs.Length; i++)
        {
            int after = GrowthLab_CountColossusReq(reqs[i]);
            if (before[i] - after != reqs[i].Stack)
                return false;
        }
        return true;
    }

    private bool GrowthLab_VerifyColossusUnchanged(GrowthLab_MatReq[] reqs, int[] before)
    {
        for (int i = 0; i < reqs.Length; i++)
        {
            int after = GrowthLab_CountColossusReq(reqs[i]);
            if (after != before[i])
                return false;
        }
        return true;
    }

    private void GrowthLab_ClearTestSlots()
    {
        if (P?.inventory == null) return;
        int end = Math.Min(P.inventory.Length, GrowthLab_TestSlotBase + GrowthLab_TestSlotCount);
        for (int i = GrowthLab_TestSlotBase; i < end; i++)
        {
            if (P.inventory[i] != null && !P.inventory[i].IsAir)
                P.inventory[i].TurnToAir();
        }
    }

    private static IEnumerable<int> GrowthLab_WaitTicks(int count)
    {
        for (int i = 0; i < count; i++)
            yield return 1;
    }

    private static Vector2 GrowthLab_FindAwakeningSurfaceSpot(Vector2 site1)
    {
        float[] offsets = [0f, 180f, -180f, 340f, -340f, 520f, -520f];
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 probe = site1 + new Vector2(offsets[i], 0f);
            if (GrowthLab_TryFindFloor(probe, out Vector2 floor, 48, 80, 18, 32)
                && floor.Y < Main.worldSurface * 16f)
                return floor;
        }
        return GrowthLab_SnapFloor(site1, 48, 80, 18, 32);
    }

    private static Vector2 GrowthLab_FindClearColossusDropSpot(Vector2 field)
    {
        float[] offsets = [0f, 120f, -120f, 240f, -240f];
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 candidate = GrowthLab_SnapFloor(field + new Vector2(offsets[i], 0f), 72, 156, 14, 24);
            Vector2 topLeft = candidate - new Vector2(36f, 156f);
            if (!Collision.SolidCollision(topLeft, 72, 148) && !Collision.LavaCollision(topLeft, 72, 148))
                return candidate;
        }
        return field;
    }

    private static bool GrowthLab_TryFindActiveNode(ApothecarySystem sys, out Vector2 pos)
    {
        for (int i = 0; i < ApothecarySystem.MaxNodes; i++)
        {
            if (sys.GetNodeView(i, out pos, out _))
                return true;
        }
        pos = Vector2.Zero;
        return false;
    }

    private static NPC GrowthLab_SpawnDisposableTarget(int npcType, Vector2 feetPos)
    {
        Vector2 snapped = GrowthLab_SnapFloor(feetPos, 40, 56, 14, 24);
        int idx = NPC.NewNPC(new EntitySource_Misc("AtlasCheck.GrowthLab"), (int)snapped.X, (int)snapped.Y, npcType);
        if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
        {
            Main.npc[idx].Bottom = snapped;
            Main.npc[idx].velocity = Vector2.Zero;
            return Main.npc[idx];
        }
        return null;
    }

    private IEnumerable<int> GrowthLab_EngageTarget(NPC target, Vector2 returnAnchor, int maxTicks)
    {
        if (target == null || !target.active)
            yield break;

        int who = target.whoAmI;
        int type = target.type;
        for (int t = 0; t < maxTicks; t++)
        {
            NPC n = Main.npc[who];
            if (!n.active || n.type != type || n.life <= 0 || n.friendly || n.dontTakeDamage || n.immortal)
                break;

            Move(n.Bottom);
            yield return 1;

            n = Main.npc[who];
            if (!n.active || n.type != type || n.life <= 0)
                break;

            if (n.immune[P.whoAmI] <= 0)
                Strike(n, 4000);

            yield return 1;
        }

        if (returnAnchor != Vector2.Zero)
            Move(returnAnchor);
    }

    private IEnumerable<int> GrowthLab_CollectDroppedItem(int itemType, Vector2 nearPos, int waitTicks)
    {
        for (int t = 0; t < waitTicks; t++)
        {
            if (P.HasItem(itemType))
                yield break;

            for (int i = 0; i < Main.maxItems; i++)
            {
                Item it = Main.item[i];
                if (it is { active: true } && it.type == itemType
                    && (it.Center.DistanceSQ(nearPos) <= 1800f * 1800f || it.Center.DistanceSQ(P.Center) <= 1800f * 1800f))
                {
                    Move(it.Bottom);
                    break;
                }
            }
            yield return 1;
        }
    }

    private bool GrowthLab_HasOrNearbyItem(int itemType, Vector2 nearPos)
    {
        if (P.HasItem(itemType))
            return true;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it is { active: true } && it.type == itemType
                && (it.Center.DistanceSQ(nearPos) <= 1800f * 1800f || it.Center.DistanceSQ(P.Center) <= 1800f * 1800f))
                return true;
        }
        return false;
    }

    private static NPC GrowthLab_FindNpcByType(int npcType, Vector2 center, float radius)
    {
        float rSq = radius * radius;
        NPC best = null;
        float bestSq = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != npcType || n.life <= 0 || n.immortal || n.dontTakeDamage)
                continue;
            float dSq = n.Center.DistanceSQ(center);
            if (dSq <= rSq && dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static int GrowthLab_CountAwakeningNpcs(int echoType, int conduitType, int wardenType)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == echoType || n.type == conduitType || n.type == wardenType)
                count++;
        }
        return count;
    }

    private static int GrowthLab_CountAwakeningProjectiles(int boltType, int shearType, int anchorType)
    {
        int count = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == boltType || proj.type == shearType || proj.type == anchorType)
                count++;
        }
        return count;
    }

    private static bool GrowthLab_NpcHasBuff(NPC npc, int buffType)
    {
        if (npc == null || !npc.active || buffType <= 0)
            return false;
        for (int b = 0; b < npc.buffType.Length; b++)
        {
            if (npc.buffType[b] == buffType && npc.buffTime[b] > 0)
                return true;
        }
        return false;
    }

    private static bool GrowthLab_HasProjectileType(int projType)
    {
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == projType)
                return true;
        }
        return false;
    }

    private bool GrowthLab_HasOwnedProjectile(int projType, float? ai0Expected = null, float? ai0Min = null)
    {
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != projType || proj.owner != P.whoAmI)
                continue;
            if (ai0Expected.HasValue && MathF.Abs(proj.ai[0] - ai0Expected.Value) > 0.25f)
                continue;
            if (ai0Min.HasValue && proj.ai[0] < ai0Min.Value)
                continue;
            return true;
        }
        return false;
    }

    private static Projectile GrowthLab_FindNearestProjectile(int projType, Vector2 from, float radius)
    {
        float rSq = radius * radius;
        Projectile best = null;
        float bestSq = float.MaxValue;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != projType) continue;
            float dSq = proj.Center.DistanceSQ(from);
            if (dSq <= rSq && dSq < bestSq)
            {
                bestSq = dSq;
                best = proj;
            }
        }
        return best;
    }

    private static Vector2 GrowthLab_SnapFloor(Vector2 origin, int width, int height, int riseTiles, int dropTiles) =>
        GrowthLab_TryFindFloor(origin, out Vector2 floor, width, height, riseTiles, dropTiles) ? floor : origin;

    private static bool GrowthLab_TryFindFloor(
        Vector2 origin, out Vector2 floor, int width, int height, int riseTiles, int dropTiles)
    {
        floor = origin;
        if (origin == Vector2.Zero || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            return false;

        int tx = (int)(origin.X / 16f);
        int ty = (int)((origin.Y + 2f) / 16f);
        if (!WorldGen.InWorld(tx, ty, 22))
            return false;

        int maxDist = Math.Max(riseTiles, dropTiles);
        for (int d = 0; d <= maxDist; d++)
        {
            int tries = d == 0 ? 1 : 2;
            for (int side = 0; side < tries; side++)
            {
                bool up = side == 1;
                if (up && d > riseTiles) continue;
                if (!up && d > dropTiles) continue;

                int j = ty + (up ? -d : d);
                if (!WorldGen.InWorld(tx, j, 22)) continue;

                Tile tile = Main.tile[tx, j];
                if (!tile.HasUnactuatedTile) continue;
                if (!Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) continue;

                Vector2 feet = new(tx * 16f + 8f, j * 16f);
                Vector2 topLeft = feet - new Vector2(width * 0.5f, height);
                if (Collision.SolidCollision(topLeft, width, height)) continue;
                if (Collision.LavaCollision(topLeft, width, height)) continue;

                floor = feet;
                return true;
            }
        }
        return false;
    }
}
