using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Doctrines;

namespace AtlasCheck;

public sealed class AimInput : ModPlayer
{
    internal static Point? Position;
    public override void SetControls()
    {
        if (Check.Running && Player.whoAmI==Main.myPlayer && Position is Point p)
        {
            PlayerInput.MouseX=Main.mouseX=p.X;
            PlayerInput.MouseY=Main.mouseY=p.Y;
        }
    }
}

public sealed partial class Check
{
    // Send a press only while the requested HUD layer draws. Restore all input
    // for the rest of the game, including vanilla UI and other mod layers.
    private string _aimLayer;
    private int _aimFrame;
    private bool _aimRead, _aimCaptured;
    private const string FactoryLayer="Warhammer40kMod: ColossusHud";
    private const string DoctrineLayer="Warhammer40kMod: Legion Doctrine HUD";
    private const string TrainingLayer="Warhammer40kMod: Apothecary HUD";

    // Passive observations only. Aiming near vanilla buff icons may hold item
    // input until release, even though no modal was opened. Keep the last
    // actual claim separate from the later retry so the two can be correlated.
    private int _barClaimTick = -1, _barMouseX, _barMouseY;
    private bool _waitingForRelease;

    public override void PostUpdateEverything()
    {
        if (!Running || Mode is not ("Loadout" or "Survival") || !LoadoutLabRuntime.Active) return;
        if (P.delayUseItem && !_waitingForRelease)
        {
            Log("loadout_item_wait", new
            {
                boss = LoadoutLabRuntime.Fight.BossKey, Main.hasFocus, Main.playerInventory,
                resourceBarClaimTick = _barClaimTick, x = _barMouseX, y = _barMouseY,
                Main.screenWidth, Main.screenHeight, Main.UIScale
            });
        }
        _waitingForRelease = P.delayUseItem;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Running && Mode is ("Loadout" or "Survival") && LoadoutLabRuntime.Active)
        {
            int bars = layers.FindIndex(layer => layer.Name == "Vanilla: Resource Bars");
            if (bars < 0) return;
            bool claimedBefore = false;
            layers.Insert(bars, new LegacyGameInterfaceLayer("AtlasCheck: Before resources", () =>
            {
                claimedBefore = P.mouseInterface;
                return true;
            }, InterfaceScaleType.UI));
            layers.Insert(bars + 2, new LegacyGameInterfaceLayer("AtlasCheck: After resources", () =>
            {
                if (!claimedBefore && P.mouseInterface)
                {
                    _barClaimTick = Tick;
                    _barMouseX = Main.mouseX;
                    _barMouseY = Main.mouseY;
                }
                return true;
            }, InterfaceScaleType.UI));
            return;
        }
        if (!Running || Mode!="HudAim" || _aimLayer==null || _aimRead) return;
        int index=layers.FindIndex(l=>l.Name==_aimLayer);
        if (index<0) return;
        bool held=false, released=false, mouse=false, aligned=false;
        int targetX=118, targetY=0;
        layers.Insert(index, new LegacyGameInterfaceLayer("AtlasCheck: Aim press", ()=>{
            held=Main.mouseLeft; released=Main.mouseLeftRelease; mouse=P.mouseInterface;
            int buffs=0;
            for(int j=0;j<Player.MaxBuffs;j++) if(P.buffType[j]>0)buffs++;
            int row=Math.Min(3,(buffs+10)/11);
            targetY=_aimLayer==TrainingLayer ? Main.screenHeight-21 : (row==0?82:80+row*50)+24;
            if (_aimLayer==FactoryLayer)
            {
                // Point inside the Invest and Refit buttons on both compact and
                // normal layouts, clear of any vanilla hotbar controls.
                targetX=Main.screenWidth-254;
                targetY=Main.screenHeight-31;
            }
            // Reproject the target on a prior input tick, before the game caches
            // its mouse position for drawing. Draw layers switch zoom internally.
            aligned=Math.Abs(Main.mouseX-targetX)<=1 && Math.Abs(Main.mouseY-targetY)<=1;
            if (!aligned)
            {
                float scale=Main.UIScale;
                // Draws can outnumber updates. Keep the same absolute target until
                // Player.SetControls has supplied it, never add a stale frame's delta.
                AimInput.Position=new Point((int)MathF.Round(targetX*scale),(int)MathF.Round(targetY*scale));
                if (Tick%30==0) Log("aim_calibrate",new{targetX,targetY,Main.mouseX,Main.mouseY,scale,
                    next=AimInput.Position});
                _aimFrame=0;
            }
            P.mouseInterface=false;
            Main.mouseLeft=aligned && _aimFrame==1;
            Main.mouseLeftRelease=true;
            return true;
        },InterfaceScaleType.UI));
        layers.Insert(index+2,new LegacyGameInterfaceLayer("AtlasCheck: Aim observation", ()=>{
            if(aligned && _aimFrame++==1)
            {
                _aimRead=true;
                Checkpoint("aim-position-"+Tick,Math.Abs(Main.mouseX-targetX)<=1 && Math.Abs(Main.mouseY-targetY)<=1,
                    $"at={Main.mouseX},{Main.mouseY} expected={targetX},{targetY}");
                _aimCaptured=P.mouseInterface;
                Log(_aimLayer==FactoryLayer ? "factory_press" : "meter_press", new {target=_aimLayer,x=Main.mouseX,y=Main.mouseY,busy=Conquest.Busy,
                    claimed=_aimCaptured,codex=LegionDebugApi.IsUiOpen,atlas=WarAtlas.Visible});
            }
            Main.mouseLeft=held; Main.mouseLeftRelease=released; P.mouseInterface=mouse;
            return true;
        },InterfaceScaleType.UI));
    }

    private IEnumerable<int> AimAt(string layer,string id,bool expectCapture)
    {
        _aimLayer=layer; _aimRead=false; _aimCaptured=false; _aimFrame=0;
        for(int i=0;i<200 && !_aimRead;i++)yield return 1;
        _aimLayer=null;
        AimInput.Position=null;
        Checkpoint(id, _aimRead && _aimCaptured==expectCapture,
            $"draws={_aimFrame} captured={_aimCaptured} expected={expectCapture}");
    }

    private IEnumerable<int> TestHudAim()
    {
        Vector2 field=OpenField();
        ClearFoes();
        Equip(20);
        Main.playerInventory=false;
        P.GetModPlayer<ApothecaryPlayer>().LoadData(new TagCompound {
            ["apothecaryPacked"]=1, ["apothecarySkill"]=0
        });
        Log("meter_fixture",new {track="Gene",tier=1,armor=20,controls="One UI-layer button press, no OS input."});
        yield return 20;
        Checkpoint("aim-ready", !Conquest.Busy && P.GetModPlayer<ApothecaryPlayer>().HasAnyTrack &&
            P.GetModPlayer<DoctrinePlayer>().HasPowerArmor);
        foreach (int t in AimAt(DoctrineLayer,"peace-codex-click",true)) yield return t;
        Checkpoint("peace-codex-open",LegionDebugApi.IsUiOpen);
        LegionDebugApi.CloseUi();
        yield return 5;
        foreach(int t in AimAt(TrainingLayer,"peace-training-click",true))yield return t;
        WarAtlas.Open();
        yield return 7;
        foreach(int t in AimAt(DoctrineLayer,"atlas-no-click-through",false))yield return t;
        Checkpoint("atlas-retained",WarAtlas.Visible && !LegionDebugApi.IsUiOpen);
        WarAtlas.Close();
        yield return 6;
        DivineEnsurePrereqBit(14, BrassExpedition.GateBit, field);
        yield return 20;
        Conquest.Send(14,0);
        yield return 30;
        Checkpoint("aim-in-battle",Conquest.NewBattle && Conquest.Module(14).IsBattle);
        foreach(int t in AimAt(DoctrineLayer,"battle-codex-passthrough",false))yield return t;
        Checkpoint("battle-no-modal",!LegionDebugApi.IsUiOpen);
        foreach(int t in AimAt(TrainingLayer,"battle-training-passthrough",false))yield return t;
        LegionDebugApi.OpenUi();
        yield return 3;
        Checkpoint("explicit-codex-allowed",LegionDebugApi.IsUiOpen);
        LegionDebugApi.CloseUi();
        Conquest.Send(14,3);
        for(int i=0;i<620 && Conquest.Busy;i++)yield return 1;
        Checkpoint("aim-withdrawal", !Conquest.Busy && !Conquest.Won(BrassExpedition.WinBit));
        foreach(int t in AimAt(DoctrineLayer,"peace-codex-restored",true)) yield return t;
        LegionDebugApi.CloseUi();
        foreach (int t in TestFactoryAim(false)) yield return t;
        foreach (int t in TestFactoryAim(true)) yield return t;
    }

    private IEnumerable<int> TestFactoryAim(bool refit)
    {
        // Start a real workshop expedition, with all supplies available. The
        // same position must be clickable when the expedition is over.
        var sys=ColossusSystem.Instance;
        string id=refit ? "refit" : "invest";
        Move(Conquest.Site(2));
        ClearFoes();
        if (refit)
        {
            // Construct a docked Titan awaiting repairs in this isolated world.
            sys.LoadWorldData(new TagCompound { ["colossusStage"]=4, ["colossusMatMask"]=15 });
            typeof(ColossusSystem).GetProperty(nameof(ColossusSystem.RefitCooldown))!.SetValue(sys,2400);
        }
        var costs=GrowthLab_GetColossusStageCosts(0);
        var before=GrowthLab_LoadColossusCosts(costs, true, 4);
        yield return 25;
        Checkpoint(id+"-fixture", !Conquest.Busy && Conquest.Near(P,2) && sys.IsBuilt==refit &&
            (refit ? sys.RefitCooldown>0 : !sys.IsCurrentStageInvested));
        Conquest.Send(SitesLab_Channel,SitesLab_ActionStart,2);
        yield return 10;
        Checkpoint(id+"-expedition",Conquest.Busy && Conquest.Module(SitesLab_Channel).IsBattle);
        foreach(int t in AimAt(FactoryLayer,id+"-passthrough",false))yield return t;
        yield return 3;
        Checkpoint(id+"-preserved",Conquest.Busy && GrowthLab_VerifyColossusUnchanged(costs,before) &&
            (refit ? sys.RefitCooldown>0 : !sys.IsCurrentStageInvested));
        Conquest.Send(SitesLab_Channel,SitesLab_ActionWithdraw,0);
        for(int i=0;i<620 && Conquest.Busy;i++)yield return 1;
        yield return 25;
        Checkpoint(id+"-withdrawn",!Conquest.Busy && Conquest.Near(P,2));
        foreach(int t in AimAt(FactoryLayer,id+"-restored",true))yield return t;
        yield return 3;
        Checkpoint(id+"-intentional-cost", refit ?
            (sys.RefitCooldown==0 && before[0]-GrowthLab_CountColossusReq(costs[0])==2) :
            (sys.IsCurrentStageInvested && GrowthLab_VerifyColossusConsumed(costs,before)));
    }
}
