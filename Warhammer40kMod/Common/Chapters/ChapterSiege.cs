using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Tyranids;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Chapters;

public sealed partial class ChapterWorld
{
    private int Formation(int slot)
    {
        if (Vigil)
            return (slot % 10) switch
            {
                0 or 6 => ModContent.NPCType<ChaosSpaceMarine>(),
                1 or 7 => ModContent.NPCType<TzeentchPinkHorror>(),
                3 or 9 => ModContent.NPCType<RubricMarine>(),
                5 => ModContent.NPCType<Berserker>(),
                8 => ModContent.NPCType<NoiseMarine>(),
                _ => ModContent.NPCType<KhorneBloodletter>()
            };
        return (slot % 7) switch
        {
            1 or 4 => ModContent.NPCType<Termagant>(),
            3 or 6 => ModContent.NPCType<TyranidWarrior>(),
            _ => ModContent.NPCType<TyranidHormagaunt>()
        };
    }

    private uint Occupied()
    {
        uint occupied = _fallen;
        foreach (var n in Main.ActiveNPCs)
        {
            if (!Ours(n)) continue;
            if (n.DistanceSQ(Scene.Center) > 2016 * 2016)
            {
                BattleOrigin.Remove(n);
                continue;
            }
            int slot = n.GetGlobalNPC<BattleOrigin>().Slot;
            if (slot > 0) occupied |= 1u << (slot - 1);
        }
        return occupied;
    }

    private int FirstOpening(uint occupied)
    {
        for (int i = 0; i < Scene.Quota; i++)
            if ((occupied & (1u << i)) == 0) return i;
        return -1;
    }

    private Vector2 Landing(int wave)
    {
        int side = (wave & 1) == 0 ? -1 : 1;
        int distance = Vigil ? 435 + (wave % 3) * 44 : (wave % 5) switch
        {
            2 => 152, 3 => 362, 4 => 464, _ => 530
        };
        for (int i = 0; i < 7; i++)
        {
            float offset = side * (distance + (i % 2 == 0 ? -1 : 1) * (i + 1) / 2 * 34);
            if (Math.Abs(offset) >= 120 && Crusade.Ground(Scene.Center + new Vector2(offset, 0),
                    out var ground, 42, 64, 16, 20)) return ground;
        }
        return side < 0 ? Scene.Left : Scene.Right;
    }

    private bool SpawnSoldier(int slot, Vector2 at, int facing, bool extra = false)
    {
        int type = extra ? ModContent.NPCType<TyranidHormagaunt>() : Formation(slot);
        int id = NPC.NewNPC(new EntitySource_WorldEvent(Scene.Practice ? "wh40k_spawn" : "wh40k_chapter"),
            (int)at.X, (int)at.Y, type);
        if ((uint)id >= Main.maxNPCs) return false;
        NPC n = Main.npc[id];
        var origin = n.GetGlobalNPC<BattleOrigin>();
        origin.Wave = Mark;
        origin.Slot = extra ? 0 : slot + 1;
        origin.Test = Scene.Practice;
        if (extra)
        {
            origin.Master = (byte)(Scene.BossIndex + 1);
            n.value = 0;
        }
        n.Bottom = at;
        n.direction = n.spriteDirection = facing;
        n.velocity = new Vector2(facing * (Vigil ? 2 : 3), Vigil ? -1 : -6);
        n.TargetClosest(false);
        n.netUpdate = true;
        return true;
    }

    private void Surge(bool duel)
    {
        if (Scene.EruptionTick == 0 && Scene.Tick >= _nextSpawn)
        {
            if (duel)
            {
                int count = 0;
                foreach (NPC n in Main.ActiveNPCs)
                    if (Ours(n) && !n.boss) count++;
                if (count >= 8) return;
            }
            else
            {
                uint occupied = Occupied();
                if (FirstOpening(occupied) < 0 || System.Numerics.BitOperations.PopCount(occupied ^ _fallen) >= 10) return;
            }
            Scene = Scene with { EruptionTick = 1, Eruption = Landing(_waves++) };
            _nextSpawn = Scene.Tick + (duel ? 296 : 126);
            Sync();
        }
        if (Scene.EruptionTick != 73) return;
        Vector2 at = Scene.Eruption;
        int side = at.X < Scene.Center.X ? 1 : -1;
        int countToSpawn = duel ? 2 : 3;
        for (int i = 0; i < countToSpawn; i++)
        {
            int slot = duel ? 0 : FirstOpening(Occupied());
            if (slot < 0) break;
            Vector2 shifted = at + Vector2.UnitX * (i == 0 ? 0 : i == 1 ? -42 : 42);
            if (!Crusade.Ground(shifted, out var site, 42, 64, 4, 5)) site = at;
            if (!SpawnSoldier(slot, site, side, duel)) break;
        }
        if (duel && Commander is { } boss)
            HostileVolley.Fire(boss, at - Vector2.UnitY * 18, new Vector2(0, -6.5f),
                Payload.Spine, 23, 5, .39f, gravity: .13f);
        Sync();
    }

