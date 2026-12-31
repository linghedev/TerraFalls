using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Bosses;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Chapters;

// The chapter is a temporary encounter, like a boss summon. Only victories are
// persistent. None of the set pieces is a real tile, chest, wall or town NPC.
public sealed partial class ChapterWorld : ModSystem
{
    public static ChapterWorld World => ModContent.GetInstance<ChapterWorld>();
    public ChapterScene Scene { get; private set; }
    public byte Victories { get; private set; }
    public bool Active => Scene.Story != Chapter.None;
    internal bool Ending => Scene.Phase is Act.Won or Act.Lost;
    internal const int Radius = 1540;
    internal const int Withdrawal = 420;
    internal const int SiegeLimit = 3 * 60 * 60;
    internal const int DuelLimit = 8 * 60 * 60;
    internal const int EndTime = 240;
    internal ushort Mark { get; private set; }
    internal int Away { get; private set; }
    public int GazeTarget => Scene.GazeTick is > 0 and < 121 ? _gazer : -1;
    private uint _fallen;
    private int _host, _gazer, _nextSpawn, _shot, _gunTurn, _waves;
    private bool _slain;
    private readonly HashSet<string> _issued = new(StringComparer.Ordinal);
    private readonly bool[] _loanSlots = new bool[Main.maxPlayers];

    // Authoritative across disconnects by character name. Receivers only need
    // the active slot mask to decide which teammates can still call a Knight.
    public bool HasUsedLoan(Player p) => Scene.Story == Chapter.Brood && p is { active: true }
        && (Main.netMode == NetmodeID.MultiplayerClient
            ? (uint)p.whoAmI < Main.maxPlayers && _loanSlots[p.whoAmI]
            : _issued.Contains(p.name));
    private readonly Dictionary<int, WalkerPilot> _pilots = new();
    private bool Vigil => Scene.Story == Chapter.Vigil;
    private int Flag => Vigil ? 1 : 2;
    internal bool Cleared => (Victories & Flag) != 0;
    internal static readonly Color Violet = new(194, 168, 255);
    internal static readonly Color Amber = new(255, 184, 104);
    internal Color Accent => Vigil ? Violet : Amber;

    private void ResetEncounter()
    {
        Deluge = false; reinforcements = 0;
        Scene = default;
        _host = _gazer = -1;
        BrokenAt = default;
        Away = _nextSpawn = _gunTurn = _waves = _shot = 0;
        _slain = false;
        _fallen = 0;
        _issued.Clear();
        Array.Clear(_loanSlots);
        _pilots.Clear();
    }

    public override void ClearWorld()
    {
        ResetEncounter();
        Victories = 0;
        Mark = 0;
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        if (Victories != 0) tag["chapterWins"] = (int)Victories;
    }

    public override void LoadWorldData(TagCompound tag) => Victories = (byte)(tag.GetInt("chapterWins") & 3);

    private static bool Living(Player p) => p is { active: true, dead: false, ghost: false };
    internal bool Nearby(Player p) => Active && Living(p) && p.DistanceSQ(Scene.Center) < Radius * Radius;

