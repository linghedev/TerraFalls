using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed partial class Check
{
    // Invoke the same localized actions as the War Atlas, with real travel,
    // auto-calibration and mission credit. No direct writes to progression.
    private IEnumerable<int> TestOrders()
    {
        AtlasCard Orders()=>AtlasIndex.Card(P,0,0);
        string Goal(string key)=>Language.GetTextValue("Mods.Warhammer40kMod.Ascension.Guide."+key);
        void Invoke(int tab,int index,string label)
        {
            var card=AtlasIndex.Card(P,tab,index);
            var choice=Array.Find(card.Actions,c=>c.Label==Goal(label));
            if (choice is not { Enabled:true }) throw new InvalidOperationException($"Cannot choose {tab}/{index} {label}");
            if (choice.Close) WarAtlas.Close();
            choice.Run();
        }
        var spawn=P.Bottom;
        Checkpoint("orders-start",Conquest.Rank(P,27)==0 && !Orders().Completed && !Conquest.Busy);
        WarAtlas.Open();
        yield return 16;
        Invoke(0,0,"Contact");yield return 12;
        Checkpoint("orders-envoy-card",WarAtlas.Visible);
        Still("first-envoy");
        yield return 10;
        Invoke(2,27,"ToPost");yield return 78;
        Checkpoint("orders-arrived",Conquest.At(P,27) && HasAgent(27) && !WarAtlas.Visible);
        WarAtlas.Toggle();
        yield return 10;
        Invoke(2,27,"Accept");yield return 22;
        Checkpoint("orders-calibrate",Conquest.Rank(P,27)==1 && !Orders().Completed &&
                Orders().Objective.Contains(Goal("OrdersCalibrate")),Orders().Objective);
        WarAtlas.Open();
        yield return 10;
        Still("first-signal");
        yield return 5;
        Invoke(0,0,"OrdersMark");yield return 12;
        Invoke(1,4,"Travel");yield return 165;
        Checkpoint("orders-signal",Conquest.Near(P,4) && EnvoysSystem.Instance.GetProgress(P,27)==1,Orders().Objective);
        WarAtlas.Open();
        yield return 10;
        Invoke(0,0,"Contact");yield return 8;
        Invoke(2,27,"ToPost");yield return 78;
        WarAtlas.Toggle();yield return 8;
        Invoke(2,27,"TurnIn");yield return 24;
        Checkpoint("orders-report",Conquest.Rank(P,27)==2 && Orders().Completed,Orders().Objective);
        var challenge=Array.Find(AtlasIndex.Card(P,2,27).Actions,c=>c.Label==Goal("Trial"));
        Checkpoint("orders-no-early-gear",challenge is {Enabled:false} && !P.HasItem(Conquest.Weapon(27))
            && Orders().Objective.Contains(Goal("OrdersField")),Orders().Objective);
        WarAtlas.Open();yield return 10;
        Still("first-reported");
        yield return 10;
        Invoke(0,0,"Return");yield return 72;
        Checkpoint("orders-home",P.Bottom.Distance(spawn)<140 && !Conquest.Busy && !Main.hardMode,P.Bottom.ToString());
    }
}
