using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed class OutridersScrapRigBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/RageCog";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.mount.SetMount(ModContent.MountType<OutridersScrapRigMount>(), player);
        player.buffTime[buffIndex] = 10;
    }
}

public sealed class OutridersJetSuitBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/PrismEye";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.mount.SetMount(ModContent.MountType<OutridersJetSuitMount>(), player);
        player.buffTime[buffIndex] = 10;
    }
}

public sealed class OutridersArtilleryBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/CeramiteBar";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}

/// <summary>
/// Rideable Armored Scrap Ram-Truck (Obtainable Machine #1).
/// Uses vanilla mount physics/networking; custom 2x2 pixel hull drawn via OutridersMachineBack/FrontLayer.
/// </summary>
public sealed class OutridersScrapRigMount : ModMount
{
    public override string Texture => "Warhammer40kMod/Assets/Walkers/Dreadnought";
    protected override string GetExtraTexture(MountTextureType textureType) =>
        textureType == MountTextureType.Back ? Texture : base.GetExtraTexture(textureType);

    public override void SetStaticDefaults()
    {
        var data = MountData;
        data.buff = ModContent.BuffType<OutridersScrapRigBuff>();
        data.spawnDust = DustID.Smoke;
        data.heightBoost = 22;
        data.fallDamage = 0f;
        data.runSpeed = 9.4f;
        data.dashSpeed = 12.2f;
        data.acceleration = 0.36f;
        data.jumpHeight = 14;
        data.jumpSpeed = 6.8f;
        data.constantJump = false;
        data.totalFrames = 10;
        data.playerYOffsets = new int[10];
        for (int i = 0; i < 10; i++) data.playerYOffsets[i] = 12;
        data.standingFrameCount = 1;
        data.standingFrameDelay = 12;
        data.runningFrameStart = 1;
        data.runningFrameCount = 6;
        data.runningFrameDelay = 4;
        data.inAirFrameStart = 3;
        data.inAirFrameCount = 1;
        data.inAirFrameDelay = 10;
        data.swimFrameCount = 1;
        data.swimFrameDelay = 10;
        data.idleFrameCount = 1;
        data.idleFrameDelay = 10;
        data.flyingFrameCount = 1;
        data.flyingFrameDelay = 10;
    }

    public override void SetMount(Player player, ref bool skipDust) => skipDust = true;
    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;
}

/// <summary>
/// Rideable Azure Jet Combat Suit (Obtainable Machine #2).
/// Agile hover-jet flight chassis with 2 synchronized orbiting Tactical Drones.
/// </summary>
public sealed class OutridersJetSuitMount : ModMount
{
    public override string Texture => "Warhammer40kMod/Assets/Walkers/Dreadnought";
    protected override string GetExtraTexture(MountTextureType textureType) =>
        textureType == MountTextureType.Back ? Texture : base.GetExtraTexture(textureType);

    public override void SetStaticDefaults()
    {
        var data = MountData;
        data.buff = ModContent.BuffType<OutridersJetSuitBuff>();
        data.spawnDust = DustID.Electric;
        data.heightBoost = 24;
        data.fallDamage = 0f;
        data.runSpeed = 8.4f;
        data.dashSpeed = 10.6f;
        data.acceleration = 0.44f;
        data.jumpHeight = 16;
        data.jumpSpeed = 7.4f;
        data.constantJump = true;
        data.totalFrames = 10;
        data.playerYOffsets = new int[10];
        for (int i = 0; i < 10; i++) data.playerYOffsets[i] = 8;
        data.standingFrameCount = 1;
        data.standingFrameDelay = 12;
        data.runningFrameStart = 1;
        data.runningFrameCount = 6;
        data.runningFrameDelay = 4;
        data.inAirFrameStart = 3;
        data.inAirFrameCount = 1;
        data.inAirFrameDelay = 10;
        data.swimFrameCount = 1;
        data.swimFrameDelay = 10;
        data.idleFrameCount = 1;
        data.idleFrameDelay = 10;
        data.flyingFrameCount = 1;
        data.flyingFrameDelay = 10;
    }

    public override void SetMount(Player player, ref bool skipDust) => skipDust = true;
    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;
}

/// <summary>
/// Drives active mechanics for the player's obtainable functional machines:
///   - Scrap Ram-Truck: plow ramming, Turbo Ram Surge, wheel/suspension animation.
///   - Azure Jet Combat Suit: vector hover-jet flight fuel, Vector Jet-Dash, linked escort drones.
///   - Siege Artillery Battery: Fire-for-Effect cooldown tracking.
/// </summary>
public sealed class OutridersMachinePlayer : ModPlayer
{
    internal bool InScrapRig => Player.mount.Active && Player.mount.Type == ModContent.MountType<OutridersScrapRigMount>();
    internal bool InJetSuit => Player.mount.Active && Player.mount.Type == ModContent.MountType<OutridersJetSuitMount>();

