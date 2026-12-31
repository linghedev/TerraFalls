using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum FusilladeCasingKind : byte
{
    None,
    BrassRifle,
    CrimsonShell,
    SpentCell,
    HeavyBrass,
    CopperPin,
    RailSleeve
}

public enum FusilladeMuzzleKind : byte
{
    None,
    AmberRifle,
    ShotgunBlast,
    FlamerJet,
    CrimsonLas,
    StormTwin,
    ToxinNeedle,
    CyanArc,
    RotaryGatling,
    ThermalCulverin,
    AzurePulse,
    VioletGrav,
    RailDischarge
}

public sealed class FusilladePlayer : ModPlayer
{
    public const int MaxSightStacks = 3;
    public const int MaxRailCapacitor = 3;
    public const float MaxRotaryHeat = 100f;

    // Active gun visual recoil, climb, slide & muzzle flash
    public int HeldGunId;
    public float RecoilKick;
    public float RecoilClimb;
    public float SlideOffset;
    public bool BarrelToggle;

    public int MuzzleTicks;
    public int MuzzleMax;
    public Vector2 MuzzlePos;
    public Vector2 MuzzleDir;
    public FusilladeMuzzleKind MuzzleKind;
    public float MuzzleScale;

    // Weapon-specific tactical resources (transient, never saved)
    public int AltCooldown;
    public int AltCooldownMax;

    // 46: Trench Autogun Suppressive Sight stacks
    public int SightStacks;
    public int SightDecayTimer;

    // 52: Galvanic Pylon FIFO serial
    public int PylonSerial;

    // 53: Rotary Assault Cannon spin-up & barrel heat
    public float RotarySpin;
    public float RotaryAngle;
    public float RotaryHeat;
    public int RotarySpinHold;
    public int RotaryShotCount;

    // 56: Graviton Singularity FIFO serial
    public int GravSerial;

    // 57: Twin-Rail Siege Marksman capacitor banks
    public int RailBanks;
    public int RailDecayTimer;

    public bool AltReady => AltCooldown <= 0;

    public void StartAltCooldown(int ticks)
    {
        AltCooldown = Math.Max(AltCooldown, ticks);
        AltCooldownMax = Math.Max(1, ticks);
    }

    public void RegisterShot(
        int gunId,
        Vector2 muzzle,
        Vector2 dir,
        FusilladeMuzzleKind muzzleKind,
        float kick,
        float climb,
        float flashScale,
        int flashTicks,
        FusilladeCasingKind casing,
        bool heavyCasing = false)
    {
        HeldGunId = gunId;
        Vector2 norm = dir.SafeNormalize(Vector2.UnitX * Player.direction);
        RecoilKick = Math.Clamp(RecoilKick * 0.4f + kick, 0f, 1.45f);
        RecoilClimb = Math.Clamp(RecoilClimb * 0.45f + climb, 0f, 0.28f);
        SlideOffset = 1f;
        BarrelToggle = !BarrelToggle;

        MuzzlePos = muzzle;
        MuzzleDir = norm;
        MuzzleKind = muzzleKind;
        MuzzleScale = flashScale;
        MuzzleMax = Math.Max(2, flashTicks);
        MuzzleTicks = MuzzleMax;

        if (!Main.dedServ && casing != FusilladeCasingKind.None)
            FusilladeUtil.EjectCasing(Player, muzzle, norm, casing, heavyCasing);
    }

    public void AddSightStack()
    {
        if (SightStacks < MaxSightStacks)
            SightStacks++;
        SightDecayTimer = 300;
    }

    public int ConsumeSightStacks()
    {
        int count = SightStacks;
        SightStacks = 0;
        SightDecayTimer = 0;
        return count;
    }

    public void AddRailBank()
    {
        if (RailBanks < MaxRailCapacitor)
        {
            RailBanks++;
            if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
                BattleEffects.Play("Lock", Player.Center, 0.34f, 0.12f * RailBanks, 2);
        }
        RailDecayTimer = 420;
    }

