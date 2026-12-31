using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Armor;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Content.Items.Support;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Trophies;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int EnvoyActionWaitTicks = 15; // EnvoysSystem._actionGate is 12 ticks
    private const int EnvoySpawnTimeoutTicks = 65; // MaintainEnvoys runs every 20 ticks
    private const int EnvoyReconTimeoutTicks = 75; // UpdateFieldObjectives runs every 15 ticks
    private const int EnvoyDwellTimeoutTicks = 175; // Auto-signal dwell is 8 * 15 = 120 ticks
    private const int EnvoyTestSlotBase = 20;
    private const int EnvoyTestSlotCount = 10;

    private static readonly Vector2[] EnvoyCloseSlimeOffsets =
    {
        new(64f, -12f), new(-64f, -12f), new(40f, -16f), new(-40f, -16f), new(0f, -24f)
    };

    private static readonly Vector2[] EnvoyFarSlimeOffsets =
    {
        new(360f, -12f), new(-360f, -12f), new(320f, -24f), new(-320f, -24f)
    };

    private bool _envoyLastSlimeKilled;

    private IEnumerable<int> TestEnvoys()
    {
        int start = Math.Clamp(Offset, 0, Conquest.Factions);
        int end = Limit > 0 ? Math.Min(Conquest.Factions, start + Limit) : Conquest.Factions;

        var aidsUsed = new List<string>();
        var passedFactions = new List<int>();
        var failedFactions = new List<int>();
        var locWarnings = new List<string>();

        bool savedDayTime = Main.dayTime;
        double savedTime = Main.time;
        bool timeModified = false;

        Log("envoys_start", new
        {
            mode = Mode,
            offset = Offset,
            limit = Limit,
            start,
            end,
            tick = Tick,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy
        });

        // ---------------------------------------------------------------------
        // 1. Preconditions: clean player, Envoys module, all 5 sites & posts
        // ---------------------------------------------------------------------
        bool cleanOk = Conquest.Clean(P);
        Checkpoint("envoys_env_clean", cleanOk, cleanOk ? "Conquest.Clean(P) == true" : "Player not clean/eligible");

        EnvoysSystem sys = EnvoysSystem.Instance;
        Expedition channelMod = Conquest.Module(EnvoysSystem.ChannelId);
        bool moduleOk = sys != null && ReferenceEquals(channelMod, sys);
        Checkpoint("envoys_env_module", moduleOk,
            moduleOk ? $"Channel {EnvoysSystem.ChannelId} bound to EnvoysSystem" : "EnvoysSystem missing on Channel 2");

        var missingSites = new List<int>();
        var siteCoords = new List<object>();
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 pos = Conquest.Site(s);
            if (pos == Vector2.Zero)
                missingSites.Add(s);
            siteCoords.Add(new { site = s, x = (int)pos.X, y = (int)pos.Y });
        }
        bool sitesOk = missingSites.Count == 0;
        Checkpoint("envoys_env_sites", sitesOk,
            sitesOk ? "All 5 sites present" : $"Missing sites: [{string.Join(",", missingSites)}]");

        var missingPosts = new List<int>();
        for (int f = start; f < end; f++)
        {
            if (Conquest.Post(f) == Vector2.Zero || Conquest.Home(f) < 0 || Conquest.Home(f) >= Conquest.Sites)
                missingPosts.Add(f);
        }
        bool postsOk = missingPosts.Count == 0;
        Checkpoint("envoys_env_posts", postsOk,
            postsOk ? $"All posts present in [{start}..{end})" : $"Missing posts: [{string.Join(",", missingPosts)}]");

        Log("envoys_world_layout", new
        {
            sites = siteCoords,
            missingSites,
            missingPosts,
            worldSize = new { x = Main.maxTilesX, y = Main.maxTilesY, surface = (int)Main.worldSurface, rock = (int)Main.rockLayer }
        });

        if (!cleanOk || !moduleOk || !sitesOk || !postsOk)
        {
            Log("envoys_abort", new { cleanOk, moduleOk, sitesOk, postsOk });
            yield break;
        }

        Vector2 arenaFeet = OpenField();
        aidsUsed.Add("Harness Move(Vector2), Gear(slot,type,stack), Equip(f), OpenField(), ClearFoes(), Strike(npc,4000)");

        //Wait a couple ticks for initial world/player update
        yield return 1;
        yield return 1;

        try
        {
            for (int f = start; f < end; f++)
            {
                string tag = $"envoys_f{f:D2}";
                Vector2 post = Conquest.Post(f);
                int homeSite = Conquest.Home(f);
                bool factionPass = true;

                EnvoyCloseDialogue();
                EnvoyClearTestSlots();
                ClearFoes();

                int initialRank = Conquest.Rank(P, f);
                if (initialRank >= 2)
                {
                    // Already trial-ready or cleared before this slice ran; verify dialogue & position.
                    Move(post);
                    NPC existingNpc = null;
                    for (int w = 0; w < EnvoySpawnTimeoutTicks; w++)
                    {
                        yield return 1;
                        existingNpc = EnvoyFindEmissary(f);
                        if (existingNpc != null) break;
                    }
                    yield return 1;
                    bool okExisting = existingNpc != null && existingNpc.ModNPC is EnvoysEmissary exEm && exEm.CanChat();
                    Checkpoint($"{tag}_already_progressed", okExisting, $"Started at rank {initialRank}");
                    if (okExisting) passedFactions.Add(f);
                    else failedFactions.Add(f);
                    continue;
                }

                // -------------------------------------------------------------
                // A. Distance gate (TooFar) & Rank-0 FieldSignal gate
                // -------------------------------------------------------------
                if (initialRank == 0)
                {
                    if (Conquest.At(P, f, 320f))
                    {
                        Vector2 farPos = !EnvoyIsNearPoint(arenaFeet, post, 400f)
                            ? arenaFeet
                            : Conquest.Site((homeSite + 1) % Conquest.Sites);
                        Move(farPos);
                        yield return 1;
                        yield return 1;
                    }

                    bool farEnough = !Conquest.At(P, f, 280f);
                    if (farEnough)
                    {
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        bool blockedFar = Conquest.Rank(P, f) == 0;
                        Checkpoint($"{tag}_gate_toofar", blockedFar,
                            blockedFar ? "Far interact blocked at rank 0" : $"Unexpected rank {Conquest.Rank(P, f)} while far");
                        if (!blockedFar) factionPass = false;
                    }

                    if (EnvoyIsSignalFaction(f) && Conquest.Rank(P, f) == 0)
                    {
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        bool blockedPreAccept = Conquest.Rank(P, f) == 0 && sys.GetProgress(P, f) == 0;
                        Checkpoint($"{tag}_gate_signal_unaccepted", blockedPreAccept,
                            blockedPreAccept ? "Signal blocked before accept" : $"Unexpected prog={sys.GetProgress(P, f)} rank={Conquest.Rank(P, f)}");
                        if (!blockedPreAccept) factionPass = false;
                    }
                }

                // -------------------------------------------------------------
                // B. Move to post, verify envoy spawn, anchor position & Rank 0 dialogue
                // -------------------------------------------------------------
                Move(post);
                NPC envoyNpc = null;
                for (int w = 0; w < EnvoySpawnTimeoutTicks; w++)
                {
                    yield return 1;
                    envoyNpc = EnvoyFindEmissary(f);
                    if (envoyNpc != null) break;
                }
                yield return 1;
                yield return 1;

                EnvoysEmissary emissary = envoyNpc?.ModNPC as EnvoysEmissary;
                float anchorDist = envoyNpc != null ? Vector2.Distance(envoyNpc.Bottom, post) : 9999f;
                bool spawnAndPosOk = envoyNpc != null
                    && envoyNpc.active
                    && emissary != null
                    && emissary.FactionId == f
                    && anchorDist <= 6f
                    && Conquest.At(P, f, 200f)
                    && envoyNpc.friendly
                    && envoyNpc.dontTakeDamage
                    && emissary.CanChat();

                Checkpoint($"{tag}_spawn_pos", spawnAndPosOk,
                    spawnAndPosOk
                        ? $"Envoy at ({(int)envoyNpc.Bottom.X},{(int)envoyNpc.Bottom.Y}) anchorErr={anchorDist:F1}px site={homeSite}"
                        : $"Spawn/pos failed: npc={(envoyNpc != null)} err={anchorDist:F1} at={Conquest.At(P, f, 200f)}");

                if (!spawnAndPosOk)
                {
                    failedFactions.Add(f);
                    continue;
                }

                // Open dialogue as player
                P.SetTalkNPC(envoyNpc.whoAmI);
                string chatR0 = emissary.GetChat();
                Main.npcChatText = chatR0;
                string btn1R0 = "";
                string btn2R0 = "";
                emissary.SetChatButtons(ref btn1R0, ref btn2R0);
                string statusR0 = Conquest.Status(EnvoysSystem.ChannelId, P, f);

                if (EnvoyShouldCaptureStill(f, start))
                {
                    Still($"envoys_f{f:D2}_r0");
                    yield return 1;
                }

                // Secondary dialogue button at Rank 0 (Story) must update chat without changing rank
                string shop = "";
                emissary.OnChatButtonClicked(false, ref shop);
                string storyChat = Main.npcChatText;
                bool secondaryR0Ok = !string.IsNullOrWhiteSpace(storyChat) && Conquest.Rank(P, f) == initialRank;

                // ActionBriefing must echo without changing rank or tripping cooldown
                Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionBriefing, f);
                yield return 1;
                bool briefingOk = Conquest.Rank(P, f) == initialRank;

                bool locR0Ok = EnvoyIsLocalizedText(chatR0) && EnvoyIsLocalizedText(storyChat)
                    && EnvoyIsLocalizedText(btn1R0) && EnvoyIsLocalizedText(btn2R0) && EnvoyIsLocalizedText(statusR0);
                if (!locR0Ok)
                    locWarnings.Add($"f{f:D2}:R0");

                // -------------------------------------------------------------
                // C. Accept mission via primary dialogue button (Rank 0 -> 1)
                // -------------------------------------------------------------
                if (Conquest.Rank(P, f) == 0)
                {
                    emissary.OnChatButtonClicked(true, ref shop);
                    for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                }

                bool acceptedOk = Conquest.Rank(P, f) == 1
                    && secondaryR0Ok
                    && briefingOk
                    && !string.IsNullOrWhiteSpace(Main.npcChatText);
                Checkpoint($"{tag}_accept", acceptedOk,
                    acceptedOk
                        ? $"Accepted via dialogue button (rank=1, npc='{envoyNpc.FullName}')"
                        : $"Accept failed: rank={Conquest.Rank(P, f)} sec={secondaryR0Ok} brief={briefingOk}");
                if (!acceptedOk)
                {
                    factionPass = false;
                    EnvoyCloseDialogue();
                    failedFactions.Add(f);
                    continue;
                }

                string btn1R1Unready = "";
                string btn2R1 = "";
                emissary.SetChatButtons(ref btn1R1Unready, ref btn2R1);
                string statusR1Unready = Conquest.Status(EnvoysSystem.ChannelId, P, f);

                // Secondary button at Rank 1 (Detailed hint)
                emissary.OnChatButtonClicked(false, ref shop);
                string hintChatR1 = Main.npcChatText;
                bool hintBtnOk = !string.IsNullOrWhiteSpace(hintChatR1) && Conquest.Rank(P, f) == 1;

                // -------------------------------------------------------------
                // D. Mission-specific negative gates + real objective completion
                // -------------------------------------------------------------
                bool gatesOk = hintBtnOk;
                bool objectiveOk = false;
                string objDetail = "";

                // Clean gear/armor state before negative gate checks
                EnvoyClearTestSlots();
                if (f is 3 or 8 or 19 or 25)
                {
                    EnvoyUnequipArmor();
                    yield return 1;
                    yield return 1;
                }

                switch (f)
                {
                    // =========================================================
                    // Category A: Proof of Gear / Wargear Inspection (non-consumed)
                    // =========================================================
                    case 0: // Dark Angels: PlasmaGun + OverchargeCore
                    {
                        EnvoyRemoveItemsOfType(ModContent.ItemType<PlasmaGun>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<OverchargeCore>());

                        // Negative gate 1: empty
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Negative gate 2: partial (PlasmaGun only, missing OverchargeCore)
                        Gear(EnvoyTestSlotBase, ModContent.ItemType<PlasmaGun>(), 1);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: add OverchargeCore
                        Gear(EnvoyTestSlotBase + 1, ModContent.ItemType<OverchargeCore>(), 1);
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Loaded PlasmaGun + OverchargeCore (show, not consumed)";
                        break;
                    }

                    case 3: // Imperial Fists: Complete Heavy Power Armor (Conquest.Suited)
                    {
                        // Negative gate: unarmored
                        gatesOk &= !Conquest.Suited(P);
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: Equip full Seal armor via harness helper
                        Equip(3);
                        yield return 1;
                        yield return 1;
                        objectiveOk = Conquest.Suited(P);
                        objDetail = $"Equipped Seal armor 03 (Suited={objectiveOk})";
                        break;
                    }

                    case 6: // Ultramarines: Chainsword + Bolter + 50 BoltRound
                    {
                        EnvoyRemoveItemsOfType(ModContent.ItemType<Chainsword>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<Bolter>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<BoltRound>());

                        // Negative gate: 49 BoltRounds (< 50)
                        Gear(EnvoyTestSlotBase, ModContent.ItemType<Chainsword>(), 1);
                        Gear(EnvoyTestSlotBase + 1, ModContent.ItemType<Bolter>(), 1);
                        Gear(EnvoyTestSlotBase + 2, ModContent.ItemType<BoltRound>(), 49);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: 50 BoltRounds
                        Gear(EnvoyTestSlotBase + 2, ModContent.ItemType<BoltRound>(), 50);
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Loaded Chainsword + Bolter + 50 BoltRound (show, not consumed)";
                        break;
                    }

                    case 8: // Raven Guard: Complete Scout Armor equipped
                    {
                        // Negative gate: Heavy Seal armor must NOT satisfy Scout requirement
                        Equip(8);
                        yield return 1;
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: Equip ScoutHelmet, ScoutBreastplate, ScoutGreaves
                        EnvoyEquipScoutArmor();
                        yield return 1;
                        yield return 1;
                        objectiveOk = P.armor[0].type == ModContent.ItemType<ScoutHelmet>()
                            && P.armor[1].type == ModContent.ItemType<ScoutBreastplate>()
                            && P.armor[2].type == ModContent.ItemType<ScoutGreaves>();
                        objDetail = $"Equipped Scout armor set (ok={objectiveOk})";
                        break;
                    }

                    case 18: // Black Templars: PowerSword OR Eviscerator OR OathGlaive
                    {
                        EnvoyRemoveItemsOfType(ModContent.ItemType<PowerSword>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<Eviscerator>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<OathGlaive>());

                        // Negative gate: none carried
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: load PowerSword
                        Gear(EnvoyTestSlotBase, ModContent.ItemType<PowerSword>(), 1);
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Loaded PowerSword (show any relic blade)";
                        break;
                    }

                    case 28: // Titans & Knights: DreadnoughtCore OR KnightCore
                    {
                        EnvoyRemoveItemsOfType(ModContent.ItemType<DreadnoughtCore>());
                        EnvoyRemoveItemsOfType(ModContent.ItemType<KnightCore>());

                        // Negative gate: none carried
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: load DreadnoughtCore
                        Gear(EnvoyTestSlotBase, ModContent.ItemType<DreadnoughtCore>(), 1);
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Loaded DreadnoughtCore (show walker core)";
                        break;
                    }

                    // =========================================================
                    // Category F: Delivering Supplies (consumed, skips favorited)
                    // =========================================================
                    case 5: // Iron Hands: 5 CeramiteBar + 10 Wire
                    {
                        int ceramite = ModContent.ItemType<CeramiteBar>();
                        EnvoyRemoveItemsOfType(ceramite);
                        EnvoyRemoveItemsOfType(ItemID.Wire);

                        // Gate 1: insufficient (4 CeramiteBar + 10 Wire)
                        Gear(EnvoyTestSlotBase, ceramite, 4);
                        Gear(EnvoyTestSlotBase + 1, ItemID.Wire, 10);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ceramite) == 4;

                        // Gate 2: favorited protection (5 CeramiteBar favorited + 10 Wire)
                        Gear(EnvoyTestSlotBase, ceramite, 7);
                        P.inventory[EnvoyTestSlotBase].favorited = true;
                        Gear(EnvoyTestSlotBase + 1, ItemID.Wire, 12);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ceramite) == 7 && EnvoyCountInventory(ItemID.Wire) == 12;

                        // Fulfill: unfavorite (surplus +2 to verify exact spend)
                        P.inventory[EnvoyTestSlotBase].favorited = false;
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Unfavorited 7 CeramiteBar + 12 Wire (expect spend 5 + 10)";
                        break;
                    }

                    case 10: // Iron Warriors: 100 BoltRound + 8 Iron/Lead Bar
                    {
                        int bolt = ModContent.ItemType<BoltRound>();
                        EnvoyRemoveItemsOfType(bolt);
                        EnvoyRemoveItemsOfType(ItemID.IronBar);
                        EnvoyRemoveItemsOfType(ItemID.LeadBar);

                        // Gate 1: insufficient (99 BoltRound)
                        Gear(EnvoyTestSlotBase, bolt, 99);
                        Gear(EnvoyTestSlotBase + 1, ItemID.IronBar, 8);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(bolt) == 99;

                        // Gate 2: favorited protection
                        Gear(EnvoyTestSlotBase, bolt, 110);
                        Gear(EnvoyTestSlotBase + 1, ItemID.IronBar, 5);
                        Gear(EnvoyTestSlotBase + 2, ItemID.LeadBar, 5);
                        P.inventory[EnvoyTestSlotBase + 1].favorited = true;
                        P.inventory[EnvoyTestSlotBase + 2].favorited = true;
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(bolt) == 110;

                        // Fulfill: unfavorite mixed Iron(5) + Lead(5) -> exercises TryConsumeEither
                        P.inventory[EnvoyTestSlotBase + 1].favorited = false;
                        P.inventory[EnvoyTestSlotBase + 2].favorited = false;
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Unfavorited 110 BoltRound + 5 IronBar + 5 LeadBar (expect spend 100 + 8)";
                        break;
                    }

                    case 24: // Imperial Guard: 50 BoltRound + 5 HealingPotion
                    {
                        int bolt = ModContent.ItemType<BoltRound>();
                        EnvoyRemoveItemsOfType(bolt);
                        EnvoyRemoveItemsOfType(ItemID.HealingPotion);

                        // Gate 1: insufficient (4 HealingPotion)
                        Gear(EnvoyTestSlotBase, bolt, 50);
                        Gear(EnvoyTestSlotBase + 1, ItemID.HealingPotion, 4);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ItemID.HealingPotion) == 4;

                        // Gate 2: favorited protection
                        Gear(EnvoyTestSlotBase, bolt, 60);
                        Gear(EnvoyTestSlotBase + 1, ItemID.HealingPotion, 7);
                        P.inventory[EnvoyTestSlotBase + 1].favorited = true;
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ItemID.HealingPotion) == 7;

                        // Fulfill: unfavorite
                        P.inventory[EnvoyTestSlotBase + 1].favorited = false;
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Unfavorited 60 BoltRound + 7 HealingPotion (expect spend 50 + 5)";
                        break;
                    }

                    case 26: // Battle Sisters: 4 CeramiteBar + 20 Torch
                    {
                        int ceramite = ModContent.ItemType<CeramiteBar>();
                        EnvoyRemoveItemsOfType(ceramite);
                        EnvoyRemoveItemsOfType(ItemID.Torch);

                        // Gate 1: insufficient (19 Torch)
                        Gear(EnvoyTestSlotBase, ceramite, 4);
                        Gear(EnvoyTestSlotBase + 1, ItemID.Torch, 19);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ItemID.Torch) == 19;

                        // Gate 2: favorited protection
                        Gear(EnvoyTestSlotBase, ceramite, 6);
                        Gear(EnvoyTestSlotBase + 1, ItemID.Torch, 25);
                        P.inventory[EnvoyTestSlotBase + 1].favorited = true;
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ItemID.Torch) == 25;

                        // Fulfill: unfavorite
                        P.inventory[EnvoyTestSlotBase + 1].favorited = false;
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Unfavorited 6 CeramiteBar + 25 Torch (expect spend 4 + 20)";
                        break;
                    }

                    case 32: // Scrap Raiders: 4 (CeramiteBar or CeramiteScrap) + 10 (Iron or Lead Bar)
                    {
                        int ceramite = ModContent.ItemType<CeramiteBar>();
                        int scrap = ModContent.ItemType<CeramiteScrap>();
                        EnvoyRemoveItemsOfType(ceramite);
                        EnvoyRemoveItemsOfType(scrap);
                        EnvoyRemoveItemsOfType(ItemID.IronBar);
                        EnvoyRemoveItemsOfType(ItemID.LeadBar);

                        // Gate 1: insufficient (3 scrap + 9 lead)
                        Gear(EnvoyTestSlotBase, scrap, 3);
                        Gear(EnvoyTestSlotBase + 1, ItemID.LeadBar, 9);
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(scrap) == 3;

                        // Gate 2: favorited protection
                        Gear(EnvoyTestSlotBase, ceramite, 3);
                        Gear(EnvoyTestSlotBase + 1, scrap, 3);
                        Gear(EnvoyTestSlotBase + 2, ItemID.LeadBar, 12);
                        P.inventory[EnvoyTestSlotBase].favorited = true;
                        P.inventory[EnvoyTestSlotBase + 1].favorited = true;
                        yield return 1;
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1 && EnvoyCountInventory(ItemID.LeadBar) == 12;

                        // Fulfill: unfavorite mixed CeramiteBar(3)+CeramiteScrap(3) + LeadBar(12)
                        P.inventory[EnvoyTestSlotBase].favorited = false;
                        P.inventory[EnvoyTestSlotBase + 1].favorited = false;
                        yield return 1;
                        objectiveOk = true;
                        objDetail = "Unfavorited 3 CeramiteBar + 3 CeramiteScrap + 12 LeadBar (expect spend 4 + 10)";
                        break;
                    }

                    // =========================================================
                    // Category B: Exploration / Recon Patrols
                    // =========================================================
                    case 1: // White Scars: ZoneSkyHeight recon
                    {
                        if (sys.GetProgress(P, f) == 0 && !P.ZoneSkyHeight)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        EnvoyCloseDialogue();

                        Vector2 skyFeet = EnvoyFindSkySpot();
                        Move(skyFeet);
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            if (Vector2.Distance(P.Bottom, skyFeet) > 48f)
                                Move(skyFeet);
                            yield return 1;
                            if (sys.GetProgress(P, f) >= 1) break;
                        }
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Sky recon at ({(int)skyFeet.X},{(int)skyFeet.Y}) ZoneSky={P.ZoneSkyHeight} prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 4: // Blood Angels: Dual site recon (City 0 + Hive 3)
                    {
                        if ((sys.GetProgress(P, f) & 3) != 3)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        EnvoyCloseDialogue();

                        // Leg 1: City (Site 0)
                        Move(Conquest.Site(0));
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            yield return 1;
                            if ((sys.GetProgress(P, f) & 1) != 0) break;
                        }
                        bool leg1 = (sys.GetProgress(P, f) & 1) != 0;

                        // Partial gate: prove progress == 1 is NOT enough to turn in
                        if ((sys.GetProgress(P, f) & 3) == 1)
                        {
                            Move(post);
                            yield return 1;
                            Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, f);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }

                        // Leg 2: Hive (Site 3)
                        Move(Conquest.Site(3));
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            yield return 1;
                            if ((sys.GetProgress(P, f) & 3) == 3) break;
                        }
                        objectiveOk = (sys.GetProgress(P, f) & 3) == 3;
                        objDetail = $"Dual recon City+Hive leg1={leg1} mask={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 7: // Salamanders: ZoneUnderworldHeight recon
                    {
                        if (sys.GetProgress(P, f) == 0 && !P.ZoneUnderworldHeight)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        EnvoyCloseDialogue();

                        Vector2 hellFeet = EnvoyFindUnderworldSpot();
                        Move(hellFeet);
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            if (Vector2.Distance(P.Bottom, hellFeet) > 48f)
                                Move(hellFeet);
                            yield return 1;
                            if (sys.GetProgress(P, f) >= 1) break;
                        }
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Underworld recon at ({(int)hellFeet.X},{(int)hellFeet.Y}) ZoneHell={P.ZoneUnderworldHeight} prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 22: // Blood Ravens: Dual site recon (Cathedral 1 + Works 2)
                    {
                        if ((sys.GetProgress(P, f) & 3) != 3)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        EnvoyCloseDialogue();

                        // Leg 1: Cathedral (Site 1)
                        Move(Conquest.Site(1));
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            yield return 1;
                            if ((sys.GetProgress(P, f) & 1) != 0) break;
                        }

                        // Leg 2: Works (Site 2)
                        Move(Conquest.Site(2));
                        for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                        {
                            yield return 1;
                            if ((sys.GetProgress(P, f) & 3) == 3) break;
                        }
                        objectiveOk = (sys.GetProgress(P, f) & 3) == 3;
                        objDetail = $"Dual recon Cathedral+Works mask={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 23: // Carcharodons: ZoneBeach && wet recon
                    {
                        if (sys.GetProgress(P, f) == 0 && !(P.ZoneBeach && P.wet))
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        EnvoyCloseDialogue();

                        Vector2 oceanFeet = EnvoyFindOceanWaterSpot();
                        if (oceanFeet != Vector2.Zero)
                        {
                            Move(oceanFeet);
                            for (int w = 0; w < EnvoyReconTimeoutTicks; w++)
                            {
                                if (Vector2.Distance(P.Bottom, oceanFeet) > 48f)
                                    Move(oceanFeet);
                                yield return 1;
                                if (sys.GetProgress(P, f) >= 1) break;
                            }
                        }
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Ocean recon at ({(int)oceanFeet.X},{(int)oceanFeet.Y}) beach={P.ZoneBeach} wet={P.wet} prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    // =========================================================
                    // Category C: Field Signals (ActionFieldSignal + auto-dwell)
                    // =========================================================
                    case 14: // Thousand Sons: Night + Near Cathedral (Site 1)
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        // Wrong-time signal gate: daytime at Cathedral must NOT lock
                        Move(Conquest.Site(1));
                        Main.dayTime = true;
                        Main.time = 27000.0;
                        timeModified = true;
                        aidsUsed.Add("f14: Main.dayTime/Main.time set for day negative gate and night signal");
                        yield return 1;
                        yield return 1;
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= sys.GetProgress(P, f) == 0;

                        // Valid signal: night at Cathedral via public channel (2, 1, 14)
                        Main.dayTime = false;
                        Main.time = 16200.0;
                        yield return 1;
                        yield return 1;
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;

                        Main.dayTime = savedDayTime;
                        Main.time = savedTime;
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Night Cathedral signal prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 16: // Word Bearers: ZoneRockLayerHeight signal
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        // Wrong-depth signal gate on surface/arena
                        if (P.ZoneRockLayerHeight)
                        {
                            Move(arenaFeet);
                            yield return 1;
                            yield return 1;
                        }
                        if (!P.ZoneRockLayerHeight)
                        {
                            Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= sys.GetProgress(P, f) == 0;
                        }

                        // Move to RockLayer cavern & send ActionFieldSignal
                        Vector2 rockFeet = EnvoyFindRockLayerSpot();
                        if (rockFeet != Vector2.Zero)
                        {
                            Move(rockFeet);
                            yield return 1;
                            yield return 1;
                            yield return 1;
                            if (Vector2.Distance(P.Bottom, rockFeet) > 48f) Move(rockFeet);
                            Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        }
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Cavern signal at ({(int)rockFeet.X},{(int)rockFeet.Y}) rock={P.ZoneRockLayerHeight} prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 17: // Alpha Legion: Near City (0) && !Near Tomb (4)
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Wrong-site signal gate at Post(17) (Tomb)
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= sys.GetProgress(P, f) == 0;
                        EnvoyCloseDialogue();

                        // Valid signal at City (Site 0)
                        Move(Conquest.Site(0));
                        yield return 1;
                        yield return 1;
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"City dead-drop signal prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 27: // Mechanists: Near Tomb (Site 4) — exercises 2s passive auto-dwell path!
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Wrong-site signal gate at Post(27) (Works)
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= sys.GetProgress(P, f) == 0;
                        EnvoyCloseDialogue();

                        // Move to Tomb (Site 4) and verify 2s auto-dwell completes signal without manual command
                        Move(Conquest.Site(4));
                        int dwellTicks = 0;
                        for (int w = 0; w < EnvoyDwellTimeoutTicks; w++)
                        {
                            yield return 1;
                            dwellTicks++;
                            if (sys.GetProgress(P, f) >= 1) break;
                        }
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Tomb auto-dwell signal prog={sys.GetProgress(P, f)} in {dwellTicks} ticks";
                        break;
                    }

                    case 31: // Tomb Dynasty: Desert OR UndergroundDesert OR Near Works (Site 2)
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        // Wrong-location signal gate (avoid accidental Desert overlap at Tomb)
                        Vector2 nonDesert = EnvoyFindNonDesertNonWorksSpot(arenaFeet);
                        if (nonDesert != Vector2.Zero)
                        {
                            Move(nonDesert);
                            yield return 1;
                            yield return 1;
                            if (!P.ZoneDesert && !P.ZoneUndergroundDesert && !Conquest.Near(P, 2))
                            {
                                Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                                for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                                gatesOk &= sys.GetProgress(P, f) == 0;
                            }
                        }

                        // Valid signal at Works (Site 2)
                        Move(Conquest.Site(2));
                        yield return 1;
                        yield return 1;
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        objectiveOk = sys.GetProgress(P, f) >= 1;
                        objDetail = $"Works phase-node signal prog={sys.GetProgress(P, f)}";
                        break;
                    }

                    case 33: // Azure Vanguard: Dual signal (Overworld && !Near Tomb) + (Near Hive 3)
                    {
                        // Premature turn-in gate
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Wrong-location signal gate at Post(33) (Tomb)
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= sys.GetProgress(P, f) == 0;
                        EnvoyCloseDialogue();

                        // Leg 1: Overworld away from Tomb
                        Vector2 overworldSpot = EnvoyFindOverworldAwayFromTomb(arenaFeet);
                        if (overworldSpot != Vector2.Zero)
                        {
                            Move(overworldSpot);
                            yield return 1;
                            yield return 1;
                            yield return 1;
                            Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        }
                        bool leg1 = (sys.GetProgress(P, f) & 1) != 0;

                        // Partial gate: progress == 1 must NOT turn in
                        if ((sys.GetProgress(P, f) & 3) == 1)
                        {
                            Move(post);
                            yield return 1;
                            Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, f);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }

                        // Leg 2: Near Hive (Site 3)
                        Move(Conquest.Site(3));
                        yield return 1;
                        yield return 1;
                        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionFieldSignal, f);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;

                        objectiveOk = (sys.GetProgress(P, f) & 3) == 3;
                        objDetail = $"Dual uplink Overworld+Hive leg1={leg1} mask={sys.GetProgress(P, f)}";
                        break;
                    }

                    // =========================================================
                    // Category D: Tactical Field Hunts (real Strike kills)
                    // =========================================================
                    case 2: // Space Wolves: 5 Snow kills
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f02: Spawned ordinary NPCID.BlueSlime in natural Snow biome (spawns suppressed by harness); killed via Strike");
                        Vector2 snowSpot = Vector2.Zero;
                        List<Vector2> snowCandidates = EnvoyFindSnowCandidates();
                        for (int c = 0; c < snowCandidates.Count; c++)
                        {
                            Move(snowCandidates[c]);
                            for (int t = 0; t < 5; t++) yield return 1;
                            if (P.ZoneSnow)
                            {
                                snowSpot = snowCandidates[c];
                                break;
                            }
                        }

                        if (snowSpot != Vector2.Zero && P.ZoneSnow)
                        {
                            for (int k = 0; k < 8 && sys.GetProgress(P, f) < 5; k++)
                            {
                                Move(snowSpot);
                                yield return 1;
                                foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                    yield return 1;
                            }
                        }
                        ClearFoes();
                        objectiveOk = sys.GetProgress(P, f) >= 5;
                        objDetail = $"Snow hunt prog={sys.GetProgress(P, f)}/5 snow={P.ZoneSnow} candidates={snowCandidates.Count}";
                        break;
                    }

                    case 11: // Night Lords: 8 Night kills
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f11: Set day/night clock and spawned NPCID.BlueSlime at OpenField; killed via Strike");
                        Move(arenaFeet);
                        Main.dayTime = true;
                        Main.time = 27000.0;
                        timeModified = true;
                        yield return 1;
                        yield return 1;

                        // Negative hunt gate: daytime kill must NOT count
                        foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                            yield return 1;
                        gatesOk &= sys.GetProgress(P, f) == 0;

                        // Night kills
                        Main.dayTime = false;
                        Main.time = 16200.0;
                        yield return 1;
                        for (int k = 0; k < 11 && sys.GetProgress(P, f) < 8; k++)
                        {
                            Move(arenaFeet);
                            yield return 1;
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                        }
                        ClearFoes();
                        Main.dayTime = savedDayTime;
                        Main.time = savedTime;
                        objectiveOk = sys.GetProgress(P, f) >= 8;
                        objDetail = $"Night hunt prog={sys.GetProgress(P, f)}/8";
                        break;
                    }

                    case 12: // World Eaters: 8 Close-quarters kills (<= 260px)
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f12: Spawned NPCID.BlueSlime at OpenField (far negative + close <=260px); killed via Strike");
                        Move(arenaFeet);
                        yield return 1;
                        yield return 1;

                        // Negative hunt gate: kill > 260px away (if Strike reaches) must NOT count
                        foreach (int _ in EnvoySpawnAndKillSlime(closeRange: false))
                            yield return 1;
                        bool farKilled = _envoyLastSlimeKilled;
                        ClearFoes();
                        if (farKilled)
                            gatesOk &= sys.GetProgress(P, f) == 0;
                        else
                            Log("envoys_f12_far_note", new { note = "Strike did not reach >270px; far-kill negative skipped cleanly" });

                        // 8 close kills (<= 260px)
                        for (int k = 0; k < 11 && sys.GetProgress(P, f) < 8; k++)
                        {
                            Move(arenaFeet);
                            yield return 1;
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                        }
                        ClearFoes();
                        objectiveOk = sys.GetProgress(P, f) >= 8;
                        objDetail = $"Close-quarters hunt prog={sys.GetProgress(P, f)}/8 farGateKilled={farKilled}";
                        break;
                    }

                    case 19: // Grey Knights: 6 kills with statDefense >= 20 && (Underworld || Dungeon || !dayTime)
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f19: Set night clock, Equip(19) for defense >= 20, spawned NPCID.BlueSlime; killed via Strike");
                        Move(arenaFeet);
                        Main.dayTime = false;
                        Main.time = 16200.0;
                        timeModified = true;
                        EnvoyUnequipArmor();
                        yield return 1;
                        yield return 1;

                        // Negative hunt gate: unarmored (defense < 20) at night must NOT count
                        if (P.statDefense < 20)
                        {
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                            gatesOk &= sys.GetProgress(P, f) == 0;
                        }

                        // Equip Seal Armor 19 (defense >= 20) + 6 night kills
                        Equip(19);
                        yield return 1;
                        yield return 1;
                        int defEquipped = P.statDefense;
                        for (int k = 0; k < 9 && sys.GetProgress(P, f) < 6; k++)
                        {
                            Move(arenaFeet);
                            yield return 1;
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                        }
                        ClearFoes();
                        Main.dayTime = savedDayTime;
                        Main.time = savedTime;
                        objectiveOk = sys.GetProgress(P, f) >= 6;
                        objDetail = $"Armored night hunt prog={sys.GetProgress(P, f)}/6 def={defEquipped}";
                        break;
                    }

                    case 20: // Deathwatch: 8 Jungle or Near Hive (Site 3) kills
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f20: Spawned NPCID.BlueSlime at Hive Site(3); killed via Strike");
                        Vector2 hiveSite = Conquest.Site(3);
                        Move(hiveSite);
                        yield return 1;
                        yield return 1;
                        for (int k = 0; k < 11 && sys.GetProgress(P, f) < 8; k++)
                        {
                            Move(hiveSite);
                            yield return 1;
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                        }
                        ClearFoes();
                        objectiveOk = sys.GetProgress(P, f) >= 8;
                        objDetail = $"Hive perimeter hunt prog={sys.GetProgress(P, f)}/8 nearHive={Conquest.Near(P, 3)}";
                        break;
                    }

                    case 29: // Chaos Daemons: 8 Evil / Underworld / (!dayTime && Near Hive 3) kills
                    {
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;
                        EnvoyCloseDialogue();

                        aidsUsed.Add("f29: Set day/night clock and spawned NPCID.BlueSlime at Hive Site(3); killed via Strike");
                        Vector2 hiveSite = Conquest.Site(3);
                        Move(hiveSite);
                        Main.dayTime = true;
                        Main.time = 27000.0;
                        timeModified = true;
                        yield return 1;
                        yield return 1;

                        // Negative hunt gate: daytime at non-evil Hive (or OpenField if Hive overlaps Evil)
                        if (P.ZoneCorrupt || P.ZoneCrimson || P.ZoneUnderworldHeight)
                        {
                            Move(arenaFeet);
                            yield return 1;
                            yield return 1;
                        }
                        if (!P.ZoneCorrupt && !P.ZoneCrimson && !P.ZoneUnderworldHeight)
                        {
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                            gatesOk &= sys.GetProgress(P, f) == 0;
                        }

                        // Fulfill: Night + Near Hive (Site 3)
                        Move(hiveSite);
                        Main.dayTime = false;
                        Main.time = 16200.0;
                        yield return 1;
                        yield return 1;
                        for (int k = 0; k < 11 && sys.GetProgress(P, f) < 8; k++)
                        {
                            Move(hiveSite);
                            yield return 1;
                            foreach (int _ in EnvoySpawnAndKillSlime(closeRange: true))
                                yield return 1;
                        }
                        ClearFoes();
                        Main.dayTime = savedDayTime;
                        Main.time = savedTime;
                        objectiveOk = sys.GetProgress(P, f) >= 8;
                        objDetail = $"Night-Hive hunt prog={sys.GetProgress(P, f)}/8";
                        break;
                    }

                    // =========================================================
                    // Category E: Prior Wars & Campaign Proofs (disjoint Conquest.Win bits)
                    // =========================================================
                    case 9: // Emperor's Children: Won(17 Cathedral) OR Won(4 Secrets) -> use disjoint bit 17
                    {
                        bool preMet = Conquest.Won(17) || Conquest.Won(4);
                        if (!preMet)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        Conquest.Win(17, Conquest.Site(1));
                        aidsUsed.Add("f09: Public Conquest.Win(17, Site(1)) prerequisite campaign setup");
                        yield return 1;
                        objectiveOk = Conquest.Won(17);
                        objDetail = $"Prior war bit 17 won={objectiveOk} (preMet={preMet})";
                        break;
                    }

                    case 13: // Death Guard: Won(3 Plague) OR Won(19 Hive) OR Won(14 Jungle) -> use disjoint bit 14
                    {
                        bool preMet = Conquest.Won(3) || Conquest.Won(19) || Conquest.Won(14);
                        if (!preMet)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        Conquest.Win(14, P.Center);
                        aidsUsed.Add("f13: Public Conquest.Win(14, P.Center) prerequisite campaign setup");
                        yield return 1;
                        objectiveOk = Conquest.Won(14);
                        objDetail = $"Prior war bit 14 won={objectiveOk} (preMet={preMet})";
                        break;
                    }

                    case 15: // Sons of Horus: Won(16 City) OR Won(0) OR Won(1) -> use disjoint bit 16
                    {
                        bool preMet = Conquest.Won(16) || Conquest.Won(0) || Conquest.Won(1);
                        if (!preMet)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        Conquest.Win(16, Conquest.Site(0));
                        aidsUsed.Add("f15: Public Conquest.Win(16, Site(0)) prerequisite campaign setup");
                        yield return 1;
                        objectiveOk = Conquest.Won(16);
                        objDetail = $"Prior war bit 16 won={objectiveOk} (preMet={preMet})";
                        break;
                    }

                    case 21: // Black Legion: Count >= 2 OR Won(2..5) -> use disjoint bit 2
                    {
                        bool preMet = Conquest.Count(P) >= 2
                            || Conquest.Won(2) || Conquest.Won(3) || Conquest.Won(4) || Conquest.Won(5);
                        if (!preMet)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        Conquest.Win(2, P.Center);
                        aidsUsed.Add("f21: Public Conquest.Win(2, P.Center) prerequisite campaign setup");
                        yield return 1;
                        objectiveOk = Conquest.Won(2);
                        objDetail = $"Prior war bit 2 won={objectiveOk} (preMet={preMet})";
                        break;
                    }

                    case 25: // Golden Guardians: Suited(P) && (Won(1) || Won(21) || Count >= 3) -> use disjoint bit 1
                    {
                        bool preWar = Conquest.Won(1) || Conquest.Won(21) || Conquest.Count(P) >= 3;

                        // Gate 1: Wearing Heavy Armor WITHOUT prior war must stay Rank 1
                        if (!preWar)
                        {
                            Equip(25);
                            yield return 1;
                            yield return 1;
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }

                        // Grant prior war via public API
                        Conquest.Win(1, Conquest.Site(0));
                        aidsUsed.Add("f25: Public Conquest.Win(1, Site(0)) + Equip(25) prerequisite setup");
                        yield return 1;

                        // Gate 2: Prior war WON, but UNSUITED must stay Rank 1
                        EnvoyUnequipArmor();
                        yield return 1;
                        yield return 1;
                        gatesOk &= !Conquest.Suited(P);
                        emissary.OnChatButtonClicked(true, ref shop);
                        for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                        gatesOk &= Conquest.Rank(P, f) == 1;

                        // Fulfill: Both Suited(P) AND Won(1)
                        Equip(25);
                        yield return 1;
                        yield return 1;
                        objectiveOk = Conquest.Suited(P) && Conquest.Won(1);
                        objDetail = $"PriorWarSuited bit1={Conquest.Won(1)} suited={Conquest.Suited(P)} (preWar={preWar})";
                        break;
                    }

                    case 30: // Hive Brood: Won(19 Hive) OR Won(6 Hive Interior) -> use disjoint bit 19
                    {
                        bool preMet = Conquest.Won(19) || Conquest.Won(6);
                        if (!preMet)
                        {
                            emissary.OnChatButtonClicked(true, ref shop);
                            for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;
                            gatesOk &= Conquest.Rank(P, f) == 1;
                        }
                        Conquest.Win(19, Conquest.Site(3));
                        aidsUsed.Add("f30: Public Conquest.Win(19, Site(3)) prerequisite campaign setup");
                        yield return 1;
                        objectiveOk = Conquest.Won(19);
                        objDetail = $"Prior war bit 19 won={objectiveOk} (preMet={preMet})";
                        break;
                    }
                }

                Checkpoint($"{tag}_gates", gatesOk, gatesOk ? "Negative/requirement gates enforced" : "One or more gates failed");
                Checkpoint($"{tag}_objective", objectiveOk, objDetail);
                if (!gatesOk || !objectiveOk)
                    factionPass = false;

                // -------------------------------------------------------------
                // E. Return to post & turn in via player dialogue button (Rank 1 -> 2)
                // -------------------------------------------------------------
                if (!Conquest.At(P, f, 200f) || EnvoyFindEmissary(f) == null)
                {
                    EnvoyCloseDialogue();
                    Move(post);
                    envoyNpc = null;
                    for (int w = 0; w < EnvoySpawnTimeoutTicks; w++)
                    {
                        yield return 1;
                        envoyNpc = EnvoyFindEmissary(f);
                        if (envoyNpc != null) break;
                    }
                    yield return 1;
                    yield return 1;
                    emissary = envoyNpc?.ModNPC as EnvoysEmissary;
                }

                if (envoyNpc == null || !envoyNpc.active || emissary == null)
                {
                    Checkpoint($"{tag}_turnin", false, "Envoy did not respawn on return to post");
                    failedFactions.Add(f);
                    continue;
                }

                P.SetTalkNPC(envoyNpc.whoAmI);
                string chatReady = emissary.GetChat();
                Main.npcChatText = chatReady;
                string btn1Ready = "";
                string btn2Ready = "";
                emissary.SetChatButtons(ref btn1Ready, ref btn2Ready);
                string statusReady = Conquest.Status(EnvoysSystem.ChannelId, P, f);

                // Snapshot item stacks before turn-in to verify consumption vs preservation
                (int beforeA, int beforeB, int beforeC) = EnvoySnapshotMissionItems(f);

                // Click primary turn-in button (Rank 1 -> 2)
                emissary.OnChatButtonClicked(true, ref shop);
                for (int t = 0; t < EnvoyActionWaitTicks; t++) yield return 1;

                int rankAfter = Conquest.Rank(P, f);
                (int afterA, int afterB, int afterC) = EnvoySnapshotMissionItems(f);
                bool inventoryDeltaOk = EnvoyVerifyInventoryDelta(f, beforeA, beforeB, beforeC, afterA, afterB, afterC, out string deltaDetail);

                string btn1R2 = "";
                string btn2R2 = "";
                emissary.SetChatButtons(ref btn1R2, ref btn2R2);
                string chatR2 = Main.npcChatText;
                string statusR2 = Conquest.Status(EnvoysSystem.ChannelId, P, f);

                // Click secondary button at Rank 2 (TrialInfo) — DO NOT click primary (Trials tested separately)
                emissary.OnChatButtonClicked(false, ref shop);
                string trialInfoChat = Main.npcChatText;
                bool r2SecondaryOk = !string.IsNullOrWhiteSpace(trialInfoChat) && Conquest.Rank(P, f) == 2;

                if (EnvoyShouldCaptureStill(f, start))
                {
                    Still($"envoys_f{f:D2}_r2");
                    yield return 1;
                }

                bool btnSwitchedToReady = btn1Ready != btn1R1Unready || f is 1 or 4 or 22;
                bool btnSwitchedToTrial = btn1R2 != btn1Ready;
                bool turnInOk = rankAfter == 2
                    && inventoryDeltaOk
                    && r2SecondaryOk
                    && !string.IsNullOrWhiteSpace(chatR2)
                    && btnSwitchedToTrial;

                Checkpoint($"{tag}_turnin", turnInOk,
                    turnInOk
                        ? $"Rank 2 reached; {deltaDetail}; btnReadySwitch={btnSwitchedToReady}"
                        : $"Turn-in failed: rank={rankAfter} invOk={inventoryDeltaOk} ({deltaDetail}) r2Sec={r2SecondaryOk} btnTrial={btnSwitchedToTrial}");

                bool locEndOk = EnvoyIsLocalizedText(chatReady) && EnvoyIsLocalizedText(statusR1Unready)
                    && EnvoyIsLocalizedText(statusReady) && EnvoyIsLocalizedText(chatR2)
                    && EnvoyIsLocalizedText(statusR2) && EnvoyIsLocalizedText(trialInfoChat)
                    && EnvoyIsLocalizedText(btn1Ready) && EnvoyIsLocalizedText(btn1R2);
                if (!locEndOk)
                    locWarnings.Add($"f{f:D2}:R1-R2");
                Checkpoint($"{tag}_dialogue_loc", locR0Ok && locEndOk,
                    (locR0Ok && locEndOk) ? "Dialogue & status localized" : "Untranslated localization key detected");

                if (!turnInOk)
                    factionPass = false;

                if (factionPass) passedFactions.Add(f);
                else failedFactions.Add(f);

                EnvoyCloseDialogue();
                EnvoyClearTestSlots();
                if (f is 3 or 8 or 19 or 25)
                {
                    EnvoyUnequipArmor();
                    yield return 1;
                }
            }
        }
        finally
        {
            EnvoyCloseDialogue();
            EnvoyClearTestSlots();
            ClearFoes();
            if (timeModified)
            {
                Main.dayTime = savedDayTime;
                Main.time = savedTime;
            }
        }

        bool allPassed = failedFactions.Count == 0 && passedFactions.Count == (end - start);
        Checkpoint("envoys_suite_complete", allPassed,
            $"Slice [{start}..{end}): passed={passedFactions.Count}/{end - start} failed=[{string.Join(",", failedFactions)}] locWarn={locWarnings.Count}");

        Log("envoys_summary", new
        {
            start,
            end,
            passedCount = passedFactions.Count,
            failedCount = failedFactions.Count,
            failedFactions,
            locWarnings,
            aidsUsed
        });
    }

    // =========================================================================
    // Helpers (Public APIs only — zero internal access or reflection)
    // =========================================================================

    private static bool EnvoyIsSignalFaction(int f) => f is 14 or 16 or 17 or 27 or 31 or 33;

    private static bool EnvoyShouldCaptureStill(int f, int sliceStart)
        => f == sliceStart || f is 0 or 1 or 2 or 5 or 9 or 14;

    private static bool EnvoyIsLocalizedText(string text)
        => !string.IsNullOrWhiteSpace(text)
            && !text.Contains("Mods.Warhammer40kMod.", StringComparison.Ordinal);

    private static bool EnvoyIsNearPoint(Vector2 a, Vector2 b, float dist)
        => a != Vector2.Zero && b != Vector2.Zero && Vector2.DistanceSquared(a, b) <= dist * dist;

    private void EnvoyCloseDialogue()
    {
        if (P != null && P.talkNPC >= 0)
            P.SetTalkNPC(-1);
        Main.npcChatText = "";
    }

    private static NPC EnvoyFindEmissary(int f)
    {
        int envoyType = ModContent.NPCType<EnvoysEmissary>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n != null && n.active && n.type == envoyType && n.ModNPC is EnvoysEmissary em && em.FactionId == f)
                return n;
        }
        return null;
    }

    private void EnvoyClearTestSlots()
    {
        if (P?.inventory == null) return;
        int end = Math.Min(EnvoyTestSlotBase + EnvoyTestSlotCount, P.inventory.Length);
        for (int i = EnvoyTestSlotBase; i < end; i++)
        {
            P.inventory[i].favorited = false;
            P.inventory[i].TurnToAir();
        }
    }

    private void EnvoyRemoveItemsOfType(int itemType)
    {
        if (P?.inventory == null || itemType <= 0) return;
        int maxSlot = Math.Min(58, P.inventory.Length);
        for (int i = 0; i < maxSlot; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
            {
                it.favorited = false;
                it.TurnToAir();
            }
        }
    }

    private int EnvoyCountInventory(int itemType)
    {
        if (P?.inventory == null || itemType <= 0) return 0;
        int total = 0;
        int maxSlot = Math.Min(58, P.inventory.Length);
        for (int i = 0; i < maxSlot; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        return total;
    }

    private void EnvoyUnequipArmor()
    {
        if (P?.armor == null || P.armor.Length < 3) return;
        for (int i = 0; i < 3; i++)
            P.armor[i].TurnToAir();
    }

    private void EnvoyEquipScoutArmor()
    {
        if (P?.armor == null || P.armor.Length < 3) return;
        P.armor[0].SetDefaults(ModContent.ItemType<ScoutHelmet>());
        P.armor[1].SetDefaults(ModContent.ItemType<ScoutBreastplate>());
        P.armor[2].SetDefaults(ModContent.ItemType<ScoutGreaves>());
    }

    private (int A, int B, int C) EnvoySnapshotMissionItems(int f)
    {
        return f switch
        {
            0 => (EnvoyCountInventory(ModContent.ItemType<PlasmaGun>()), EnvoyCountInventory(ModContent.ItemType<OverchargeCore>()), 0),
            6 => (EnvoyCountInventory(ModContent.ItemType<Chainsword>()), EnvoyCountInventory(ModContent.ItemType<Bolter>()), EnvoyCountInventory(ModContent.ItemType<BoltRound>())),
            18 => (EnvoyCountInventory(ModContent.ItemType<PowerSword>()), 0, 0),
            28 => (EnvoyCountInventory(ModContent.ItemType<DreadnoughtCore>()), 0, 0),
            5 => (EnvoyCountInventory(ModContent.ItemType<CeramiteBar>()), EnvoyCountInventory(ItemID.Wire), 0),
            10 => (EnvoyCountInventory(ModContent.ItemType<BoltRound>()), EnvoyCountInventory(ItemID.IronBar) + EnvoyCountInventory(ItemID.LeadBar), 0),
            24 => (EnvoyCountInventory(ModContent.ItemType<BoltRound>()), EnvoyCountInventory(ItemID.HealingPotion), 0),
            26 => (EnvoyCountInventory(ModContent.ItemType<CeramiteBar>()), EnvoyCountInventory(ItemID.Torch), 0),
            32 => (EnvoyCountInventory(ModContent.ItemType<CeramiteBar>()) + EnvoyCountInventory(ModContent.ItemType<CeramiteScrap>()),
                   EnvoyCountInventory(ItemID.IronBar) + EnvoyCountInventory(ItemID.LeadBar), 0),
            _ => (0, 0, 0)
        };
    }

    private bool EnvoyVerifyInventoryDelta(int f, int bA, int bB, int bC, int aA, int aB, int aC, out string detail)
    {
        switch (f)
        {
            case 0:
            case 6:
            case 18:
            case 28:
            {
                bool preserved = aA == bA && aB == bB && aC == bC;
                detail = $"Non-consumed ({bA},{bB},{bC})->({aA},{aB},{aC})";
                return preserved;
            }
            case 3:
            case 25:
            {
                bool ok = Conquest.Suited(P);
                detail = $"Heavy armor preserved={ok}";
                return ok;
            }
            case 8:
            {
                bool ok = P.armor[0].type == ModContent.ItemType<ScoutHelmet>()
                    && P.armor[1].type == ModContent.ItemType<ScoutBreastplate>()
                    && P.armor[2].type == ModContent.ItemType<ScoutGreaves>();
                detail = $"Scout armor preserved={ok}";
                return ok;
            }
            case 5:
            {
                bool ok = (bA - aA) == 5 && (bB - aB) == 10;
                detail = $"Spent Ceramite={bA - aA}/5 Wire={bB - aB}/10";
                return ok;
            }
            case 10:
            {
                bool ok = (bA - aA) == 100 && (bB - aB) == 8;
                detail = $"Spent Bolt={bA - aA}/100 IronLead={bB - aB}/8";
                return ok;
            }
            case 24:
            {
                bool ok = (bA - aA) == 50 && (bB - aB) == 5;
                detail = $"Spent Bolt={bA - aA}/50 Potion={bB - aB}/5";
                return ok;
            }
            case 26:
            {
                bool ok = (bA - aA) == 4 && (bB - aB) == 20;
                detail = $"Spent Ceramite={bA - aA}/4 Torch={bB - aB}/20";
                return ok;
            }
            case 32:
            {
                bool ok = (bA - aA) == 4 && (bB - aB) == 10;
                detail = $"Spent CeramiteOrScrap={bA - aA}/4 IronLead={bB - aB}/10";
                return ok;
            }
            default:
                detail = "No item transfer";
                return true;
        }
    }

    private IEnumerable<int> EnvoySpawnAndKillSlime(bool closeRange)
    {
        _envoyLastSlimeKilled = false;
        Vector2[] offsets = closeRange ? EnvoyCloseSlimeOffsets : EnvoyFarSlimeOffsets;

        Vector2 spawnPos = P.Center + offsets[0];
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 cand = P.Center + offsets[i];
            if (!Collision.SolidCollision(cand - new Vector2(12f, 12f), 24, 24)
                && !Collision.LavaCollision(cand - new Vector2(12f, 12f), 24, 24))
            {
                spawnPos = cand;
                break;
            }
        }

        int idx = NPC.NewNPC(
            new EntitySource_WorldEvent("atlascheck_envoys_hunt"),
            (int)spawnPos.X,
            (int)spawnPos.Y,
            NPCID.BlueSlime);

        if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active)
            yield break;

        NPC slime = Main.npc[idx];
        slime.velocity = Vector2.Zero;
        yield return 1;
        yield return 1;

        for (int attempt = 0; attempt < 5 && slime.active; attempt++)
        {
            if (!closeRange && P.Distance(slime.Center) <= 270f)
                yield break;
            slime.velocity = Vector2.Zero;
            Strike(slime, 4000);
            yield return 1;
            yield return 1;
        }

        _envoyLastSlimeKilled = !slime.active;
    }

    // =========================================================================
    // World Coordinate Finders (read-only tile scans)
    // =========================================================================

    private static bool EnvoyIsSolidTile(int tx, int ty)
    {
        if (!WorldGen.InWorld(tx, ty, 12)) return true;
        Tile t = Main.tile[tx, ty];
        return t.HasUnactuatedTile && Main.tileSolid[t.TileType];
    }

    private static bool EnvoyIsDryAirPocket(int cx, int footY, int halfW, int height)
    {
        for (int x = cx - halfW; x <= cx + halfW; x++)
        {
            for (int y = footY - height; y < footY; y++)
            {
                if (!WorldGen.InWorld(x, y, 16)) return false;
                Tile t = Main.tile[x, y];
                if ((t.HasUnactuatedTile && Main.tileSolid[t.TileType]) || t.LiquidAmount > 0)
                    return false;
            }
        }
        return true;
    }

    private static Vector2 EnvoyFindSkySpot()
    {
        int skyY = Math.Clamp((int)(Main.worldSurface * 0.22), 48, Math.Max(50, (int)(Main.worldSurface * 0.30)));
        for (int step = 0; step <= 400; step += 16)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int tx = Main.spawnTileX + step * sign;
                if (EnvoyIsDryAirPocket(tx, skyY, 1, 4))
                    return new Vector2(tx * 16f + 8f, skyY * 16f);
                if (step == 0) break;
            }
        }
        return new Vector2(Main.spawnTileX * 16f + 8f, skyY * 16f);
    }

    private static Vector2 EnvoyFindUnderworldSpot()
    {
        int minY = Math.Max(45, Main.maxTilesY - 175);
        int maxY = Math.Max(minY + 12, Main.maxTilesY - 85);
        for (int step = 0; step <= 900; step += 16)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int tx = Main.spawnTileX + step * sign;
                for (int ty = minY; ty <= maxY; ty += 4)
                {
                    if (EnvoyIsDryAirPocket(tx, ty, 1, 4))
                        return new Vector2(tx * 16f + 8f, ty * 16f);
                }
                if (step == 0) break;
            }
        }
        return new Vector2(Main.spawnTileX * 16f + 8f, (Main.maxTilesY - 140) * 16f);
    }

    private static Vector2 EnvoyFindRockLayerSpot()
    {
        int minRockY = (int)Main.rockLayer + 12;
        int maxRockY = Main.maxTilesY - 215;

        // Prefer already-safe underground Bastion chambers if inside rock layer
        for (int s = 3; s <= 4; s++)
        {
            Vector2 site = Conquest.Site(s);
            if (site != Vector2.Zero)
            {
                int ty = (int)(site.Y / 16f);
                if (ty >= minRockY && ty <= maxRockY)
                    return site;
            }
        }

        for (int step = 0; step <= 900; step += 16)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int tx = Main.spawnTileX + step * sign;
                for (int ty = minRockY + 10; ty <= maxRockY; ty += 6)
                {
                    if (EnvoyIsDryAirPocket(tx, ty, 1, 4))
                        return new Vector2(tx * 16f + 8f, ty * 16f);
                }
                if (step == 0) break;
            }
        }
        return Vector2.Zero;
    }

    private static Vector2 EnvoyFindOceanWaterSpot()
    {
        int maxY = Math.Max(60, (int)Main.worldSurface - 6);
        int[] starts = new[] { 55, Math.Max(55, Main.maxTilesX - 360) };
        int[] ends = new[] { Math.Min(360, Main.maxTilesX - 55), Main.maxTilesX - 55 };

        for (int side = 0; side < 2; side++)
        {
            for (int tx = starts[side]; tx <= ends[side]; tx += 4)
            {
                for (int ty = 48; ty <= maxY; ty += 2)
                {
                    bool solidOrLava = false;
                    int waterTiles = 0;
                    for (int x = tx - 1; x <= tx + 1 && !solidOrLava; x++)
                    {
                        for (int y = ty - 3; y <= ty && !solidOrLava; y++)
                        {
                            if (!WorldGen.InWorld(x, y, 16)) { solidOrLava = true; break; }
                            Tile t = Main.tile[x, y];
                            if ((t.HasUnactuatedTile && Main.tileSolid[t.TileType])
                                || (t.LiquidAmount > 0 && t.LiquidType != LiquidID.Water))
                            {
                                solidOrLava = true;
                                break;
                            }
                            if (y >= ty - 1 && t.LiquidType == LiquidID.Water && t.LiquidAmount >= 128)
                                waterTiles++;
                        }
                    }
                    if (!solidOrLava && waterTiles >= 4)
                        return new Vector2(tx * 16f + 8f, (ty + 1) * 16f);
                }
            }
        }
        return Vector2.Zero;
    }

    private static List<Vector2> EnvoyFindSnowCandidates()
    {
        var scored = new List<(int Score, int Tx, int Ty)>();
        int minY = Math.Max(55, (int)(Main.worldSurface * 0.45));
        int maxY = Math.Min(Main.maxTilesY - 240, (int)Main.rockLayer + 60);

        for (int tx = 240; tx < Main.maxTilesX - 240; tx += 48)
        {
            for (int ty = minY; ty <= maxY; ty += 24)
            {
                int count = 0;
                for (int dx = -16; dx <= 16; dx += 8)
                {
                    for (int dy = -16; dy <= 16; dy += 8)
                    {
                        int x = tx + dx;
                        int y = ty + dy;
                        if (!WorldGen.InWorld(x, y, 20)) continue;
                        Tile t = Main.tile[x, y];
                        if (!t.HasTile) continue;
                        ushort id = t.TileType;
                        if (id is TileID.SnowBlock or TileID.IceBlock or TileID.Slush)
                            count++;
                    }
                }
                if (count >= 6)
                    scored.Add((count, tx, ty));
            }
        }

        scored.Sort((a, b) => b.Score.CompareTo(a.Score));

        var results = new List<Vector2>();
        for (int i = 0; i < scored.Count && results.Count < 6; i++)
        {
            var (_, cx, cy) = scored[i];
            bool tooClose = false;
            for (int j = 0; j < results.Count; j++)
            {
                if (MathF.Abs(results[j].X - cx * 16f) < 600f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            Vector2 pocket = EnvoyFindLocalPocket(cx, cy, 48, 40);
            if (pocket != Vector2.Zero)
                results.Add(pocket);
        }
        return results;
    }

    private static Vector2 EnvoyFindLocalPocket(int cx, int cy, int rangeX, int rangeY)
    {
        Vector2 airFallback = Vector2.Zero;
        for (int dx = 0; dx <= rangeX; dx += 4)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int tx = cx + dx * sign;
                for (int dy = -rangeY; dy <= rangeY; dy += 2)
                {
                    int ty = cy + dy;
                    if (!EnvoyIsDryAirPocket(tx, ty, 2, 4)) continue;
                    Vector2 feet = new(tx * 16f + 8f, ty * 16f);
                    if (EnvoyIsSolidTile(tx, ty))
                        return feet;
                    if (airFallback == Vector2.Zero)
                        airFallback = feet;
                }
                if (dx == 0) break;
            }
        }
        return airFallback;
    }

    private static Vector2 EnvoyFindNonDesertNonWorksSpot(Vector2 arenaFeet)
    {
        Vector2[] candidates = new[] { arenaFeet, Conquest.Site(0), Conquest.Site(1), Conquest.Site(3) };
        for (int i = 0; i < candidates.Length; i++)
        {
            Vector2 c = candidates[i];
            if (c != Vector2.Zero && !EnvoyIsNearPoint(c, Conquest.Site(2), 1450f))
                return c;
        }
        return arenaFeet;
    }

    private Vector2 EnvoyFindOverworldAwayFromTomb(Vector2 arenaFeet)
    {
        Vector2 tomb = Conquest.Site(4);
        Vector2[] candidates = new[] { arenaFeet, Conquest.Site(0), Conquest.Site(1), Conquest.Site(2) };
        int minOvY = (int)(Main.worldSurface * 0.36);
        int maxOvY = (int)Main.worldSurface - 2;

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector2 c = candidates[i];
            if (c == Vector2.Zero) continue;
            int ty = (int)(c.Y / 16f);
            if (ty >= minOvY && ty <= maxOvY && !EnvoyIsNearPoint(c, tomb, 1450f))
                return c;
        }

        // Scan surface around world spawn away from Tomb
        for (int step = 0; step <= 600; step += 24)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int tx = Main.spawnTileX + step * sign;
                for (int ty = minOvY + 4; ty <= maxOvY; ty += 2)
                {
                    if (!EnvoyIsDryAirPocket(tx, ty, 1, 4)) continue;
                    Vector2 feet = new(tx * 16f + 8f, ty * 16f);
                    if (!EnvoyIsNearPoint(feet, tomb, 1450f))
                        return feet;
                }
                if (step == 0) break;
            }
        }
        return arenaFeet;
    }
}
