using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Relics;

namespace Warhammer40kMod.Common.Systems;

public enum AssaultPhase : byte { Idle, Rally, Fighting, Break, Won, Lost }

public sealed partial class Crusade : ModSystem
{
    public static Crusade World => ModContent.GetInstance<Crusade>();
    public Front Theatre { get; private set; }
    public AssaultPhase Stage { get; private set; }
    public int Wave { get; private set; }
    public int Integrity { get; private set; }
    public int Timer { get; private set; }
    public int Cooldown { get; private set; }
    public Vector2 Beacon { get; private set; }
    public byte Defended { get; private set; }
    public byte Defeated { get; private set; }
    public bool DuskArmed { get; private set; }
    public bool Active => Theatre != Front.None && Stage is AssaultPhase.Rally or AssaultPhase.Fighting or AssaultPhase.Break;
    public bool Ending => Stage is AssaultPhase.Won or AssaultPhase.Lost;
    public bool Restoring { get; private set; }
    public bool Sandbox { get; private set; }
    public ushort Serial { get; private set; }
    public int Remaining => Math.Max(0, _total - System.Numerics.BitOperations.PopCount((uint)_fallen));
    public int Quota => _total;
    public bool HasWon(Front front) => front != Front.None && (Defended & (1 << ((int)front-1))) != 0;
    public bool HasWon(Order boss) => boss >= Order.Blood && boss <= Order.Overlord && (Defeated & (1 << ((int)boss-(int)Order.Blood))) != 0;
    public bool Complete => Defended == 7 && Defeated == 63;
    private int _total, _fallen, _outside, _deployed, _nextSpawn, _party, _saveTimer;
    private bool _day;
    private Vector2 _duskSite;
    internal Vector2 DuskSite => _duskSite;
    private int _bossDelay;
    internal static readonly string[] Champions = ["Bloodthirster", "GreatUncleanOne", "LordOfChange",
        "KeeperOfSecrets", "HiveTyrant", "NecronOverlord"];
    internal static Color Hue(Front f) => f switch
    {
        Front.Hive => new Color(255, 155, 87),
        Front.Dynasty => new Color(138, 255, 97),
        _ => new Color(208, 151, 255)
    };

    // Active server session only. An abrupt disconnect may skip character
    // saving. Discard these entries on a world switch or after one minute.
    private readonly Dictionary<string,(ulong radio,ulong refit)> _parked = new();

    internal void RememberPilot(string name,int radio,int refit)
    {
        if (string.IsNullOrEmpty(name) || radio+refit==0) return;
        ulong now = Main.GameUpdateCount;
        _parked[name] = (now+(ulong)radio, now+(ulong)refit);
    }

    internal bool RecallPilot(string name,ref int radio,ref int refit)
    {
        if (!_parked.Remove(name,out var wait)) return false;
        ulong now = Main.GameUpdateCount;
        if (wait.radio>now) radio = Math.Max(radio,(int)(wait.radio-now));
        if (wait.refit>now) refit = Math.Max(refit,(int)(wait.refit-now));
        return true;
    }

    private void ExpireReservations()
    {
        if (_parked.Count==0 || Main.GameUpdateCount%120!=0) return;
        foreach (var (name,wait) in _parked)
            if (Math.Max(wait.radio,wait.refit)<=Main.GameUpdateCount) _parked.Remove(name);
    }

    public override void ClearWorld()
    {
        _parked.Clear();
        Theatre = Front.None;
        Stage = AssaultPhase.Idle;
        Wave = Integrity = Timer = Cooldown = 0;
        Defeated = Defended = 0;
        Serial = 0;
        _total = _fallen = _outside = _deployed = _nextSpawn = _party = _saveTimer = _bossDelay = 0;
        _duskSite = Beacon = Vector2.Zero;
        Restoring = DuskArmed = Sandbox = false;
        _day = Main.dayTime;
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        tag["defended"] = (int)Defended;
        tag["defeated"] = (int)Defeated;
        tag["cooldown"] = Cooldown;
        if (DuskArmed) tag["dusk"] = _duskSite;
        if (!Active || Sandbox) return;
        tag["assault"] = new TagCompound {
            ["front"] = (int)Theatre, ["wave"] = Wave, ["beacon"] = Beacon, ["health"] = Integrity,
            ["fallen"] = _fallen, ["total"] = _total, ["party"] = _party,
            ["time"] = Restoring || Stage == AssaultPhase.Rally ? _saveTimer : Stage == AssaultPhase.Fighting ? Timer : 0
        };
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Defended = (byte)(tag.GetInt("defended") & 7);
        Defeated = (byte)(tag.GetInt("defeated") & 63);
        Cooldown = Math.Clamp(tag.GetInt("cooldown"),0,3600);
        _day = Main.dayTime;
        if (tag.ContainsKey("dusk"))
        {
            _duskSite = tag.Get<Vector2>("dusk");
            DuskArmed = Valid(_duskSite);
        }
        if (!tag.ContainsKey("assault")) return;
        var data = tag.GetCompound("assault");
        var position = data.Get<Vector2>("beacon");
        int front = data.GetInt("front");
        if (front < 1 || front > 3 || !Valid(position)) return;
        Theatre = (Front)front;
        Stage = AssaultPhase.Rally;
        Serial = 1;
        Wave = Math.Clamp(data.GetInt("wave"),1,3);
        Beacon = position;
        _party = Math.Clamp(data.GetInt("party"),1,4);
        _total = Math.Clamp(data.GetInt("total"),1,24);
        _fallen = data.GetInt("fallen") & ((1 << _total)-1);
        Integrity = Math.Clamp(data.GetInt("health"),1,100);
        _saveTimer = Math.Clamp(data.GetInt("time"),0,WaveTicks-1);
        Timer = 240;
        Restoring = true;
        // Persisting the kill mask prevents repeated payouts or replaying a cleared wave.
    }