    public int ConsumeRailBanks()
    {
        int banks = RailBanks;
        RailBanks = 0;
        RailDecayTimer = 0;
        return banks;
    }

    public void StepRotaryFire()
    {
        RotarySpin = Math.Clamp(RotarySpin + 0.16f, 0f, 1f);
        RotarySpinHold = 22;
        RotaryHeat = Math.Clamp(RotaryHeat + 6.5f, 0f, MaxRotaryHeat);
        RotaryShotCount++;
    }

    public float ConsumeRotaryHeat()
    {
        float h = RotaryHeat;
        RotaryHeat = 0f;
        RotarySpin *= 0.45f;
        return h;
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        int currentGun = Player.HeldItem?.ModItem is FusilladeGun fg ? fg.GunId : 0;
        if (currentGun != HeldGunId)
        {
            if (HeldGunId == 53 && currentGun != 53)
                RotarySpin *= 0.5f;
            HeldGunId = currentGun;
        }

        // Recoil & slide decay
        RecoilKick = RecoilKick > 0.005f ? RecoilKick * 0.72f : 0f;
        RecoilClimb = RecoilClimb > 0.002f ? RecoilClimb * 0.79f : 0f;
        SlideOffset = SlideOffset > 0.01f ? SlideOffset * 0.68f : 0f;

        if (MuzzleTicks > 0)
            MuzzleTicks--;

        // Alt-fire cooldown & subtle ready chime
        if (AltCooldown > 0)
        {
            AltCooldown--;
            if (AltCooldown == 0 && currentGun != 0 && Player.whoAmI == Main.myPlayer && !Main.dedServ)
            {
                BattleEffects.Play("Ready", Player.Center, 0.28f, 0.28f, 1);
            }
        }

        // 46 Sight stacks decay
        if (SightDecayTimer > 0)
        {
            SightDecayTimer--;
            if (SightDecayTimer == 0)
                SightStacks = 0;
        }

        // 53 Rotary spin & heat decay
        if (RotarySpinHold > 0)
        {
            RotarySpinHold--;
            RotaryAngle += 0.22f + RotarySpin * 0.52f;
        }
        else
        {
            RotarySpin = RotarySpin > 0.01f ? RotarySpin * 0.90f : 0f;
            RotaryAngle += RotarySpin * 0.35f;
            if (RotaryHeat > 0f)
                RotaryHeat = MathF.Max(0f, RotaryHeat - (currentGun == 53 ? 0.55f : 1.1f));
        }

        if (!Main.dedServ && currentGun == 53 && RotaryHeat >= 50f && Main.GameUpdateCount % (BattleEffects.Reduced ? 10 : 6) == 0)
        {
            Vector2 vent = Player.MountedCenter + new Vector2(Player.direction * 14f, -4f * Player.gravDir);
            var d = Dust.NewDustPerfect(vent, RotaryHeat >= 80f ? DustID.Torch : DustID.Smoke,
                new Vector2(-Player.direction * 0.9f, -1.4f * Player.gravDir), 90, default, 0.8f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }

        // 57 Rail capacitor decay
        if (RailDecayTimer > 0)
        {
            RailDecayTimer--;
            if (RailDecayTimer == 0)
                RailBanks = 0;
        }
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        HeldGunId = 0;
        RecoilKick = 0f;
        RecoilClimb = 0f;
        SlideOffset = 0f;
        MuzzleTicks = 0;
        MuzzleMax = 0;
        AltCooldown = 0;
        AltCooldownMax = 0;
        SightStacks = 0;
        SightDecayTimer = 0;
        RotarySpin = 0f;
        RotaryHeat = 0f;
        RotarySpinHold = 0;
        RotaryShotCount = 0;
        RailBanks = 0;
        RailDecayTimer = 0;
    }
}

/// <summary>
/// Per-NPC transient tactical marks applied and detonated by Fusillade weapons (47, 48, 49, 51, 52, 54, 55, 56).
/// Renders crisp 2x2 pixel-snapped status indicators without allocating per frame.
/// </summary>
public sealed class FusilladeNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public const int MaxNeedleStacks = 6;
    public const int MaxThermalStacks = 6;

