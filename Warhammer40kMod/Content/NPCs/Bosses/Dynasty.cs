using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

[AutoloadBossHead]
public sealed class NecronOverlord : Commander
{
    private bool _spent;
    protected override Order Seal => Order.Overlord;
    protected override int Spoil => ModContent.ItemType<CrownShard>();
    protected override Color Accent => new(144,247,73);
    protected override string Voice => "Toll";
    protected override bool DashAttack => false;
    protected override int Windup => Move==0 ? 71:44;
    protected override int ActionLength => Move==0 ? 104 : Move==1 ? 68:49;
    private float Sign => (Cycle/3)%2==0 ? 1:-1;
    private float StartAngle => LineOfFire.ToRotation()-Sign*.68f;
    internal bool Sweeping => Casting && Move==0;

    public override void SetDefaults() => Body(74,99,8500,48,24);
    protected override void WriteSpecific(BinaryWriter w) => w.Write(_spent);
    protected override void ReadSpecific(BinaryReader r) => _spent = r.ReadBoolean();

    protected override void ArrivalAction()
    {
        Call<ReanimationOrb>(NPC.Center+new Vector2(145,-36),1);
        if (Authority) Words.Announce("Boss.Orb",Color.GreenYellow);
    }

    protected override void TelegraphArt(float fraction)
    {
        if (Move!=0) { base.TelegraphArt(fraction); return; }
        var from = NPC.Center;
        float length = Math.Clamp(NPC.Distance(Point)+120,240,728);
        for (int i = 0; i <= 6; i++)
        {
            var ray = (StartAngle + Sign*1.36f*i/6).ToRotationVector2();
            BattleEffects.Line(from,Targeting.End(from,ray,length),Accent*(i==0?.85f:.17f),i==0?3:1);
        }
        BattleEffects.Ring(from,91,Accent,4,28,StartAngle,Sign*1.36f*fraction);
    }

    protected override void Act()
    {
        switch (Move)
        {
            case 0:
                if (Tick!=1) break;
                BattleEffects.Play("Gauss",NPC.Center,.83f,-.35f);
                if (Authority) Projectile.NewProjectile(NPC.GetSource_FromAI(),NPC.Center,Vector2.Zero,
                    ModContent.ProjectileType<ReaperSweep>(),RoundDamage+4,2,Main.myPlayer,NPC.whoAmI+1,StartAngle,Sign);
                break;
            case 1:
                if (Tick==1 || Tick==31)
                {
                    Call<Scarab>(NPC.Center+new Vector2(Tick==1?95:-95,-48),Enraged?5:3);
                    BattleEffects.Play("Chitin",NPC.Center);
                }
                if (Tick==52) Corona(Payload.Gauss,Enraged?13:9,5.24f,1.2f);
                break;
            default:
                if (Tick is 1 or 20 or 39)
                {
                    var v=LineOfFire.RotatedBy(.18f*MathF.Sin(Tick*.21f));
                    Volley(Payload.Gauss,v*10f,Enraged?5:3,.15f);
                    BattleEffects.Play("Gauss",NPC.Center,.47f);
                }
                break;
        }
    }

    private NPC Orb()
    {
        foreach (var n in Main.ActiveNPCs)
            if (n.ModNPC is ReanimationOrb && n.GetGlobalNPC<BattleOrigin>().Master==NPC.whoAmI+1) return n;
        return null;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!_spent && Orb()!=null) return;
        base.HitEffect(hit);
    }

    public override bool CheckDead()
    {
        NPC orb = Orb();
        if (_spent || orb==null) return true;
        _spent = true;
        NPC.life = (int)(NPC.lifeMax*.36f);
        NPC.ai[0] = 4;
        NPC.ai[1] = 0;
        NPC.ai[3] = Math.Max(1,NPC.ai[3]);
        if (Authority)
        {
            BattleOrigin.Remove(orb);
            NPC.HealEffect(NPC.life);
            NPC.netUpdate = true;
            Words.Announce("Boss.Revive",Color.GreenYellow);
        }
        BattleEffects.Burst(NPC.Center,Accent,32,9);
        BattleEffects.Play("Toll",NPC.Center,.87f);
        return false;
    }
}
