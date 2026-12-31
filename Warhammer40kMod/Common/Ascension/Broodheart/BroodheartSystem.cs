using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Ascension;

public enum BroodheartStage : byte
{
    Idle = 0,
    Hatchery = 1,
    BossIntro = 2,
    BossFight = 3,
    BossDefeat = 4,
    Won = 5,
    Lost = 6
}

/// <summary>
/// Channel 5 Expedition: Underground Hive Assault inside Site(3).
/// Extends Chapter C with interactive Hatchery / Incubation / Hive Infection mechanics,
/// capped brood waves that hatch if ignored, the wholly original Broodheart Matriarch boss,
/// server-authoritative sync & safe withdrawal, persistent bit 6 victory, and repeat-clear Mastery.
/// </summary>
public sealed class BroodheartSystem : Expedition
{
    public const int AssignedChannel = 5;
    public const int VictoryBit = 6;
    public const int HiveSiteId = 3;

    internal const float ArenaRadius = 1550f;
    internal const int WithdrawalTicks = 420; // 7s return window before safe withdrawal
    internal const int TimeLimitTicks = 10 * 60 * 60; // 10 min safety cap
    internal const int EndLingerTicks = 180;
    internal const int BaseCauterizeCd = 480; // 8s
    internal const int GlandCauterizeCd = 300; // 5s when wearing BroodheartGland

    private const byte OpSnapshot = 0;
    private const byte OpCauterizeFx = 1;
    private const byte OpEventFx = 2;

    internal const byte FxHatch = 0;
    internal const byte FxPurge = 1;
    internal const byte FxBacklash = 2;
    internal const byte FxCollapse = 3;

    public static BroodheartSystem Instance => ModContent.GetInstance<BroodheartSystem>();
    public static int MasteryTier => Math.Clamp(Instance?.TotalClears ?? 0, 0, 3);

    public override int Channel => AssignedChannel;
    public override bool IsBattle => Active;

    // Authoritative & client-synced state
    public BroodheartStage Stage { get; private set; }
    public int StageTick { get; private set; }
    public bool Escalated { get; private set; }
    public int TotalClears { get; private set; }
    public Vector2 Center { get; private set; }
    public int Infection { get; private set; } // 0..100
    public int PurgedCount { get; private set; }
    public int TotalHatcheries { get; private set; }
    public int BossIndex { get; private set; } = -1;
    public int BossPhase { get; private set; }
    public int SiphonNodeIndex { get; private set; } = -1;
    public int BossExposedTicks { get; private set; }
    public int AwayTicks { get; private set; }
    public ushort WaveMark { get; private set; }

    public bool Active => Stage != BroodheartStage.Idle;
    internal bool Ending => Stage is BroodheartStage.Won or BroodheartStage.Lost;

    // Per-player server-validated Cauterize cooldowns & local HUD cooldown mirror
    private readonly int[] _cauterizeCd = new int[Main.maxPlayers];
    internal int LocalCauterizeCd { get; private set; }
    private int _hostWhoAmI = -1;
    private int _encounterElapsed;
    private int _infectionHazardTimer;
    private int _nextNodeSlot;

    // Client-side transient cauterize beam visual (drawn cleanly without Begin/End via HUD or particles)
    internal Vector2 LastCauterizeFrom { get; private set; }
    internal Vector2 LastCauterizeTo { get; private set; }
    internal int LastCauterizeTimer { get; private set; }

    private static bool IsLiving(Player p) => p is { active: true, dead: false, ghost: false };
    internal bool NearArena(Player p) => Active && IsLiving(p) && p.DistanceSQ(Center) <= ArenaRadius * ArenaRadius;

    private void ResetEncounter()
    {
        Stage = BroodheartStage.Idle;
        StageTick = 0;
        Escalated = false;
        Center = Vector2.Zero;
        Infection = 0;
        PurgedCount = 0;
        TotalHatcheries = 0;
        BossIndex = -1;
        BossPhase = 0;
        SiphonNodeIndex = -1;
        BossExposedTicks = 0;
        AwayTicks = 0;
        _hostWhoAmI = -1;
        _encounterElapsed = 0;
        _infectionHazardTimer = 0;
        _nextNodeSlot = 0;
        Array.Clear(_cauterizeCd);
        LocalCauterizeCd = 0;
        LastCauterizeTimer = 0;
    }

    public override void ClearWorld()
    {
        ResetEncounter();
        TotalClears = 0;
        WaveMark = 0;
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        if (TotalClears > 0)
            tag["broodheartClears"] = TotalClears;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        TotalClears = Math.Clamp(tag.GetInt("broodheartClears"), 0, 999);
    }