    public int BuckshotShredTimer;   // 47: shattered by Breacher Slug
    public int FuelSoakTimer;        // 48: detonated by Ignition Flare
    public int OpticLockTimer;       // 49: amplified by Overload Beam
    public int ToxinNeedles;         // 51: ruptured by Catalyst Dart
    public int ToxinDecayTimer;
    public int ArcChargeTimer;       // 52: chains lightning with Ground-Rod Pylons
    public int ThermalStacks;        // 54: collapsed by Deflagration Pulse
    public int ThermalDecayTimer;
    public int MarkerlightTimer;     // 55: homing lock + crit/AP boost
    public int MarkerlightOwner = -1;
    public int GravWeightTimer;      // 56: heavy gravity drag + armor crush

    public void ApplyBuckshotShred(int ticks = 210) => BuckshotShredTimer = Math.Max(BuckshotShredTimer, ticks);
    public void ApplyFuelSoak(int ticks = 270) => FuelSoakTimer = Math.Max(FuelSoakTimer, ticks);
    public void ApplyOpticLock(int ticks = 240) => OpticLockTimer = Math.Max(OpticLockTimer, ticks);
    public void ApplyArcCharge(int ticks = 240) => ArcChargeTimer = Math.Max(ArcChargeTimer, ticks);
    public void ApplyGravWeight(int ticks = 180) => GravWeightTimer = Math.Max(GravWeightTimer, ticks);

    public void AddNeedleStack()
    {
        if (ToxinNeedles < MaxNeedleStacks)
            ToxinNeedles++;
        ToxinDecayTimer = 300;
    }

    public int ConsumeNeedleStacks()
    {
        int n = ToxinNeedles;
        ToxinNeedles = 0;
        ToxinDecayTimer = 0;
        return n;
    }

    public void AddThermalStack()
    {
        if (ThermalStacks < MaxThermalStacks)
            ThermalStacks++;
        ThermalDecayTimer = 270;
    }

    public int ConsumeThermalStacks()
    {
        int n = ThermalStacks;
        ThermalStacks = 0;
        ThermalDecayTimer = 0;
        return n;
    }

    public void ApplyMarkerlight(int ownerWhoAmI, int ticks = 360)
    {
        MarkerlightOwner = ownerWhoAmI;
        MarkerlightTimer = Math.Max(MarkerlightTimer, ticks);
    }