    internal float WheelSpin;
    internal float RigSquash;
    internal int TurboTicks;
    internal int TurboCooldown;
    internal int RecoilTicks;

    internal float JetFuel = 100f;
    internal bool Jetting;
    internal int DashTicks;
    internal int DashCooldown;
    internal int ArtilleryBarrageCooldown;

    private int _ramHitCooldown;
    private bool _wasAirborne;

    public override void ResetEffects()
    {
        Jetting = false;
    }

    public override void OnEnterWorld()
    {
        JetFuel = 100f;
        TurboTicks = TurboCooldown = RecoilTicks = DashTicks = DashCooldown = ArtilleryBarrageCooldown = 0;
        RigSquash = 0f;
    }

    public override void PostUpdateEquips()
    {
        if (InScrapRig)
        {
            Player.statDefense += 18;
            Player.noKnockback = true;
            Player.noFallDmg = true;
            Player.endurance += 0.08f;
        }
        else if (InJetSuit)
        {
            Player.statDefense += 16;
            Player.noFallDmg = true;
            Player.endurance += 0.06f;
        }
    }

    public override void PostUpdate()
    {
        if (TurboTicks > 0) TurboTicks--;
        if (TurboCooldown > 0) TurboCooldown--;
        if (RecoilTicks > 0) RecoilTicks--;
        if (DashTicks > 0) DashTicks--;
        if (DashCooldown > 0) DashCooldown--;
        if (ArtilleryBarrageCooldown > 0) ArtilleryBarrageCooldown--;
        if (_ramHitCooldown > 0) _ramHitCooldown--;
        RigSquash *= 0.8f;

        if (InScrapRig)
            UpdateScrapRig();
        else if (InJetSuit)
            UpdateJetSuit();
        else
            JetFuel = MathF.Min(100f, JetFuel + 1.5f);
    }

    private void UpdateScrapRig()
    {
        WheelSpin += Player.velocity.X * 0.14f;
        bool onGround = Player.velocity.Y == 0f;
        if (_wasAirborne && onGround)
        {
            RigSquash = 1f;
            if (!Main.dedServ)
                BattleEffects.Play("Step", Player.Bottom, 0.42f, -0.2f, 2);
        }
        _wasAirborne = !onGround;

        if (TurboTicks > 0)
        {
            Player.velocity.X = MathHelper.Lerp(Player.velocity.X, Player.direction * 14.2f, 0.25f);
            if (!Main.dedServ && TurboTicks % 2 == 0)
                BattleEffects.Sparks(Player.Bottom + new Vector2(-Player.direction * 28f, -38f), DustID.Torch, 2, 2.2f, 1.15f);
        }

        // Automatic front spiked-plow ram when driving at speed or during Turbo Surge
        if (Player.whoAmI == Main.myPlayer && _ramHitCooldown <= 0 && (MathF.Abs(Player.velocity.X) > 5.8f || TurboTicks > 0))
        {
            _ramHitCooldown = TurboTicks > 0 ? 10 : 16;
            int dmg = TurboTicks > 0 ? 115 : 68;
            Projectile.NewProjectile(
                Player.GetSource_FromThis(),
                Player.Bottom + new Vector2(Player.direction * 38f, -20f),
                Vector2.Zero,
                ModContent.ProjectileType<OutridersRigRamProj>(),
                dmg,
                TurboTicks > 0 ? 9f : 6f,
                Player.whoAmI,
                ai0: TurboTicks > 0 ? 1f : 0f);
        }
    }

