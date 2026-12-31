using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

using Warhammer40kMod.Common.Ascension;

namespace Warhammer40kMod.Content.Trophies;

/// <summary>
/// Client-side cached references to existing project transparent PNG textures used by the Three Fronts trophy weapons.
/// Zero textures are created at runtime and nothing is requested on dedicated servers.
/// </summary>
public sealed class TrophyAssets : ModSystem
{
    internal static Asset<Texture2D> WarpStaffTex;
    internal static Asset<Texture2D> MirrorShardTex;
    internal static Asset<Texture2D> SonicBlasterTex;
    internal static Asset<Texture2D> SporeNestTex;
    internal static Asset<Texture2D> BlightBudTex;
    internal static Asset<Texture2D> StormLanceTex;
    internal static Asset<Texture2D> PowerSwordTex;

    public override void Load()
    {
        if (Main.dedServ) return;
        WarpStaffTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Weapons/WarpStaff");
        MirrorShardTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/NPCs/Bosses/MirrorShard");
        SonicBlasterTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Weapons/SonicBlaster");
        SporeNestTex = ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/SporeNest");
        BlightBudTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/NPCs/Bosses/BlightBud");
        StormLanceTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Weapons/StormLance");
        PowerSwordTex = ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Weapons/PowerSword");
    }

    public override void Unload()
    {
        WarpStaffTex = null;
        MirrorShardTex = null;
        SonicBlasterTex = null;
        SporeNestTex = null;
        BlightBudTex = null;
        StormLanceTex = null;
        PowerSwordTex = null;
    }

    internal static Texture2D Ready(Asset<Texture2D> asset) =>
        Main.dedServ || asset == null ? null : asset.Value;
}

/// <summary>
/// Transient per-player rhythm, counter, and recoil state for the three chapter signature weapons.
/// Never writes to player save data; all fields cleanly reset on death, respawn, and world entry.
/// </summary>
public sealed class TrophyPlayer : ModPlayer
{
    public const int MaxOathSurgeTicks = 150;

    // VigilPrism transient feedback, deterministic FIFO serial & per-shot anti-stacking budget
    public int MirrorSerial;
    public int VigilShotSerial;
    public int VigilCastFlash;
    public int VigilMirrorCooldown;
    private readonly int[] _vigilShotStamp = new int[Main.maxNPCs + 1];
    private readonly float[] _vigilShotUsed = new float[Main.maxNPCs + 1];

    // BroodMortar transient recoil, detonation pulse & FIFO serial
    public int PodSerial;
    public float MortarRecoil;
    public int MortarFlashTicks;
    public Vector2 MortarMuzzlePos;
    public Vector2 MortarMuzzleDir;

    // OathGlaive melee combo cadence & catch-empowered Oath Surge
    public int OathComboStep;
    public int OathComboWindow;
    public int OathSurgeTicks;
    public int OathRecallCueTicks;

    public bool HasOathSurge => OathSurgeTicks > 0;

    public void GrantOathSurge()
    {
        OathSurgeTicks = MaxOathSurgeTicks;
        OathRecallCueTicks = 16;
    }

    public int ConsumeOathSwing(out bool empowered)
    {
        if (OathSurgeTicks > 0)
        {
            OathSurgeTicks = 0;
            OathComboStep = 0;
            OathComboWindow = 56;
            empowered = true;
            return 2;
        }

        empowered = false;
        int step = OathComboWindow > 0 ? OathComboStep : 0;
        OathComboStep = (step + 1) % 2;
        OathComboWindow = 56;
        return step;
    }

    public void RegisterMortarFire(Vector2 muzzle, Vector2 dir)
    {
        MortarRecoil = 1f;
        MortarFlashTicks = 6;
        MortarMuzzlePos = muzzle;
        MortarMuzzleDir = dir.SafeNormalize(Vector2.UnitX * Player.direction);
    }

    internal float GetVigilShotRemaining(int shotId, int npcIndex, float cap)
    {
        if (shotId <= 0 || npcIndex < 0 || npcIndex >= _vigilShotStamp.Length)
            return cap;
        float used = _vigilShotStamp[npcIndex] == shotId ? _vigilShotUsed[npcIndex] : 0f;
        return MathF.Max(0f, cap - used);
    }

