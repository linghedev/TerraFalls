using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Warhammer40kMod.Content.Mounts;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Players;

public sealed class WalkerPilot : ModPlayer
{
    internal const int FallTime = 54;
    internal const int FullCharge = 1000;
    internal Order Model;
    internal int Timer, Descent, Battery, Secondary, Recoil, RadioDelay, MarkTime, Refit;
    internal int Heat;
    internal Vector2 Aim, Mark;
    internal bool Practice => _test;
    internal bool OnLoan;
    internal bool Heavy => Model == Order.Knight;
    internal bool Driving => Model != Order.None && Descent == 0;
    internal int Facing => Aim.X >= Player.Center.X ? 1 : -1;
    internal int Stride => 1 + (int)(_walk / 8 % 6);
    internal float Height => 678f * (1f - MathF.Pow(1f - (float)Descent / FallTime, 1.55f));
    internal bool DropSlamming => _dropSlam;
    internal bool SalvoActive => _salvoQueue > 0 || _salvoVisual > 0;
    internal bool Venting => _ventTicks > 0;
    internal float RecoilVisual => _recoilVisual;
    internal int MuzzleFlash => _muzzleFlash;
    internal int LandSquash => _landSquash;
    internal int PodFlash => _podFlash;
    internal int PodTube => _podTube;
    internal float WalkPhase => _walk;
    internal float PrimaryReloadRatio => _primaryMax > 0 ? MathHelper.Clamp(1f - _primary / (float)_primaryMax, 0f, 1f) : 1f;

    private int MountId => Heavy ? ModContent.MountType<ImperialKnight>() : ModContent.MountType<Dreadnought>();
    private bool Mounted => Player.mount.Active && Player.mount.Type == MountId;
    private int _primary, _primaryMax, _stale, _send, _grace;
    private byte _keys, _sent;
    private bool _exit, _test, _left, _right, _healing;
    private int _savedRadio, _savedRefit;
    private bool _receivedTimers, _reserveRead;
    private float _walk;

    // Upgraded feel, heat/venting, drop-slam, and staggered salvo state.
    private const int DropSlamDuration = 55;
    private const int ServerDropSlamGrace = 10;
    private int _idleFireTicks, _ventTicks, _shotCounter;
    private int _airTicks, _landSquash, _muzzleFlash, _podFlash, _podTube, _salvoVisual;
    private float _recoilVisual;
    private bool _dropSlam;
    private bool _dropSlamLocalLock;
    private int _dropSlamTicks;
    private int _salvoQueue, _salvoGap;
    private Vector2 _salvoAim;
    private readonly int[] _salvoTargets = new int[6];

    private const string EjectKeyName = nameof(Warhammer40kMod) + "/Eject";
    private static ModKeybind _eject;
    private bool _ejectKeyHeld;
    internal static string ExitBinding => KeyLabels.Format(EjectKeyName, "V");

    public override void Load()
    {
        _eject = KeybindLoader.RegisterKeybind(Mod, "Eject", "V");
        On_Player.QuickHeal += QuickHeal;
    }

    public override void Unload()
    {
        On_Player.QuickHeal -= QuickHeal;
        _eject = null;
    }

    // Shared muzzle and firing-axis helper: gameplay projectiles and client muzzle flashes
    // use the exact same origin and vector so visuals and hitboxes stay aligned.
    internal Vector2 GetMuzzle(out Vector2 aimDir, out Vector2 recoilShift)
    {
        int face = Facing;
        Vector2 raw = Player.Bottom + new Vector2((Heavy ? 74f : 56f) * face, Heavy ? -90f : -46f);
        if (!Collision.CanHitLine(Player.Center, 1, 1, raw, 1, 1))
            raw = Player.Center + new Vector2(12f * face, Heavy ? -16f : -8f);
        aimDir = (Aim - raw).SafeNormalize(Vector2.UnitX * face);
        recoilShift = -aimDir * (_recoilVisual * (Heavy ? 7.5f : 3.2f));
        return raw;
    }

    internal Vector2 GetPodTubeWorld(int tubeIndex)
    {
        int face = Facing;
        int col = tubeIndex % 3;
        int row = tubeIndex / 3;
        return Player.Bottom + new Vector2((-44f + col * 6f) * face, -148f + row * 6f);
    }

    internal Vector2 GetDorsalVentWorld()
    {
        int face = Facing;
        return Heavy
            ? Player.Bottom + new Vector2(-24f * face, -134f)
            : Player.Bottom + new Vector2(-26f * face, -86f);
    }

    // Only open the item gate while vanilla is selecting and using a heal.
    // Another mod can set controlUseItem after SetControls, including on gamepad.
    private static void QuickHeal(On_Player.orig_QuickHeal orig, Player player)
    {
        if (!player.TryGetModPlayer<WalkerPilot>(out var pilot) || !pilot.Driving)
        {
            orig(player);
            return;
        }
        bool previous = pilot._healing;
        pilot._healing = true;
        try { orig(player); }
        finally { pilot._healing = previous; }
    }

