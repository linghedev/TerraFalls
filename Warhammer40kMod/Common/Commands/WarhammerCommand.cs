using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Commands;

public sealed class WarhammerCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "wh40k";
    public override string Usage => "/wh40k <a|deluge|b|c|ride|stop|wrath|legion|guide|atlas|fronts|help|ui|god|fly|kit|spawn|duel|straight|pink|reset|clear|rift>";
    public override string Description => Words.Text("DebugPanel.Description");

    internal static readonly (string Key, string Name)[] Roster =
    [
        ("chaos","ChaosSpaceMarine"), ("khorne","KhorneBloodletter"),
        ("nurgle","NurglePlaguebearer"), ("tzeentch","TzeentchPinkHorror"),
        ("slaanesh","SlaaneshDaemonette"), ("tyranid","TyranidHormagaunt"),
        ("necron","NecronWarrior"), ("blue","TzeentchBlueHorror"),
        ("nurgling","Nurgling"), ("berserker","Berserker"),
        ("plague","PlagueMarine"), ("rubric","RubricMarine"), ("noise","NoiseMarine"),
        ("termagant","Termagant"), ("warrior","TyranidWarrior"), ("scarab","Scarab"),
        ("flayed","FlayedOne")
    ];

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        var player = caller.Player;
        string key = args.Length == 0 ? "ui" : args[0].ToLowerInvariant();
        if (key=="atlas" && !Main.dedServ) { Ascension.WarAtlas.Toggle(); return; }
        if (key=="help")
        {
            caller.Reply(Usage,Color.Gold);
            caller.Reply(Words.Text("DebugPanel.Help"),Color.LightCyan);
            return;
        }
        if (key == "fronts" && Main.netMode != NetmodeID.Server && !player.dead)
        {
            ModContent.GetInstance<ManualSystem>().OpenPage(ManualPage.ChaptersPageIndex);
            return;
        }
        if (key=="guide" && Main.netMode!=NetmodeID.Server && !player.dead)
        {
            ModContent.GetInstance<ManualSystem>().Toggle();
            return;
        }
        if (Main.netMode!=NetmodeID.SinglePlayer || player.dead || player.ghost)
        {
            caller.Reply(Words.Text("DebugPanel.Single"),Color.Orange);
            return;
        }
        string argument = args.Length>1 ? args[1].ToLowerInvariant() : "";
        var range = ProvingGround.Range;
        switch (key)
        {
            case "ui":
                if (argument == "wrath") ModContent.GetInstance<DebugPanelSystem>().OpenWrath();
                else ModContent.GetInstance<DebugPanelSystem>().Toggle();
                break;
            case "a":
            case "vigil": ChapterWorld.World.Start(player, Chapter.Vigil, true); break;
            case "deluge": ChapterWorld.World.BeginDeluge(player); break;
            case "c":
            case "brood": ChapterWorld.World.Start(player, Chapter.Brood, true); break;
            case "ride":
                if (ChapterWorld.World.Scene is { Story: Chapter.Brood, Phase: Act.Descent or Act.Duel })
                    ChapterWorld.World.Start(player, Chapter.Brood, true);
                break;
            case "b":
            case "wrath":
                switch (argument)
                {
                    case "help":
                    case "guide":
                        WrathAccess.PrintUsageGuide(player);
                        break;
                    case "ui":
                    case "panel":
                        ModContent.GetInstance<DebugPanelSystem>().OpenWrath();
                        break;
                    case "reset":
                    case "cool":
                        WrathAccess.ResetPracticeCooldowns(player);
                        break;
                    case "legion":
                        WrathAccess.RunLegionCommand(caller, args, startIndex: 2);
                        break;
                    case "":
                    case "pack":
                    case "kit":
                        WrathAccess.IssueLoadout(player);
                        break;
                    default:
                        caller.Reply(
                            WrathAccess.Local(
                                "DebugPanel.WrathUsage",
                                "用法：/wh40k wrath [pack|ui|guide|reset|legion]",
                                "Usage: /wh40k wrath [pack|ui|guide|reset|legion]"),
                            Color.Orange);
                        break;
                }
                break;
            case "legion":
                WrathAccess.RunLegionCommand(caller, args, startIndex: 1);
                break;
            case "god": player.GetModPlayer<DebugProtection>().Toggle(); break;
            case "fly": ToggleFlight(); break;
            case "kit":
                if (argument == "wrath") WrathAccess.IssueLoadout(player);
                else GiveKit(player, argument);
                break;
            case "spawn":
                string target=argument==""?"all":argument;
                int count=Spawn(player,target);
                if (count==0) caller.Reply(Words.Text("DebugPanel.SpawnHelp"),Color.Orange);
                else caller.Reply($"[40K] {target} × {count}",Color.LightSalmon);
                break;
            case "duel": range.Replay(Drill.Split,argument=="here"); break;
            case "straight": range.Replay(Drill.Straight,argument=="here"); break;
            case "pink": range.Replay(Drill.Pink,argument=="here"); break;
            case "reset": range.Replay(range.Mode); break;
            case "stop": range.Stop(); ChapterWorld.World.CancelPractice(); break;
            case "clear": Clear(); break;
            case "rift": Rift(); break;
            case "cool": ChapterWorld.World.MakePractice(player); ProvingGround.Vent(player); break;
            case "day": SetClock(true); break;
            case "night": SetClock(false); break;
            case "lock": ModContent.GetInstance<DebugPanelSystem>().ToggleTimeLock(); break;
            case "eject": player.GetModPlayer<WalkerPilot>().Leave(); break;
            default: caller.Reply(Usage,Color.Orange); break;
        }
    }

    internal static void HealForDebug(Player player)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player.statLife >= player.statLifeMax2) return;
        ChapterWorld.World.MakePractice(player);
        player.GetModPlayer<Oaths.OathPlayer>().RecordDebugAssist(1800);
        player.Heal(player.statLifeMax2 - player.statLife);
    }

    internal static void SetClock(bool day)
    {
        if (Main.netMode != NetmodeID.SinglePlayer) return;
        ChapterWorld.World.MakePractice(Main.LocalPlayer);
        Main.SkipToTime((int)((day ? Main.dayLength : Main.nightLength) / 2), day);
        Crusade.World.ObserveDebugClock();
    }

    internal static void Rift()
    {
        TheatreSky.Preview = TheatreSky.Preview>0 ? 0:720;
        BattleEffects.Play("Split",Main.LocalPlayer.Center,.65f,-.27f);
    }

    internal static void Clear()
    {
        if (Main.netMode!=NetmodeID.SinglePlayer) return;
        ProvingGround.Range.Stop();
        Crusade.World.ResetTest();
        ChapterWorld.World.CancelPractice();
        BattleOrigin.Clear(tests:true);
        TheatreSky.Preview = 0;
    }

    internal static void ToggleFlight()
    {
        var player=Main.LocalPlayer;
        if (Main.netMode!=NetmodeID.SinglePlayer || player.dead) return;
        var pilot=player.GetModPlayer<WalkerPilot>();
        if (pilot.Model!=Order.None) pilot.Leave();
        var debug = player.GetModPlayer<DebugProtection>();
        if (player.mount.Active && player.mount.Type==MountID.UFO)
        {
            debug.SetTestFlight(false);
            player.mount.Dismount(player);
        }
        else
        {
            ChapterWorld.World.MakePractice(player);
            player.mount.SetMount(MountID.UFO,player);
            debug.SetTestFlight(true);
        }
    }

    internal static void GiveKit(Player p, string kind = "")
    {
        if (Main.netMode!=NetmodeID.SinglePlayer || p.dead) return;
        var src = p.GetSource_GiftOrReward("wh40k_kit");
        void Give(string item, int count=1)
            => p.QuickSpawnItem(src,ModContent.Find<ModItem>("Warhammer40kMod/"+item).Type,count);
        void Pack(params string[] ids) { foreach (string id in ids) Give(id); }
        void Suit(string name) => Pack(name+"Helmet",name+"Breastplate",name+"Greaves");
        switch (kind)
        {
            case "weapons":
                Pack("Lasgun","PowerSword","GaussFlayer","Meltagun","ThunderHammer","Chainaxe",
                    "SonicBlaster","WarpStaff","StormLance");
                break;
            case "armor":
                Suit("Scout"); Suit("Terminator"); Give("VictoryStandard");
                break;
            case "support":
                Pack("DropFlare","AirstrikePod","OrbitalTargeter","DreadnoughtCore","KnightCore");
                break;
            case "signals":
                Pack("WarpBeacon","HiveLure","TombKey","BloodSigil","PlagueCenser","ShiftingEye","SirenPearl","BroodFang","RoyalCrown");
                break;
            case "salvage":
                foreach (string id in new[]{"RiftSeal","HiveSynapse","DynastySigil","RageCog","BlightCell",
                    "RunePlate","Resonator","BloodEmber","RotHeart","PrismEye","DiscordPearl","TyrantFang","CrownShard"})
                    Give(id,8);
                break;
            case "plasma": Pack("PlasmaGun","OverchargeCore"); break;
            case "":
                Pack("FieldManual","ImperialForgeItem","Chainsword","Eviscerator","Bolter","PlasmaGun","OverchargeCore");
                Give("BoltRound",500);
                Suit("Astartes");
                Give("CeramiteBar",50); Give("CeramiteScrap",30); Give("TyranidChitin",20);
                Give("NecrodermisShard",20); Give("WarpEssence",20);
                p.QuickSpawnItem(src,ItemID.IronBar,30);
                p.QuickSpawnItem(src,ItemID.Chain,20);
                p.QuickSpawnItem(src,ItemID.Glass,10);
                break;
            default:
                Words.Tell(p,"DebugPanel.BadKit",Color.Orange);
                return;
        }
        Words.Tell(p,"DebugPanel.Given",Color.Gold);
    }

    internal static int Spawn(Player player, string target)
    {
        if (Main.netMode!=NetmodeID.SinglePlayer || player.dead) return 0;
        int count=0;
        bool group=target is "all" or "xenos" or "legion" or "roster";
        for (int i=0;i<Roster.Length;i++)
        {
            var (key,name)=Roster[i];
            bool chosen=target switch
            {
                "all" => i<7,
                "legion" => i is >=9 and <=12,
                "xenos" => i is 5 or 6 or >=13,
                "roster" => true,
                _ => key==target || name.Equals(target,StringComparison.OrdinalIgnoreCase)
            };
            if (!chosen) continue;
            int distance=group?(170+count/2*50)*(count%2==0?1:-1):205;
            var at=player.Bottom+new Vector2(distance,-12);
            if (Crusade.Ground(at,out var ground,42,62)) at=ground;
            if (!WorldGen.InWorld((int)at.X/16,(int)at.Y/16,15)) continue;
            int type=ModContent.Find<ModNPC>("Warhammer40kMod/"+name).Type;
            if (NPC.NewNPC(player.GetSource_Misc("wh40k_spawn"),(int)at.X,(int)at.Y,type) < Main.maxNPCs) count++;
        }
        return count;
    }
}