    private void UpdateJetSuit()
    {
        bool onGround = Player.velocity.Y == 0f;

        // Smooth vector jet hover & climb when holding Jump in mid-air
        if (Player.controlJump && !onGround && JetFuel > 2f)
        {
            Jetting = true;
            JetFuel = MathF.Max(0f, JetFuel - 1.35f);
            float targetVy = Player.controlDown ? 2.5f : Player.controlUp ? -6.8f : -3.8f;
            Player.velocity.Y = MathHelper.Lerp(Player.velocity.Y, targetVy, 0.18f);
            if (!Main.dedServ && Main.GameUpdateCount % 3 == 0)
                BattleEffects.Sparks(Player.Center + new Vector2(-Player.direction * 14f, 6f), DustID.Electric, 1, 1.6f, 0.9f, Vector2.UnitY * 3f);
        }
        else
        {
            JetFuel = MathF.Min(100f, JetFuel + (onGround ? 2.8f : 0.65f));
            if (!onGround && Player.velocity.Y > 6.5f)
                Player.velocity.Y = 6.5f; // Controlled thruster glide descent
        }

        // Maintain 2 orbiting Tactical Linked Drones while piloting the Azure Jet Combat Suit
        if (Player.whoAmI == Main.myPlayer && Main.GameUpdateCount % 20 == 0)
        {
            int droneType = ModContent.ProjectileType<OutridersAllyDroneProj>();
            bool has0 = false, has1 = false;
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Player.whoAmI || p.type != droneType) continue;
                if ((int)p.ai[0] == 0) has0 = true;
                else has1 = true;
            }
            if (!has0)
                Projectile.NewProjectile(Player.GetSource_FromThis(), Player.Center + new Vector2(-46f, -34f), Vector2.Zero, droneType, 54, 2f, Player.whoAmI, 0f);
            if (!has1)
                Projectile.NewProjectile(Player.GetSource_FromThis(), Player.Center + new Vector2(46f, -34f), Vector2.Zero, droneType, 54, 2f, Player.whoAmI, 1f);
        }
    }

    internal bool TryTurboSurge()
    {
        if (!InScrapRig || TurboCooldown > 0) return false;
        TurboTicks = 28;
        TurboCooldown = 210; // 3.5s
        RecoilTicks = 8;
        Player.velocity.X = Player.direction * 14.5f;
        if (!Main.dedServ)
        {
            BattleEffects.Play("Boost", Player.Center, 0.66f, -0.22f, 2);
            BattleEffects.Kick(Player.Center, 2.8f, 600f);
        }
        return true;
    }

    internal bool TryVectorDash(Vector2 aimWorld, int missileDamage)
    {
        if (!InJetSuit || DashCooldown > 0) return false;
        DashTicks = 16;
        DashCooldown = 180; // 3s
        RecoilTicks = 8;
        JetFuel = MathF.Min(100f, JetFuel + 28f);

        Vector2 dir = (aimWorld - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);
        Player.velocity = new Vector2(dir.X * 13.5f, Math.Clamp(dir.Y * 10.5f - 2.2f, -9.5f, 6.5f));

        if (Player.whoAmI == Main.myPlayer)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 mVel = new Vector2(Player.direction * (3.5f + i * 1.1f), -6.5f - (i % 2) * 2.2f);
                Projectile.NewProjectile(
                    Player.GetSource_FromThis(),
                    Player.Center + new Vector2(-Player.direction * 8f, -18f),
                    mVel,
                    ModContent.ProjectileType<OutridersSuitMissileProj>(),
                    Math.Max(1, missileDamage),
                    3.5f,
                    Player.whoAmI);
            }
        }
        if (!Main.dedServ)
        {
            BattleEffects.Play("Missile", Player.Center, 0.56f, 0.15f, 2);
            BattleEffects.Play("Boost", Player.Center, 0.52f, 0.25f, 2);
        }
        return true;
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender) return;

        if (InScrapRig)
        {
            PlayerDrawLayers.MountBack.Hide();
            PlayerDrawLayers.MountFront.Hide();
        }
        else if (InJetSuit)
        {
            foreach (var layer in PlayerDrawLayerLoader.Layers)
            {
                if (layer is not OutridersMachineFrontLayer)
                    layer.Hide();
            }
        }
    }
}

public sealed class OutridersMachineBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.MountBack);
    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        !drawInfo.headOnlyRender && drawInfo.shadow == 0f && drawInfo.drawPlayer.GetModPlayer<OutridersMachinePlayer>().InScrapRig;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var mp = p.GetModPlayer<OutridersMachinePlayer>();
        Color light = Lighting.GetColor(p.Center.ToTileCoordinates());
        Vector2 footScreen = drawInfo.Position + new Vector2(p.width * 0.5f, p.height + p.gfxOffY) - Main.screenPosition;
        OutridersArt.DrawPlayerScrapRigBack(ref drawInfo, footScreen, p.direction, light, mp.TurboTicks);
    }
}

public sealed class OutridersMachineFrontLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;
    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender || drawInfo.shadow > 0f) return false;
        var mp = drawInfo.drawPlayer.GetModPlayer<OutridersMachinePlayer>();
        return mp.InScrapRig || mp.InJetSuit;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var mp = p.GetModPlayer<OutridersMachinePlayer>();
        Color light = Color.Lerp(Lighting.GetColor(p.Center.ToTileCoordinates()), Color.White, 0.32f);

        if (mp.InScrapRig)
        {
            Vector2 footScreen = drawInfo.Position + new Vector2(p.width * 0.5f, p.height + p.gfxOffY) - Main.screenPosition;
            OutridersArt.DrawPlayerScrapRigFront(ref drawInfo, footScreen, p.direction, light, mp.WheelSpin, mp.TurboTicks, mp.RecoilTicks, mp.RigSquash);
        }
        else if (mp.InJetSuit)
        {
            Vector2 centerScreen = drawInfo.Position + new Vector2(p.width * 0.5f, p.height * 0.5f + p.gfxOffY) - Main.screenPosition;
            float tilt = Math.Clamp(p.velocity.X * 0.025f, -0.22f, 0.22f);
            OutridersArt.DrawPlayerJetSuit(ref drawInfo, centerScreen, p.direction, light, mp.Jetting, mp.DashTicks, mp.RecoilTicks, tilt);
        }
    }
}