    public override void PostAI(NPC npc)
    {
        if (BuckshotShredTimer > 0) BuckshotShredTimer--;
        if (FuelSoakTimer > 0) FuelSoakTimer--;
        if (OpticLockTimer > 0) OpticLockTimer--;
        if (ArcChargeTimer > 0) ArcChargeTimer--;
        if (MarkerlightTimer > 0)
        {
            MarkerlightTimer--;
            if (MarkerlightTimer == 0) MarkerlightOwner = -1;
        }

        if (ToxinDecayTimer > 0)
        {
            ToxinDecayTimer--;
            if (ToxinDecayTimer == 0) ToxinNeedles = 0;
        }

        if (ThermalDecayTimer > 0)
        {
            ThermalDecayTimer--;
            if (ThermalDecayTimer == 0) ThermalStacks = 0;
        }

        if (GravWeightTimer > 0)
        {
            GravWeightTimer--;
            // Tactile heavy-gravity drag on non-boss enemies without clipping terrain
            if (!npc.boss && npc.knockBackResist > 0f && !npc.immortal)
            {
                npc.velocity.X *= 0.945f;
                if (!npc.noGravity && npc.velocity.Y < 8f)
                    npc.velocity.Y += 0.14f;
                else if (npc.noGravity && npc.velocity.Y < 4f)
                    npc.velocity.Y += 0.08f;
            }
        }

        if (Main.dedServ || BattleEffects.Reduced) return;

        if (FuelSoakTimer > 0 && Main.GameUpdateCount % 12 == 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Torch, 0f, -0.7f, 80, default, 0.75f);
            d.noGravity = true;
            d.noLight = true;
        }
        else if (ThermalStacks >= 3 && Main.GameUpdateCount % 10 == 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Flare, 0f, -1.2f, 60, default, 0.85f);
            d.noGravity = true;
            d.noLight = true;
        }
        else if (ArcChargeTimer > 0 && Main.GameUpdateCount % 14 == 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Electric, 0f, 0f, 80, default, 0.7f);
            d.noGravity = true;
            d.noLight = true;
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active || npc.life <= 0) return;

        Vector2 top = new(npc.Center.X, npc.Top.Y - 10f);
        float flash = BattleEffects.Flash;
        Texture2D px = TextureAssets.MagicPixel.Value;

        // 55: Azure Markerlight Reticle (high-priority readable lock)
        if (MarkerlightTimer > 0)
        {
            float r = MathF.Max(14f, MathF.Min(34f, MathF.Max(npc.width, npc.height) * 0.56f));
            Color col = new Color(76, 224, 255) * (0.78f + 0.22f * flash);
            Color ink = new Color(16, 22, 34) * 0.88f;
            Vector2 c = ArsenalFx.Snap2(npc.Center) - screenPos;
            DrawCornerTick(spriteBatch, px, c + new Vector2(-r, -r), 1, 1, ink, col);
            DrawCornerTick(spriteBatch, px, c + new Vector2(r, -r), -1, 1, ink, col);
            DrawCornerTick(spriteBatch, px, c + new Vector2(-r, r), 1, -1, ink, col);
            DrawCornerTick(spriteBatch, px, c + new Vector2(r, r), -1, -1, ink, col);
        }

        // 49: Crimson Optic Lock diamond
        if (OpticLockTimer > 0)
        {
            Vector2 c = ArsenalFx.Snap2(npc.Center) - screenPos;
            Color ink = new Color(24, 14, 18) * 0.88f;
            Color col = new Color(255, 68, 86) * (0.78f + 0.22f * flash);
            DrawUiBox(spriteBatch, px, c, 12f, 4f, ink);
            DrawUiBox(spriteBatch, px, c, 4f, 12f, ink);
            DrawUiBox(spriteBatch, px, c, 8f, 2f, col);
            DrawUiBox(spriteBatch, px, c, 2f, 8f, col);
        }

        // 51: Toxin Needle pips stacked above NPC
        if (ToxinNeedles > 0)
        {
            DrawPipRow(spriteBatch, px, top - screenPos, ToxinNeedles, new Color(18, 22, 24), new Color(116, 244, 126));
            top.Y -= 10f;
        }

        // 54: Thermal Instability pips stacked above NPC
        if (ThermalStacks > 0)
        {
            Color hot = ThermalStacks >= 4 ? new Color(255, 228, 124) : new Color(255, 92, 48);
            DrawPipRow(spriteBatch, px, top - screenPos, ThermalStacks, new Color(28, 14, 16), hot);
            top.Y -= 10f;
        }

        // 48: Fuel Soak drop marker
        if (FuelSoakTimer > 0)
        {
            Vector2 p = ArsenalFx.Snap2(top) - screenPos;
            DrawUiBox(spriteBatch, px, p, 8f, 8f, new Color(24, 16, 14));
            DrawUiBox(spriteBatch, px, p, 4f, 4f, new Color(255, 162, 46));
            top.Y -= 10f;
        }

        // 47: Buckshot Shred cracked-plate marker
        if (BuckshotShredTimer > 0)
        {
            Vector2 p = ArsenalFx.Snap2(top) - screenPos;
            DrawUiBox(spriteBatch, px, p, 10f, 6f, new Color(24, 16, 18));
            DrawUiBox(spriteBatch, px, p, 6f, 2f, new Color(244, 112, 62));
            top.Y -= 10f;
        }

        // 52: Galvanic Arc Charge dipole marker
        if (ArcChargeTimer > 0)
        {
            Vector2 p = ArsenalFx.Snap2(top) - screenPos;
            DrawUiBox(spriteBatch, px, p, 8f, 8f, new Color(14, 24, 34));
            DrawUiBox(spriteBatch, px, p, 4f, 4f, new Color(92, 240, 255));
        }

        // 56: Graviton downward chevrons beneath feet
        if (GravWeightTimer > 0)
        {
            Vector2 foot = ArsenalFx.Snap2(new Vector2(npc.Center.X, npc.Bottom.Y + 6f)) - screenPos;
            DrawUiBox(spriteBatch, px, foot, 14f, 6f, new Color(20, 16, 34) * 0.85f);
            DrawUiBox(spriteBatch, px, foot, 10f, 2f, new Color(162, 104, 255) * 0.9f);
        }
    }

    private static void DrawPipRow(SpriteBatch sb, Texture2D px, Vector2 center, int count, Color ink, Color fill)
    {
        float total = (count - 1) * 6f;
        Vector2 basePos = ArsenalFx.Snap2(center);
        for (int i = 0; i < count; i++)
        {
            Vector2 p = basePos + new Vector2(-total * 0.5f + i * 6f, 0f);
            DrawUiBox(sb, px, p, 6f, 6f, ink);
            DrawUiBox(sb, px, p, 2f, 2f, fill);
        }
    }

    private static void DrawCornerTick(SpriteBatch sb, Texture2D px, Vector2 corner, int sx, int sy, Color ink, Color fill)
    {
        DrawUiBox(sb, px, corner + new Vector2(sx * 3f, 0f), 8f, 4f, ink);
        DrawUiBox(sb, px, corner + new Vector2(0f, sy * 3f), 4f, 8f, ink);
        DrawUiBox(sb, px, corner + new Vector2(sx * 3f, 0f), 6f, 2f, fill);
        DrawUiBox(sb, px, corner + new Vector2(0f, sy * 3f), 2f, 6f, fill);
    }

    private static void DrawUiBox(SpriteBatch sb, Texture2D px, Vector2 pos, float w, float h, Color color)
    {
        sb.Draw(px, pos, new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f, 0.5f), new Vector2(w, h), SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Tinted bouncing shell casing / power cell / rail sleeve dust using existing Brass.png backing texture.
/// </summary>
public sealed class FusilladeCasingDust : ModDust
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    public override void OnSpawn(Dust dust)
    {
        dust.frame = new Rectangle(0, 0, 8, 6);
        dust.fadeIn = 0f;
        dust.noLight = true;
        dust.rotation = Main.rand.NextFloat(MathHelper.TwoPi);
    }

    public override bool Update(Dust dust)
    {
        dust.velocity.Y += 0.25f;
        dust.rotation += dust.velocity.X * 0.21f;

        if (dust.velocity.Y > 0f && Collision.SolidCollision(dust.position + dust.velocity, 5, 3))
        {
            if (dust.fadeIn >= 2f)
            {
                dust.active = false;
                return false;
            }
            dust.fadeIn += 1f;
            dust.velocity *= new Vector2(0.60f, -0.45f);
            if (dust.fadeIn == 1f && !BattleEffects.Reduced && dust.scale >= 1.05f)
            {
                var glint = Dust.NewDustPerfect(dust.position, DustID.GoldCoin, -Vector2.UnitY * 1.0f, 90, default, 0.48f);
                glint.noGravity = true;
                glint.noLight = true;
            }
        }

        dust.position += dust.velocity;
        dust.alpha += 4;
        if (dust.alpha >= 238)
            dust.active = false;
        return false;
    }
}

