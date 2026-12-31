using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Commands;

namespace AtlasCheck;

public sealed partial class Check
{
    private sealed class SingleCaller(Player player) : CommandCaller
    {
        public CommandType CommandType=>CommandType.Chat;
        public Player Player=>player;
        public void Reply(string text,Color color=default) { }
    }

    private IEnumerable<int> TestPractice()
    {
        var cmd=ModLoader.GetMod("Warhammer40kMod").GetContent<WarhammerCommand>().Single();
        var caller=new SingleCaller(P);
        void Invoke(string key)=>cmd.Action(caller,"/wh40k "+key,[key]);

        WarAtlas.Open();
        yield return 10;
        Conquest.Send(7,30);
        yield return 12;
        Checkpoint("console-replaces-atlas",!WarAtlas.Visible);
        Still("lab-console");
        yield return 5;
        WarAtlas.Open(4,2);
        yield return 15;
        Checkpoint("atlas-replaces-console",WarAtlas.Visible);
        Still("lab-closed");
        yield return 7;
        Invoke("ui");yield return 12;
        Checkpoint("debug-replaces-atlas",!WarAtlas.Visible);
        WarAtlas.Open(4,4);yield return 12;
        Checkpoint("atlas-replaces-debug",WarAtlas.Visible);
        WarAtlas.Close();
        Conquest.Send(63,0,0);
        yield return 86;
        foreach (string key in new[]{"god","fly","lock"})
        {
            Conquest.Send(4,0,0);
            yield return 33;
            Checkpoint("started-"+key,Conquest.Module(4).IsBattle && Conquest.Clean(P));
            Invoke(key);
            yield return 16;
            Checkpoint("blocked-"+key,!Conquest.Clean(P));
            Invoke(key);
            yield return 22;
            Conquest.Win(0,P.Center);
            var advanced=Conquest.Advance(P,27,0);
            Checkpoint("practice-latched-"+key,Conquest.Module(4).IsBattle && !Conquest.Clean(P) && !Conquest.Won(0) && !advanced);
            Conquest.Send(4,1);
            for(int i=0;i<460 && Conquest.Busy;i++) yield return 1;
            yield return 32;
            Checkpoint("withdrawn-"+key,Conquest.Clean(P) && !Conquest.Busy && !Conquest.Won(0) && Conquest.Rank(P,27)==0);
        }
    }
}
