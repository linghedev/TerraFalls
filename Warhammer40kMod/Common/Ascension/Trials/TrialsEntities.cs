using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original unnamed combatant construct for all 34 faction trials.
/// Packs faction, archetype, flags, and order index into ai[0] for automatic MP sync.
/// Zero loot/coin drops; strictly cleaned up when the trial ends or unloads.
/// </summary>
public sealed class TrialsFoeNpc : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    internal int Packed => (int)NPC.ai[0];
    internal int Faction => Packed & 0x3F;
    internal TrialsFoeArchetype Archetype => (TrialsFoeArchetype)((Packed >> 6) & 0x0F);
    internal TrialsFoeFlags Flags => (TrialsFoeFlags)((Packed >> 10) & 0x7F);
    internal int OrderIndex => (Packed >> 17) & 0x07;

    internal int State
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }

    internal int Timer
    {
        get => (int)NPC.ai[2];
        set => NPC.ai[2] = value;
    }

    internal float AimAngle
    {
        get => NPC.ai[3];
        set => NPC.ai[3] = value;
    }

    internal bool IsChampion => (Flags & TrialsFoeFlags.Champion) != 0;
    internal bool IsPriority => (Flags & TrialsFoeFlags.Priority) != 0;
    internal bool IsShieldedFlag => (Flags & TrialsFoeFlags.Shielded) != 0;
    internal bool IsDecoy => (Flags & TrialsFoeFlags.Decoy) != 0;
    internal bool IsTrueCipher => (Flags & TrialsFoeFlags.TrueCipher) != 0;
    internal bool Reanimates => (Flags & TrialsFoeFlags.Reanimates) != 0;
    internal bool IsCoreHunter => (Flags & TrialsFoeFlags.CoreHunter) != 0;

    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private bool _sized;
    private int _stuckTicks;
    private int _phaseTicks;
    private int _stance;
    private int _markerTicks;

    internal static int Pack(int faction, TrialsFoeArchetype arch, TrialsFoeFlags flags, int order = 0)
        => (faction & 0x3F) | (((int)arch & 0x0F) << 6) | (((int)flags & 0x7F) << 10) | ((order & 0x07) << 17);

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
        NPCID.Sets.ImmuneToRegularBuffs[Type] = false;
    }

    public override void SetDefaults()
    {
        NPC.width = 36;
        NPC.height = 46;
        NPC.lifeMax = 300;
        NPC.damage = 32;
        NPC.defense = 10;
        NPC.knockBackResist = 0.35f;
        NPC.aiStyle = -1;
        NPC.lavaImmune = true;
        NPC.value = 0f;
        NPC.npcSlots = 0.5f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override bool CheckActive() => !(TrialsSystem.Instance?.Active ?? false);

    public override bool? CanFallThroughPlatforms()
    {
        if (IsAirborne(Archetype)) return true;
        if (!NPC.HasValidTarget) return false;
        Player t = Main.player[NPC.target];
        return t.Top.Y > NPC.Bottom.Y + 18f;
    }

    internal static bool IsAirborne(TrialsFoeArchetype arch) => arch is
        TrialsFoeArchetype.Marksman or
        TrialsFoeArchetype.Aerodiver or
        TrialsFoeArchetype.Stalker or
        TrialsFoeArchetype.Psychic or
        TrialsFoeArchetype.Drone or
        TrialsFoeArchetype.TitanProxy;

    private void ConfigureDimensions()
    {
        if (_sized) return;
        _sized = true;
        bool boss = IsChampion;
        switch (Archetype)
        {
            case TrialsFoeArchetype.Drone:
                NPC.width = 28; NPC.height = 28;
                NPC.noGravity = true; NPC.noTileCollide = true;
                NPC.knockBackResist = 0.55f;
                break;
            case TrialsFoeArchetype.Juggernaut:
                NPC.width = boss ? 54 : 46; NPC.height = boss ? 58 : 52;
                NPC.noGravity = false; NPC.knockBackResist = 0.08f;
                break;
            case TrialsFoeArchetype.TitanProxy:
                NPC.width = 68; NPC.height = 84;
                NPC.noGravity = true; NPC.noTileCollide = true;
                NPC.knockBackResist = 0f;
                break;
            case TrialsFoeArchetype.ScrapRig:
                NPC.width = boss ? 58 : 48; NPC.height = 36;
                NPC.noGravity = false; NPC.knockBackResist = 0.12f;
                break;
            case TrialsFoeArchetype.Aerodiver:
            case TrialsFoeArchetype.Psychic:
            case TrialsFoeArchetype.Stalker:
            case TrialsFoeArchetype.Marksman:
                NPC.width = boss ? 42 : 34; NPC.height = boss ? 50 : 44;
                NPC.noGravity = true; NPC.noTileCollide = true;
                NPC.knockBackResist = boss ? 0.15f : 0.35f;
                break;
            default:
                NPC.width = boss ? 42 : 34; NPC.height = boss ? 52 : 46;
                NPC.noGravity = false;
                NPC.knockBackResist = boss ? 0.12f : 0.3f;
                break;
        }
    }

    internal bool ShieldActiveNow()
    {
        if (!IsShieldedFlag) return false;
        var sys = TrialsSystem.Instance;
        return sys != null && sys.Active && sys.HasActiveShieldAnchors();
    }

    private void SwitchState(int next)
    {
        State = next;
        Timer = 0;
        if (Authority) NPC.netUpdate = true;
    }

    public override void AI()
    {
        var sys = TrialsSystem.Instance;
        if (sys == null || !sys.Active || sys.Faction != Faction)
        {
            if (Authority)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        ConfigureDimensions();

        // Freeze combat progression while no players are in the arena (withdrawal countdown)
        if (sys.AwayTicks > 0)
        {
            NPC.velocity *= 0.85f;
            return;
        }

        TrialsProfile prof = TrialsCatalog.Get(Faction);
        Player target = sys.FindTargetPlayer(NPC.Center);
        if (target == null)
        {
            NPC.velocity *= 0.9f;
            return;
        }
        NPC.target = target.whoAmI;
        Timer++;

        // Enrage speed modifier (Space Wolves Howler Totems / Chaos Brass Shift)
        float tempo = sys.GetFoeTempoMultiplier();
        int dmg = sys.HazardDamage(IsChampion ? 1.15f : 1f);

        // Keep grounded units from ever getting trapped behind compact room walls
        if (!IsAirborne(Archetype))
        {
            if (_phaseTicks > 0)
            {
                _phaseTicks--;
                NPC.noTileCollide = true;
                Vector2 pull = (sys.Anchor - Vector2.UnitY * 32f - NPC.Center).SafeNormalize(Vector2.UnitX);
                NPC.velocity = Vector2.Lerp(NPC.velocity, pull * 6.2f, 0.18f);
                if (_phaseTicks == 0) NPC.noTileCollide = false;
                NPC.direction = NPC.velocity.X >= 0 ? 1 : -1;
                NPC.spriteDirection = NPC.direction;
                return;
            }
            bool farOrBlocked = NPC.DistanceSQ(sys.Anchor) > 480f * 480f ||
                !Collision.CanHitLine(NPC.Center, 2, 2, target.Center, 2, 2);
            if (farOrBlocked && Math.Abs(NPC.velocity.X) < 0.7f)
                _stuckTicks++;
            else
                _stuckTicks = Math.Max(0, _stuckTicks - 2);

            if (_stuckTicks > 78)
            {
                _stuckTicks = 0;
                _phaseTicks = 32;
                if (!Main.dedServ) BattleEffects.Burst(NPC.Center, prof.Palette.Accent, 6, 3f);
            }
        }
        else
        {
            // Keep hovering units gently inside forgiving room bounds around anchor
            Vector2 rel = NPC.Center - sys.Anchor;
            if (Math.Abs(rel.X) > 360f) NPC.velocity.X -= Math.Sign(rel.X) * 0.45f;
            if (rel.Y < -230f) NPC.velocity.Y += 0.35f;
            if (rel.Y > 110f) NPC.velocity.Y -= 0.4f;
        }

        // Core-hunter behavior for BastionDefend & MovingEscort
        bool huntingCore = IsCoreHunter && sys.HasProtectableFocus;
        Vector2 focusGoal = huntingCore ? sys.FocusPos : target.Center;

        switch (Archetype)
        {
            case TrialsFoeArchetype.Vanguard:
                RunVanguard(sys, prof, target, focusGoal, huntingCore, tempo, dmg);
                break;
            case TrialsFoeArchetype.Marksman:
                RunMarksman(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.Aerodiver:
                RunAerodiver(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.Juggernaut:
                RunJuggernaut(sys, prof, target, focusGoal, huntingCore, tempo, dmg);
                break;
            case TrialsFoeArchetype.Stalker:
                RunStalker(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.Psychic:
                RunPsychic(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.Drone:
                RunDrone(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.ScrapRig:
                RunScrapRig(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.Duelist:
                RunDuelist(sys, prof, target, tempo, dmg);
                break;
            case TrialsFoeArchetype.TitanProxy:
                RunTitanProxy(sys, prof, target, tempo, dmg);
                break;
        }

        NPC.spriteDirection = NPC.direction == 0 ? 1 : NPC.direction;

        if (!Main.dedServ)
        {
            Color glow = State == 3 ? Color.Gold : prof.Palette.Accent;
            Lighting.AddLight(NPC.Center, glow.ToVector3() * (IsChampion ? 0.52f : 0.3f));
        }
    }

    private void StepGroundToward(Vector2 dest, float speed)
    {
        float dx = dest.X - NPC.Center.X;
        NPC.direction = dx >= 0 ? 1 : -1;
        float wish = Math.Abs(dx) < 28f ? 0f : NPC.direction * speed;
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, wish, 0.14f);
        if (NPC.velocity.Y == 0f)
        {
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
            if ((NPC.collideX && Math.Abs(wish) > 0.2f) || (dest.Y < NPC.Top.Y - 14f && Math.Abs(dx) < 170f))
                NPC.velocity.Y = -8.4f;
        }
    }

    private void RunVanguard(TrialsSystem sys, TrialsProfile prof, Player target, Vector2 goal, bool huntingCore, float tempo, int dmg)
    {
        int warnTicks = (int)(38 / tempo);
        if (State == 0)
        {
            StepGroundToward(goal, (IsChampion ? 4.1f : 3.2f) * tempo);
            float dist = Vector2.Distance(NPC.Center, goal);
            if (huntingCore && dist < 56f && Timer >= 42)
            {
                AimAngle = (goal - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
            else if (!huntingCore && dist < 240f && Timer >= (int)(66 / tempo) && NPC.velocity.Y == 0f)
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity.X *= 0.8f;
            NPC.direction = MathF.Cos(AimAngle) >= 0 ? 1 : -1;
            if (Timer >= warnTicks)
            {
                if (huntingCore && Vector2.Distance(NPC.Center, sys.FocusPos) < 86f)
                {
                    if (Authority) sys.DamageFocus(IsChampion ? 9 : 5, NPC.Center);
                    if (!Main.dedServ) BattleEffects.Play(prof.ImpactCue, NPC.Center, 0.55f);
                    SwitchState(0);
                }
                else
                {
                    NPC.velocity = new Vector2(NPC.direction * (8.5f * tempo), -4.2f);
                    if (!Main.dedServ) BattleEffects.Play("Rush", NPC.Center, 0.45f);
                    SwitchState(2);
                }
            }
        }
        else if (State == 2)
        {
            NPC.velocity.X *= 0.96f;
            if (Timer == 10 && Authority && IsChampion)
                FireHazard(TrialsHazardKind.ShockRing, NPC.Center, Vector2.Zero, dmg, 16, 110f);
            if (Timer >= 24) SwitchState(0);
        }
        else SwitchState(0);
    }

    private void RunMarksman(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        Vector2 hover = sys.Anchor + new Vector2((OrderIndex % 2 == 0 ? -1 : 1) * 195f, -75f - (OrderIndex % 3) * 32f);
        if (State == 0)
        {
            Vector2 toSlot = hover - NPC.Center;
            if (toSlot.Length() > 28f)
                NPC.velocity = Vector2.Lerp(NPC.velocity, toSlot.SafeNormalize(Vector2.Zero) * 3.8f * tempo, 0.08f);
            else
                NPC.velocity *= 0.9f;
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (Timer >= (int)(78 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity *= 0.85f;
            NPC.direction = MathF.Cos(AimAngle) >= 0 ? 1 : -1;
            if (Timer >= (int)(44 / tempo))
            {
                if (Authority)
                {
                    Vector2 dir = AimAngle.ToRotationVector2();
                    if (prof.Hazard == TrialsHazardKind.Lance || IsPriority)
                        FireHazard(TrialsHazardKind.Lance, NPC.Center, Vector2.Zero, dmg, 22, AimAngle);
                    else
                    {
                        int count = IsChampion ? 3 : 2;
                        for (int i = 0; i < count; i++)
                        {
                            float spread = (i - (count - 1) * 0.5f) * 0.16f;
                            FireHazard(TrialsHazardKind.Bolt, NPC.Center, dir.RotatedBy(spread) * 8.2f, dmg, 8, 0f);
                        }
                    }
                }
                if (!Main.dedServ) BattleEffects.Play(prof.CastCue, NPC.Center, 0.5f);
                SwitchState(2);
            }
        }
        else
        {
            NPC.velocity *= 0.92f;
            if (Timer >= 22) SwitchState(0);
        }
    }

    private void RunAerodiver(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        if (State == 0)
        {
            // Hover above target / room tier
            Vector2 perch = new(
                MathHelper.Clamp(target.Center.X + (OrderIndex % 2 == 0 ? -90f : 90f), sys.Anchor.X - 280f, sys.Anchor.X + 280f),
                sys.Anchor.Y - 155f);
            Vector2 delta = perch - NPC.Center;
            NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) * Math.Min(6.5f * tempo, delta.Length() * 0.14f), 0.12f);
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (Timer >= (int)(66 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity *= 0.78f;
            if (Timer == 4 && Authority && prof.Twist == TrialsTwist.SolarDive)
                FireHazard(TrialsHazardKind.MortarZone, target.Bottom, Vector2.Zero, dmg, 42, 74f);
            if (Timer >= (int)(40 / tempo))
            {
                NPC.velocity = AimAngle.ToRotationVector2() * (11.5f * tempo);
                if (!Main.dedServ) BattleEffects.Play("Boost", NPC.Center, 0.55f);
                SwitchState(2);
            }
        }
        else if (State == 2)
        {
            NPC.velocity *= 0.985f;
            if (prof.Twist == TrialsTwist.LightningTrail && Timer % 8 == 0 && Authority)
                FireHazard(TrialsHazardKind.Lance, NPC.Center, Vector2.Zero, dmg, 24, MathHelper.PiOver2);
            if (Timer >= 24)
            {
                if (Authority) FireHazard(TrialsHazardKind.ShockRing, NPC.Center, Vector2.Zero, dmg, 14, 84f);
                if (!Main.dedServ) BattleEffects.Play("Landing", NPC.Center, 0.5f);
                SwitchState(3); // Exposed punish recovery!
            }
        }
        else if (State == 3)
        {
            NPC.velocity *= 0.86f;
            if (Timer >= 52) SwitchState(0);
        }
        else SwitchState(0);
    }

    private void RunJuggernaut(TrialsSystem sys, TrialsProfile prof, Player target, Vector2 goal, bool huntingCore, float tempo, int dmg)
    {
        if (State == 0)
        {
            StepGroundToward(goal, (IsChampion ? 2.2f : 1.75f) * tempo);
            if (huntingCore && Vector2.Distance(NPC.Center, sys.FocusPos) < 76f && Timer >= 55)
            {
                AimAngle = (sys.FocusPos - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
            else if (Timer >= (int)(92 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity.X *= 0.78f;
            NPC.direction = MathF.Cos(AimAngle) >= 0 ? 1 : -1;
            if (Timer >= (int)(50 / tempo))
            {
                if (Authority)
                {
                    if (huntingCore && Vector2.Distance(NPC.Center, sys.FocusPos) < 92f)
                        sys.DamageFocus(IsChampion ? 14 : 9, NPC.Center);
                    else if (prof.Twist == TrialsTwist.TrenchTank && IsChampion)
                        FireHazard(TrialsHazardKind.Lance, NPC.Center - Vector2.UnitY * 10f, Vector2.Zero, dmg + 4, 34, NPC.direction > 0 ? 0f : MathHelper.Pi);
                    else if (prof.Hazard == TrialsHazardKind.MagmaGeyser)
                        FireHazard(TrialsHazardKind.MagmaGeyser, target.Bottom, Vector2.Zero, dmg, 40, 150f);
                    else if (prof.Hazard == TrialsHazardKind.MirePool)
                        FireHazard(TrialsHazardKind.MirePool, target.Bottom, Vector2.Zero, dmg, 34, 72f);
                    else
                        FireHazard(TrialsHazardKind.MortarZone, target.Bottom, Vector2.Zero, dmg, 46, 86f);
                }
                if (!Main.dedServ) BattleEffects.Play(prof.ImpactCue, NPC.Center, 0.58f);
                SwitchState(2);
            }
        }
        else
        {
            NPC.velocity.X *= 0.85f;
            if (Timer >= 28) SwitchState(0);
        }
    }

    private void RunStalker(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        if (State == 0)
        {
            // Orbit silently then enter submerge/blink
            Vector2 flank = target.Center + new Vector2((OrderIndex % 2 == 0 ? -160f : 160f), -42f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, (flank - NPC.Center).SafeNormalize(Vector2.Zero) * 4.6f * tempo, 0.1f);
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (Timer >= (int)(54 / tempo))
                SwitchState(4);
        }
        else if (State == 4)
        {
            // Submerge / smoke-blink reposition
            NPC.velocity *= 0.84f;
            if (Timer == 16 && Authority)
            {
                Vector2 slot = sys.PickRoomSlot((OrderIndex + Main.rand.Next(1, 5)) % 6);
                NPC.Center = slot - Vector2.UnitY * 26f;
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                NPC.netUpdate = true;
            }
            if (Timer >= 28)
            {
                if (!Main.dedServ) BattleEffects.Play("Blink", NPC.Center, 0.42f);
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            // Bright glint / ripple telegraph
            NPC.velocity *= 0.75f;
            AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            NPC.direction = MathF.Cos(AimAngle) >= 0 ? 1 : -1;
            if (Timer >= (int)(36 / tempo))
            {
                if (prof.Twist == TrialsTwist.AbyssalLunge && Authority)
                    FireHazard(TrialsHazardKind.JawLunge, target.Bottom, Vector2.Zero, dmg, 34, 128f);
                else if (prof.Hazard == TrialsHazardKind.RiftSlash && Authority)
                    FireHazard(TrialsHazardKind.RiftSlash, target.Center, Vector2.Zero, dmg, 32, AimAngle);

                NPC.velocity = AimAngle.ToRotationVector2() * (10.2f * tempo);
                if (!Main.dedServ) BattleEffects.Play("Cleave", NPC.Center, 0.5f);
                SwitchState(2);
            }
        }
        else if (State == 2)
        {
            NPC.velocity *= 0.94f;
            if (Timer >= 20) SwitchState(3);
        }
        else
        {
            // Surfaced punish window
            NPC.velocity *= 0.84f;
            if (Timer >= 44) SwitchState(0);
        }
    }

    private void RunPsychic(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        float orbit = (Main.GameUpdateCount * 0.024f) + OrderIndex * 1.9f;
        Vector2 hover = sys.Anchor + new Vector2(MathF.Cos(orbit) * 180f, -95f + MathF.Sin(orbit * 1.4f) * 44f);
        if (State == 0)
        {
            NPC.velocity = Vector2.Lerp(NPC.velocity, (hover - NPC.Center).SafeNormalize(Vector2.Zero) * 3.8f * tempo, 0.09f);
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (Timer >= (int)(78 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity *= 0.82f;
            if (Timer >= (int)(44 / tempo))
            {
                if (Authority)
                {
                    if (prof.Hazard == TrialsHazardKind.BladeOrbit)
                    {
                        for (int i = -1; i <= 1; i++)
                            FireHazard(TrialsHazardKind.BladeOrbit, NPC.Center + new Vector2(i * 34f, -26f), Vector2.Zero, dmg, 38, target.whoAmI);
                    }
                    else if (prof.Hazard == TrialsHazardKind.ShockRing)
                    {
                        FireHazard(TrialsHazardKind.ShockRing, NPC.Center, Vector2.Zero, dmg, 26, 165f);
                    }
                    else
                    {
                        FireHazard(TrialsHazardKind.RiftSlash, target.Center, Vector2.Zero, dmg, 36, AimAngle + 0.55f);
                        if (IsChampion)
                            FireHazard(TrialsHazardKind.RiftSlash, target.Center, Vector2.Zero, dmg, 42, AimAngle - 0.55f);
                    }
                }
                if (!Main.dedServ) BattleEffects.Play(prof.CastCue, NPC.Center, 0.52f);
                SwitchState(2);
            }
        }
        else
        {
            NPC.velocity *= 0.9f;
            if (Timer >= 26) SwitchState(0);
        }
    }

    private void RunDrone(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        float t = Main.GameUpdateCount * 0.035f + OrderIndex * 2.1f;
        Vector2 slot = sys.Anchor + new Vector2(MathF.Cos(t) * 210f, -110f + MathF.Sin(t * 1.7f) * 38f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (slot - NPC.Center).SafeNormalize(Vector2.Zero) * 4.5f * tempo, 0.1f);
        NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        if (prof.Twist == TrialsTwist.MarkerlightLock)
        {
            // Paint cyan markerlight laser; if completed, fires an Azure railgun Lance!
            if (State == 0)
            {
                if (Timer >= (int)(72 / tempo))
                {
                    AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                    _markerTicks = 0;
                    SwitchState(1);
                }
            }
            else if (State == 1)
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                _markerTicks++;
                if (Timer >= 72)
                {
                    if (Authority)
                        FireHazard(TrialsHazardKind.Lance, NPC.Center, Vector2.Zero, dmg + 3, 20, AimAngle);
                    if (!Main.dedServ) BattleEffects.Play("Las", NPC.Center, 0.58f);
                    SwitchState(0);
                }
            }
            else SwitchState(0);
        }
        else
        {
            if (State == 0 && Timer >= (int)(86 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
            else if (State == 1 && Timer >= 32)
            {
                if (Authority)
                    FireHazard(TrialsHazardKind.Bolt, NPC.Center, AimAngle.ToRotationVector2() * 7.8f, dmg, 6, 0f);
                if (!Main.dedServ) BattleEffects.Play("Servo", NPC.Center, 0.42f);
                SwitchState(0);
            }
        }
    }

    private void RunScrapRig(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        if (State == 0)
        {
            // Pick lane side and rev engine
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.velocity.X *= 0.85f;
            if (Timer >= (int)(44 / tempo))
            {
                AimAngle = NPC.direction > 0 ? 0f : MathHelper.Pi;
                if (!Main.dedServ) BattleEffects.Play("Roar", NPC.Center, 0.55f);
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            // Telegraph revving lane stripe
            NPC.velocity.X *= 0.8f;
            if (Timer >= 36)
            {
                NPC.velocity.X = NPC.direction * (11.2f * tempo);
                if (!Main.dedServ) BattleEffects.Play("Boost", NPC.Center, 0.55f);
                SwitchState(2);
            }
        }
        else if (State == 2)
        {
            // Full ram across room lane, dropping scrap mortar halfway
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, NPC.direction * (11.2f * tempo), 0.2f);
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
            if (Timer == 22 && Authority)
                FireHazard(TrialsHazardKind.MortarZone, NPC.Bottom, Vector2.Zero, dmg, 40, 68f);
            bool hitEdge = NPC.collideX || Math.Abs(NPC.Center.X - sys.Anchor.X) > 295f || Timer >= 52;
            if (hitEdge)
            {
                NPC.velocity.X = -NPC.direction * 2.5f;
                if (!Main.dedServ) BattleEffects.Play("Hammer", NPC.Center, 0.55f);
                SwitchState(3); // Overheated engine stall!
            }
        }
        else if (State == 3)
        {
            // Exposed smoking stall window (1.45x damage taken)
            NPC.velocity.X *= 0.84f;
            if (Timer >= 78) SwitchState(0);
        }
        else SwitchState(0);
    }

    private void RunDuelist(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        if (State == 0)
        {
            StepGroundToward(target.Center, (IsChampion ? 4.3f : 3.6f) * tempo);
            if (Timer >= (int)(54 / tempo) && Vector2.Distance(NPC.Center, target.Center) < 300f)
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            NPC.velocity.X *= 0.78f;
            NPC.direction = MathF.Cos(AimAngle) >= 0 ? 1 : -1;
            int warn = (int)(36 / tempo);
            if (Timer >= warn)
            {
                int stance = _stance++ % 3;
                if (stance == 0)
                {
                    // Precision thrust corridor + dash
                    NPC.velocity = AimAngle.ToRotationVector2() * (10.5f * tempo);
                    if (Authority) FireHazard(TrialsHazardKind.Lance, NPC.Center, Vector2.Zero, dmg, 16, AimAngle);
                    if (!Main.dedServ) BattleEffects.Play("Cleave", NPC.Center, 0.56f);
                }
                else if (stance == 1)
                {
                    // Whirlwind shock ring
                    if (Authority) FireHazard(TrialsHazardKind.ShockRing, NPC.Center, Vector2.Zero, dmg, 18, 125f);
                    if (!Main.dedServ) BattleEffects.Play("Sonic", NPC.Center, 0.5f);
                }
                else
                {
                    // Cross-slash blades
                    if (Authority)
                    {
                        Vector2 dir = AimAngle.ToRotationVector2();
                        FireHazard(TrialsHazardKind.Bolt, NPC.Center, dir.RotatedBy(-0.22f) * 8.6f, dmg, 6, 0f);
                        FireHazard(TrialsHazardKind.Bolt, NPC.Center, dir * 9.2f, dmg, 6, 0f);
                        FireHazard(TrialsHazardKind.Bolt, NPC.Center, dir.RotatedBy(0.22f) * 8.6f, dmg, 6, 0f);
                    }
                    if (!Main.dedServ) BattleEffects.Play(prof.CastCue, NPC.Center, 0.52f);
                }
                SwitchState(2);
            }
        }
        else if (State == 2)
        {
            NPC.velocity.X *= 0.92f;
            if (Timer >= 22) SwitchState(_stance % 3 == 0 ? 3 : 0);
        }
        else
        {
            // Post-combo breath/expose window
            NPC.velocity.X *= 0.82f;
            if (Timer >= 50) SwitchState(0);
        }
    }

    private void RunTitanProxy(TrialsSystem sys, TrialsProfile prof, Player target, float tempo, int dmg)
    {
        Vector2 perch = sys.Anchor + new Vector2(0f, -96f + MathF.Sin(Main.GameUpdateCount * 0.03f) * 14f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (perch - NPC.Center) * 0.08f, 0.14f);
        NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;

        bool shielded = ShieldActiveNow();
        if (!shielded && State != 3)
        {
            // Void-Shield cracked -> cooling vent punish window!
            if (!Main.dedServ) BattleEffects.Play("Overload", NPC.Center, 0.65f);
            SwitchState(3);
            return;
        }

        if (State == 3)
        {
            // Exposed cooling vent phase (lasts until capacitors respawn in stage or 180 ticks)
            if (Timer >= 180 && shielded) SwitchState(0);
            if (Timer % 75 == 40 && Authority)
                FireHazard(TrialsHazardKind.ShockRing, NPC.Center, Vector2.Zero, dmg, 26, 175f);
            return;
        }

        if (State == 0)
        {
            if (Timer >= (int)(86 / tempo))
            {
                AimAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                SwitchState(1);
            }
        }
        else if (State == 1)
        {
            if (Timer >= 44)
            {
                if (Authority)
                {
                    FireHazard(TrialsHazardKind.Lance, NPC.Center, Vector2.Zero, dmg + 4, 24, AimAngle);
                    FireHazard(TrialsHazardKind.MortarZone, target.Bottom, Vector2.Zero, dmg, 48, 84f);
                }
                if (!Main.dedServ) BattleEffects.Play("Hammer", NPC.Center, 0.6f);
                SwitchState(0);
            }
        }
        else SwitchState(0);
    }

    private void FireHazard(TrialsHazardKind kind, Vector2 pos, Vector2 vel, int damage, int telegraph, float param)
    {
        if (!Authority) return;
        int packed = TrialsHazardProj.Pack(Faction, kind, IsChampion ? 1 : 0);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel,
            ModContent.ProjectileType<TrialsHazardProj>(), damage, 1f, Main.myPlayer,
            packed, telegraph, param);
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var sys = TrialsSystem.Instance;
        if (ShieldActiveNow())
        {
            modifiers.FinalDamage *= 0.22f;
        }
        else if (State == 3)
        {
            modifiers.FinalDamage *= 1.45f;
        }

        // Deathwatch Adaptive Aspect (mild reward for matching style, never hard-walls any build)
        if (sys != null && sys.Active && sys.Profile.Twist == TrialsTwist.AdaptiveAspect)
        {
            bool match = sys.WarpAspect switch
            {
                0 => modifiers.DamageType.CountsAsClass(DamageClass.Melee),
                1 => modifiers.DamageType.CountsAsClass(DamageClass.Ranged),
                _ => modifiers.DamageType.CountsAsClass(DamageClass.Magic) || modifiers.DamageType.CountsAsClass(DamageClass.Summon)
            };
            modifiers.FinalDamage *= match ? 1.38f : 0.85f;
        }
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        => TrialsSystem.Instance?.OnTrialFoeDamaged(NPC, player, damageDone);

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        Player owner = (uint)projectile.owner < Main.maxPlayers && Main.player[projectile.owner].active
            ? Main.player[projectile.owner] : null;
        TrialsSystem.Instance?.OnTrialFoeDamaged(NPC, owner, damageDone);
    }

    public override bool PreKill()
    {
        if (Authority) TrialsSystem.Instance?.OnTrialNpcKilled(NPC, isObjective: false);
        return false; // Zero loot, coins, banners, or duplicate drops
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        TrialsProfile prof = TrialsCatalog.Get(Faction);
        if (NPC.life <= 0)
        {
            BattleEffects.Burst(NPC.Center, prof.Palette.Accent, 12, 4.5f);
            BattleEffects.Sparks(NPC.Center, DustID.Smoke, 5, 3f);
        }
        else if (ShieldActiveNow())
        {
            BattleEffects.Sparks(NPC.Center, DustID.Electric, 3, 2.5f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return false;
        TrialsArt.DrawFoe(spriteBatch, this, screenPos);
        return false;
    }
}

/// <summary>
/// Destructible trial objective construct (Conduit, Totem, Forge Vent, Resonator, Spotter,
/// Blight Cyst, Rune-Seal, Dark Obelisk, Rift Anchor, Synapse Node, Reanimation Core, Capacitor, Warp Tear).
/// </summary>
public sealed class TrialsObjectiveNpc : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    internal int Packed => (int)NPC.ai[0];
    internal int Faction => Packed & 0x3F;
    internal TrialsObjKind Kind => (TrialsObjKind)((Packed >> 6) & 0x0F);
    internal TrialsFoeFlags Flags => (TrialsFoeFlags)((Packed >> 10) & 0x3F);
    internal int OrderNum => (Packed >> 16) & 0x07;

    internal int Age
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }

    internal int MaxTimer
    {
        get => (int)NPC.ai[2];
        set => NPC.ai[2] = value;
    }

    internal bool IsTrueCipher => (Flags & TrialsFoeFlags.TrueCipher) != 0;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    internal static int Pack(int faction, TrialsObjKind kind, TrialsFoeFlags flags = TrialsFoeFlags.None, int orderNum = 0)
        => (faction & 0x3F) | (((int)kind & 0x0F) << 6) | (((int)flags & 0x3F) << 10) | ((orderNum & 0x07) << 16);

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 34;
        NPC.height = 40;
        NPC.lifeMax = 220;
        NPC.damage = 0;
        NPC.defense = 6;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.value = 0f;
        NPC.npcSlots = 0.25f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override bool CheckActive() => !(TrialsSystem.Instance?.Active ?? false);

    public override void AI()
    {
        var sys = TrialsSystem.Instance;
        if (sys == null || !sys.Active || sys.Faction != Faction)
        {
            if (Authority)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        if (sys.AwayTicks > 0) return;

        NPC.velocity = Vector2.Zero;
        Age++;

        // Timed objective expiration (Reanimation Core revival / Blight Cyst burst / Plasma Meltdown)
        if (MaxTimer > 0 && Age >= MaxTimer && Authority)
        {
            sys.OnObjectiveExpired(NPC, Kind);
            NPC.life = 0;
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            return;
        }

        if (!Main.dedServ)
        {
            TrialsProfile prof = TrialsCatalog.Get(Faction);
            Lighting.AddLight(NPC.Center, prof.Palette.Accent.ToVector3() * 0.48f);
        }
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var sys = TrialsSystem.Instance;
        if (sys == null || !sys.Active) return;

        // Mechanists Ordered Circuit: enforce 1 -> 2 -> 3 order softly via heavy armor on out-of-order nodes
        if (sys.Profile.Twist == TrialsTwist.OrderedCircuit && OrderNum > 0)
        {
            int nextOrder = sys.LowestObjectiveOrder();
            if (OrderNum != nextOrder)
                modifiers.FinalDamage *= 0.14f;
            else
                modifiers.FinalDamage *= 1.25f;
        }
    }

    public override bool PreKill()
    {
        if (Authority) TrialsSystem.Instance?.OnTrialNpcKilled(NPC, isObjective: true);
        return false; // Zero loot/coins
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        TrialsProfile prof = TrialsCatalog.Get(Faction);
        if (NPC.life <= 0)
        {
            BattleEffects.Play("Shield", NPC.Center, 0.52f);
            BattleEffects.Burst(NPC.Center, prof.Palette.Accent, 14, 5f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return false;
        TrialsArt.DrawObjective(spriteBatch, this, screenPos);
        return false;
    }
}
