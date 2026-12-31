using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

// Combat barks are time-sensitive. Keep only the newest on screen, never a wall
// of stale warnings. Outcomes and permanent rewards stay in searchable chat.
public sealed class SignalsFeed : ModSystem
{
    internal const byte Channel=62;
    private static string _line;
    private static Color _color;
    private static ulong _until;
    public override void ClearWorld() { _line=null; _until=0; }
    public override void Unload()=>ClearWorld();

    internal static bool Recent(out string line,out Color color)
    {
        line=_line;
        color=Color.Lerp(_color,Color.White,.27f);
        return !string.IsNullOrWhiteSpace(line) && Main.GameUpdateCount<_until;
    }

    internal static bool TryPersonal(Player p,string key,Color color,object[] args)
    {
        if (!key.StartsWith("Ascension.Apothecary.Error.",StringComparison.Ordinal) &&
            key is not ("Ascension.Apothecary.Chat.ModeSwitched" or "Ascension.Apothecary.Chat.SkillBound"
            or "Ascension.Apothecary.Chat.Upgraded" or "Ascension.Colossus.CycleBoost" or "Ascension.Colossus.CycleStarted"
            or "Ascension.Colossus.StageAlreadyInvested" or "Ascension.Colossus.Boarded"
            or "Ascension.Colossus.NeedFactory" or "Ascension.Colossus.NeedInvestFirst"
            or "Ascension.Core.NoReturn" or "Ascension.Core.Missing" or "Ascension.Core.TravelBlocked"
            or "Ascension.Core.Unsafe" or "Ascension.Core.EndDrill")) return false;
        if (Main.netMode==NetmodeID.Server || p.whoAmI==Main.myPlayer)
            Dispatch(key,color,args,p.whoAmI);
        return true;
    }

    internal static bool TryCue(string key,Color color,object[] args)
    {
        if (!key.StartsWith("Ascension.",StringComparison.Ordinal)) return false;
        // The Watch synchronizes these captions with the street HUD, including for late joins.
        if (key.StartsWith("Ascension.Watch.Beat.", StringComparison.Ordinal)) return true;
        int end=key.IndexOf('.',10);
        if (end<=10 || key[10..end] is not ("Brass" or "Velvet" or "Orchard" or "Refraction"
            or "Scourge" or "Epitaph" or "Broodheart" or "Watch" or "Portents" or "Outriders"
            or "Trials" or "Reliquary" or "Convoy" or "Apothecary" or "Colossus")) return false;
        string id=key[(end+1)..];
        if (id=="Built" || id.Contains("Victory") || id.Contains("Fail") || id.Contains("Withdraw") || id.Contains("Wipe")
            || id.Contains("Reward") || id.Contains("Clear") || id.Contains("Tainted") || id.Contains("Lost")
            || id.Contains("Complete") || id.Contains("NotClean") || id.Contains("Win") || id.Contains("Defeat")
            || id.Contains("Success") || id.Contains("Unlock") || id.Contains("Cancel")) return false;
        Dispatch(key,color,args,-1);
        return true;
    }

    private static void Dispatch(string key,Color color,object[] args,int target)
    {
        if(Main.netMode==NetmodeID.Server)
        {
            var pkt=Conquest.Packet(Channel);
            pkt.Write(color.PackedValue);
            NetworkText.FromKey(Words.Root+key,args).Serialize(pkt);
            pkt.Send(target);
        }
        else Show(Words.Text(key,args),color);
    }

    internal static void Read(BinaryReader reader)
    {
        var color=new Color { PackedValue=reader.ReadUInt32() };
        Show(NetworkText.Deserialize(reader).ToString(),color);
    }
    private static void Show(string line,Color color)
    {
        if(string.IsNullOrWhiteSpace(line)) return;
        _line=line;
        _color=color;
        _until=Main.GameUpdateCount+270;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        if (i>=0) layers.Insert(i,new LegacyGameInterfaceLayer("Warhammer40kMod: Radio",Draw,InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        if (string.IsNullOrEmpty(_line) || Main.gameMenu || Main.hideUI || Main.playerInventory || Main.mapFullscreen ||
            Main.drawingPlayerChat || Main.ingameOptionsWindow || WarAtlas.Visible || ApothecaryHudSystem.PanelOpen ||
            Main.LocalPlayer.talkNPC>=0 || Main.GameUpdateCount>=_until) return true;
        int w=Main.screenWidth,h=Main.screenHeight;
        if (w<392 || h<344) return true;
        float alpha=Math.Min(1f,(_until-Main.GameUpdateCount)/32f);
        int width=TacticalChrome.Snap2(Math.Clamp((int)(FontAssets.MouseText.Value.MeasureString(_line).X*.88f)+40,254,Math.Min(w-48,948)));
        int x=TacticalChrome.Snap2((w-width)/2);
        int y=TacticalChrome.Snap2(h-Math.Clamp(h/5,112,177));
        var titan=ColossusSystem.Instance;
        if (x+width>w-360 && (titan.IsPilotedBy(Main.LocalPlayer) || titan.IsPlayerNearFactory(Main.LocalPlayer)))
            y=TacticalChrome.Snap2(Math.Max(96,h-228));
        var sb=Main.spriteBatch;
        TacticalChrome.Px(sb,x+4,y,width-8,34,TacticalChrome.Ink*(alpha*.93f));
        TacticalChrome.Px(sb,x,y+4,4,26,_color*alpha);
        TacticalChrome.Px(sb,x+width-4,y+4,4,26,_color*alpha);
        TacticalChrome.Px(sb,x+6,y+32,width-12,2,_color*(alpha*.6f));
        TacticalChrome.FittedText(sb,_line,new Vector2(x+width/2,y+16),
            Color.Lerp(_color,Color.White,.39f)*alpha,width-28,21,.88f,.42f,.5f);
        return true;
    }
}
