using System;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ExpeditionPolicy : ModConfig
{
    public override ConfigScope Mode=>ConfigScope.ServerSide;
    // The owner can open this on an old dedicated server for the retrofit,
    // and close it again as soon as the last missing site is built.
    [DefaultValue(false)] public bool AllowLegacyConstruction;
}

public sealed class StarRoutes : Expedition
{
    public override int Channel=>63;
    private readonly Vector2[] _return=new Vector2[Main.maxPlayers];
    private readonly string[] _travelers=new string[Main.maxPlayers];
    private readonly ulong[] _next=new ulong[Main.maxPlayers];
    public override void ClearWorld()
    {
        Array.Clear(_return);
        Array.Clear(_travelers);
        Array.Clear(_next);
    }
    internal void Depart(int slot)
    {
        if ((uint)slot>=Main.maxPlayers) return;
        _return[slot]=default;
        _travelers[slot]=null;
        _next[slot]=0;
    }
    public override void Handle(Player p,int action,int value,Vector2 aim)
    {
        if (action==3) { Conquest.SendLedger(p); return; }
        if ((uint)action>2) return;
        int i=p.whoAmI;
        void Hint(string key)=>Words.Tell(p,"Ascension.Core."+key,Color.Orange);
        if (Conquest.Busy || p.hostile || p.mount.Active || p.gravDir!=1 ||
            p.GetModPlayer<WalkerPilot>().Model!=Order.None || p.grappling[0]>=0 || p.talkNPC>=0 ||
            p.chest!=-1 || _next[i]>Main.GameUpdateCount)
        { Hint("TravelBlocked"); return; }
        Vector2 destination=action switch {
            0=>Conquest.Site(value), 1=>Conquest.Post(value),
            _=>_travelers[i]==p.name ? _return[i] : default
        };
        if (destination==default) { Hint(action==2?"NoReturn":"Missing"); return; }
        if (!TryLanding(p,destination,out var topLeft)) { Hint("Unsafe"); return; }
        if (action==2) _return[i]=default;
        else if (_return[i]==default || _travelers[i]!=p.name)
        {
            _return[i]=p.Bottom;
            _travelers[i]=p.name;
        }
        _next[i]=Main.GameUpdateCount+70;
        if (Main.netMode==NetmodeID.Server) RemoteClient.CheckSection(p.whoAmI,topLeft);
        p.velocity=Vector2.Zero;
        p.Teleport(topLeft,TeleportationStyleID.RodOfDiscord);
        p.fallStart=(int)topLeft.Y/16;
        if (Main.netMode==NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity,-1,-1,null,0,p.whoAmI,topLeft.X,topLeft.Y,TeleportationStyleID.RodOfDiscord);
    }

    // Find the nearest unobstructed landing with a supporting block or
    // platform. Players may have renovated their outposts since generation.
    private static bool TryLanding(Player p,Vector2 feet,out Vector2 pos)
    {
        pos=default;
        int x=(int)(feet.X/16), y=(int)(feet.Y/16);
        if (!WorldGen.InWorld(x,y,18)) return false;
        int best=int.MaxValue;
        for (int dx=-7;dx<=7;dx++)
            for (int dy=-6;dy<=12;dy++)
            {
                int distance=dx*dx+dy*dy;
                if (distance>=best) continue;
                Tile t=Main.tile[x+dx,y+dy];
                if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])) continue;
                var test=new Vector2((x+dx)*16+8-p.width/2,(y+dy)*16-p.height);
                if (Collision.SolidCollision(test,p.width,p.height) ||
                    Collision.LavaCollision(test,p.width,p.height) || Collision.WetCollision(test,p.width,p.height)) continue;
                best=distance;
                pos=test;
            }
        return best<int.MaxValue;
    }
}

[Autoload(Side=ModSide.Client)]
public sealed class AtlasKey : ModSystem
{
    internal const string Id="Warhammer40kMod/WarAtlas";
    internal static string Label=>KeyLabels.Format(Id,"U");
    private bool _held;
    public override void Load()=>KeybindLoader.RegisterKeybind(Mod,"WarAtlas","U");
    public override void OnWorldLoad()=>_held=true;
    public override void UpdateUI(GameTime time)
    {
        if (Main.gameMenu || Main.LocalPlayer.dead || Main.LocalPlayer.ghost || !Main.hasFocus ||
            Main.hideUI || Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.ingameOptionsWindow ||
            PlayerInput.WritingText || Main.blockInput || Main.mapFullscreen || Main.inFancyUI)
        { _held=true; return; }
        bool down=KeyLabels.IsDown(Id,Keys.U);
        if (down && !_held) WarAtlas.Toggle();
        _held=down;
    }
}

public sealed class AtlasCommand : ModCommand
{
    public override CommandType Type=>CommandType.Chat;
    public override string Command=>"tf";
    public override string Usage=>"/tf [atlas | site <0-4> | post <0-33> | back | act | status | <channel> [action] [value]]";
    public override string Description=>Words.Text("Ascension.Core.Command");
    public override void Action(CommandCaller caller,string input,string[] args)
    {
        if (Main.dedServ || Main.gameMenu) return;
        string key=args.Length==0 ? "atlas" : args[0].ToLowerInvariant();
        int Num(int i,int fallback=0) => i>=args.Length ? fallback :
            int.TryParse(args[i],NumberStyles.None,CultureInfo.InvariantCulture,out int result) ? result : -1;
        switch (key)
        {
            case "atlas": WarAtlas.Toggle(); return;
            case "site" when (uint)Num(1,-1)<Conquest.Sites: Conquest.Send(63,0,Num(1)); return;
            case "post" when (uint)Num(1,-1)<Conquest.Factions: Conquest.Send(63,1,Num(1)); return;
            case "act": BattleControls.Act(); return;
            case "back": Conquest.Send(63,2); return;
            case "status":
                caller.Reply(Words.Text("Ascension.Core.Total",Conquest.Count(caller.Player),
                    System.Numerics.BitOperations.PopCount(Conquest.Records)),Color.Gold);
                for(int c=1;c<63;c++)
                    if(Conquest.Module(c)?.IsBattle==true) caller.Reply(Conquest.Status(c,caller.Player),Color.LightCyan);
                return;
        }
        if (args.Length<=3 && Conquest.Module(Num(0))!=null && (uint)Num(1)<256 && (uint)Num(2)<=65535)
            Conquest.Send(Num(0),Num(1),Num(2));
        else caller.Reply(Usage,Color.Gold);
    }
}