    private void Siege(Player p)
    {
        if (Scene.Tick >= SiegeLimit) { Finish(false); return; }
        if (Scene.Tick % 60 == 0)
        {
            foreach (var n in Main.ActiveNPCs)
            {
                if (!Ours(n) || n.boss || n.DistanceSQ(Scene.Center) < 880 * 880 &&
                    Math.Abs(n.Center.Y - Scene.Center.Y) < 384) continue;
                var formation = n.GetGlobalNPC<BattleOrigin>();
                if (formation.Slot == 0) { BattleOrigin.Remove(n); continue; }
                // Rejoin on the same flank. No new life, slot or kill credit.
                n.Bottom = Landing(n.Center.X < Scene.Center.X ? 0 : 1);
                n.velocity = new Vector2(Math.Sign(Scene.Center.X - n.Center.X) * 2f, -3f);
                n.netUpdate = true;
            }
        }
        if (Scene.Kills >= Scene.Quota)
        {
            // Quota counts the designated attackers only. Split offspring
            // retreat with their wave and cannot strand a completed siege.
            Enter(Act.Descent);
            _nextSpawn = 125;
            return;
        }
        if (Vigil)
        {
            if (Scene.Tick >= _nextSpawn)
            {
                uint occupied = Occupied();
                int slot = FirstOpening(occupied);
                if (slot >= 0)
                {
                    Vector2 point = Landing(slot);
                    SpawnSoldier(slot, point, point.X < Scene.Center.X ? 1 : -1);
                }
                _nextSpawn = Scene.Tick + (slot % 3 == 2 ? 108 : 29);
            }
            Scene = Scene with { Focus = Vector2.Lerp(Scene.Focus, p.Center, .07f) };
            return;
        }
        Surge(false);
        HoldTheLine();
    }

    private void BroodDuel()
    {
        Surge(true);
        HoldTheLine();
    }

    private void HoldTheLine()
    {
        if (Scene.Tick % 24 == 0)
        {
            int left = 0, right = 0, pressure = 0;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!Ours(n) || n.boss) continue;
                int weight = n.ModNPC is TyranidWarrior ? 2 : 1;
                pressure += weight;
                if (n.DistanceSQ(Scene.Left - Vector2.UnitY * 24) < 146 * 146) left += weight;
                if (n.DistanceSQ(Scene.Right - Vector2.UnitY * 24) < 146 * 146) right += weight;
            }
            int threat = Math.Clamp(Scene.Threat + Math.Clamp(pressure - 2, -2, 4), 4, 100);
            Scene = Scene with
            {
                LeftLife = Condition(Scene.Left, Scene.LeftLife, left, threat),
                RightLife = Condition(Scene.Right, Scene.RightLife, right, threat),
                Threat = threat
            };
            if (Scene.LeftLife + Scene.RightLife == 0 && Scene.Phase == Act.Siege)
            {
                Finish(false);
                return;
            }
        }
        // Alternate the guns rather than doubling damage on the same update.
        if (++_shot >= 31)
        {
            _shot = 0;
            bool left = (++_gunTurn & 1) != 0;
            if ((left ? Scene.LeftLife : Scene.RightLife) > 0)
                Gun((left ? Scene.Left : Scene.Right) - Vector2.UnitY * 44);
        }
    }

    private static int Condition(Vector2 at, int life, int pressure, int threat)
    {
        if (life == 0) return 0;
        int change = -Math.Min(10, pressure * 2) - (threat >= 80 ? 2 : 0);
        foreach (var p in Main.ActivePlayers)
        {
            if (!Living(p) || p.DistanceSQ(at - Vector2.UnitY * 24) > 92 * 92) continue;
            change += 4;
            break;
        }
        return Math.Clamp(life + change, 0, 100);
    }

    private void Gun(Vector2 from)
    {
        NPC target = null;
        float distance = 680 * 680;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!Ours(n) || n.friendly || n.immortal || n.dontTakeDamage || n.life <= 0) continue;
            float d = n.DistanceSQ(from);
            if (d >= distance || !Collision.CanHitLine(from, 2, 2, n.Center, 2, 2)) continue;
            target = n;
            distance = d;
        }
        if (target == null) return;
        var point = target.Center;
        var hit = target.CalculateHitInfo(target.boss ? 38 : 49, Math.Sign(point.X - from.X), false, .4f);
        target.StrikeNPC(hit, noPlayerInteraction: true);
        if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(target, hit);
        Tracer(from, point);
    }
}
