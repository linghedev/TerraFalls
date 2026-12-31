using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Doctrines;

namespace Warhammer40kMod.Common.Doctrines;

public sealed class DoctrineCombatNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    internal int PrescienceTicks;    // Blood Ravens: +20% crit, +18% incoming damage
    internal int TerrorTicks;        // Night Lords: +25% incoming damage, -15% contact damage (non-boss)
    internal int LitanyTicks;        // Word Bearers: dark pact detonation on death
    internal int LitanyOwner = -1;
    internal int LitanyDamage;
    internal int LitanyRank = 1;
    internal int LastArtOwner = -1;
    internal LegionId LastArtLegion = LegionId.Ultramarines;
    internal int LastArtStampTicks;

    private bool _artKillHandled;
    private bool _litanyDetonated;

    internal void MarkHitByArt(Player owner, LegionId legion)
    {
        if (owner == null || !owner.active) return;
        LastArtOwner = owner.whoAmI;
        LastArtLegion = legion;
        LastArtStampTicks = 240;
    }

    internal bool ApplyPrescience(int ticks)
    {
        int next = Math.Max(PrescienceTicks, ticks);
        bool meaningful = PrescienceTicks == 0 || next > PrescienceTicks + 15;
        PrescienceTicks = next;
        return meaningful;
    }

    internal bool ApplyTerror(int ticks)
    {
        int next = Math.Max(TerrorTicks, ticks);
        bool meaningful = TerrorTicks == 0 || next > TerrorTicks + 15;
        TerrorTicks = next;
        return meaningful;
    }

    internal bool ApplyLitany(int ticks, int ownerWhoAmI, int damage, int rank)
    {
        int next = Math.Max(LitanyTicks, ticks);
        bool meaningful = LitanyTicks == 0 || next > LitanyTicks + 15;
        LitanyTicks = next;
        LitanyOwner = ownerWhoAmI;
        LitanyDamage = Math.Max(LitanyDamage, damage);
        LitanyRank = Math.Max(LitanyRank, rank);
        return meaningful;
    }

    internal void ApplySyncedMarks(int prescienceTicks, int terrorTicks, int litanyTicks)
    {
        PrescienceTicks = Math.Clamp(prescienceTicks, 0, 600);
        TerrorTicks = Math.Clamp(terrorTicks, 0, 600);
        LitanyTicks = Math.Clamp(litanyTicks, 0, 600);
    }

    public override void PostAI(NPC npc)
    {
        if (PrescienceTicks > 0) PrescienceTicks--;
        if (TerrorTicks > 0) TerrorTicks--;
        if (LitanyTicks > 0) LitanyTicks--;
        if (LastArtStampTicks > 0) LastArtStampTicks--;

        if (Main.dedServ) return;

        if (LitanyTicks > 0 && Main.GameUpdateCount % 12 == 0 && !BattleEffects.Reduced)
            BattleEffects.Sparks(npc.Center, DustID.PurpleTorch, 1, 1.4f, 0.9f, -Vector2.UnitY * 1.2f);
        else if (TerrorTicks > 0 && Main.GameUpdateCount % 15 == 0 && !BattleEffects.Reduced)
            BattleEffects.Sparks(npc.Center, DustID.Electric, 1, 1.2f, 0.85f);
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (!DoctrineTargetFilter.CanAffectNpc(npc))
            return;

        if (PrescienceTicks > 0)
        {
            modifiers.FinalDamage *= 1.18f;
            if (Main.rand.NextFloat() < 0.20f)
                modifiers.SetCrit();
        }

        if (TerrorTicks > 0)
        {
            modifiers.FinalDamage *= npc.boss ? 1.12f : 1.25f;
        }
    }

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (TerrorTicks > 0 && !npc.boss)
            modifiers.FinalDamage *= 0.85f;
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool validMastery = DoctrineTargetFilter.CanGrantMastery(npc);

        // Award mastery XP and World Eaters blood frenzy heal on kill.
        // Preserve LastArtStampTicks so downstream GlobalNPCs (e.g. OathCombatNpc) can still read kill attribution.
        if (!_artKillHandled && LastArtStampTicks > 0 && (uint)LastArtOwner < Main.maxPlayers)
        {
            _artKillHandled = true;
            int creditOwner = LastArtOwner;
            LegionId creditLegion = LastArtLegion;

            Player owner = Main.player[creditOwner];
            if (owner.active && !owner.dead)
            {
                var dp = owner.GetModPlayer<DoctrinePlayer>();
                if (validMastery)
                    dp.AwardMasteryServer(creditLegion, npc.boss ? 45 : 8);
                dp.OnDoctrineKillServer(npc);
            }
        }

        // Word Bearers Dark Litany detonation on death.
        // Preserve LitanyTicks so downstream GlobalNPCs (e.g. OathCombatNpc / OathTargets) can still read Litany state.
        if (!_litanyDetonated && LitanyTicks > 0 && LitanyDamage > 0 && (uint)LitanyOwner < Main.maxPlayers
            && DoctrineTargetFilter.CanAffectNpc(npc, allowDead: true))
        {
            _litanyDetonated = true;
            int detonateOwner = LitanyOwner;
            int detonateDamage = LitanyDamage;
            int detonateRank = LitanyRank;
            LitanyDamage = 0;

            Player owner = Main.player[detonateOwner];
            if (owner.active && !owner.dead)
            {
                owner.GetModPlayer<DoctrinePlayer>().NoteLitanyDetonationServer();
                Systems.FieldOrders.SpawnDoctrineProjectile(
                    owner,
                    npc.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<DoctrineShockwaveProj>(),
                    (int)(detonateDamage * 0.95f),
                    5f,
                    (int)LegionId.WordBearers,
                    detonateRank + 20f,
                    0f);
            }
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active || !DoctrineTargetFilter.CanAffectNpc(npc))
            return;

        Vector2 overhead = npc.Top - new Vector2(0f, 14f);
        float pulse = 0.7f + 0.3f * MathF.Sin(Main.GameUpdateCount * 0.16f);

        if (PrescienceTicks > 0)
        {
            Color c = new Color(255, 188, 92) * (0.85f * pulse);
            BattleEffects.Line(overhead + new Vector2(-8, -4), overhead + new Vector2(0, 4), c, 2f);
            BattleEffects.Line(overhead + new Vector2(8, -4), overhead + new Vector2(0, 4), c, 2f);
        }

        if (TerrorTicks > 0)
        {
            Color c = new Color(112, 176, 255) * (0.85f * pulse);
            BattleEffects.Line(overhead + new Vector2(-7, -8), overhead + new Vector2(-2, -14), c, 2f);
            BattleEffects.Line(overhead + new Vector2(7, -8), overhead + new Vector2(2, -14), c, 2f);
        }

        if (LitanyTicks > 0)
        {
            Color c = new Color(238, 72, 124) * (0.8f * pulse);
            BattleEffects.Ring(npc.Center, Math.Max(14f, npc.width * 0.55f), c, 2f, 8, Main.GameUpdateCount * 0.06f);
        }
    }
}