    internal void RecordVigilShotUsage(int shotId, int npcIndex, float amount)
    {
        if (shotId <= 0 || amount <= 0f || npcIndex < 0 || npcIndex >= _vigilShotStamp.Length)
            return;
        if (_vigilShotStamp[npcIndex] != shotId)
        {
            _vigilShotStamp[npcIndex] = shotId;
            _vigilShotUsed[npcIndex] = amount;
        }
        else
        {
            _vigilShotUsed[npcIndex] += amount;
        }
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        if (VigilCastFlash > 0) VigilCastFlash--;
        if (VigilMirrorCooldown > 0) VigilMirrorCooldown--;

        if (MortarRecoil > 0.01f) MortarRecoil *= 0.78f;
        else MortarRecoil = 0f;
        if (MortarFlashTicks > 0) MortarFlashTicks--;

        if (OathRecallCueTicks > 0) OathRecallCueTicks--;

        bool holdingGlaive = Player.HeldItem?.ModItem is OathGlaive;
        if (!holdingGlaive || Player.CCed || Player.noItems)
        {
            OathComboStep = 0;
            OathComboWindow = 0;
        }
        else if (OathComboWindow > 0)
        {
            OathComboWindow--;
            if (OathComboWindow == 0) OathComboStep = 0;
        }

        if (OathSurgeTicks > 0)
        {
            OathSurgeTicks--;
            if (!Main.dedServ && holdingGlaive && OathSurgeTicks % (BattleEffects.Reduced ? 8 : 5) == 0)
            {
                Vector2 pt = Player.MountedCenter + new Vector2(Player.direction * 10f, -8f * Player.gravDir);
                ArsenalFx.DirectionalSparks(pt, -Vector2.UnitY, DustID.GoldFlame, 1, 2.1f, 0.8f, 0.85f);
            }
        }
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        VigilCastFlash = 0;
        VigilMirrorCooldown = 0;
        Array.Clear(_vigilShotStamp, 0, _vigilShotStamp.Length);
        Array.Clear(_vigilShotUsed, 0, _vigilShotUsed.Length);
        MortarRecoil = 0f;
        MortarFlashTicks = 0;
        OathComboStep = 0;
        OathComboWindow = 0;
        OathSurgeTicks = 0;
        OathRecallCueTicks = 0;
    }
}

