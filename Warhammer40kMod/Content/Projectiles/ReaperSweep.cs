using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Content.Projectiles;

public sealed class ReaperSweep : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";
    private Vector2 _tip;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 98;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void AI()
    {
        int id = (int)Projectile.ai[0]-1;
        if ((uint)id>=Main.maxNPCs || !Main.npc[id].active || Main.npc[id].ModNPC is not NecronOverlord lord ||
            !lord.Sweeping && Main.netMode!=NetmodeID.MultiplayerClient)
        {
            Projectile.Kill();
            return;
        }
        NPC boss=Main.npc[id];
        Projectile.Center = boss.Center;
        // Derive phase from the replicated boss clock for late joiners.
        float t=MathHelper.Clamp((boss.ai[1]-1)/97,0,1);
        float angle=Projectile.ai[1]+1.36f*t*Projectile.ai[2];
        Vector2 dir = angle.ToRotationVector2();
        _tip=Targeting.End(Projectile.Center,dir,920);
        if (Main.dedServ) return;
        BattleEffects.Sparks(_tip,DustID.CursedTorch,4,4);
        for(float d=0;d<Projectile.Distance(_tip);d+=38)
            Lighting.AddLight(Projectile.Center+dir*d,new Vector3(.25f,.82f,.18f)*BattleEffects.Flash);
    }

    public override bool? Colliding(Rectangle projHitbox,Rectangle targetHitbox)
        => Targeting.Hits(targetHitbox,Projectile.Center,_tip,14);

    public override void OnHitPlayer(Player target,Player.HurtInfo info) => target.AddBuff(BuffID.BrokenArmor,131);

    public override bool PreDraw(ref Color lightColor)
    {
        if (_tip==Vector2.Zero) return false;
        BattleEffects.Beam(Projectile.Center,_tip,Color.GreenYellow,12+2*MathF.Sin(Projectile.timeLeft*.53f));
        BattleEffects.Ring(_tip,12,Color.White,3,12);
        return false;
    }
}
