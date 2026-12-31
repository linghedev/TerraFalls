using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Chapters;

public sealed partial class ChapterWorld
{
    internal const int BeamHalfWidth = 30, BeamHalfHeight = 740;
    internal const int Reprieve = 150;
    internal Vector2 BrokenAt { get; private set; }

    internal bool IsMirror(NPC n) => n.ModNPC is MirrorShard && Ours(n)
        && n.GetGlobalNPC<BattleOrigin>().Master == Scene.BossIndex + 1;

    private void Mirrors(NPC boss, Player p)
    {
        bool left = false, right = false;
        foreach (NPC n in Main.ActiveNPCs)
        {
            // The original mirrors vanish at age 284. Don't signal a counter if
            // it will expire before the beam reaches its locked destination.
            if (!IsMirror(n) || n.ai[1] > 151 || n.DistanceSQ(p.Center) > 510 * 510) continue;
            if (n.Center.X < p.Center.X) left = true;
            else right = true;
        }
        for (int direction = -1; direction <= 1; direction += 2)
        {
            if (direction < 0 ? left : right) continue;
            Vector2 at = p.Bottom + new Vector2(direction * 204, -112);
            if (Crusade.Ground(at + Vector2.UnitY * 112, out var floor, 30, 42, 8, 12))
                at = floor - Vector2.UnitY * 118;
            if (!WorldGen.InWorld((int)at.X / 16, (int)at.Y / 16, 14)) continue;
            int id = NPC.NewNPC(boss.GetSource_FromAI(), (int)at.X, (int)at.Y,
                ModContent.NPCType<MirrorShard>(), Target: p.whoAmI);
            if ((uint)id >= Main.maxNPCs) return;
            Main.npc[id].value = 0;
            Main.npc[id].netUpdate = true;
        }
    }

    private void Watch(Player p, NPC boss)
    {
        int t = Scene.Tick;
        if (Scene.GazeTick == 0 && t >= _nextSpawn && Scene.Breach == 0)
        {
            // Round-robin targets within the arena. Never retarget after the lock.
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                _gazer = (_gazer + 1) % Main.maxPlayers;
                if (Nearby(Main.player[_gazer])) break;
            }
            p = Main.player[_gazer];
            Mirrors(boss, p);
            Scene = Scene with { GazeTick = 1, Focus = p.Center };
            _nextSpawn = t + (boss.life * 4 < boss.lifeMax ? 246 : 316);
            Sync();
        }
        if (Scene.GazeTick == 0)
        {
            Scene = Scene with { Focus = Vector2.Lerp(Scene.Focus, Scene.Breach > 0 ? boss.Center : p.Center, .08f) };
            return;
        }
        if (Scene.GazeTick <= 72)
        {
            if ((uint)_gazer < Main.maxPlayers && Nearby(Main.player[_gazer]))
                Scene = Scene with { Focus = Main.player[_gazer].Center };
            return;
        }
        if (Scene.GazeTick == 73) { Sync(); return; }
        if (Scene.GazeTick != 121) return;
        bool shattered = false;
        foreach (var n in Main.ActiveNPCs)
        {
            if (!IsMirror(n) || Math.Abs(n.Center.X - Scene.Focus.X) > BeamHalfWidth + n.width * .5f ||
                Math.Abs(n.Center.Y - Scene.Focus.Y) > BeamHalfHeight + n.height * .5f) continue;
            if (!shattered) BrokenAt = n.Center;
            BattleOrigin.Remove(n);
            shattered = true;
        }
        if (shattered)
        {
            // Cancel crossfire already in the air, then allow ordinary melee to
            // capitalize on the opening. The original mirrors remain attackable.
            BattleOrigin.ClearFire(0, boss.whoAmI + 1);
            Scene = Scene with { Breach = Reprieve };
            boss.velocity = Vector2.Zero;
            boss.netUpdate = true;
        }
        Projectile.NewProjectile(boss.GetSource_FromAI(), Scene.Focus, Vector2.Zero,
            ModContent.ProjectileType<JudgementColumn>(), 38, 2, Main.myPlayer);
        Sync();
    }
}

public sealed class JudgementColumn : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    public override void SetDefaults()
    {
        Projectile.width = ChapterWorld.BeamHalfWidth * 2;
        Projectile.height = ChapterWorld.BeamHalfHeight * 2;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool CanHitPlayer(Player target) => ChapterWorld.World.Nearby(target);
    public override bool PreDraw(ref Color lightColor) => false;
}

// The two normal boss summons keep their original timing, scale and defenses.
public sealed class ChapterBoss : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => entity.ModNPC is LordOfChange or HiveTyrant;

    private static bool InStory(NPC n, out ChapterScene s)
    {
        var world = ChapterWorld.World;
        s = world.Scene;
        return s.Phase == Act.Duel && s.BossIndex == n.whoAmI && world.Ours(n);
    }

    public override bool PreAI(NPC npc)
    {
        if (!InStory(npc, out var s)) return true;
        if (ChapterWorld.World.Away != 0)
        {
            npc.velocity = Vector2.Zero;
            npc.dontTakeDamage = true;
            npc.timeLeft = 750;
            return false;
        }
        if (s.Story == Chapter.Brood)
        {
            if (npc.width == 97)
            {
                Vector2 center = npc.Center;
                npc.scale = 1.5f;
                npc.width = 144;
                npc.height = 182;
                npc.Center = center;
            }
            return true;
        }
        if (s.Breach == 0) return true;
        npc.dontTakeDamage = false;
        npc.velocity = Vector2.Zero;
        npc.timeLeft = 750;
        return false;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (!InStory(npc, out var s)) return;
        if (s.Breach > 0) modifiers.FinalDamage *= 1.75f;
        if (s.Story == Chapter.Brood && s.Threat >= 80) modifiers.FinalDamage *= .8f;
    }

    public override void PostDraw(NPC npc, SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (npc.IsABestiaryIconDummy || !InStory(npc, out var s) || s.Breach <= 0) return;
        BattleEffects.Ring(npc.Center, 70, Color.LightGoldenrodYellow, 4, 32,
            -MathHelper.PiOver2, MathHelper.TwoPi * s.Breach / ChapterWorld.Reprieve);
        BattleEffects.Sight(npc.Center, 47, Color.White, s.Tick * .04f);
    }
}
