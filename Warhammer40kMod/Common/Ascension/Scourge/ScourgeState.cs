using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Warhammer40kMod.Common.Ascension;

public enum ScourgeArena : byte
{
    None = 0,
    Blood = 1,
    Decay = 2
}

public enum ScourgePhase : byte
{
    Idle = 0,
    Intro = 1,
    Duel = 2,
    Defeat = 3,
    Withdraw = 4
}

public enum ScourgeUltPhase : byte
{
    None = 0,
    Telegraph = 1,
    Execute = 2,
    Countered = 3
}

public readonly record struct ScourgeState(
    ScourgeArena Arena,
    ScourgePhase Phase,
    int Tick,
    int Age,
    Vector2 Center,
    Vector2 Left,
    Vector2 Right,
    int BossIndex,
    byte Stage,
    ScourgeUltPhase UltPhase,
    int UltTick,
    sbyte CounterSide,
    int CounterNodeIndex,
    int Breach,
    int MiasmaArmor,
    Vector2 DeathPos,
    sbyte DeathFacing,
    float Fade);

/// <summary>
/// Per-NPC ownership tag scoped strictly to a single Scourge encounter instance.
/// Prevents cleanup or gameplay hooks from ever affecting unrelated wild enemies or regular boss summons.
/// </summary>
public sealed class ScourgeOrigin : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal ushort Mark;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } && parent.active)
        {
            ushort inherited = parent.GetGlobalNPC<ScourgeOrigin>().Mark;
            if (inherited != 0)
                Mark = inherited;
        }
    }

    public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        bits.WriteBit(Mark != 0);
        if (Mark != 0)
            writer.Write(Mark);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        Mark = bits.ReadBit() ? reader.ReadUInt16() : (ushort)0;
    }
}

/// <summary>
/// Per-projectile ownership tag for Scourge encounter hazards and Commander-spawned volleys.
/// </summary>
public sealed class ScourgeShotOrigin : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation)
        => entity.ModProjectile?.Mod == Mod;

    internal ushort Mark;
    internal bool Canceled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent } && parent.active)
        {
            ushort inherited = parent.GetGlobalNPC<ScourgeOrigin>().Mark;
            if (inherited != 0)
                Mark = inherited;
        }
        else if (source is EntitySource_Parent { Entity: Projectile shot } && shot.active
            && shot.TryGetGlobalProjectile<ScourgeShotOrigin>(out var origin) && origin.Mark != 0)
        {
            Mark = origin.Mark;
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer)
    {
        bool tagged = Main.netMode == NetmodeID.Server && Mark != 0;
        bits.WriteBit(tagged);
        if (tagged)
            writer.Write(Mark);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader)
    {
        bool tagged = bits.ReadBit();
        ushort mark = tagged ? reader.ReadUInt16() : (ushort)0;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Mark = mark;
    }

    public override bool PreKill(Projectile projectile, int timeLeft) => !Canceled;
}

/// <summary>
/// Tracks weapon-specific combat state for Scourge trophy rewards (Crucible Cleaver slag heat &amp; cooldowns).
/// </summary>
public sealed class ScourgePlayer : ModPlayer
{
    public const int MaxSlagHeat = 3;
    public int SlagHeat;
    public int SlagDecayTimer;
    public int CleaverAltCooldown;
    public int CenserAltCooldown;
    public int SporeCloudSerial;

    public override void ResetEffects()
    {
        if (CleaverAltCooldown > 0) CleaverAltCooldown--;
        if (CenserAltCooldown > 0) CenserAltCooldown--;
        if (SlagHeat > 0)
        {
            if (++SlagDecayTimer >= 360)
            {
                SlagHeat--;
                SlagDecayTimer = 0;
            }
        }
        else
        {
            SlagDecayTimer = 0;
        }
    }

    public void AddSlagHeat(int amount = 1)
    {
        SlagHeat = Math.Clamp(SlagHeat + amount, 0, MaxSlagHeat);
        SlagDecayTimer = 0;
    }

    public int ConsumeSlagHeat()
    {
        int heat = SlagHeat;
        SlagHeat = 0;
        SlagDecayTimer = 0;
        return heat;
    }

    public override void OnRespawn()
    {
        SlagHeat = 0;
        SlagDecayTimer = 0;
        CleaverAltCooldown = 0;
        CenserAltCooldown = 0;
    }

    public override void OnEnterWorld()
    {
        SlagHeat = 0;
        SlagDecayTimer = 0;
        CleaverAltCooldown = 0;
        CenserAltCooldown = 0;
        SporeCloudSerial = 0;
    }
}

/// <summary>
/// Corrosion debuff applied by the Belfry Purge Censer's spore clouds.
/// Primes targets for explosive Backdraft Detonation.
/// </summary>
public sealed class ScourgeBlightedBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<ScourgeBlightedNpc>().Blighted = true;
    }
}

public sealed class ScourgeBlightedNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal bool Blighted;

    public override void ResetEffects(NPC npc) => Blighted = false;

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (!Blighted) return;
        if (npc.lifeRegen > 0) npc.lifeRegen = 0;
        npc.lifeRegen -= 36;
        if (damage < 6) damage = 6;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!Blighted) return;
        drawColor = Color.Lerp(drawColor, new Color(186, 238, 76), 0.24f);
        if (!Main.dedServ && Main.rand.NextBool(8))
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.CursedTorch, 0f, -0.8f, 100, default, 0.9f);
            d.noGravity = true;
        }
    }
}
