using System;
using Warhammer40kMod.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Ascension;

public enum ScourgeHazardKind : byte
{
    SlagWave = 0,
    MoltenCinder = 1,
    SporeBillow = 2,
    BileDrop = 3
}

/// <summary>
/// Enhances ONLY the Bloodthirster or GreatUncleanOne owned by an active Scourge encounter.
/// Regular boss summons via BloodSigil / PlagueCenser remain 100% untouched.
/// </summary>
public sealed class ScourgeCommanderHook : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => entity.ModNPC is Bloodthirster or GreatUncleanOne;

    private static bool Owned(NPC npc, out ScourgeSystem sys, out ScourgeState s)
    {
        sys = ScourgeSystem.Instance;
        if (sys == null || !sys.IsOwnedBoss(npc))
        {
            s = default;
            return false;
        }
        s = sys.State;
        return true;
    }

    public override bool PreAI(NPC npc)
    {
        if (!Owned(npc, out var sys, out var s)) return true;

        // Pause cleanly while all players are outside the arena so Commander's own abandon doesn't fire early.
        if (sys.Away != 0)
        {
            npc.velocity = Vector2.Zero;
            npc.dontTakeDamage = true;
            npc.timeLeft = 750;
            return false;
        }

        bool blood = s.Arena == ScourgeArena.Blood;

        // Countered stagger / punish window
        if (s.Breach > 0)
        {
            npc.dontTakeDamage = false;
            npc.timeLeft = 750;
            if (blood)
            {
                // Lower to comfortable melee-accessible height during Quench Shock
                Vector2 punishSpot = s.Center + new Vector2(0f, -108f);
                Vector2 delta = punishSpot - npc.Center;
                npc.velocity = Vector2.Lerp(npc.velocity, delta * 0.08f, 0.16f);
            }
            else
            {
                npc.velocity *= 0.84f;
            }
            return false;
        }

        // Ultimate Telegraph: hold theatrical channeling position above furnace bridge or between breathing towers
        if (s.UltPhase == ScourgeUltPhase.Telegraph)
        {
            npc.dontTakeDamage = false;
            npc.timeLeft = 750;
            Vector2 channelSpot = blood
                ? s.Center + new Vector2(0f, -218f)
                : s.Center + new Vector2(0f, -58f);
            Vector2 delta = channelSpot - npc.Center;
            npc.velocity = Vector2.Lerp(npc.velocity, delta.SafeNormalize(Vector2.Zero) * Math.Min(12f, delta.Length() * 0.14f), 0.18f);
            npc.direction = npc.spriteDirection = s.CounterSide < 0 ? -1 : 1;
            return false;
        }

        // Ultimate Execution: slam / exhalation pose
        if (s.UltPhase == ScourgeUltPhase.Execute)
        {
            npc.dontTakeDamage = false;
            npc.timeLeft = 750;
            Vector2 slamSpot = blood
                ? s.Center + new Vector2(0f, s.UltTick < 8 ? -64f : -124f)
                : s.Center + new Vector2(0f, -58f);
            Vector2 delta = slamSpot - npc.Center;
            npc.velocity = Vector2.Lerp(npc.velocity, delta.SafeNormalize(Vector2.Zero) * Math.Min(16f, delta.Length() * 0.2f), 0.22f);
            return false;
        }

        return true;
    }

    public override void PostAI(NPC npc)
    {
        if (!Owned(npc, out var sys, out var s) || sys.Away != 0) return;

        // Soft arena tether so the boss stays framed against the war scenery
        Vector2 offset = npc.Center - s.Center;
        if (Math.Abs(offset.X) > 640f)
            npc.velocity.X += -Math.Sign(offset.X) * 0.45f;
        if (offset.Y < -440f)
            npc.velocity.Y += 0.4f;

        // Stage 2/3 subtle overdrive momentum during normal attacks
        if (s.UltPhase == ScourgeUltPhase.None && s.Breach == 0 && s.Stage >= 2)
        {
            float boost = s.Stage >= 3 ? 1.016f : 1.008f;
            if (npc.velocity.LengthSquared() < 22f * 22f)
                npc.velocity *= boost;
        }

        if (!Main.dedServ && !BattleEffects.Reduced && s.Age % 6 == 0)
        {
            if (s.Breach > 0)
            {
                int dust = s.Arena == ScourgeArena.Blood ? DustID.Cloud : DustID.Torch;
                BattleEffects.Sparks(npc.Center + Main.rand.NextVector2Circular(34f, 34f), dust, 2, 2.5f, 1.1f, -Vector2.UnitY * 1.4f);
            }
            else if (s.Stage >= 2)
            {
                int dust = s.Arena == ScourgeArena.Blood ? DustID.Torch : DustID.CursedTorch;
                BattleEffects.Sparks(npc.Center + Main.rand.NextVector2Circular(42f, 42f), dust, 1, 1.8f, 0.95f, -Vector2.UnitY * 0.8f);
            }
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (!Owned(npc, out _, out var s)) return;

        if (s.Breach > 0)
            modifiers.FinalDamage *= 1.65f;
        else if (s.UltPhase == ScourgeUltPhase.Telegraph)
            modifiers.FinalDamage *= 0.50f;
        else if (s.Arena == ScourgeArena.Decay && s.Stage >= 2 && s.MiasmaArmor > 0)
            modifiers.FinalDamage *= 0.85f;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (npc.IsABestiaryIconDummy || !Owned(npc, out var sys, out var s)) return;

        bool blood = s.Arena == ScourgeArena.Blood;
        if (s.Breach > 0)
        {
            float maxBreach = blood ? ScourgeSystem.BloodBreachTicks : ScourgeSystem.DecayBreachTicks;
            Color col = sys.CounterColor;
            BattleEffects.Ring(npc.Center, 74f, col, 4f, 28, -MathHelper.PiOver2, MathHelper.TwoPi * (s.Breach / maxBreach));
            BattleEffects.Sight(npc.Center, 48f, Color.White, s.Age * 0.045f);
        }
        else if (s.UltPhase == ScourgeUltPhase.Telegraph)
        {
            float ratio = Math.Clamp(s.UltTick / (float)sys.UltTelegraphDuration, 0f, 1f);
            Color col = Color.Lerp(sys.Accent, Color.White, ratio * 0.45f);
            BattleEffects.Ring(npc.Center, 86f - ratio * 24f, col * 0.85f, 3f, 24);
        }
        else if (!blood && s.MiasmaArmor > 0)
        {
            BattleEffects.Ring(npc.Center, 68f, ScourgeSystem.DecayAccent * 0.52f, 2f, 18, s.Age * 0.02f, MathHelper.TwoPi);
        }
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (Owned(npc, out var sys, out _))
            sys.OnBossSlain(npc);
    }
}