    public override void SaveData(TagCompound tag)
    {
        if (RadioDelay > 0) tag["supportDelay"] = RadioDelay;
        int delay = Math.Max(Refit, Model != Order.None && !_test && !OnLoan ? (Heavy ? 2100 : 1500) : 0);
        if (delay > 0) tag["walkerDelay"] = delay;
    }

    public override void LoadData(TagCompound tag)
    {
        _savedRadio = RadioDelay = Math.Clamp(tag.GetInt("supportDelay"), 0, 3600);
        _savedRefit = Refit = Math.Clamp(tag.GetInt("walkerDelay"), 0, 2100);
    }

    public override void OnEnterWorld()
    {
        if (Model == Order.None) OnLoan = false;
        ResetVisualState();
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer) return;
        // Characters can change servers. A save may only extend its own wait,
        // never grant a mount or reduce a server-issued cooldown.
        var packet = FieldOrders.Packet(PacketKind.ReturningPilot);
        packet.Write((ushort)Math.Max(_savedRadio, RadioDelay));
        packet.Write((ushort)Math.Max(_savedRefit, Refit));
        packet.Send();
        _savedRadio = _savedRefit = 0;
    }

    internal void RestoreTimers(int radio, int refit)
    {
        if (_receivedTimers) return;
        _receivedTimers = true;
        RadioDelay = Math.Max(RadioDelay, Math.Clamp(radio, 0, 3600));
        Refit = Math.Max(Refit, Math.Clamp(refit, 0, 2100));
        Sync();
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode != NetmodeID.Server) return;
        int wait = Model != Order.None && !_test && !OnLoan ? Math.Max(Refit, Heavy ? 2100 : 1500) : Refit;
        Crusade.World.RememberPilot(Player.name, RadioDelay, wait);
        Model = Order.None;
        OnLoan = false;
        _test = false;
        Descent = Timer = Secondary = Battery = Recoil = 0;
        _keys = _sent = 0;
        _salvoQueue = 0;
        _dropSlam = false;
        _reserveRead = _receivedTimers = false;
    }

    private void ResetVisualState()
    {
        Heat = 0;
        _idleFireTicks = _ventTicks = _shotCounter = 0;
        _airTicks = _landSquash = _muzzleFlash = _podFlash = _podTube = _salvoVisual = 0;
        _recoilVisual = 0f;
        _dropSlam = false;
        _dropSlamLocalLock = false;
        _dropSlamTicks = 0;
        _salvoQueue = _salvoGap = 0;
        _primary = _primaryMax = 0;
    }

    internal void Deploy(Order order, bool test) => Deploy(order, test, loan: false);

    internal void Deploy(Order order, bool test, bool loan = false)
    {
        if (Model != Order.None || Main.netMode == NetmodeID.MultiplayerClient) return;
        if (Refit > 0 && !test && !loan)
        {
            Words.Tell(Player, "Support.Refit", Color.Orange, (Refit + 59) / 60);
            return;
        }
        int id = order == Order.Knight ? ModContent.MountType<ImperialKnight>() : ModContent.MountType<Dreadnought>();
        if (!Player.ZoneOverworldHeight || Player.gravDir != 1 || Player.mount.Active || !Player.mount.CanMount(id, Player))
        {
            Words.Tell(Player, "Support.Space", Color.Orange);
            return;
        }
        OnLoan = loan;
        _test = test;
        Model = order;
        var armor = Player.GetModPlayer<PowerArmor>();
        armor.CancelManeuvers(broadcast: false);
        armor.DonningTimer = 0;
        Aim = Player.Center + Vector2.UnitX * Player.direction * 200;
        Descent = FallTime;
        Battery = FullCharge;
        Timer = Heavy ? 2700 : 2100;
        _stale = _send = Secondary = Recoil = MarkTime = 0;
        _keys = _sent = 0;
        _exit = false;
        _walk = 0f;
        ResetVisualState();
        if (!test && !loan) Refit = 0;
        Sync();
        BattleEffects.Play("Missile", Player.Center, .72f, Heavy ? -.42f : -.30f);
    }

    internal void Leave()
    {
        if (Model == Order.None) return;
        bool loaned = OnLoan;
        OnLoan = false;
        if (Mounted) Player.mount.Dismount(Player);
        if (!_test && !loaned) Refit = Heavy ? 2100 : 1500;
        Model = Order.None;
        Descent = Timer = Secondary = Battery = Recoil = 0;
        _keys = _sent = 0;
        _exit = _left = _right = _test = false;
        ResetVisualState();
        if (Player.whoAmI == Main.myPlayer) Player.releaseUseItem = false;
        if (!Main.dedServ)
        {
            BattleEffects.Play("Servo", Player.Center, .66f, -.22f);
            BattleEffects.Sparks(Player.Bottom, DustID.Smoke, 18, 4);
            EngineEffects.SpawnSmoke(Player.Center, 6, 18f, 1.5f, new Color(56, 62, 74), new Color(165, 175, 190), 8f, 32);
        }
        Sync();
    }

    private void Touchdown(bool authority)
    {
        Player.mount.SetMount(MountId, Player);
        _grace = 16;
        _landSquash = Heavy ? 20 : 15;
        _ventTicks = Heavy ? 28 : 18;
        if (!Main.dedServ)
        {
            BattleEffects.Play("Landing", Player.Bottom, Heavy ? .98f : .88f, Heavy ? -.22f : -.06f);
            BattleEffects.Play("Servo", Player.Center, .56f, Heavy ? -.34f : -.16f);
            BattleEffects.Burst(Player.Bottom, Heavy ? Color.Cyan : Color.Gold, Heavy ? 36 : 28, Heavy ? 11 : 9);
            BattleEffects.Kick(Player.Bottom, Heavy ? 10.5f : 7.2f, 1450);
            BattleEffects.Sparks(Player.Bottom, DustID.Smoke, Heavy ? 34 : 26, 8, 2, Vector2.UnitY * -3);
            EngineEffects.SpawnShockwave(Player.Bottom, 16f, Heavy ? 140f : 105f,
                Heavy ? Color.Gold : Color.DeepSkyBlue, Color.LightYellow, Heavy ? 20 : 16, grounded: true);
            EngineEffects.SpawnDebris(Player.Bottom - Vector2.UnitY * 4f, Heavy ? 22 : 16, 3.5f, Heavy ? 9.5f : 7.5f,
                new Color(72, 76, 88), Heavy ? Color.Gold : Color.OrangeRed, -4.6f);
            EngineEffects.SpawnSmoke(Player.Bottom - Vector2.UnitY * 6f, Heavy ? 12 : 9, Heavy ? 38f : 28f, 1.7f,
                new Color(38, 42, 52), Heavy ? new Color(180, 140, 80) : new Color(150, 115, 70), Heavy ? 12f : 10f, 44);
            EngineEffects.SpawnScorch(Player.Bottom, Heavy ? 62f : 46f, Heavy ? Color.Cyan : Color.Orange, 200);
            EngineEffects.PulseAmbient(Player.Bottom, Heavy ? new Color(130, 195, 255) : new Color(255, 190, 110),
                Heavy ? .16f : .11f, 1200f, 3, .86f);
        }
        // Authoritative deployment impact shockwave clears enemies crowding the drop zone.
        if (authority)
        {
            FieldOrders.Friendly(Player, Player.Bottom - Vector2.UnitY * 14f, Vector2.Zero,
                ModContent.ProjectileType<SupportPulse>(), Heavy ? 110 : 65, Heavy ? 9f : 6f, 3f, Heavy ? 1f : 0f);
        }
    }

    // Quick Heal runs through CanUseItem. Keep vanilla inventory, potion sickness,
    // and healing hooks. Mouse attacks are consumed by the walker below.
    public override bool CanUseItem(Item item) =>
        Model == Order.None || (Driving && _healing && item.potion && item.healLife > 0);

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ) return;
        bool down = KeyLabels.IsDown(EjectKeyName, Keys.V);
        bool pressed = down && !_ejectKeyHeld;
        _ejectKeyHeld = down;
        if (!pressed || !Main.hasFocus || Main.drawingPlayerChat ||
            Main.editSign || Main.editChest || Main.ingameOptionsWindow || PlayerInput.WritingText || Main.blockInput) return;
        if (Model != Order.None) { _exit = true; return; }
        // The same context key also works for a teammate without the host's token.
        if (Main.playerInventory || Main.mapFullscreen || Player.mouseInterface ||
            ModContent.GetInstance<DebugPanelSystem>()?.Open == true ||
            ModContent.GetInstance<ManualSystem>()?.Open == true ||
            ModContent.GetInstance<Doctrines.DoctrineUISystem>()?.Open == true) return;
        Chapters.ChapterWorld.RequestLoan(Player);
    }

    public override void SetControls()
    {
        if (Model == Order.None || Player.whoAmI != Main.myPlayer) return;
        _left = Player.controlUseItem;
        _right = Player.controlUseTile;
        if (Player.controlMount) _exit = true;
        Player.controlUseItem = Player.controlUseTile = Player.controlMount = Player.controlHook = false;
    }

    public override void PostUpdateEquips()
    {
        if (!Driving || !Mounted) return;
        Player.noFallDmg = true;
        Player.noKnockback = true;
        Player.statDefense += Heavy ? 28 : 17;
        Player.endurance += Heavy ? .10f : .07f;
    }

    public override void UpdateDead()
    {
        MarkTime = 0;
        ResetVisualState();
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Leave();
            return;
        }
        if (Mounted && Model != Order.None) Player.mount.Dismount(Player);
        Model = Order.None;
        OnLoan = false;
        Descent = Timer = Secondary = Battery = Recoil = 0;
        _keys = _sent = 0;
        _exit = _left = _right = _test = false;
    }

    internal void Input(byte flags, Vector2 cursor)
    {
        if (Model == Order.None || Player.dead || Player.ghost || !float.IsFinite(cursor.X) || !float.IsFinite(cursor.Y)) return;
        if ((flags & 4) != 0) { Leave(); return; }
        if (!Driving || Player.CCed || Player.noItems) { _keys = 0; return; }
        Vector2 delta = cursor - Player.Center;
        if (!float.IsFinite(delta.LengthSquared())) return;
        Aim = delta.LengthSquared() > 1200f * 1200f ? Player.Center + Vector2.Normalize(delta) * 1200f : cursor;
        _keys = (byte)(flags & 3);
        _stale = 18;
    }

    private void Controls()
    {
        if (Main.myPlayer != Player.whoAmI || Main.dedServ) return;
        bool ui = Player.mouseInterface || Main.playerInventory || Main.drawingPlayerChat || Main.mapFullscreen || !Main.hasFocus;
        int keys = 0;
        if (!ui && Driving)
        {
            if (_left || Player.controlUseItem || Main.mouseLeft) keys |= 1;
            if (_right || Main.mouseRight || Player.controlUseTile) keys |= 2;
        }
        if (_exit || Player.controlMount) keys |= 4;
        _left = _right = _exit = false;
        Vector2 cursor = Main.MouseWorld;
        if (Main.netMode == NetmodeID.SinglePlayer) { Input((byte)keys, cursor); return; }
        if (Driving) Aim = cursor;
        if (++_send < 5 && keys == _sent) return;
        _send = 0;
        _sent = (byte)keys;
        var packet = FieldOrders.Packet(PacketKind.WalkerInput);
        packet.Write(_sent);
        packet.Write(cursor.X);
        packet.Write(cursor.Y);
        packet.Send();
    }

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.Server && !_reserveRead && !string.IsNullOrEmpty(Player.name))
        {
            _reserveRead = true;
            if (Crusade.World.RecallPilot(Player.name, ref RadioDelay, ref Refit)) Sync();
        }
        if (RadioDelay > 0) RadioDelay--;
        if (Refit > 0) Refit--;
        if (MarkTime > 0) MarkTime--;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (Model == Order.None)
        {
            // A mount buff restored without an active chassis cannot confer stats.
            if (authority && Player.mount.Active && (Player.mount.Type == ModContent.MountType<Dreadnought>() ||
                Player.mount.Type == ModContent.MountType<ImperialKnight>())) Player.mount.Dismount(Player);
            return;
        }
        Controls();
        if (Model == Order.None) return;

        // Phase 1: Drop descent & retro-thruster braking.
        if (Descent > 0)
        {
            if (!authority && Descent == 1) return;
            if (--Descent == 0)
            {
                if (Player.mount.Active || Player.gravDir != 1 || !Player.mount.CanMount(MountId, Player))
                {
                    if (OnLoan && authority)
                        Chapters.ChapterWorld.World.RefundLoan(Player);
                    _test = true;
                    Leave();
                    Words.Tell(Player, "Support.Space", Color.Orange);
                    return;
                }
                Touchdown(authority);
                Sync();
            }
            else if (!Main.dedServ)
            {
                UpdateDescentVisuals();
            }
            return;
        }

        if (_grace > 0) _grace--;
        if (authority && (Timer <= 1 || _grace == 0 && !Mounted || Player.gravDir != 1))
        {
            Leave();
            return;
        }

        // Core chassis timers & battery regeneration.
        if (Timer > 0) Timer--;
        if (Timer == 180) BattleEffects.Play("Alarm", Player.Center, .67f);
        if (Recoil > 0) Recoil--;
        if (Secondary > 0) Secondary--;
        if (_primary > 0) _primary--;
        if (_muzzleFlash > 0) _muzzleFlash--;
        if (_podFlash > 0) _podFlash--;
        if (_landSquash > 0) _landSquash--;
        if (_salvoVisual > 0) _salvoVisual--;
        if (_ventTicks > 0) _ventTicks--;
        _recoilVisual *= Heavy ? .80f : .72f;
        if (_recoilVisual < .01f) _recoilVisual = 0f;

        Battery = Math.Min(FullCharge, Battery + (Heavy ? 5 : 4));

        // Thermal dissipation & active dorsal steam venting when firing pauses.
        _idleFireTicks++;
        if (_idleFireTicks > (Heavy ? 14 : 9) && Heat > 0)
        {
            int drop = Heavy ? 2 : 1;
            if (_idleFireTicks > 26) drop++;
            if (Heat >= 45 && _ventTicks == 0 && _idleFireTicks == (Heavy ? 16 : 12))
            {
                _ventTicks = Heavy ? 26 : 18;
                if (!Main.dedServ) BattleEffects.Play("Servo", GetDorsalVentWorld(), .36f, Heavy ? -.36f : -.12f);
            }
            Heat = Math.Max(0, Heat - drop);
        }

        // Locomotion, footfall weight, airborne thrusters, and drop-slam physics.
        UpdateLocomotion(authority);

        // Client-side chassis lighting & exhaust venting.
        if (!Main.dedServ) UpdateChassisVisuals();

        if (!authority) return;

        // Authoritative staggered 6-pod Knight missile launch queue.
        if (_salvoQueue > 0)
        {
            if (Player.CCed || Player.noItems || !Mounted)
            {
                _salvoQueue = 0;
            }
            else if (_salvoGap > 0)
            {
                _salvoGap--;
            }
            else
            {
                LaunchNextSalvoRocket();
            }
        }

        if (--_stale <= 0) _keys = 0;
        if (Mounted && !Player.CCed && !Player.noItems && !_dropSlam)
        {
            if ((_keys & 2) != 0 && Secondary == 0 && Battery >= (Heavy ? 360 : 250))
                Salvo();
            else if ((_keys & 1) != 0 && _primary == 0 && Battery >= (Heavy ? 155 : 32))
                Fire();
        }
        if (Timer % 20 == 0) Sync();
    }

    private void UpdateDescentVisuals()
    {
        if (Descent == 26)
            BattleEffects.Play("Boost", Player.Bottom - Vector2.UnitY * Height, .68f, Heavy ? -.28f : -.12f);

        Vector2 bodyBase = Player.Bottom - Vector2.UnitY * Height;
        if (Descent < 38)
        {
            int dustType = Heavy ? DustID.IceTorch : DustID.Torch;
            float spread = Heavy ? 28f : 18f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 nozzle = bodyBase + new Vector2(side * spread, Heavy ? -22f : -16f);
                BattleEffects.Sparks(nozzle, dustType, Heavy ? 4 : 3, 2.2f, Heavy ? 1.65f : 1.45f, Vector2.UnitY * 5.8f);
            }
            Lighting.AddLight(bodyBase - Vector2.UnitY * 20f,
                Heavy ? new Vector3(.45f, .88f, 1.25f) : new Vector3(1.1f, .62f, .28f));

            // Ground-wash dust blowing outward as retro-thrusters near the floor.
            if (Descent < 22 && Descent % 2 == 0)
            {
                float ratio = 1f - Descent / 22f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 wash = Player.Bottom + new Vector2(side * (16f + ratio * 38f), -4f);
                    BattleEffects.Sparks(wash, DustID.Smoke, 2, 1.5f, 1.15f + ratio * .5f, new Vector2(side * (3.5f + ratio * 3f), -1.2f));
                }
            }
        }
    }

    private void UpdateLocomotion(bool authority)
    {
        bool onGround = Player.velocity.Y == 0f;

        if (_dropSlam)
        {
            // Dreadnought airborne Drop-Slam plunge.
            Player.velocity.Y = Math.Max(Player.velocity.Y, 16.8f);
            Player.velocity.X *= .84f;
            if (!Main.dedServ)
            {
                BattleEffects.Sparks(Player.Center - Vector2.UnitY * 24f, DustID.Electric, 4, 2.5f, 1.35f, -Vector2.UnitY * 5f);
                BattleEffects.Sparks(Player.Bottom, DustID.Torch, 3, 2.2f, 1.2f, -Vector2.UnitY * 4f);
            }
            if (onGround)
            {
                _dropSlam = false;
                _dropSlamTicks = 0;
                _landSquash = 18;
                _ventTicks = 30;
                if (authority) DetonateSeismicSlam(empowered: true);
                else _dropSlamLocalLock = true;
            }
            else if (--_dropSlamTicks <= 0 || Player.wet)
            {
                _dropSlam = false;
                _dropSlamTicks = 0;
                if (authority) Sync();
                else _dropSlamLocalLock = true;
            }
            return;
        }

        if (!onGround)
        {
            _airTicks++;
            if (!Main.dedServ && _airTicks % 2 == 0)
            {
                Vector2 vent = GetDorsalVentWorld();
                int dust = Heavy ? DustID.IceTorch : DustID.Torch;
                BattleEffects.Sparks(vent, dust, 2, 1.4f, 1.05f, new Vector2(-Facing * 1.4f, 3.2f));
            }
            return;
        }

        // Heavy landing knee-compression when returning from a jump.
        if (_airTicks >= 10)
        {
            _landSquash = Math.Min(14, _airTicks / 2 + 4);
            if (!Main.dedServ)
            {
                bool hard = _airTicks >= 24;
                BattleEffects.Play("Step", Player.Bottom, hard ? .64f : .42f, Heavy ? -.36f : -.14f);
                BattleEffects.Sparks(Player.Bottom, DustID.Smoke, hard ? 12 : 6, hard ? 3.5f : 2.1f, 1.15f, -Vector2.UnitY * 1.4f);
                if (hard)
                {
                    BattleEffects.Kick(Player.Bottom, Heavy ? 3.6f : 2.3f, 700f);
                    EngineEffects.SpawnShockwave(Player.Bottom, 10f, Heavy ? 68f : 48f,
                        (Heavy ? Color.Gold : Color.LightSteelBlue) * .75f, Color.White * .6f, 11, grounded: true);
                    EngineEffects.SpawnDebris(Player.Bottom - Vector2.UnitY * 2f, Heavy ? 8 : 5, 2f, 5f,
                        new Color(74, 78, 88), Color.LightGray, -2.8f);
                }
            }
        }
        _airTicks = 0;

        // Heavy hydraulic walking stride.
        if (Math.Abs(Player.velocity.X) > .15f)
        {
            int step = (int)(_walk / 24f);
            _walk += Math.Abs(Player.velocity.X) * (Heavy ? .21f : .27f);
            if ((int)(_walk / 24f) != step && !Main.dedServ)
            {
                bool alt = (int)(_walk / 24f) % 2 == 0;
                BattleEffects.Play("Step", Player.Bottom, Heavy ? .46f : .34f,
                    (Heavy ? -.36f : -.12f) + (alt ? .04f : -.04f));
                BattleEffects.Play("Servo", Player.Bottom, Heavy ? .24f : .28f, Heavy ? -.28f : -.04f);
                Vector2 footPos = Player.Bottom + new Vector2((alt ? 16f : -16f) * Facing, -2f);
                BattleEffects.Sparks(footPos, DustID.Smoke, Heavy ? 5 : 4, 1.7f, Heavy ? 1.15f : .95f, -Vector2.UnitY * .9f);
                if (Heavy && Math.Abs(Player.velocity.X) > 3.2f)
                    BattleEffects.Kick(Player.Bottom, 1.15f, 440f);
            }
        }
    }

    private void UpdateChassisVisuals()
    {
        if (Main.LocalPlayer.DistanceSQ(Player.Center) > 2200f * 2200f) return;
        // Cockpit & optics headlight.
        Vector2 optics = Player.Bottom + new Vector2((Heavy ? 20f : 24f) * Facing, Heavy ? -132f : -64f);
        Lighting.AddLight(optics, Heavy ? new Vector3(.38f, .76f, .92f) : new Vector3(.82f, .44f, .26f));

        // Hot barrel glow light.
        if (Heat > 25)
        {
            float hk = (Heat - 25) / 75f;
            Vector2 muzzle = GetMuzzle(out _, out _);
            Lighting.AddLight(muzzle, Heavy
                ? new Vector3(.22f, .62f, .95f) * hk
                : new Vector3(.95f, .42f, .14f) * hk);
        }

        // Dorsal exhaust steam/heat venting plumes.
        if (_ventTicks > 0 && _ventTicks % (BattleEffects.Reduced ? 5 : 3) == 0)
        {
            Vector2 vent = GetDorsalVentWorld();
            Color warm = Heavy ? new Color(150, 225, 255) : new Color(255, 175, 105);
            EngineEffects.SpawnSmoke(vent, 1, 5f, Heavy ? 2.1f : 1.7f, new Color(85, 92, 106), warm, Heavy ? 8f : 6f, 24);
            if (Heat > 60 && !BattleEffects.Reduced)
                BattleEffects.Sparks(vent, Heavy ? DustID.Electric : DustID.Torch, 1, 1.4f, .9f, new Vector2(-Facing * 1.3f, -2.4f));
        }
    }

    private void Fire()
    {
        Vector2 muzzle = GetMuzzle(out Vector2 dir, out _);
        float speed = Heavy ? 21f : 15.5f;
        Vector2 velocity = dir * speed;
        _shotCounter++;
        bool specialRound = Heavy ? Heat >= 60 : _shotCounter % 4 == 0;
        int damage = Heavy ? 215 : (specialRound ? 54 : 46);
        float kb = Heavy ? 8f : (specialRound ? 3.2f : 2f);

        FieldOrders.Friendly(Player, muzzle, velocity, ModContent.ProjectileType<CannonShell>(),
            damage, kb, Heavy ? 1f : 0f, specialRound ? 1f : 0f);

        bool spunUp = !Heavy && Heat >= 55;
        _primary = _primaryMax = Heavy ? 24 : (spunUp ? 5 : 6);
        Recoil = Heavy ? 12 : 4;
        _recoilVisual = 1f;
        _muzzleFlash = Heavy ? 6 : 3;
        _idleFireTicks = 0;
        Heat = Math.Min(100, Heat + (Heavy ? 26 : 9));
        if (Heavy) _ventTicks = Math.Max(_ventTicks, 14);
        Battery -= Heavy ? 155 : 32;

        if (Heavy || specialRound) Sync();
    }

    internal void NotifyClientShot(Vector2 muzzle, Vector2 velocity, bool heavy, bool special)
    {
        if (Main.dedServ) return;
        _recoilVisual = 1f;
        _muzzleFlash = heavy ? 6 : 3;
        _idleFireTicks = 0;
        if (Main.LocalPlayer.DistanceSQ(muzzle) > 2200f * 2200f) return;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * Facing);
        if (heavy)
        {
            EngineEffects.SpawnSmoke(muzzle + dir * 8f, 3, 6f, 1.1f, new Color(56, 66, 84), new Color(130, 230, 255), 8f, 24);
            EngineEffects.SpawnShockwave(muzzle + dir * 6f, 6f, 34f, Color.Aqua * .9f, Color.White, 9, grounded: false);
            BattleEffects.Sparks(muzzle, DustID.Electric, 10, 4.5f, 1.35f, dir * 5.2f);
        }
        else
        {
            BattleEffects.Sparks(muzzle, DustID.Torch, special ? 7 : 4, 2.4f, special ? 1.25f : 1.05f, dir * 4f);
            // Eject spinning brass casing from Dreadnought autocannon breech.
            Vector2 breech = muzzle - dir * 24f;
            Vector2 eject = new(-Facing * Main.rand.NextFloat(1.6f, 3.6f), Main.rand.NextFloat(-5.4f, -3.4f));
            Dust.NewDustPerfect(breech, ModContent.DustType<Brass>(), eject);
        }
    }

    internal void NotifyClientPodLaunch(Vector2 launchPos)
    {
        if (Main.dedServ) return;
        _podFlash = 5;
        _podTube = (_podTube + 1) % 6;
        _recoilVisual = Math.Max(_recoilVisual, .45f);
        _salvoVisual = 10;
        if (Main.LocalPlayer.DistanceSQ(launchPos) > 2200f * 2200f) return;
        BattleEffects.Play("Missile", launchPos, .50f, .06f + _podTube * .03f);
        BattleEffects.Sparks(launchPos, DustID.Torch, 6, 2.4f, 1.25f, new Vector2(-Facing * 2.2f, -3.8f));
        EngineEffects.SpawnSmoke(launchPos + new Vector2(-Facing * 8f, 4f), 2, 6f, 1.3f,
            new Color(52, 56, 66), new Color(245, 165, 85), 7f, 22);
    }

    private void Salvo()
    {
        if (Heavy)
        {
            AcquireSalvoTargets();
            _salvoQueue = 6;
            _salvoGap = 0;
            _salvoAim = Aim;
            _salvoVisual = 22;
            Battery -= 360;
            Secondary = 135;
            Recoil = 12;
            _recoilVisual = .85f;
            _idleFireTicks = 0;
            Heat = Math.Min(100, Heat + 34);
            _ventTicks = Math.Max(_ventTicks, 26);
            LaunchNextSalvoRocket();
            Sync();
            return;
        }

        // Dreadnought right-click: airborne Drop-Slam OR grounded Seismic Slam.
        if (Player.velocity.Y != 0f)
        {
            _dropSlam = true;
            _dropSlamTicks = Main.netMode == NetmodeID.Server ? DropSlamDuration + ServerDropSlamGrace : DropSlamDuration;
            Player.velocity.Y = Math.Max(Player.velocity.Y, 15.5f);
            Battery -= 250;
            Secondary = 92;
            Recoil = 10;
            _idleFireTicks = 0;
            Heat = Math.Min(100, Heat + 20);
            if (!Main.dedServ) BattleEffects.Play("Boost", Player.Center, .74f, -.24f);
            Sync();
            return;
        }

        Battery -= 250;
        Secondary = 86;
        Recoil = 12;
        _recoilVisual = 1f;
        _landSquash = 14;
        _idleFireTicks = 0;
        Heat = Math.Min(100, Heat + 28);
        _ventTicks = Math.Max(_ventTicks, 24);
        DetonateSeismicSlam(empowered: false);
        Sync();
    }

    private void DetonateSeismicSlam(bool empowered)
    {
        Vector2 feet = Player.Bottom - Vector2.UnitY * 13f;
        int pulseDmg = empowered ? 185 : 148;
        int waveDmg = empowered ? 128 : 108;
        float waveSpeed = empowered ? 12.2f : 10.6f;

        FieldOrders.Friendly(Player, feet, Vector2.Zero, ModContent.ProjectileType<SupportPulse>(),
            pulseDmg, empowered ? 12f : 10f, 2f, empowered ? 1f : 0f);
        for (int s = -1; s <= 1; s += 2)
        {
            FieldOrders.Friendly(Player, feet, Vector2.UnitX * s * waveSpeed,
                ModContent.ProjectileType<SeismicWave>(), waveDmg, empowered ? 8f : 6.5f);
        }
        Sync();
    }

    private void AcquireSalvoTargets()
    {
        Span<int> found = stackalloc int[6];
        Span<float> dists = stackalloc float[6];
        int count = 0;

        foreach (var n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            if (Player.DistanceSQ(n.Center) > 1300f * 1300f) continue;
            float dSq = Vector2.DistanceSquared(n.Center, Aim);
            if (dSq > 300f * 300f) continue;

            // Insert sorted by proximity to cursor.
            int insert = count;
            for (int i = 0; i < count; i++)
            {
                if (dSq < dists[i]) { insert = i; break; }
            }
            if (insert >= 6) continue;
            int limit = Math.Min(count, 5);
            for (int j = limit; j > insert; j--)
            {
                found[j] = found[j - 1];
                dists[j] = dists[j - 1];
            }
            found[insert] = n.whoAmI;
            dists[insert] = dSq;
            if (count < 6) count++;
        }

        for (int i = 0; i < 6; i++)
            _salvoTargets[i] = count > 0 ? found[i % count] : -1;
    }

    private void LaunchNextSalvoRocket()
    {
        int idx = 6 - _salvoQueue;
        _salvoQueue--;
        _salvoGap = 3;

        Vector2 start = GetPodTubeWorld(idx);
        int npcId = _salvoTargets[idx];
        Vector2 targetPos = _salvoAim + new Vector2((idx - 2.5f) * 24f, Main.rand.NextFloat(-14f, 14f));
        float lockCode = 1f;
        if ((uint)npcId < Main.maxNPCs && Main.npc[npcId] is { active: true } npc && npc.CanBeChasedBy())
        {
            targetPos = npc.Center;
            lockCode = npcId + 2f;
        }

        Vector2 launchVel = new(Facing * -1.4f + (idx - 2.5f) * 2.3f, -12.4f - (idx % 2) * 1.5f);
        FieldOrders.Friendly(Player, start, launchVel, ModContent.ProjectileType<SupportRocket>(),
            112, 5f, targetPos.X, targetPos.Y, lockCode);

        _podFlash = 5;
        _podTube = idx;
        _recoilVisual = Math.Max(_recoilVisual, .45f);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer) => Sync(toWho);

    internal void Sync(int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = FieldOrders.Packet(PacketKind.WalkerState);
        packet.Write((byte)Player.whoAmI);
        packet.Write((byte)Model);
        packet.Write((ushort)RadioDelay);
        packet.Write((ushort)Refit);
        packet.Write((ushort)MarkTime);
        packet.Write(Mark.X);
        packet.Write(Mark.Y);
        if (Model != Order.None)
        {
            packet.Write((ushort)Timer);
            packet.Write((byte)Descent);
            packet.Write((ushort)Battery);
            packet.Write((byte)Secondary);
            packet.Write((byte)Recoil);
            packet.Write(Aim.X);
            packet.Write(Aim.Y);
            packet.Write((byte)Math.Clamp(Heat, 0, 100));
            byte flags = (byte)((_dropSlam ? 1 : 0) | (_salvoQueue > 0 ? 2 : 0) | (_ventTicks > 0 ? 4 : 0) | (OnLoan ? 8 : 0));
            packet.Write(flags);
        }
        packet.Send(toWho);
    }

    internal void Receive(BinaryReader reader)
    {
        bool wasDriving = Driving;
        int prevRecoil = Recoil;
        bool mounted = Mounted && Model != Order.None;
        Order nextModel = (Order)reader.ReadByte();
        RadioDelay = reader.ReadUInt16();
        Refit = reader.ReadUInt16();
        ushort markTime = reader.ReadUInt16();
        var mark = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        if (nextModel == Order.None)
        {
            Model = Order.None;
            OnLoan = false;
            MarkTime = Player.dead || Player.ghost ? 0 : markTime;
            if (float.IsFinite(mark.X) && float.IsFinite(mark.Y)) Mark = mark;
            if (mounted) Player.mount.Dismount(Player);
            if (wasDriving && !Player.dead && !Player.ghost) BattleEffects.Play("Servo", Player.Center);
            Descent = Timer = Secondary = Battery = Recoil = 0;
            _keys = _sent = 0;
            _exit = _left = _right = false;
            ResetVisualState();
            return;
        }
        ushort timer = reader.ReadUInt16();
        byte descent = reader.ReadByte();
        ushort battery = reader.ReadUInt16();
        byte secondary = reader.ReadByte();
        byte recoil = reader.ReadByte();
        var cursor = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        byte heat = reader.ReadByte();
        byte flags = reader.ReadByte();

        // Ignore late in-flight chassis packets once this player is inactive/dead/ghost,
        // while keeping server-authoritative cooldown timers (RadioDelay/Refit) intact.
        if (!Player.active || Player.dead || Player.ghost)
        {
            Model = Order.None;
            OnLoan = false;
            MarkTime = 0;
            if (mounted) Player.mount.Dismount(Player);
            Descent = Timer = Secondary = Battery = Recoil = 0;
            _keys = _sent = 0;
            _exit = _left = _right = false;
            ResetVisualState();
            return;
        }

        Model = nextModel;
        OnLoan = (flags & 8) != 0;
        MarkTime = markTime;
        if (float.IsFinite(mark.X) && float.IsFinite(mark.Y)) Mark = mark;
        Timer = timer;
        Descent = descent;
        Battery = battery;
        Secondary = secondary;
        Recoil = recoil;
        Heat = heat;

        var armor = Player.GetModPlayer<PowerArmor>();
        armor.CancelManeuvers(broadcast: false);
        armor.DonningTimer = 0;

        bool nextSlam = (flags & 1) != 0;
        if (!nextSlam)
        {
            _dropSlam = false;
            _dropSlamTicks = 0;
            _dropSlamLocalLock = false;
        }
        else if (!_dropSlam && !_dropSlamLocalLock)
        {
            _dropSlam = true;
            _dropSlamTicks = DropSlamDuration;
            if (Driving)
            {
                Player.velocity.Y = Math.Max(Player.velocity.Y, 15.5f);
                BattleEffects.Play("Boost", Player.Center, .74f, -.24f);
            }
        }
        if ((flags & 2) != 0) _salvoVisual = 12;
        if ((flags & 4) != 0 && _ventTicks < 8) _ventTicks = 12;

        if (float.IsFinite(cursor.X) && float.IsFinite(cursor.Y) && (!wasDriving || Player.whoAmI != Main.myPlayer))
            Aim = cursor;
        if (Recoil > prevRecoil && Driving)
        {
            _recoilVisual = Math.Max(_recoilVisual, .85f);
            _idleFireTicks = 0;
        }
        if (!wasDriving && Driving) Touchdown(authority: false);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender || !Driving) return;
        foreach (var layer in PlayerDrawLayerLoader.Layers)
            if (layer is not WalkerLayer) layer.Hide();
    }
}