internal static class FusilladeUtil
{
    internal static int ActiveTrial =>
        Main.netMode == NetmodeID.SinglePlayer && ProvingGround.Range != null ? ProvingGround.Range.Trial : 0;

    internal static bool CanTargetNpc(NPC npc, int trial = -1, bool allowDummy = false)
    {
        if (npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.dontTakeDamage)
            return false;
        if (npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        if (npc.type == NPCID.TargetDummy)
            return allowDummy;
        if (npc.immortal)
            return false;

        int t = trial >= 0 ? trial : ActiveTrial;
        if (t != 0 && npc.TryGetGlobalNPC<BattleOrigin>(out var origin) && origin.Trial != t)
            return false;

        return true;
    }

    internal static int FindNearestNpc(Vector2 origin, float maxRange, int excludeNpc = -1, bool requireLos = true, bool preferMarkedByOwner = false, int ownerWhoAmI = -1)
    {
        int trial = ActiveTrial;
        int best = -1;
        float bestScore = maxRange * maxRange;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpc || !CanTargetNpc(npc, trial))
                continue;
            float distSq = Vector2.DistanceSquared(origin, npc.Center);
            if (distSq > maxRange * maxRange)
                continue;
            if (requireLos && !Collision.CanHitLine(origin, 2, 2, npc.position, npc.width, npc.height))
                continue;

            float score = distSq;
            if (preferMarkedByOwner && ownerWhoAmI >= 0)
            {
                var fn = npc.GetGlobalNPC<FusilladeNpc>();
                if (fn.MarkerlightTimer > 0 && fn.MarkerlightOwner == ownerWhoAmI)
                    score *= 0.25f;
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = npc.whoAmI;
            }
        }
        return best;
    }

    internal static void EjectCasing(Player p, Vector2 muzzle, Vector2 dir, FusilladeCasingKind kind, bool heavy)
    {
        if (Main.dedServ || kind == FusilladeCasingKind.None) return;

        Vector2 breech = muzzle - dir * 18f - Vector2.UnitY * (3f * p.gravDir);
        Vector2 ejection = new(
            -p.direction * Main.rand.NextFloat(1.5f, heavy ? 3.9f : 3.0f),
            Main.rand.NextFloat(heavy ? -5.8f : -4.8f, -3.2f) * p.gravDir
        );

        Color tint = kind switch
        {
            FusilladeCasingKind.CrimsonShell => new Color(214, 52, 48),
            FusilladeCasingKind.SpentCell => new Color(134, 232, 255),
            FusilladeCasingKind.CopperPin => new Color(224, 148, 72),
            FusilladeCasingKind.RailSleeve => new Color(172, 212, 238),
            FusilladeCasingKind.HeavyBrass => new Color(246, 206, 84),
            _ => new Color(236, 198, 96)
        };

        var d = Dust.NewDustPerfect(breech, ModContent.DustType<FusilladeCasingDust>(), ejection, 0, tint, heavy ? 1.15f : 0.96f);
        d.noLight = true;

        // Subtle breech wisp on spent energy cells / rail sleeves
        if (!BattleEffects.Reduced && kind is FusilladeCasingKind.SpentCell or FusilladeCasingKind.RailSleeve)
        {
            var wisp = Dust.NewDustPerfect(breech, DustID.Smoke, ejection * 0.35f - Vector2.UnitY * 0.6f, 110, default, 0.72f);
            wisp.noGravity = true;
            wisp.noLight = true;
        }
    }

    internal static Vector2 SafeMuzzle(Player player, Vector2 aimDir, float forwardLen, float verticalOffset)
    {
        Vector2 origin = player.MountedCenter;
        Vector2 perp = new(-aimDir.Y, aimDir.X);
        Vector2 muzzle = origin + aimDir * forwardLen - perp * (player.direction * player.gravDir * verticalOffset);
        if (Collision.CanHitLine(origin, 2, 2, muzzle, 2, 2))
            return muzzle;
        return origin + aimDir * MathF.Min(12f, forwardLen * 0.4f);
    }
}