/// <summary>
/// Playable environmental counter object spawned during each Scourge ultimate telegraph:
/// - Blood Arena (ai[0] == 0): Pressurized Cryo-Steam Quench Valve
/// - Decay Arena (ai[0] == 1): Sanctified Promethium Purge Brazier
/// Can be activated either by damaging it with ANY player attack OR standing beside it briefly (0.4s).
/// </summary>
public sealed class ScourgeCounterNode : ModNPC
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Pylon";

    private bool IsDecay => NPC.ai[0] >= 0.5f;
    private int ManualCharge => (int)NPC.ai[2];
    private const int ManualChargeMax = 24;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 56;
        NPC.lifeMax = 180;
        NPC.defense = 0;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.npcSlots = 0.25f;
        NPC.value = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Keep quick and responsive (1-2 hits) across Classic, Expert, Master, and multiplayer.
        NPC.lifeMax = Math.Clamp((int)(180 * Math.Min(1.45f, 0.9f + numPlayers * 0.12f)), 160, 260);
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void AI()
    {
        var sys = ScourgeSystem.Instance;
        if (sys == null || !sys.Active || sys.State.Phase != ScourgePhase.Duel
            || sys.State.UltPhase != ScourgeUltPhase.Telegraph || !sys.IsOwnedEntity(NPC))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                BattleOrigin.Remove(NPC);
            return;
        }

        NPC.velocity = Vector2.Zero;
        NPC.timeLeft = 600;
        NPC.ai[3]++;

        // Proximity manual release (0.4s standing next to valve/brazier) so melee/low-DPS players always have a crisp option.
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            bool nearPlayer = false;
            foreach (Player p in Main.ActivePlayers)
            {
                if (!ScourgeSystem.Living(p) || p.DistanceSQ(NPC.Center) > 64f * 64f) continue;
                nearPlayer = true;
                break;
            }
            if (nearPlayer)
            {
                NPC.ai[2]++;
                if (NPC.ai[2] % 6 == 1) NPC.netUpdate = true;
                if (NPC.ai[2] >= ManualChargeMax)
                {
                    sys.OnCounterNodeTriggered(NPC);
                    return;
                }
            }
            else if (NPC.ai[2] > 0)
            {
                NPC.ai[2] = Math.Max(0, NPC.ai[2] - 2);
            }
        }

        if (!Main.dedServ)
        {
            Color c = IsDecay ? ScourgeSystem.DecayCounter : ScourgeSystem.BloodCounter;
            Lighting.AddLight(NPC.Center, c.ToVector3() * 0.95f);
            if ((int)NPC.ai[3] % (BattleEffects.Reduced ? 12 : 6) == 0)
            {
                int dust = IsDecay ? DustID.GoldFlame : DustID.IceTorch;
                BattleEffects.Sparks(NPC.Center - Vector2.UnitY * 14f, dust, 2, 2.2f, 1.0f, -Vector2.UnitY * 1.6f);
            }
        }
    }

    public override bool PreKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            ScourgeSystem.Instance?.OnCounterNodeTriggered(NPC);
        return false; // Never drops vanilla coins or hearts
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        Color col = IsDecay ? ScourgeSystem.DecayCounter : ScourgeSystem.BloodCounter;
        BattleEffects.Burst(NPC.Center, col, NPC.life <= 0 ? 22 : 8, NPC.life <= 0 ? 7f : 4f);
        if (NPC.life > 0)
            BattleEffects.Play("Lock", NPC.Center, 0.55f, 0.25f, 2);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return false;
        float hpRatio = Math.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
        float holdRatio = Math.Clamp(ManualCharge / (float)ManualChargeMax, 0f, 1f);
        ScourgeArt.DrawCounterStation(spriteBatch, NPC.Center, IsDecay, active: true, hpRatio, holdRatio, NPC.ai[3]);
        return false;
    }
}

