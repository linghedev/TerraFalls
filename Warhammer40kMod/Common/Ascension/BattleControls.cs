using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

// A single context action for the current encounter. This layer never starts a fight,
// spends materials, fast-travels or withdraws the group. All decisions still go
// through the same validated requests used by the atlas and chat command.
[Autoload(Side=ModSide.Client)]
public sealed class BattleControls : ModSystem
{
    private const string Id="Warhammer40kMod/BattleAction";
    private bool _held;
    private readonly record struct Order(int Channel,int Op,int Value,string Caption);
    internal static string Label=>KeyLabels.Format(Id,"J");
    internal static int Top(int height)
    {
        var player=Main.LocalPlayer;
        TacticalDock.ComputeLayout(player,out _,out int minimum,out _,out _);
        var doctrine=TacticalDock.GetDoctrineHudRect(player,out _);
        if (!doctrine.IsEmpty) minimum=Math.Max(minimum,doctrine.Bottom);
        if (Main.GameUpdateCount-TacticalDock.MeterTick<=2)
            minimum=Math.Max(minimum,TacticalDock.MeterBottom);
        int top=Math.Max(minimum+36,Math.Clamp(height/4,128,172));
        return TacticalChrome.Snap2(Math.Min(top, Math.Max(128,height-124)));
    }
    internal static int Banner(int height)=>TacticalChrome.Snap2(Math.Clamp(height/6,92,158));

    public override void Load()=>KeybindLoader.RegisterKeybind(Mod,"BattleAction","J");
    public override void OnWorldLoad()=>_held=true;

    private static bool Blocked=>Main.gameMenu || Main.hideUI || Main.mapFullscreen ||
        Main.ingameOptionsWindow || Main.inFancyUI || Main.playerInventory || Main.drawingPlayerChat ||
        Main.editSign || Main.editChest || Main.LocalPlayer is not { active:true, dead:false, ghost:false, talkNPC:<0 } ||
        WarAtlas.Visible || ApothecaryHudSystem.PanelOpen ||
        ModContent.GetInstance<ManualSystem>()?.Open==true ||
        ModContent.GetInstance<DebugPanelSystem>()?.Open==true ||
        ModContent.GetInstance<DoctrineUISystem>()?.Open==true;

    private static Order Context()
    {
        // The chapter owns the encounter lock during Hivefall. The column
        // still supplies the same barrage, without claiming a second battle.
        if (Conquest.Module(6) is ConvoySystem {Mode:ConvoyMode.ChapterC,HasActiveColumn:true} column &&
            column.IsPlayerNearColumn(Main.LocalPlayer) && Conquest.Clean(Main.LocalPlayer))
            return new(6,3,0,"Volley");
        for(int i=3;i<=17;i++)
        {
            if (Conquest.Module(i) is PortentsSystem { Phase:PortentsPhase.Omen, ActiveKind:>=0 } omen
                && !Conquest.Busy) return new(10,3,omen.ActiveKind,"Engage");
            if(Conquest.Module(i) is not { IsBattle:true } op) continue;
            return i switch {
                4=>new(4,2,0,"Signal"),
                5=>new(5,1,0,"Burn"),
                6=>new(6,3,0,"Volley"),
                7=>new(7,21,0,"Attune"),
                9=>new(9,1,0,"Touch"),
                10 when op is PortentsSystem signs=>new(10,3,signs.ActiveKind,"Trace"),
                11=>new(11,1,0,"Interact"),
                13=>new(13,1,0,"Disrupt"),
                14 when op is BrassExpedition b && b.State.Phase==BrassPhase.Phase4FinalStand
                    && b.State.GunlineDeploy>=.8f && b.State.GunlineCharge>=50f && b.State.GoldenSignTicks==0
                    =>new(14,2,0,"Battery"),
                14=>new(14,1,0,"Focus"),
                15=>new(15,1,0,"Cleanse"),
                16=>new(16,1,0,"Refract"),
                17=>new(17,1,0,"Mute"),
                _=>default
            };
        }
        return default;
    }

    internal static void Act()
    {
        Order order=Context();
        if (order.Channel!=0) {Conquest.Send(order.Channel,order.Op,order.Value);return;}
        if (Conquest.Busy) return;
        // Away from battle, only tag a viable mission objective. Never accept a
        // new contract on the player's behalf or lose an existing mission.
        var p=Main.LocalPlayer;
        for(int f=0;f<Conquest.Factions;f++)
        {
            if(!EnvoysCatalog.IsSignalMission(f) || Conquest.Rank(p,f)!=1) continue;
            byte have=EnvoysSystem.Instance.GetProgress(p,f);
            if (EnvoysCatalog.EvaluateSignalCondition(p,f,have)<=have) continue;
            Conquest.Send(2,1,f);
            return;
        }
        Words.Tell(p,"Ascension.Input.Idle",Color.LightSteelBlue,AtlasKey.Label);
    }

    public override void UpdateUI(GameTime time)
    {
        if (Blocked || !Main.hasFocus || PlayerInput.WritingText || Main.blockInput)
        { _held=true; return; }
        bool down=KeyLabels.IsDown(Id,Keys.J);
        if(down && !_held) Act();
        _held=down;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        if (i>=0)layers.Insert(i,new LegacyGameInterfaceLayer("Warhammer40kMod: Field Action",Draw,InterfaceScaleType.UI));
    }
    private static bool Draw()
    {
        if(Blocked || Main.screenWidth<540 || Main.screenHeight<368) return true;
        var order=Context();
        if(order.Channel==0) return true;
        var sb=Main.spriteBatch;
        int y=Top(Main.screenHeight)-28;
        int w=Math.Clamp(Main.screenWidth/5,210,300);
        string text=Words.Text("Ascension.Input."+order.Caption);
        string key=Label;
        TacticalChrome.Px(sb,16,y,w,26,TacticalChrome.Ink*.93f);
        TacticalChrome.Px(sb,16,y,2,26,TacticalChrome.StormCyan);
        TacticalChrome.FittedText(sb,key,new Vector2(25,y+12),TacticalChrome.StormCyan,38,16,.79f);
        TacticalChrome.Px(sb,65,y+4,2,18,TacticalChrome.GoldShadow);
        TacticalChrome.FittedText(sb,text,new Vector2(74,y+12),TacticalChrome.Parchment,w-66,16,.78f);
        return true;
    }
}