    // =========================================================================
    // Expedition Contract: Handle (SERVER / SP ONLY) & Status
    // =========================================================================

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active) return;

        switch (action)
        {
            case 0: // Start Broodheart Assault near Site(3) (value 0 = standard, value 1 = escalated repeat clear)
                HandleStart(p, value != 0);
                break;

            case 1: // Thermal Cauterize Pulse (interactive hatchery & infection counterplay)
                HandleCauterize(p, aim);
                break;

            case 2: // Tactical Withdrawal (fail-safe manual retreat)
                HandleRetreat(p);
                break;

            case 3: // Read-only status query (combat-compatible)
                Words.Tell(p, "Ascension.Broodheart.StatusReport", BroodheartArt.AcidHot, Status(p, value));
                break;
        }
    }

    // Preserve earlier saves. The surface Tyrant (regular or Hivefall) is
    // the source of fangs before the underground replay route takes over.
    internal static bool Unlocked => Conquest.Won(VictoryBit) ||
        Crusade.World.HasWon(Order.Tyrant) || (Chapters.ChapterWorld.World.Victories & 2)!=0;

    public override string Status(Player p, int value)
    {
        if (!Active)
        {
            if (Conquest.Won(VictoryBit))
                return Words.Text("Ascension.Broodheart.StatusCleared", TotalClears, MasteryTier);
            if (!Unlocked) return Words.Text("Ascension.Input.BroodGate");
            if (p != null && Conquest.Site(HiveSiteId) != Vector2.Zero && Conquest.Near(p, HiveSiteId))
                return Words.Text("Ascension.Broodheart.StatusReady");
            return Words.Text("Ascension.Broodheart.StatusLocate");
        }

        return Stage switch
        {
            BroodheartStage.Hatchery => Words.Text("Ascension.Broodheart.ObjHatchery", PurgedCount, TotalHatcheries, Infection),
            BroodheartStage.BossIntro => Words.Text("Ascension.Broodheart.ObjIntro"),
            BroodheartStage.BossFight when BossExposedTicks > 0 => Words.Text("Ascension.Broodheart.ObjExposed", (BossExposedTicks + 5) / 6 / 10f),
            BroodheartStage.BossFight when SiphonNodeIndex >= 0 => Words.Text("Ascension.Broodheart.ObjSiphon", Infection),
            BroodheartStage.BossFight => Words.Text("Ascension.Broodheart.ObjBoss", BossPhase + 1, Infection),
            BroodheartStage.BossDefeat => Words.Text("Ascension.Broodheart.ObjDefeat"),
            BroodheartStage.Won => Words.Text("Ascension.Broodheart.ObjWon"),
            BroodheartStage.Lost => Words.Text("Ascension.Broodheart.ObjLost"),
            _ => Words.Text("Ascension.Broodheart.StatusLocate")
        };
    }

    private void HandleStart(Player p, bool wantEscalated)
    {
        if (Active)
        {
            Words.Tell(p, "Ascension.Broodheart.Busy", Color.Orange);
            return;
        }
        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Broodheart.Busy", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Broodheart.NotClean", Color.Orange);
            return;
        }
        if (!Unlocked)
        {
            Words.Tell(p,"Ascension.Input.BroodGate",Color.Orange);
            return;
        }
        Vector2 site = Conquest.Site(HiveSiteId);
        if (site == Vector2.Zero || !Conquest.Near(p, HiveSiteId))
        {
            Words.Tell(p, "Ascension.Broodheart.TooFar", Color.Orange);
            return;
        }
        if (wantEscalated && !Conquest.Won(VictoryBit))
        {
            Words.Tell(p, "Ascension.Broodheart.NeedClearFirst", Color.Orange);
            return;
        }

        ResetEncounter();
        WaveMark = (ushort)(0xA000 | ((WaveMark + 1) & 0x1FFF));
        Center = FindChamberPoint(site, Vector2.Zero, 80, 90, preferFloor: false);
        Escalated = wantEscalated;
        _hostWhoAmI = p.whoAmI;
        TotalHatcheries = Escalated ? 4 : 3;
        PurgedCount = 0;
        Infection = Escalated ? 20 : 8;
        Stage = BroodheartStage.Hatchery;
        StageTick = 0;

        SpawnInitialHatcheries();

        Words.Announce(Escalated ? "Ascension.Broodheart.StartEscalated" : "Ascension.Broodheart.Start",
            BroodheartArt.AcidHot);
        SyncState();
    }

    private void HandleCauterize(Player p, Vector2 aim)
    {
        if (!Active || Stage is not (BroodheartStage.Hatchery or BroodheartStage.BossFight))
        {
            Words.Tell(p, "Ascension.Broodheart.CauterizeNoBattle", Color.Silver);
            return;
        }
        if (!Conquest.Clean(p) || !NearArena(p))
        {
            Words.Tell(p, "Ascension.Broodheart.TooFar", Color.Orange);
            return;
        }
        if ((uint)p.whoAmI >= Main.maxPlayers) return;
        if (_cauterizeCd[p.whoAmI] > 0)
        {
            Words.Tell(p, "Ascension.Broodheart.CauterizeCooldown", Color.Orange, (_cauterizeCd[p.whoAmI] + 59) / 60);
            return;
        }

        bool hasGland = p.GetModPlayer<BroodheartPlayer>().HasGland;
        int cd = hasGland ? GlandCauterizeCd : BaseCauterizeCd;
        _cauterizeCd[p.whoAmI] = cd;
        if (p.whoAmI == Main.myPlayer) LocalCauterizeCd = cd;

        Vector2 safeAim = float.IsFinite(aim.X) && float.IsFinite(aim.Y) ? aim : p.Center;

        // Find the best Incubator within 640px of player (preferring closest to cursor aim, then Siphoned nodes)
        NPC bestNpc = null;
        float bestScore = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not BroodheartIncubator inc || !IsOurs(n)) continue;
            if (n.DistanceSQ(p.Center) > 640f * 640f) continue;
            float score = n.Center.Distance(safeAim) - (inc.IsSiphoned ? 180f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                bestNpc = n;
            }
        }

        Vector2 targetPos = bestNpc != null ? bestNpc.Center : p.Center;
        bool backlash = false;

        if (bestNpc?.ModNPC is BroodheartIncubator hitInc)
        {
            int dmg = hasGland ? 420 : 280;
            float rollback = hasGland ? 65f : 45f;
            backlash = hitInc.ApplyCauterize(dmg, rollback);
        }

        // Purge nearby Acid Pools & cleanse Bio-Infection debuff from nearby defenders
        int poolType = ModContent.ProjectileType<BroodheartAcidPoolProj>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == poolType && proj.Center.DistanceSQ(targetPos) <= 280f * 280f)
                CancelProjectileCleanly(proj);
        }
        int debuffType = ModContent.BuffType<BroodheartInfectionDebuff>();
        foreach (Player ally in Main.ActivePlayers)
        {
            if (IsLiving(ally) && ally.DistanceSQ(p.Center) <= 320f * 320f)
                ally.ClearBuff(debuffType);
        }

        AddInfection(hasGland ? -18 : -12);
        BroadcastCauterizeFx(p.Center, targetPos, p.whoAmI, cd, backlash);
        SyncState();
    }

    private void HandleRetreat(Player p)
    {
        if (!Active || Ending)
        {
            Words.Tell(p, "Ascension.Broodheart.NoActiveRetreat", Color.Silver);
            return;
        }
        if (p.whoAmI != _hostWhoAmI && !NearArena(p))
        {
            Words.Tell(p, "Ascension.Broodheart.TooFar", Color.Orange);
            return;
        }
        FinishEncounter(won: false, manualRetreat: true);
    }

    // =========================================================================
    // Main Server / Client Update Loop
    // =========================================================================

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;

        if (LastCauterizeTimer > 0) LastCauterizeTimer--;
        if (LocalCauterizeCd > 0) LocalCauterizeCd--;

        if (!Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (AwayTicks == 0 || Ending) StageTick++;
            return;
        }

        // Server / SP tick
        for (int i = 0; i < _cauterizeCd.Length; i++)
            if (_cauterizeCd[i] > 0) _cauterizeCd[i]--;

        if (Ending)
        {
            StageTick++;
            if (StageTick >= EndLingerTicks)
            {
                ResetEncounter();
                SyncState();
            }
            return;
        }

        _encounterElapsed++;
        if (_encounterElapsed >= TimeLimitTicks)
        {
            FinishEncounter(won: false, manualRetreat: false);
            return;
        }

        // Check living players inside chamber; handle fail-safe withdrawal cleanly
        Player nearest = NearestPlayer(Center);
        if (nearest == null && Stage != BroodheartStage.BossDefeat)
        {
            if (++AwayTicks >= WithdrawalTicks)
            {
                FinishEncounter(won: false, manualRetreat: false);
                return;
            }
            if (AwayTicks % 20 == 1) SyncState();
            return;
        }

        bool returned = AwayTicks > 0;
        AwayTicks = 0;
        StageTick++;
        if (returned) SyncState();

        // High Hive Infection chamber hazard (capped & readable)
        if (Stage is BroodheartStage.Hatchery or BroodheartStage.BossFight)
        {
            UpdateChamberInfection(nearest);
        }

        switch (Stage)
        {
            case BroodheartStage.Hatchery:
                // Safety guard: if all initial hatcheries are gone, enter staged boss intro
                if (PurgedCount >= TotalHatcheries || (StageTick > 60 && CountActiveHatcheries() == 0))
                    StartBossIntro();
                break;

            case BroodheartStage.BossIntro:
            case BroodheartStage.BossFight:
                NPC boss = GetLiveBoss();
                if (boss == null)
                {
                    // Unexpected boss despawn -> clean safe retreat
                    FinishEncounter(won: false, manualRetreat: false);
                    return;
                }
                if (boss.ModNPC is BroodheartMatriarch mat)
                {
                    BossPhase = mat.Phase;
                    SiphonNodeIndex = mat.SiphonNodeIndex;
                    BossExposedTicks = mat.ExposedTicks;
                }
                break;

            case BroodheartStage.BossDefeat:
                if (GetLiveBoss() == null && StageTick > 20)
                    FinishEncounter(won: true, manualRetreat: false);
                break;
        }

        int syncCadence = (SiphonNodeIndex >= 0 || BossExposedTicks > 0) ? 10 : 24;
        if (StageTick % syncCadence == 0)
            SyncState();
    }

    private void UpdateChamberInfection(Player nearest)
    {
        if (Infection <= 0) return;

        // Gentle natural decay when infection is moderate so players can stabilize the room
        if (StageTick % 90 == 0 && Infection < 75)
            AddInfection(-1);

        if (Infection < 40 || nearest == null) return;

        _infectionHazardTimer++;
        int interval = Infection >= 75 ? 190 : 300;
        if (_infectionHazardTimer < interval) return;
        _infectionHazardTimer = 0;

        // Cap live acid pools to 4 inside the chamber
        int poolType = ModContent.ProjectileType<BroodheartAcidPoolProj>();
        int pools = 0;
        foreach (Projectile pr in Main.ActiveProjectiles)
            if (pr.type == poolType) pools++;

        if (pools < 4)
        {
            Vector2 floorPt = FindChamberPoint(nearest.Bottom, new Vector2(Main.rand.NextFloat(-120f, 120f), 0f), 72, 24, preferFloor: true);
            int id = Projectile.NewProjectile(new EntitySource_WorldEvent("wh40k_broodheart"),
                floorPt - new Vector2(0f, 8f), Vector2.Zero, poolType, 18, 0f, Main.myPlayer);
            if ((uint)id < Main.maxProjectiles) TagProjectile(Main.projectile[id]);
        }

        if (Infection >= 75)
        {
            int debuff = ModContent.BuffType<BroodheartInfectionDebuff>();
            foreach (Player p in Main.ActivePlayers)
                if (NearArena(p)) p.AddBuff(debuff, 180);
        }
    }

    // =========================================================================
    // Enclosed-Space Safe Anchor Finder & Entity Spawning
    // =========================================================================

    internal static Vector2 FindChamberPoint(Vector2 origin, Vector2 preferredOffset, int w, int h, bool preferFloor)
    {
        Vector2 desired = origin + preferredOffset;
        if (preferFloor && Crusade.Ground(desired, out Vector2 grounded, w, h, 14, 24)
            && Collision.CanHitLine(origin - Vector2.UnitY * 24f, 4, 4, grounded - Vector2.UnitY * 24f, 4, 4))
            return grounded;

        // Compact spiral probe in enclosed space (no unbounded world scans!)
        ReadOnlySpan<int> dx = stackalloc int[] { 0, -48, 48, -96, 96, -144, 144 };
        ReadOnlySpan<int> dy = stackalloc int[] { 0, -40, 40, -88, 88, -136 };
        for (int yi = 0; yi < dy.Length; yi++)
        {
            for (int xi = 0; xi < dx.Length; xi++)
            {
                Vector2 probe = desired + new Vector2(dx[xi], dy[yi]);
                int tx = (int)(probe.X / 16f);
                int ty = (int)(probe.Y / 16f);
                if (!WorldGen.InWorld(tx, ty, 20)) continue;

                if (preferFloor && Crusade.Ground(probe, out Vector2 floor, w, h, 8, 16)
                    && Collision.CanHitLine(origin - Vector2.UnitY * 24f, 4, 4, floor - Vector2.UnitY * 24f, 4, 4))
                    return floor;

                Vector2 topLeft = probe - new Vector2(w * 0.5f, h * 0.5f);
                if (!Collision.SolidCollision(topLeft, w, h) && !Collision.LavaCollision(topLeft, w, h)
                    && Collision.CanHitLine(origin, 4, 4, probe, 4, 4))
                    return probe;
            }
        }
        return origin;
    }

    private void SpawnInitialHatcheries()
    {
        Vector2[] offsets = Escalated
            ? [new(-270f, -20f), new(-110f, -135f), new(110f, -135f), new(270f, -20f)]
            : [new(-250f, -24f), new(0f, -145f), new(250f, -24f)];

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 pt = FindChamberPoint(Center, offsets[i], 52, 60, preferFloor: i != 1 || Escalated);
            SpawnIncubatorEntity(pt, BroodheartIncubator.RoleHatchery, i, bossIndex: -1, initialIncubation: 10f + i * 14f);
        }
    }

    private int SpawnIncubatorEntity(Vector2 pos, int role, int slot, int bossIndex, float initialIncubation)
    {
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_broodheart"),
            (int)pos.X, (int)pos.Y, ModContent.NPCType<BroodheartIncubator>(),
            ai0: role, ai1: initialIncubation, ai2: slot, ai3: bossIndex + 1);
        if ((uint)id >= Main.maxNPCs) return -1;

        NPC n = Main.npc[id];
        n.Center = pos - new Vector2(0f, 24f);
        if (Escalated)
            n.life = n.lifeMax = (int)(n.lifeMax * 1.2f);
        TagNpc(n, allowOnKill: true);
        n.netUpdate = true;
        return id;
    }

    private void StartBossIntro()
    {
        // Clear lingering hatchery brood adds cleanly so the boss intro is crisp & readable
        ClearBroodAddsAndHazards();

        Stage = BroodheartStage.BossIntro;
        StageTick = 0;
        BossPhase = 0;
        SiphonNodeIndex = -1;
        BossExposedTicks = 0;

        Vector2 spawnPos = Center - new Vector2(0f, 108f);
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_broodheart"),
            (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<BroodheartMatriarch>());
        if ((uint)id >= Main.maxNPCs)
        {
            FinishEncounter(won: false, manualRetreat: false);
            return;
        }

        NPC boss = Main.npc[id];
        boss.Center = BossTerrain.Reachable(boss, spawnPos);
        TagNpc(boss, allowOnKill: true);
        boss.netUpdate = true;
        BossIndex = id;

        Words.Announce("Ascension.Broodheart.BossAwakens", BroodheartArt.SporeHot);
        SyncState();
    }

    internal void EnterBossFight(NPC boss)
    {
        if (Stage != BroodheartStage.BossIntro) return;
        Stage = BroodheartStage.BossFight;
        StageTick = 0;
        SpawnBossIncubator(boss);
        Words.Announce("Ascension.Broodheart.BossEngage", BroodheartArt.AcidHot);
        SyncState();
    }

    internal void OnBossPhaseChanged(NPC boss, int phase)
    {
        BossPhase = phase;
        Words.Announce(phase >= 2 ? "Ascension.Broodheart.Phase3" : "Ascension.Broodheart.Phase2", BroodheartArt.SporeHot);
        SyncState();
    }

    internal void BeginBossCollapse(Vector2 deathPos)
    {
        Stage = BroodheartStage.BossDefeat;
        StageTick = 0;
        SiphonNodeIndex = -1;
        BossExposedTicks = 0;
        ClearBroodAddsAndHazards();
        BroadcastEventFx(deathPos, FxCollapse);
        SyncState();
    }

    internal void OnBossDefeated(Vector2 deathPos)
    {
        if (!Active || Ending) return;
        FinishEncounter(won: true, manualRetreat: false, victoryPos: deathPos);
    }

    // =========================================================================
    // Incubator Hatching, Boss-Node Linkage & Cross-Lashes
    // =========================================================================

    internal void AddInfection(int delta)
    {
        Infection = Math.Clamp(Infection + delta, 0, 100);
    }

    internal void OnIncubatorPurged(NPC incNpc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active) return;
        AddInfection(-18);
        BroadcastEventFx(incNpc.Center, FxPurge);

        if (Stage == BroodheartStage.Hatchery && incNpc.ModNPC is BroodheartIncubator inc
            && inc.Role == BroodheartIncubator.RoleHatchery)
        {
            PurgedCount = Math.Min(TotalHatcheries, PurgedCount + 1);
            Words.Announce("Ascension.Broodheart.HatcheryPurged", BroodheartArt.AcidHot, PurgedCount, TotalHatcheries);
        }
        SyncState();
    }

    internal void HatchFromIncubator(NPC incNpc, bool emergencyBossSurge = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active) return;

        AddInfection(emergencyBossSurge ? 22 : 18);
        BroadcastEventFx(incNpc.Center, FxHatch);

        // Cap active brood adds strictly so enclosed spaces never flood or lag
        int cap = Escalated ? 9 : 7;
        int liveAdds = CountActiveAdds();
        int toSpawn = Math.Min(emergencyBossSurge ? 3 : 2, Math.Max(0, cap - liveAdds));

        for (int i = 0; i < toSpawn; i++)
        {
            int npcType;
            if ((emergencyBossSurge || Infection >= 75) && i == 0)
                npcType = ModContent.NPCType<TyranidWarrior>();
            else if (i % 2 == 1)
                npcType = ModContent.NPCType<Termagant>();
            else
                npcType = ModContent.NPCType<TyranidHormagaunt>();

            Vector2 spawn = FindChamberPoint(incNpc.Center, new Vector2((i - 0.5f) * 56f, 18f), 40, 56, preferFloor: true);
            int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_broodheart"), (int)spawn.X, (int)spawn.Y, npcType);
            if ((uint)id >= Main.maxNPCs) continue;

            NPC add = Main.npc[id];
            add.Bottom = spawn;
            add.velocity = new Vector2((i == 0 ? -2.8f : 2.8f), -4.2f);
            add.value = 0f; // Prevent infinite minion farming
            TagNpc(add, allowOnKill: false);
            add.TargetClosest(false);
            add.netUpdate = true;
        }

        // Leave a short-lived acid pool beneath the hatching sac
        int poolType = ModContent.ProjectileType<BroodheartAcidPoolProj>();
        Vector2 poolPos = FindChamberPoint(incNpc.Center, Vector2.Zero, 72, 24, preferFloor: true);
        int pid = Projectile.NewProjectile(new EntitySource_WorldEvent("wh40k_broodheart"),
            poolPos - new Vector2(0f, 8f), Vector2.Zero, poolType, 18, 0f, Main.myPlayer);
        if ((uint)pid < Main.maxProjectiles) TagProjectile(Main.projectile[pid]);

        if (!emergencyBossSurge)
            Words.Announce("Ascension.Broodheart.WaveHatched", Color.OrangeRed, Infection);

        SyncState();
    }

    internal bool SpawnBossIncubator(NPC boss)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || boss == null || !boss.active) return false;
        int slot = _nextNodeSlot++;
        int side = (slot & 1) == 0 ? -1 : 1;
        Vector2 offset = new(side * (230f + (slot % 2) * 36f), -64f + ((slot / 2) % 2) * 52f);
        Vector2 pt = FindChamberPoint(Center, offset, 52, 60, preferFloor: false);
        int id = SpawnIncubatorEntity(pt, BroodheartIncubator.RoleBossNode, slot, boss.whoAmI, initialIncubation: 12f);
        return id >= 0;
    }

    internal int CountBossNodes(int bossWhoAmI)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is BroodheartIncubator inc && IsOurs(n) && inc.Role >= BroodheartIncubator.RoleBossNode && inc.BossIndex == bossWhoAmI)
                count++;
        return count;
    }

    internal int PulseBossIncubators(int bossWhoAmI, int damage)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not BroodheartIncubator inc || !IsOurs(n)) continue;
            if (inc.Role < BroodheartIncubator.RoleBossNode || inc.BossIndex != bossWhoAmI) continue;
            inc.ChannelBossPulse(damage);
            count++;
        }
        return count;
    }

    internal void FireIncubatorCrossLashes(NPC boss, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not BroodheartIncubator inc || !IsOurs(n)) continue;
            if (inc.Role < BroodheartIncubator.RoleBossNode || inc.BossIndex != boss.whoAmI) continue;
            Player target = NearestPlayer(n.Center);
            if (target == null) continue;
            Vector2 dir = (target.Center - n.Center).SafeNormalize(Vector2.UnitX);
            int id = Projectile.NewProjectile(n.GetSource_FromAI(), n.Center, dir * 8.4f,
                ModContent.ProjectileType<BroodheartLashProj>(), damage, 1f, Main.myPlayer, 1f);
            if ((uint)id < Main.maxProjectiles) TagProjectile(Main.projectile[id]);
        }
    }

    internal int EnsureSiphonNode(NPC boss)
    {
        // Reuse an existing boss incubator if present; otherwise spawn one cleanly
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is BroodheartIncubator inc && IsOurs(n)
                && inc.Role >= BroodheartIncubator.RoleBossNode && inc.BossIndex == boss.whoAmI)
            {
                inc.Role = BroodheartIncubator.RoleBossSiphon;
                n.netUpdate = true;
                return n.whoAmI;
            }
        }
        if (SpawnBossIncubator(boss))
        {
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.ModNPC is BroodheartIncubator inc && IsOurs(n)
                    && inc.Role == BroodheartIncubator.RoleBossNode && inc.BossIndex == boss.whoAmI)
                {
                    inc.Role = BroodheartIncubator.RoleBossSiphon;
                    n.netUpdate = true;
                    return n.whoAmI;
                }
            }
        }
        return -1;
    }

    // =========================================================================
    // Victory Payout, Repeat Clear Improvement & Zero-Remnant Cleanup
    // =========================================================================

    private void FinishEncounter(bool won, bool manualRetreat, Vector2? victoryPos = null)
    {
        if (!Active || Ending) return;

        Vector2 payoutPos = victoryPos ?? Center;
        ClearAllEncounterEntities();

        if (won)
        {
            bool cleanWin = Main.netMode != NetmodeID.SinglePlayer || Conquest.Clean(Main.LocalPlayer);
            if (!cleanWin)
            {
                Words.Announce("Ascension.Broodheart.NotClean", Color.LightGray);
            }
            else
            {
                bool firstClear = !Conquest.Won(VictoryBit);
                Conquest.Win(VictoryBit, payoutPos);
                TotalClears = Math.Min(999, TotalClears + 1);
                Conquest.SyncWorld();

                int glandType = ModContent.ItemType<BroodheartGland>();
                int masteryBonus = MasteryTier;
                int chitinStack = 8 + masteryBonus * 3 + (Escalated ? 6 : 0);
                int synapseStack = 2 + masteryBonus + (Escalated ? 2 : 0);
                int fangStack = 2 + (Escalated ? 2 : 0);

                foreach (Player p in Main.ActivePlayers)
                {
                    if (!Conquest.Clean(p) || p.DistanceSQ(Center) > (ArenaRadius + 400f) * (ArenaRadius + 400f)) continue;
                    // Guarantee the new functional drop for every participating defender on clear
                    if (firstClear || !HasItem(p, glandType))
                        Conquest.Give(p, glandType, 1);
                    Conquest.Give(p, ModContent.ItemType<HiveSynapse>(), synapseStack);
                    Conquest.Give(p, ModContent.ItemType<TyrantFang>(), fangStack);
                    Conquest.Give(p, ModContent.ItemType<TyranidChitin>(), chitinStack);
                    if (Escalated)
                        Conquest.Give(p, ModContent.ItemType<CeramiteBar>(), 4 + masteryBonus);
                }

                Words.Announce(firstClear ? "Ascension.Broodheart.VictoryFirst" : "Ascension.Broodheart.VictoryRepeat",
                    Color.Gold, TotalClears, MasteryTier);
            }
        }
        else
        {
            Words.Announce(manualRetreat ? "Ascension.Broodheart.Retreated" : "Ascension.Broodheart.Withdrawn",
                Color.LightGray);
        }

        BossIndex = -1;
        SiphonNodeIndex = -1;
        BossExposedTicks = 0;
        AwayTicks = 0;
        Infection = 0;
        Stage = won ? BroodheartStage.Won : BroodheartStage.Lost;
        StageTick = 0;
        SyncState();
    }

    private static bool HasItem(Player p, int itemType)
    {
        for (int i = 0; i < p.inventory.Length; i++)
            if (p.inventory[i].type == itemType && p.inventory[i].stack > 0) return true;
        for (int i = 3; i < 10; i++)
            if (p.armor[i].type == itemType) return true;
        return false;
    }

    internal bool IsOurs(NPC n) => WaveMark != 0 && n.active && n.GetGlobalNPC<BattleOrigin>().Wave == WaveMark;

    private void TagNpc(NPC n, bool allowOnKill)
    {
        var origin = n.GetGlobalNPC<BattleOrigin>();
        origin.Wave = WaveMark;
        // BattleOrigin.PreKill returns false when Master != 0 on non-boss NPCs (preventing infinite add farming).
        // Keep Master = 0 on Incubators and the Matriarch so their OnKill() hooks always run cleanly.
        origin.Master = allowOnKill ? (byte)0 : (byte)1;
    }

    internal void TagProjectile(Projectile p)
    {
        if (p.TryGetGlobalProjectile<ShotOrigin>(out var origin))
            origin.Wave = WaveMark;
    }

    private static void CancelProjectileCleanly(Projectile p)
    {
        if (p.TryGetGlobalProjectile<ShotOrigin>(out var origin))
            origin.Canceled = true;
        p.localAI[1] = 1f;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
        p.Kill();
    }

    private void ClearBroodAddsAndHazards()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurs(n) && n.ModNPC is not BroodheartMatriarch)
                BattleOrigin.Remove(n);
        ClearHostileProjectiles();
    }

    private void ClearAllEncounterEntities()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (WaveMark != 0)
            BattleOrigin.Clear(wave: WaveMark);

        // Belt-and-suspenders sweep for any Broodheart boss/incubator/hostile projectile
        int incType = ModContent.NPCType<BroodheartIncubator>();
        int bossType = ModContent.NPCType<BroodheartMatriarch>();
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == incType || n.type == bossType)
                BattleOrigin.Remove(n);

        ClearHostileProjectiles();
    }

    private void ClearHostileProjectiles()
    {
        if (WaveMark != 0)
            BattleOrigin.ClearFire(WaveMark, 0);
        int sporeType = ModContent.ProjectileType<BroodheartSporeProj>();
        int lashType = ModContent.ProjectileType<BroodheartLashProj>();
        int poolType = ModContent.ProjectileType<BroodheartAcidPoolProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.type == sporeType || p.type == lashType || p.type == poolType)
                CancelProjectileCleanly(p);
    }

    private int CountActiveHatcheries()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is BroodheartIncubator inc && IsOurs(n) && inc.Role == BroodheartIncubator.RoleHatchery)
                count++;
        return count;
    }

    private int CountActiveAdds()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurs(n) && n.ModNPC is not BroodheartIncubator and not BroodheartMatriarch)
                count++;
        return count;
    }

    internal NPC GetLiveBoss()
    {
        if ((uint)BossIndex >= Main.maxNPCs) return null;
        NPC n = Main.npc[BossIndex];
        return n.active && n.ModNPC is BroodheartMatriarch ? n : null;
    }

    internal Player NearestPlayer(Vector2 pos)
    {
        Player best = null;
        float bestSq = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!NearArena(p)) continue;
            float dSq = p.DistanceSQ(pos);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = p;
            }
        }
        return best;
    }

    internal int CountNearbyPlayers()
    {
        int count = 0;
        foreach (Player p in Main.ActivePlayers)
            if (NearArena(p)) count++;
        return count;
    }

    // =========================================================================
    // Server -> Client Sync (Expedition Packet Channel 5 + ModSystem NetSend/Receive)
    // =========================================================================

    internal void SyncState()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(OpSnapshot);
        WriteSnapshot(packet);
        packet.Send();
    }

    private void BroadcastCauterizeFx(Vector2 from, Vector2 to, int actorWhoAmI, int cdTicks, bool backlash)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayCauterizeFx(from, to, actorWhoAmI, cdTicks, backlash);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(OpCauterizeFx);
        packet.Write(WaveMark);
        packet.Write(from.X);
        packet.Write(from.Y);
        packet.Write(to.X);
        packet.Write(to.Y);
        packet.Write((byte)actorWhoAmI);
        packet.Write((short)cdTicks);
        packet.Write(backlash);
        packet.Send();
    }

    internal void BroadcastEventFx(Vector2 pos, byte kind)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayEventFx(pos, kind);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(OpEventFx);
        packet.Write(WaveMark);
        packet.Write(pos.X);
        packet.Write(pos.Y);
        packet.Write(kind);
        packet.Send();
    }

    private void WriteSnapshot(BinaryWriter w)
    {
        w.Write(WaveMark);
        w.Write((byte)Stage);
        w.Write((ushort)Math.Clamp(TotalClears, 0, ushort.MaxValue));
        if (!Active) return;
        w.Write(StageTick);
        w.Write(Escalated);
        w.Write(Center.X);
        w.Write(Center.Y);
        w.Write((byte)Infection);
        w.Write((byte)PurgedCount);
        w.Write((byte)TotalHatcheries);
        w.Write((short)BossIndex);
        w.Write((byte)BossPhase);
        w.Write((short)SiphonNodeIndex);
        w.Write((short)BossExposedTicks);
        w.Write((ushort)AwayTicks);
    }

    private void ReadSnapshot(BinaryReader r)
    {
        ushort mark = r.ReadUInt16();
        BroodheartStage stage = (BroodheartStage)r.ReadByte();
        int clears = r.ReadUInt16();

        if (stage == BroodheartStage.Idle)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ResetEncounter();
                WaveMark = mark;
                TotalClears = clears;
            }
            return;
        }

        int tick = r.ReadInt32();
        bool esc = r.ReadBoolean();
        Vector2 center = new(r.ReadSingle(), r.ReadSingle());
        int inf = r.ReadByte();
        int purged = r.ReadByte();
        int totalH = r.ReadByte();
        int bossIdx = r.ReadInt16();
        int bossPhase = r.ReadByte();
        int siphonIdx = r.ReadInt16();
        int exposed = r.ReadInt16();
        int away = r.ReadUInt16();

        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        WaveMark = mark;
        Stage = stage;
        TotalClears = clears;
        StageTick = tick;
        Escalated = esc;
        Center = center;
        Infection = inf;
        PurgedCount = purged;
        TotalHatcheries = totalH;
        BossIndex = bossIdx;
        BossPhase = bossPhase;
        SiphonNodeIndex = siphonIdx;
        BossExposedTicks = exposed;
        AwayTicks = away;
    }

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        byte op = r.ReadByte();
        switch (op)
        {
            case OpSnapshot:
                ReadSnapshot(r);
                break;

            case OpCauterizeFx:
                ushort mark = r.ReadUInt16();
                Vector2 from = new(r.ReadSingle(), r.ReadSingle());
                Vector2 to = new(r.ReadSingle(), r.ReadSingle());
                int actor = r.ReadByte();
                int cd = r.ReadInt16();
                bool backlash = r.ReadBoolean();
                if (mark == WaveMark)
                    PlayCauterizeFx(from, to, actor, cd, backlash);
                break;

            case OpEventFx:
                ushort emark = r.ReadUInt16();
                Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
                byte kind = r.ReadByte();
                if (emark == WaveMark)
                    PlayEventFx(pos, kind);
                break;
        }
    }

    public override void NetSend(BinaryWriter writer) => WriteSnapshot(writer);
    public override void NetReceive(BinaryReader reader) => ReadSnapshot(reader);

    // Client-side synchronized feedback
    private void PlayCauterizeFx(Vector2 from, Vector2 to, int actorWhoAmI, int cdTicks, bool backlash)
    {
        if (actorWhoAmI == Main.myPlayer)
            LocalCauterizeCd = cdTicks;

        if (Main.dedServ) return;
        LastCauterizeFrom = from;
        LastCauterizeTo = to;
        LastCauterizeTimer = 22;

        BattleEffects.Play("Melta", to, 0.70f, 0.12f, 3);
        BattleEffects.Kick(to, backlash ? 6.5f : 3.4f, 1100f);
        BattleEffects.Burst(to, BroodheartArt.CauterizeGold, 16, 6.2f);
        EngineEffects.SpawnShockwave(to, 12f, backlash ? 140f : 90f, BroodheartArt.CauterizeGold, BroodheartArt.CauterizeCore, 20, false);
        if (backlash)
        {
            BattleEffects.Play("Shield", to, 0.85f, 0.24f, 2);
            BattleEffects.Burst(to, BroodheartArt.AcidHot, 24, 8.5f);
        }
    }

    private static void PlayEventFx(Vector2 pos, byte kind)
    {
        if (Main.dedServ) return;
        switch (kind)
        {
            case FxHatch:
                BattleEffects.Play("Chitin", pos, 0.72f, -0.22f, 3);
                BattleEffects.Kick(pos, 3.8f, 1100f);
                BattleEffects.Burst(pos, BroodheartArt.SporeHot, 16, 5.5f);
                break;
            case FxPurge:
                BattleEffects.Play("Burst", pos, 0.68f, -0.14f, 3);
                BattleEffects.Burst(pos, BroodheartArt.AcidHot, 18, 6.5f);
                break;
            case FxBacklash:
                BattleEffects.Play("Shield", pos, 0.88f, 0.22f, 2);
                BattleEffects.Kick(pos, 7.2f, 1400f);
                BattleEffects.Burst(pos, BroodheartArt.AcidHot, 28, 9.2f);
                EngineEffects.SpawnShockwave(pos, 18f, 180f, BroodheartArt.CauterizeGold, BroodheartArt.AcidHot, 24, false);
                break;
            case FxCollapse:
                BattleEffects.Play("Overload", pos, 0.82f, -0.24f, 2);
                BattleEffects.Kick(pos, 6.0f, 1450f);
                break;
        }
    }
}
