using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// Impacts may occur inside an AI, kill or collision callback, including when
// the associated projectile will never be drawn again. Own those few frames.
[Autoload(Side=ModSide.Client)]
public sealed class ImpactRipples : ModSystem
{
    private readonly record struct Wave(ulong Start,Vector2 Point,float Radius,Color Outer,Color Core,
        float Width,int Sides,float Strength);
    private const uint Life=13;
    private static readonly Wave[] Waves=new Wave[48];
    private static int cursor;
    private static ulong until;

    internal static void Emit(Vector2 p,float radius,Color outer,Color core,float width,int sides,float opacity)
    {
        if (Main.dedServ || Main.gameMenu || radius<=0) return;
        ulong now=Main.GameUpdateCount;
        Waves[cursor]=new(now,p,radius,outer,core,width,sides,opacity);
        cursor=(cursor+1)%Waves.Length;
        until=now+Life;
    }

    public override void ClearWorld()
    {
        Array.Clear(Waves);
        cursor=0;
        until=0;
    }

    public override void PostDrawTiles()
    {
        ulong now=Main.GameUpdateCount;
        if (Main.gameMenu || now>=until) return;
        SpriteBatch sb=Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone,null,Main.GameViewMatrix.TransformationMatrix);
        try
        {
            foreach (var wave in Waves)
            {
                if (wave.Strength<=0 || now-wave.Start>=Life) continue;
                float tail=1f-(now-wave.Start)/(float)Life;
                float bloom=1f-.78f*tail*tail;
                ArsenalFx.ShockRing(wave.Point,wave.Radius*bloom,wave.Outer,wave.Core,
                    wave.Width,wave.Sides,wave.Strength*tail*(BattleEffects.Reduced?.56f:1f));
            }
        }
        finally { sb.End(); }
    }
}