    private Player Nearest(Vector2 pos, out int count)
    {
        Player closest = null;
        count = 0;
        float best = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            count++;
            float dist = p.DistanceSQ(pos);
            if (dist >= best) continue;
            best = dist;
            closest = p;
        }
        return closest;
    }

    internal bool Ours(NPC n) => Active && n.active && n.GetGlobalNPC<BattleOrigin>().Wave == Mark;
    internal NPC Commander => (uint)Scene.BossIndex < Main.maxNPCs
        && Main.npc[Scene.BossIndex] is { active: true, boss: true } n && Ours(n) ? n : null;

    // Seek the nearest safe surface. A hillside can shift an emplacement;
    // no tile edits or teleports are needed to create a perfectly flat stage.
    private static bool FindPost(Vector2 center, int side, out Vector2 ground)
    {
        foreach (int offset in new[] { 288, 256, 320, 224, 352, 192, 384, 416, 160 })
            if (Crusade.Ground(center + new Vector2(side * offset, 0), out ground, 38, 88, 9, 9)
                && Collision.CanHitLine(center - Vector2.UnitY * 44, 2, 2, ground - Vector2.UnitY * 44, 2, 2))
                return true;
        ground = default;
        return false;
    }

    internal void Start(Player player, Chapter story, bool preview)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Living(player)
            || story is not (Chapter.Vigil or Chapter.Brood)) return;
        bool practice = preview && Main.netMode == NetmodeID.SinglePlayer;
        if (Active)
        {
            if (Scene.Story == story && Nearby(player) && Scene.Practice == practice)
            {
                if (Scene.Phase == Act.Omen && player.whoAmI == _host && (Cleared || practice))
                {
                    Enter(Act.Siege);
                    return;
                }
                if (!Vigil && Scene.Phase is Act.Descent or Act.Duel)
                {
                    BorrowWalker(player);
                    return;
                }
            }
            Words.Tell(player, "Campaign.Busy", Color.Orange);
            return;
        }
        var war = Crusade.World;
        string reason = war.Blocked(player, practice);
        if (reason != null || ProvingGround.Range.Trial != 0)
        {
            Words.Tell(player, "Campaign." + (reason ?? "Busy"), Color.Orange, (war.Cooldown + 59) / 60);
            return;
        }
        if (!practice && (player.GetModPlayer<DoctrinePlayer>().DebugUnlockAll ||
            player.GetModPlayer<DebugProtection>().Active || Oaths.OathValidator.IsDebugFlightActive(player) ||
            !Main.dedServ && Main.netMode == NetmodeID.SinglePlayer && ModContent.GetInstance<UI.DebugPanelSystem>()?.TimeLocked == true))
        {
            Words.Tell(player, "Chapters.EndTrial", Color.Orange);
            return;
        }
        if (!player.ZoneOverworldHeight || !Crusade.Ground(player.Bottom, out var center, 26, 48)
            || !WorldGen.InWorld((int)center.X / 16, (int)center.Y / 16, 56)
            || !FindPost(center, -1, out var left) || !FindPost(center, 1, out var right))
        {
            Words.Tell(player, "Chapters.Site", Color.Orange);
            return;
        }
        ResetEncounter();
        Mark = (ushort)(0x8000 | ((Mark + 1) & 0x7fff));
        _host = player.whoAmI;
        Scene = new ChapterScene(story, Act.Omen, 0, 0, center, left, right, 100, 100, 0, 0, -1, 0,
            player.Center, 0, 0, center, 0, 0, practice);
        Nearest(center, out int party);
        Scene = Scene with { Quota = (Vigil ? 10 : 15) + 3 * Math.Clamp(party - 1, 0, 3) };
        if (practice) Words.Tell(player, "Chapters.Practice", Color.Gold);
        if (Cleared || practice) Words.Tell(player, "Chapters.Skip", Color.Silver);
        Sync();
    }

    // Enabling a test aid mid-fight converts this encounter once. Turning it
    // back off cannot turn its kills, boss or payout into a real clear again.
    internal void MakePractice(Player p)
    {
        Ascension.Conquest.Practice(p);
        if (!Active || Ending || Scene.Practice || Main.netMode != NetmodeID.SinglePlayer) return;
        Scene = Scene with { Practice = true };
        foreach (NPC n in Main.ActiveNPCs)
            if (Ours(n)) n.GetGlobalNPC<BattleOrigin>().Test = true;
        Words.Tell(p, "Chapters.Practice", Color.Gold);
    }

    internal void RefundLoan(Player p)
    {
        if (!_pilots.TryGetValue(p.whoAmI, out var loan) ||
            !ReferenceEquals(loan, p.GetModPlayer<WalkerPilot>())) return;
        _issued.Remove(p.name);
        _pilots.Remove(p.whoAmI);
        Sync();
    }

    private void BorrowWalker(Player p)
    {
        if (HasUsedLoan(p))
        {
            Words.Tell(p, "Chapters.Spent", Color.Orange);
            return;
        }
        var pilot = p.GetModPlayer<WalkerPilot>();
        if (pilot.Model != Order.None) return;
        pilot.Deploy(Order.Knight, Scene.Practice, loan: true);
        if (pilot.Model != Order.Knight) return;
        _issued.Add(p.name);
        _pilots[p.whoAmI] = pilot;
        Sync();
    }

    public override void PreSaveAndQuit() => RecallWalkers();

    private void RecallWalkers(bool onlyAbsent = false)
    {
        foreach (var (id, pilot) in _pilots)
        {
            if (Main.player[id] is not { active: true } p || !ReferenceEquals(p.GetModPlayer<WalkerPilot>(), pilot)) continue;
            if (pilot.OnLoan && pilot.Model == Order.Knight && (!onlyAbsent || !Nearby(p)))
                pilot.Leave();
        }
        if (!onlyAbsent) _pilots.Clear();
    }

    private void Enter(Act phase)
    {
        Scene = Scene with { Phase = phase, Tick = 0, GazeTick = 0, Breach = 0, EruptionTick = 0 };
        if (phase == Act.Siege)
        {
            Words.Announce(Vigil ? "Chapters.Fall" : "Chapters.Line", Accent);
            _nextSpawn = 18;
        }
        if (phase == Act.Descent)
        {
            BattleOrigin.Clear(wave: Mark);
            Scene = Scene with { Threat = Math.Min(44, Scene.Threat) };
        }
        Sync();
    }

    // Called only on actual deaths. A despawned attacker may be replaced but
    // it never counts as a kill or earns an extra slot for its children.
    internal void Death(NPC n, BattleOrigin origin)
    {
        if (!Active || Main.netMode == NetmodeID.MultiplayerClient || origin.Wave != Mark) return;
        if (Scene.Phase == Act.Duel && n.whoAmI == Scene.BossIndex && n.boss) _slain = true;
        if (Scene.Phase != Act.Siege || origin.Slot <= 0 || origin.Slot > Scene.Quota) return;
        _fallen |= 1u << (origin.Slot - 1);
        Scene = Scene with { Kills = System.Numerics.BitOperations.PopCount(_fallen) };
    }

    private void Finish(bool won)
    {
        if (!Active || Ending) return;
        // The boss may already have released its slot. Only the wave mark is
        // stable at this point, so never sweep by NPC index during teardown.
        BattleOrigin.Clear(wave: Mark);
        RecallWalkers();
        if (won && !Scene.Practice)
        {
            Victories |= (byte)Flag;
            int trophy = Vigil ? ModContent.ItemType<VigilPrism>() : ModContent.ItemType<BroodMortar>();
            Item.NewItem(new EntitySource_WorldEvent("wh40k_chapter"), (int)Scene.Center.X - 8,
                (int)Scene.Center.Y - 44, 16, 16, trophy);
            Words.Announce(Vigil ? "Chapters.Mended" : "Chapters.Relief", Color.Gold);
        }
        else Words.Announce(won ? "Chapters.DrillWin" : "Chapters.Retreat", Color.LightGray);
        Away = 0;
        Scene = Scene with { BossIndex = -1, Threat = 0 };
        Enter(won ? Act.Won : Act.Lost);
    }

    internal void CancelPractice()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !Active || !Scene.Practice) return;
        if (!Ending) Finish(false);
        ResetEncounter();
    }

    private void Summon(Player p)
    {
        int type = Vigil ? ModContent.NPCType<LordOfChange>() : ModContent.NPCType<HiveTyrant>();
        Vector2 pos = Scene.Center + (Vigil ? new Vector2(-216, -230) : new Vector2(0, -78));
        int index = NPC.NewNPC(new EntitySource_WorldEvent(Scene.Practice ? "wh40k_spawn" : "wh40k_chapter"),
            (int)pos.X, (int)pos.Y, type, Target: p.whoAmI);
        if ((uint)index >= Main.maxNPCs) { Finish(false); return; }
        NPC n = Main.npc[index];
        var tag = n.GetGlobalNPC<BattleOrigin>();
        tag.Wave = Mark;
        tag.Test = Scene.Practice;
        n.life = n.lifeMax = (int)(n.lifeMax * (Vigil ? 1.42f : 1.82f));
        n.netUpdate = true;
        Scene = Scene with { BossIndex = index };
        Enter(Act.Duel);
    }

    internal static ChapterScene Advance(ChapterScene s)
    {
        int age = s.Age + 1;
        return s with
        {
            Tick = s.Tick + 1, Age = age, Breach = Math.Max(s.Breach - 1, 0),
            GazeTick = s.GazeTick is > 0 and < 145 ? s.GazeTick + 1 : 0,
            EruptionTick = s.EruptionTick is > 0 and < 100 ? s.EruptionTick + 1 : 0,
            Fade = s.Phase is Act.Won or Act.Lost ? Math.Clamp((EndTime - s.Tick) / 85f, 0, 1) : Math.Min(1, age / 50f)
        };
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Away == 0 || Ending) Scene = Advance(Scene);
            return;
        }
        if (Ending)
        {
            Scene = Advance(Scene);
            if (Scene.Tick >= EndTime) { ResetEncounter(); Sync(); }
            return;
        }
        if (_pilots.Count > 0) RecallWalkers(onlyAbsent: true);
        if (_slain) { Finish(true); return; }
        Player p = Nearest(Scene.Center, out _);
        if (p == null)
        {
            if (++Away >= Withdrawal) { Finish(false); return; }
            if (Away % 20 == 1) Sync();
            return;
        }
        // A missing party must not cross a strike frame. Resume the exact
        // phase clock only when an eligible character is back in the arena.
        bool returned = Away != 0;
        Away = 0;
        Scene = Advance(Scene);
        if (returned) Sync();
        if (Scene.Phase is Act.Omen or Act.Siege) Spill();
        switch (Scene.Phase)
        {
            case Act.Omen:
                if (Vigil)
                {
                    Vector2 focus = Scene.Tick < 355 ? p.Center : Scene.Left - Vector2.UnitY * 190;
                    Scene = Scene with { Focus = Vector2.Lerp(Scene.Focus, focus, .10f) };
                }
                else Scene = Scene with { Threat = Math.Clamp((Scene.Tick - 200) / 9, 0, 44) };
                if (Scene.Tick >= (Vigil ? 840 : 600)) Enter(Act.Siege);
                break;
            case Act.Siege:
                Siege(p);
                break;
            case Act.Descent:
                if (Scene.Tick >= 360) Summon(p);
                break;
            case Act.Duel:
                if (Commander is not { } boss || Scene.Tick >= DuelLimit) { Finish(false); break; }
                if (Vigil) Watch(p, boss);
                else BroodDuel();
                break;
        }
        if (Scene.Tick % (Scene.GazeTick is > 0 and < 74 ? 3 : 24) == 0) Sync();
    }
}
