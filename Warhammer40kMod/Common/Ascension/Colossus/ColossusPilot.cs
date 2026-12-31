using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ColossusPilot : ModPlayer
{
    private bool _leftHeld;
    private bool _rightHeld;
    private bool _stationQueued;
    private bool _withdrawQueued;
    private int _sentMask;
    private int _mpGateTimer;
    private int _latchedActions;

    internal bool IsActivePilot => ColossusSystem.Instance?.IsPilotedBy(Player) == true;
    internal bool IsDriving => ColossusSystem.Instance is { State: ColossusState.Piloted } sys && sys.PilotWhoAmI == Player.whoAmI;
    internal bool IsDescending => ColossusSystem.Instance is { State: ColossusState.Descending } sys && sys.PilotWhoAmI == Player.whoAmI;

    public override void OnEnterWorld()
    {
        ResetLocalInputs();
        int mountId = ModContent.MountType<ColossusMount>();
        if (Player.mount.Active && Player.mount.Type == mountId && !IsDriving)
            Player.mount.Dismount(Player);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server)
            ColossusSystem.Instance?.SendStatePacket(toWho);
    }

    public override void PlayerDisconnect()
    {
        ResetLocalInputs();
        ColossusSystem.Instance?.OnPilotDisconnectOrDeath(Player, disconnect: true);
    }

    public override void UpdateDead()
    {
        ResetLocalInputs();
        int mountId = ModContent.MountType<ColossusMount>();
        if (Player.mount.Active && Player.mount.Type == mountId)
            Player.mount.Dismount(Player);
        ColossusSystem.Instance?.OnPilotDisconnectOrDeath(Player, disconnect: false);
    }

    private void ResetLocalInputs()
    {
        _leftHeld = _rightHeld = _stationQueued = _withdrawQueued = false;
        _sentMask = _mpGateTimer = _latchedActions = 0;
    }

    // Allow vanilla Quick Heal potions while piloting; suppress conflicting weapons/walkercore items.
    public override bool CanUseItem(Item item)
    {
        if (!IsActivePilot)
            return true;
        return IsDriving && item.potion && item.healLife > 0;
    }

    public override void SetControls()
    {
        if (Player.whoAmI != Main.myPlayer || !IsActivePilot)
            return;

        _leftHeld = Player.controlUseItem;
        _rightHeld = Player.controlUseTile;

        // Zero compulsory new keybinds:
        // Standard Mount key (R) = Station in place; Down + Mount key (S+R) = Immediate Withdraw.
        if (Player.controlMount)
        {
            if (Player.controlDown)
                _withdrawQueued = true;
            else
                _stationQueued = true;
        }

        // During Siege Strike Charge/Fire, plant feet solidly (reduced lateral creep for heavy siege feel).
        var sys = ColossusSystem.Instance;
        if (sys != null && sys.SiegePhase is ColossusSiegePhase.Charging or ColossusSiegePhase.Firing)
            Player.controlJump = false;

        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.controlMount = false;
        Player.controlHook = false;
    }

    public override void PostUpdateEquips()
    {
        if (!IsDriving)
            return;

        int mountId = ModContent.MountType<ColossusMount>();
        if (!Player.mount.Active || Player.mount.Type != mountId)
            return;

        Player.noFallDmg = true;
        Player.noKnockback = true;
        Player.statDefense += 42;
        Player.endurance += 0.18f;

        var sys = ColossusSystem.Instance;
        if (sys != null && sys.SiegePhase is ColossusSiegePhase.Charging or ColossusSiegePhase.Firing)
        {
            Player.maxRunSpeed *= 0.28f;
            Player.runAcceleration *= 0.45f;
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!IsDriving)
            return;
        // Heavy Titan carapace absorbs 40% of boss/enemy hit damage into Hull Integrity.
        modifiers.FinalDamage *= 0.60f;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!IsDriving || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        int hullLoss = Math.Clamp((int)MathF.Round(info.Damage * 1.35f), 8, 95);
        ColossusSystem.Instance?.ApplyHullDamage(Player, hullLoss);
    }

    public override void PostUpdate()
    {
        var sys = ColossusSystem.Instance;
        bool activePilot = sys != null && sys.IsPilotedBy(Player);

        // Stale mount protection on authority (cannot keep Colossus mount stats without owning Colossus).
        int mountId = ModContent.MountType<ColossusMount>();
        if (Main.netMode != NetmodeID.MultiplayerClient && !activePilot && Player.mount.Active && Player.mount.Type == mountId)
            Player.mount.Dismount(Player);

        if (!activePilot)
        {
            ResetLocalInputs();
            return;
        }

        // Strict runtime anti-exploit guard against old WalkerPilot overlap.
        if (Main.netMode != NetmodeID.MultiplayerClient && Player.TryGetModPlayer<WalkerPilot>(out var oldWalker) &&
            oldWalker.Model != Order.None)
            oldWalker.Leave();

        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        bool uiBlocked = Player.mouseInterface || Main.playerInventory || Main.drawingPlayerChat ||
            Main.mapFullscreen || Main.ingameOptionsWindow || !Main.hasFocus || ColossusHud.IsHoveringInteractiveButton;

        int mask = 0;
        if (IsDriving && !uiBlocked)
        {
            if (_leftHeld || Main.mouseLeft) mask |= 1;
            if (_rightHeld || Main.mouseRight) mask |= 2;
        }
        if (_stationQueued) mask |= 4;
        if (_withdrawQueued) mask |= 8;
        _leftHeld = _rightHeld = _stationQueued = _withdrawQueued = false;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (IsDriving || (mask & 8) != 0)
                Conquest.Send(ColossusData.ChannelId, ColossusData.ActionPilotInput, mask);
            return;
        }

        // Throttled MP input packets aligned strictly with Conquest's 5-tick server gate
        // so discrete clicks (Siege RMB, Station, Withdraw) are latched and never dropped.
        if (!IsDriving && (mask & 12) == 0 && (_latchedActions & 12) == 0)
            return;

        _latchedActions |= (mask & 14);
        _mpGateTimer++;
        int outgoing = (mask & 1) | _latchedActions;

        if (_mpGateTimer >= 5 && (outgoing != _sentMask || _mpGateTimer >= 6))
        {
            _mpGateTimer = 0;
            _sentMask = outgoing;
            _latchedActions = 0;
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionPilotInput, outgoing);
        }
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender || !IsActivePilot)
            return;

        // Hide vanilla player body & legacy mount/armor layers while inside the Siege Colossus;
        // keep ColossusBackdropLayer and ColossusLayer visible.
        foreach (var layer in PlayerDrawLayerLoader.Layers)
        {
            if (layer is not ColossusLayer and not ColossusBackdropLayer)
                layer.Hide();
        }
    }
}