/// <summary>
/// Renders distinct layered combat silhouettes for VigilPrism, BroodMortar, and idle OathGlaive
/// using existing transparent project textures + 2x2 pixel-snapped C# overlays.
/// </summary>
public sealed class TrophyWeaponLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is VigilPrism or BroodMortar or OathGlaive;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is VigilPrism)
        {
            DrawHeldVigilPrism(ref drawInfo, p);
        }
        else if (p.HeldItem?.ModItem is BroodMortar)
        {
            DrawHeldBroodMortar(ref drawInfo, p);
        }
        else if (p.HeldItem?.ModItem is OathGlaive)
        {
            DrawHeldOathGlaive(ref drawInfo, p);
        }
    }

    private static void DrawHeldVigilPrism(ref PlayerDrawSet drawInfo, Player p)
    {
        if (p.itemAnimation <= 0) return;

        var state = p.GetModPlayer<TrophyPlayer>();
        float aimAngle = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
        Vector2 dir = aimAngle.ToRotationVector2();
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float castPulse = state.VigilCastFlash > 0 ? state.VigilCastFlash / 8f : 0f;
        Vector2 anchor = hand + dir * (16f - castPulse * 4f);

        Color lit = Lighting.GetColor((int)(anchor.X / 16f), (int)(anchor.Y / 16f));
        Color staffTint = Color.Lerp(lit, new Color(172, 232, 255), 0.35f);
        Vector2 tip = hand + dir * (44f - castPulse * 3f);
        ArmorySprites.AtMuzzle(drawInfo.DrawDataCache, 108, tip, aimAngle, p.direction * p.gravDir < 0, staffTint, 38f);
        // Crisp 2x2 golden prism focus diamond at staff tip
        float flash = BattleEffects.Flash;
        Color coreCol = (castPulse > 0.2f ? TrophyArt.VigilCore : TrophyArt.VigilCyan) * (0.75f + 0.25f * flash);
        AddPixelBox(drawInfo.DrawDataCache, tip, 10f, 4f, TrophyArt.InkDark * 0.9f);
        AddPixelBox(drawInfo.DrawDataCache, tip, 4f, 10f, TrophyArt.InkDark * 0.9f);
        AddPixelBox(drawInfo.DrawDataCache, tip, 6f, 2f, coreCol);
        AddPixelBox(drawInfo.DrawDataCache, tip, 2f, 6f, coreCol);
    }

    private static void DrawHeldBroodMortar(ref PlayerDrawSet drawInfo, Player p)
    {
        var state = p.GetModPlayer<TrophyPlayer>();
        bool firing = p.itemAnimation > 0;

        // Compact local-only spore-pod counter above player when pods are armed
        if (p.whoAmI == Main.myPlayer)
        {
            int podCount = BroodMortar.CountActivePods(p, out int ripeCount);
            if (podCount > 0)
            {
                Vector2 pipBase = p.MountedCenter - Vector2.UnitY * (p.gravDir * 36f);
                float totalW = (podCount - 1) * 10f;
                for (int i = 0; i < podCount; i++)
                {
                    bool ripe = i < ripeCount;
                    Vector2 pip = pipBase + new Vector2(-totalW * 0.5f + i * 10f, 0f);
                    AddPixelBox(drawInfo.DrawDataCache, pip, 8f, 8f, TrophyArt.BroodInk);
                    AddPixelBox(drawInfo.DrawDataCache, pip, 4f, 4f,
                        ripe ? TrophyArt.BroodAcidBright : TrophyArt.BroodCrimson);
                }
            }
        }

        if (!firing) return;

        float aimAngle = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
        Vector2 dir = aimAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float kick = state.MortarRecoil * 9f;
        Vector2 bodyPos = hand + dir * (14f - kick) - perp * (p.direction * p.gravDir * 2f);

        Color lit = Lighting.GetColor((int)(bodyPos.X / 16f), (int)(bodyPos.Y / 16f));
        Color chitinTint = Color.Lerp(lit, new Color(216, 174, 224), 0.34f);
        ArmorySprites.AtCenter(drawInfo.DrawDataCache, 109, bodyPos, aimAngle, p.direction * p.gravDir < 0, chitinTint, .90f);
        // Brief toxic-acid mortar muzzle plume
        if (state.MortarFlashTicks > 0)
        {
            float prog = state.MortarFlashTicks / 6f;
            float flash = BattleEffects.Flash;
            Vector2 muzzle = state.MortarMuzzlePos;
            Vector2 mDir = state.MortarMuzzleDir;
            AddPixelSegment(drawInfo.DrawDataCache, muzzle, muzzle + mDir * (20f * prog + 6f), TrophyArt.BroodCrimson * (0.85f * prog), 10f * prog + 2f);
            AddPixelSegment(drawInfo.DrawDataCache, muzzle, muzzle + mDir * (14f * prog + 4f), TrophyArt.BroodAcidBright * (prog * flash), 4f * prog + 2f);
        }
    }

    private static void DrawHeldOathGlaive(ref PlayerDrawSet drawInfo, Player p)
    {
        // Hide idle held model while actively swinging or while thrown in flight
        if (p.ownedProjectileCounts[ModContent.ProjectileType<OathGlaiveSwingProj>()] > 0 ||
            p.ownedProjectileCounts[ModContent.ProjectileType<OathGlaiveThrowProj>()] > 0)
            return;

        var state = p.GetModPlayer<TrophyPlayer>();
        bool surge = state.HasOathSurge;
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float restAngle = p.direction >= 0 ? -0.58f : MathHelper.Pi + 0.58f;
        if (p.gravDir < 0f) restAngle = -restAngle;

        Vector2 dir = restAngle.ToRotationVector2();
        Vector2 pos = hand + dir * 10f;
        Color lit = Lighting.GetColor((int)(pos.X / 16f), (int)(pos.Y / 16f));
        Color ironGold = Color.Lerp(lit, surge ? TrophyArt.OathGoldBright : new Color(224, 214, 188), surge ? 0.45f : 0.24f);
        ArmorySprites.InHand(drawInfo.DrawDataCache, 107, pos, restAngle, p.direction * p.gravDir < 0, ironGold, .94f);
        // Flowing crimson purity seal & golden Oath Surge glint at the collar
        Vector2 collar = hand + dir * 16f;
        float sway = MathF.Sin(Main.GameUpdateCount * 0.14f) * 3f;
        AddPixelBox(drawInfo.DrawDataCache, collar, 6f, 6f, TrophyArt.InkDark);
        AddPixelBox(drawInfo.DrawDataCache, collar, 2f, 2f, TrophyArt.OathSealRed);
        AddPixelSegment(drawInfo.DrawDataCache, collar, collar + new Vector2(-p.direction * 9f, 8f * p.gravDir + sway), TrophyArt.OathSealRed, 2f);

        if (surge)
        {
            float flash = BattleEffects.Flash;
            Vector2 bladeTip = hand + dir * 36f;
            AddPixelBox(drawInfo.DrawDataCache, bladeTip, 12f, 2f, TrophyArt.OathGoldBright * (0.9f * flash));
            AddPixelBox(drawInfo.DrawDataCache, bladeTip, 2f, 12f, TrophyArt.OathGoldBright * (0.9f * flash));
        }
    }

    private static void AddPixelBox(System.Collections.Generic.List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(w * 0.5f) * 2f), MathF.Max(2f, MathF.Round(h * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }

    private static void AddPixelSegment(System.Collections.Generic.List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f || color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(from) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }
}