    private static bool Valid(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y)
        && WorldGen.InWorld((int)(point.X/16),(int)(point.Y/16),20);

    public override void NetSend(BinaryWriter w)
    {
        w.Write((byte)Theatre); w.Write((byte)Stage); w.Write((byte)Wave); w.Write((byte)Integrity);
        w.Write(Timer); w.Write(Cooldown); w.Write(Beacon.X); w.Write(Beacon.Y);
        w.Write(Defended); w.Write(Defeated); w.Write(DuskArmed); w.Write(Restoring); w.Write(Serial);
        w.Write(_total); w.Write(_fallen); w.Write(_duskSite.X); w.Write(_duskSite.Y);
    }

    public override void NetReceive(BinaryReader r)
    {
        var previous = Stage;
        Theatre = (Front)r.ReadByte(); Stage = (AssaultPhase)r.ReadByte(); Wave = r.ReadByte(); Integrity = r.ReadByte();
        Timer = r.ReadInt32(); Cooldown = r.ReadInt32(); Beacon = new Vector2(r.ReadSingle(),r.ReadSingle());
        Defended = r.ReadByte(); Defeated = r.ReadByte(); DuskArmed = r.ReadBoolean(); Restoring = r.ReadBoolean();
        Serial = r.ReadUInt16(); _total = r.ReadInt32(); _fallen = r.ReadInt32();
        _duskSite = new Vector2(r.ReadSingle(), r.ReadSingle());
        if (!Main.gameMenu && Stage != previous) Cue();
    }

    internal void Sync()
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = FieldOrders.Packet(PacketKind.State);
        NetSend(packet);
        packet.Send();
    }

    private void Cue()
    {
        if (Main.dedServ || Main.gameMenu) return;
        string cue = Stage switch
        {
            AssaultPhase.Rally => "Rift", AssaultPhase.Fighting => "Wave",
            AssaultPhase.Won => "Victory", AssaultPhase.Lost => "Defeat", _ => null
        };
        if (cue != null) BattleEffects.Play(cue, Beacon, .82f);
        if (Stage is AssaultPhase.Rally or AssaultPhase.Won or AssaultPhase.Lost)
            BattleEffects.Kick(Beacon, 6, 1600);
    }

    private static bool OtherInvasion => Main.invasionType > 0 || Main.pumpkinMoon || Main.snowMoon ||
        Main.eclipse || DD2Event.Ongoing;
    private static bool HasBoss()
    {
        foreach (var n in Main.ActiveNPCs) if (n.boss) return true;
        return false;
    }

    internal string Blocked(Player player, bool debug)
    {
        if (Ascension.Conquest.NewBattle || Chapters.ChapterWorld.World.Active || Active || Ending || HasBoss() || OtherInvasion || _bossDelay > 0) return "Busy";
        if (debug) return null;
        if (Cooldown > 0) return "Cooling";
        if (!player.ZoneOverworldHeight || !Valid(player.Center)) return "Surface";
        return null;
    }

    internal void ArmAtDusk(Player player)
    {
        if (DuskArmed)
        {
            DuskArmed = false;
            Sync();
            Words.Announce("Campaign.Disarmed", Color.LightYellow);
            return;
        }
        if (!player.HasItem(ModContent.ItemType<HiveLure>()))
        {
            Words.Tell(player,"Campaign.NeedLure",Color.Orange);
            return;
        }
        string error = Blocked(player, false);
        if (error != null) { Words.Tell(player, "Campaign."+error, Color.Orange, (Cooldown+59)/60); return; }
        if (!Ground(player.Bottom, out _duskSite)) { Words.Tell(player,"Campaign.NoGround",Color.Orange); return; }
        DuskArmed = true;
        _day = Main.dayTime;
        Sync();
        Words.Announce("Campaign.Armed", Color.LightGreen);
    }

    internal void Summon(Player player, Order order, bool test)
    {
        int kind = Mod.Find<ModNPC>(Champions[(int)order-(int)Order.Blood]).Type;
        Vector2 where = player.Center + new Vector2(player.direction * 420,-226);
        if (!Valid(where)) where = player.Center + new Vector2(-player.direction*380,-180);
        int id = NPC.NewNPC(player.GetSource_Misc(test ? "wh40k_spawn" : "wh40k_call"),
            (int)where.X, (int)where.Y, kind, Target: player.whoAmI);
        if (id >= Main.maxNPCs) { Words.Tell(player,"Campaign.Busy",Color.Orange); return; }
        Main.npc[id].netUpdate = true;
        _bossDelay = 60;
        Words.Announce("Campaign.Arrive"+order, Color.OrangeRed);
    }

    private bool FirstVictory(bool alreadyComplete)
    {
        if (alreadyComplete || !Complete) return false;
        Words.Announce("Campaign.Complete", Color.Gold);
        if (Main.netMode == NetmodeID.Server) FieldOrders.Packet(PacketKind.Complete).Send();
        else VictoryDisplay.Celebrate();
        return true;
    }

    internal void Victory(Order order, bool test)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || test) return;
        bool before = Complete;
        Defeated |= (byte)(1 << ((int)order - (int)Order.Blood));
        if (!FirstVictory(before) && !Chapters.ChapterWorld.World.Active)
            Words.Announce("Campaign.Felled"+order, Color.LightGreen);
        Sync();
    }
}