public sealed class ColossusMount : ModMount
{
    public override string Texture => "Warhammer40kMod/Assets/Walkers/ImperialKnight";

    protected override string GetExtraTexture(MountTextureType textureType) =>
        textureType == MountTextureType.Back ? Texture : base.GetExtraTexture(textureType);

    public override void SetStaticDefaults()
    {
        var data = MountData;
        data.buff = ModContent.BuffType<ColossusLink>();
        data.spawnDust = DustID.Smoke;
        data.heightBoost = 112;
        data.fallDamage = 0;
        data.runSpeed = 5.0f;
        data.dashSpeed = 5.0f;
        data.acceleration = 0.17f;
        data.jumpHeight = 19;
        data.jumpSpeed = 6.9f;
        data.constantJump = false;
        data.totalFrames = 1;
        data.playerYOffsets = new int[1];
        data.standingFrameCount = 1;
        data.standingFrameDelay = 12;
        data.runningFrameStart = 0;
        data.runningFrameCount = 1;
        data.runningFrameDelay = 12;
        data.inAirFrameStart = 0;
        data.inAirFrameCount = 1;
        data.inAirFrameDelay = 12;
        data.swimFrameCount = 1;
        data.swimFrameDelay = 12;
        data.idleFrameCount = 1;
        data.idleFrameDelay = 12;
        data.flyingFrameCount = 1;
        data.flyingFrameDelay = 12;
    }

    public override void SetMount(Player player, ref bool skipDust) => skipDust = true;
    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;
}

public sealed class ColossusLink : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/KnightCore";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (ColossusSystem.Instance is { State: ColossusState.Piloted } sys && sys.PilotWhoAmI == player.whoAmI)
        {
            player.buffTime[buffIndex] = 10;
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            player.DelBuff(buffIndex);
            buffIndex--;
        }
    }
}