/// <summary>
/// Owned hostile projectiles for Scourge arena environmental hazards and non-countered ultimates.
/// Tagged by ScourgeShotOrigin &amp; ShotOrigin so cleanup and counters cancel them cleanly across peers.
/// </summary>
public sealed class ScourgeHazardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private ScourgeHazardKind Kind => (ScourgeHazardKind)(int)Projectile.ai[0];
    private int Stage => Math.Clamp((int)Projectile.ai[1], 1, 3);
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            switch (Kind)
            {
                case ScourgeHazardKind.SlagWave:
                    Projectile.width = 40;
                    Projectile.height = 56;
                    Projectile.timeLeft = 96;
                    break;
                case ScourgeHazardKind.MoltenCinder:
                    Projectile.width = 20;
                    Projectile.height = 20;
                    Projectile.timeLeft = 135;
                    break;
                case ScourgeHazardKind.SporeBillow:
                    Projectile.width = 48;
                    Projectile.height = 52;
                    Projectile.timeLeft = 118;
                    break;
                case ScourgeHazardKind.BileDrop:
                    Projectile.width = 18;
                    Projectile.height = 18;
                    Projectile.timeLeft = 140;
                    break;
            }
        }

        switch (Kind)
        {
            case ScourgeHazardKind.SlagWave:
                // Hug surface contour smoothly without ever editing tiles
                if (Crusade.Ground(Projectile.Bottom, out Vector2 floor, 24, 48, 8, 12))
                    Projectile.Bottom = Vector2.Lerp(Projectile.Bottom, floor, 0.45f);
                Projectile.velocity.X *= 1.008f;
                break;

            case ScourgeHazardKind.MoltenCinder:
                if (Age > 28)
                    Projectile.velocity.Y = Math.Min(11.5f, Projectile.velocity.Y + 0.16f);
                else
                    Projectile.velocity.Y *= 0.94f; // Brief midair hang telegraph before dropping!
                break;

            case ScourgeHazardKind.SporeBillow:
                if (Crusade.Ground(Projectile.Bottom, out Vector2 sFloor, 28, 48, 8, 12))
                    Projectile.Bottom = Vector2.Lerp(Projectile.Bottom, sFloor - Vector2.UnitY * 4f, 0.35f);
                Projectile.velocity.Y = MathF.Sin(Age * 0.18f) * 0.7f;
                break;

            case ScourgeHazardKind.BileDrop:
                Projectile.velocity.Y = Math.Min(10.5f, Projectile.velocity.Y + 0.15f);
                break;
        }

        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Color glow = Kind is ScourgeHazardKind.SlagWave or ScourgeHazardKind.MoltenCinder
                ? ScourgeSystem.BloodAccent
                : ScourgeSystem.DecayAccent;
            Lighting.AddLight(Projectile.Center, glow.ToVector3() * 0.55f);

            if (Age % (BattleEffects.Reduced ? 8 : 4) == 0)
            {
                int dust = Kind is ScourgeHazardKind.SlagWave or ScourgeHazardKind.MoltenCinder
                    ? DustID.Torch
                    : DustID.CursedTorch;
                BattleEffects.Sparks(Projectile.Center, dust, 1, 1.8f, 1.0f, -Vector2.UnitY * 0.9f);
            }
        }
    }

    public override bool? CanDamage()
    {
        if (Kind == ScourgeHazardKind.MoltenCinder && Age < 24) return false;
        return Projectile.timeLeft > 8 ? null : false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Kind is ScourgeHazardKind.SlagWave or ScourgeHazardKind.MoltenCinder)
            target.AddBuff(BuffID.OnFire3, 150);
        else
            target.AddBuff(BuffID.Poisoned, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        ScourgeArt.DrawHazardProjectile(Projectile, Kind, Age, Stage);
        return false;
    }
}
