using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed partial class Check
{
    // Isolate a single deflectable wave at a controlled distance. Advance the
    // projectile's actual AI across the parry edge, including the return hit.
    private IEnumerable<int> TestClash()
    {
        Vector2 field=OpenField();
        Move(field);
        ClearFoes();
        DivineEnsurePrereqBit(14, BrassExpedition.GateBit, field);
        yield return 20;
        Conquest.Send(14,0);
        yield return BrassExpedition.IntroDuration + 10;
        NPC boss=DivineFindNpc(ModContent.NPCType<BrassAvatar>());
        bool ready=boss!=null && !boss.dontTakeDamage && Conquest.Module(14).IsBattle;
        Checkpoint("clash-ready",ready);
        if(!ready)yield break;

        Projectile Wave(int item, bool swing)
        {
            P.selectedItem=0;
            Gear(0,item);
            P.itemAnimation=swing?10:0;
            int id=Projectile.NewProjectile(new EntitySource_Misc("Controlled parry check"),
                P.Center+new Vector2(76,0), -Vector2.UnitX, ModContent.ProjectileType<BrassDeflectableProj>(),
                40, 0, Main.myPlayer, 2, boss.whoAmI);
            Projectile shot=Main.projectile[id];
            shot.localAI[0]=4;
            shot.ModProjectile.AI();
            P.itemAnimation=0;
            return shot;
        }
        var idle=Wave(ItemID.IronBroadsword,false);
        Checkpoint("idle-sword-can-be-hit",idle.hostile && idle.ai[2]==0);
        idle.Kill();
        var gun=Wave(ItemID.Minishark,true);
        Checkpoint("firing-cannot-auto-parry",gun.hostile && gun.ai[2]==0);
        gun.Kill();
        var blade=Wave(ItemID.IronBroadsword,true);
        Checkpoint("swing-reflects",!blade.hostile && blade.ai[2]==1);
        blade.Kill();
        Conquest.Send(14,1);
        Checkpoint("explicit-focus",P.GetModPlayer<BrassPlayer>().IsAnyParryActive);
        var active=Wave(ItemID.Minishark,true);
        Checkpoint("focused-gun-reflects",!active.hostile && active.ai[2]==1);
        int before=boss.life;
        active.Center=boss.Center;
        active.ModProjectile.AI();
        int dealt=before-boss.life;
        Checkpoint("single-disk-impact",!active.active && dealt>0 && dealt<=boss.lifeMax*.08f,
            $"life={before} hpSpent={dealt} cap={boss.lifeMax*.08f}");
        yield return 8;
        Conquest.Send(14,3);
        for(int i=0; i<620 && Conquest.Busy; i++)yield return 1;
        Checkpoint("clash-withdrawal",!Conquest.Busy && !Conquest.Won(BrassExpedition.WinBit));
    }
}
