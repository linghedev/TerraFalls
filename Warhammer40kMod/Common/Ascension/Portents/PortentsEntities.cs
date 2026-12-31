using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Tracks Portents encounter ownership per NPC without interfering with Crusade/ChapterWorld
/// BattleOrigin counters, and listens for authentic vanilla boss defeats for Portent 3.
/// </summary>
public sealed class PortentsNpcTag : GlobalNPC
{
    public override bool InstancePerEntity => true;

    internal ushort Serial;
    internal byte Role; // 0 = raider, 1 = anomaly, 2 = node
    internal byte PortentKind;
    internal bool SuppressLoot;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent })
        {
            var pTag = parent.GetGlobalNPC<PortentsNpcTag>();
            if (pTag.Serial != 0)
            {
                Serial = pTag.Serial;
                PortentKind = pTag.PortentKind;
                SuppressLoot = true;
            }
        }
    }

    public override bool PreKill(NPC npc)
    {
        if (Serial != 0 && SuppressLoot)
        {
            ModContent.GetInstance<PortentsSystem>()?.OnPortentNpcKilled(npc, this);
            return false;
        }
        return true;
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        var sys = ModContent.GetInstance<PortentsSystem>();
        if (sys == null) return;

        if (Serial != 0)
        {
            sys.OnPortentNpcKilled(npc, this);
            return;
        }

        if (PortentsRules.IsVanillaRealBoss(npc))
            sys.OnVanillaBossDefeated(npc);
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bool tagged = Serial != 0;
        bitWriter.WriteBit(tagged);
        if (!tagged) return;
        binaryWriter.Write(Serial);
        binaryWriter.Write(Role);
        binaryWriter.Write(PortentKind);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        if (!bitReader.ReadBit())
        {
            Serial = 0;
            Role = 0;
            PortentKind = 0;
            return;
        }
        Serial = binaryReader.ReadUInt16();
        Role = binaryReader.ReadByte();
        PortentKind = binaryReader.ReadByte();
    }
}

/// <summary>
/// Tracks Portents encounter ownership per Projectile so teardown removes every hazard
/// immediately with zero detonation or lingering damage.
/// </summary>
public sealed class PortentsProjTag : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    internal ushort Serial;
    internal bool Canceled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source is EntitySource_Parent { Entity: NPC parent })
        {
            var nTag = parent.GetGlobalNPC<PortentsNpcTag>();
            if (nTag.Serial != 0)
                Serial = nTag.Serial;
        }
        else if (source is EntitySource_Parent { Entity: Projectile parentProj }
            && parentProj.TryGetGlobalProjectile<PortentsProjTag>(out var pTag)
            && pTag.Serial != 0)
        {
            Serial = pTag.Serial;
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bool tagged = Main.netMode == NetmodeID.Server && Serial != 0;
        bitWriter.WriteBit(tagged);
        if (tagged) binaryWriter.Write(Serial);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader)
    {
        bool tagged = bitReader.ReadBit();
        ushort serial = tagged ? binaryReader.ReadUInt16() : (ushort)0;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Serial = serial;
    }

    public override bool PreKill(Projectile projectile, int timeLeft) => !Canceled;
}

/// <summary>
/// Centerpiece anomaly NPC for each of the four Portents (ai[0] = PortentsKind 0..3).
/// Rendered procedurally on a crisp 2x2 pixel grid with bold dark silhouettes and clear
/// fortified vs. exposed state tells. Never damages world tiles.
/// </summary>
public sealed class PortentsAnomalyNpc : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private PortentsKind Kind => (PortentsKind)Math.Clamp((int)NPC.ai[0], 0, 3);
    private bool Shielded => NPC.ai[3] > 0.5f;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 64;
        NPC.height = 80;
        NPC.lifeMax = 1600;
        NPC.defense = 14;
        NPC.damage = 24;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 4f;
        NPC.value = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.buffImmune[BuffID.Confused] = true;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = ModContent.GetInstance<PortentsSystem>();
        var tag = NPC.GetGlobalNPC<PortentsNpcTag>();
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (sys == null || !sys.IsBattle || tag.Serial != sys.EncounterSerial)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }
        }

        NPC.ai[1]++;
        int tick = (int)NPC.ai[1];
        PortentsKind kind = Kind;
        PortentsTheme pal = PortentsPalette.For(kind);

        // Hover smoothly around anchor (Dungeon Ruin gently shifts between open-air phase offsets).
        Vector2 home = sys != null && sys.Anchor != Vector2.Zero ? sys.Anchor : NPC.Center;
        float bob = MathF.Sin(tick * 0.045f) * 10f;
        Vector2 targetPos = home + new Vector2(0f, bob);

        if (kind == PortentsKind.DungeonRuin)
        {
            int phaseSlot = (tick / 540) % 3;
            float shiftX = phaseSlot == 1 ? 132f : phaseSlot == 2 ? -132f : 0f;
            float shiftY = phaseSlot == 0 ? 0f : -28f;
            Vector2 cand = home + new Vector2(shiftX, shiftY + bob);
            if (PortentsRules.InSafeWorldBounds(cand))
                targetPos = cand;
        }
        else if (kind == PortentsKind.BloodMoon)
        {
            targetPos = home + new Vector2(MathF.Cos(tick * 0.022f) * 44f, bob);
        }

        Vector2 delta = targetPos - NPC.Center;
        NPC.velocity = Vector2.Lerp(NPC.velocity, delta * 0.08f, 0.16f);
        if (NPC.velocity.LengthSquared() > 49f)
            NPC.velocity = Vector2.Normalize(NPC.velocity) * 7f;

        if (Main.netMode != NetmodeID.MultiplayerClient && sys != null)
        {
            bool shouldShield = sys.IsAnomalyShielded();
            float desired = shouldShield ? 1f : 0f;
            if (Math.Abs(NPC.ai[3] - desired) > 0.1f)
            {
                NPC.ai[3] = desired;
                NPC.netUpdate = true;
            }

            RunServerAttacks(sys, kind, tick);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(NPC.Center, pal.Accent.ToVector3() * (Shielded ? 0.55f : 0.85f));
            if (tick % (BattleEffects.Reduced ? 24 : 12) == 0)
            {
                int dustId = kind switch
                {
                    PortentsKind.BloodMoon => DustID.Blood,
                    PortentsKind.DungeonRuin => DustID.CursedTorch,
                    PortentsKind.JungleHive => DustID.JungleSpore,
                    _ => DustID.Torch
                };
                BattleEffects.Sparks(NPC.Center + Main.rand.NextVector2Circular(28f, 34f), dustId, 2, 1.4f, 0.95f);
            }
        }
    }

    private void RunServerAttacks(PortentsSystem sys, PortentsKind kind, int tick)
    {
        Player target = sys.FindNearestParticipant(NPC.Center);
        if (target == null) return;

        int tier = sys.ActiveTier;
        int hazardDamage = PortentsRules.ScaleDamage(kind == PortentsKind.BossEscalation ? 24 : 20, tier);
        int volleyDamage = PortentsRules.ScaleDamage(16, tier);
        bool enraged = NPC.life * 2 <= NPC.lifeMax;
        var src = NPC.GetSource_FromAI();

        switch (kind)
        {
            case PortentsKind.BloodMoon:
                {
                    int interval = enraged ? 270 : 340;
                    if (tick > 90 && tick % interval == 0)
                    {
                        int lanes = enraged ? 3 : 2;
                        for (int i = 0; i < lanes; i++)
                        {
                            float off = (i - (lanes - 1) * 0.5f) * 148f;
                            Vector2 pos = new(target.Center.X + off, target.Center.Y - 32f);
                            SpawnHazard(src, pos, Vector2.Zero, 0, hazardDamage, sys.EncounterSerial);
                        }
                        sys.EmitCue(PortentsCueKind.HazardWarn, target.Center);
                    }
                    if (enraged && tick % 145 == 65)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 7.6f;
                        HostileVolley.Fire(NPC, NPC.Center, dir, Payload.Blood, volleyDamage, 3, 0.22f);
                    }
                    break;
                }

            case PortentsKind.DungeonRuin:
                {
                    int interval = enraged ? 310 : 380;
                    if (tick > 110 && tick % interval == 0)
                    {
                        SpawnHazard(src, NPC.Center, Vector2.Zero, 1, hazardDamage + 4, sys.EncounterSerial, NPC.whoAmI);
                        sys.EmitCue(PortentsCueKind.HazardWarn, NPC.Center);
                    }
                    if (tick % 160 == 80)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 8.2f;
                        HostileVolley.Fire(NPC, NPC.Center, dir, Payload.Gauss, volleyDamage, enraged ? 4 : 3, 0.18f);
                    }
                    break;
                }

            case PortentsKind.JungleHive:
                {
                    int interval = enraged ? 250 : 320;
                    if (tick > 90 && tick % interval == 0)
                    {
                        int count = enraged ? 3 : 2;
                        for (int i = 0; i < count; i++)
                        {
                            Vector2 aimPos = target.Center + new Vector2((i - (count - 1) * 0.5f) * 125f, -52f);
                            Vector2 vel = (aimPos - NPC.Center).SafeNormalize(Vector2.UnitX) * 4.4f;
                            SpawnHazard(src, NPC.Center, vel, 2, hazardDamage, sys.EncounterSerial);
                        }
                        sys.EmitCue(PortentsCueKind.HazardWarn, NPC.Center);
                    }
                    if (tick % 150 == 75)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * 7.2f;
                        HostileVolley.Fire(NPC, NPC.Center, dir, Payload.Spine, volleyDamage, enraged ? 4 : 3, 0.24f);
                    }
                    break;
                }

            default: // BossEscalation
                {
                    int interval = enraged ? 280 : 350;
                    if (tick > 100 && tick % interval == 0)
                    {
                        int strikes = Math.Clamp(1 + tier, 2, 4);
                        for (int i = 0; i < strikes; i++)
                        {
                            float spread = (i - (strikes - 1) * 0.5f) * 144f;
                            Vector2 drop = new(target.Center.X + spread, target.Center.Y - 24f);
                            SpawnHazard(src, drop, Vector2.Zero, 3, hazardDamage + 4, sys.EncounterSerial);
                        }
                        sys.EmitCue(PortentsCueKind.HazardWarn, target.Center);
                    }
                    if (tick % 155 == 70)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 8.4f;
                        Payload pKind = (tier >= 2 && enraged) ? Payload.Scythe : Payload.Rune;
                        HostileVolley.Fire(NPC, NPC.Center, dir, pKind, volleyDamage, Math.Clamp(2 + tier, 3, 5), 0.16f);
                    }
                    break;
                }
        }
    }

    internal static void SpawnHazard(
        IEntitySource src, Vector2 pos, Vector2 vel, int mode, int damage, ushort serial, float ai1 = 0f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int id = Projectile.NewProjectile(
            src, pos, vel, ModContent.ProjectileType<PortentsHazardProj>(),
            damage, 1f, Main.myPlayer, mode, ai1, 0f);
        if ((uint)id < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[id];
            p.GetGlobalProjectile<PortentsProjTag>().Serial = serial;
            p.netUpdate = true;
        }
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Shielded)
            modifiers.FinalDamage *= 0.30f;
        else
            modifiers.FinalDamage *= 1.35f;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        PortentsTheme pal = PortentsPalette.For(Kind);
        if (NPC.life <= 0)
        {
            BattleEffects.Burst(NPC.Center, pal.Accent, 24, 7.5f);
            BattleEffects.Play("Split", NPC.Center, 0.85f);
            BattleEffects.Kick(NPC.Center, 7f, 1400f);
        }
        else
        {
            BattleEffects.Sparks(NPC.Center, DustID.TintableDustLighted, Shielded ? 2 : 5, Shielded ? 2f : 4f, 0.9f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        PortentsKind kind = Kind;
        PortentsTheme pal = PortentsPalette.For(kind);
        Vector2 c = NPC.Center;
        float t = Main.GameUpdateCount * 0.05f;
        float pulse = 0.5f + 0.5f * MathF.Sin(t * 2.1f);
        float flash = BattleEffects.Flash;

        // Distinct 2x2 pixel-art gothic silhouette per Portent
        switch (kind)
        {
            case PortentsKind.BloodMoon:
                // Sanguine Siphon Spire: tall gothic censer obelisk + arterial crescent crown
                ArsenalFx.PixelRect(c, 34f, 70f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c, 26f, 62f, 0f, pal.Shadow);
                ArsenalFx.PixelRect(c + new Vector2(0f, -22f), 46f, 14f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, -22f), 38f, 8f, 0f, pal.Mid);
                ArsenalFx.PixelRect(c + new Vector2(0f, 18f), 42f, 12f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, 18f), 34f, 6f, 0f, pal.Mid);
                ArsenalFx.PixelRect(c, 16f, 28f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c, 10f, 20f, 0f, pal.Accent * (0.75f + 0.25f * pulse * flash));
                // Floating crescent horns above spire
                ArsenalFx.PixelRect(c + new Vector2(-18f, -38f), 10f, 14f, -0.35f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(-18f, -38f), 6f, 10f, -0.35f, pal.Accent);
                ArsenalFx.PixelRect(c + new Vector2(18f, -38f), 10f, 14f, 0.35f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(18f, -38f), 6f, 10f, 0.35f, pal.Accent);
                break;

            case PortentsKind.DungeonRuin:
                // Spatial Ruin Monolith: fractured diamond crypt prism + counter-rotating shards
                ArsenalFx.PixelRect(c, 48f, 48f, MathHelper.PiOver4, pal.Ink);
                ArsenalFx.PixelRect(c, 40f, 40f, MathHelper.PiOver4, pal.Shadow);
                ArsenalFx.PixelRect(c, 26f, 26f, MathHelper.PiOver4, pal.Ink);
                ArsenalFx.PixelRect(c, 20f, 20f, MathHelper.PiOver4, pal.Mid);
                ArsenalFx.PixelRect(c, 10f, 10f, t * 0.6f, pal.Accent * (0.75f + 0.25f * pulse * flash));
                for (int i = 0; i < 4; i++)
                {
                    float ang = t * 0.45f + i * MathHelper.PiOver2;
                    Vector2 shard = c + ang.ToRotationVector2() * 38f;
                    ArsenalFx.PixelRect(shard, 12f, 12f, ang, pal.Ink);
                    ArsenalFx.PixelRect(shard, 6f, 6f, ang, pal.Accent);
                }
                break;

            case PortentsKind.JungleHive:
                // Mycelial Bio-Bloom Core: bulbous chitin pod + bone ribs + pulsing acid sacs
                ArsenalFx.PixelRect(c, 58f, 48f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c, 48f, 58f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c, 48f, 40f, 0f, pal.Shadow);
                ArsenalFx.PixelRect(c, 40f, 48f, 0f, pal.Shadow);
                // Bone carapace ribs
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 rib = c + new Vector2(i * 14f, -4f);
                    ArsenalFx.PixelRect(rib, 8f, 34f, i * 0.14f, pal.Ink);
                    ArsenalFx.PixelRect(rib, 4f, 28f, i * 0.14f, pal.Mid);
                }
                // Luminous acid core sacs
                float sac = 12f + pulse * 4f;
                ArsenalFx.PixelRect(c, sac + 4f, sac + 4f, MathHelper.PiOver4, pal.Ink);
                ArsenalFx.PixelRect(c, sac, sac, MathHelper.PiOver4, pal.Accent * (0.8f + 0.2f * flash));
                break;

            default:
                // Escalation War Relay: armored imperial drop-beacon tower + orbital dish
                ArsenalFx.PixelRect(c + new Vector2(0f, 6f), 44f, 64f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, 6f), 36f, 56f, 0f, pal.Shadow);
                // Side stabilizer fins
                ArsenalFx.PixelRect(c + new Vector2(-24f, 18f), 14f, 32f, 0.18f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(-24f, 18f), 8f, 26f, 0.18f, pal.Mid);
                ArsenalFx.PixelRect(c + new Vector2(24f, 18f), 14f, 32f, -0.18f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(24f, 18f), 8f, 26f, -0.18f, pal.Mid);
                // Upper orbital dish + glowing amber core
                ArsenalFx.PixelRect(c + new Vector2(0f, -32f), 50f, 12f, 0f, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, -32f), 42f, 6f, 0f, pal.Mid);
                ArsenalFx.PixelRect(c + new Vector2(0f, -6f), 18f, 18f, MathHelper.PiOver4, pal.Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, -6f), 12f, 12f, MathHelper.PiOver4, pal.Accent * (0.75f + 0.25f * pulse * flash));
                break;
        }

        // Readable fortified barrier ring vs. exposed breach reticle
        if (Shielded)
        {
            ArsenalFx.ShockRing(c, 52f + pulse * 3f, pal.Mid, pal.Accent, 4f, 20, 0.72f);
        }
        else
        {
            BattleEffects.Sight(c, 48f, Color.White * (0.65f + 0.35f * pulse), t * 0.5f);
        }

        // World-space crisp pixel HP bar above the anomaly
        float hpRatio = Math.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
        ArsenalFx.PixelBar(c - new Vector2(0f, 58f), hpRatio, Shielded ? pal.Mid : pal.Accent, pal.Accent, !Shielded, 30f);

        return false;
    }
}

/// <summary>
/// Destructible tactical sub-objective nodes for each Portent (ai[0] = PortentsKind 0..3):
/// Blood Siphon Vials, Dungeon Phase Pylons, Jungle Incubation Cysts, and War Shield Beacons.
/// </summary>
public sealed class PortentsNodeNpc : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private PortentsKind Kind => (PortentsKind)Math.Clamp((int)NPC.ai[0], 0, 3);
    private int Slot => (int)NPC.ai[2];
    private int ParentIndex => (int)NPC.ai[3];

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
    }

    public override void SetDefaults()
    {
        NPC.width = 36;
        NPC.height = 36;
        NPC.lifeMax = 320;
        NPC.defense = 8;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 0.4f;
        NPC.value = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath6;
        NPC.buffImmune[BuffID.Confused] = true;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = ModContent.GetInstance<PortentsSystem>();
        var tag = NPC.GetGlobalNPC<PortentsNpcTag>();
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (sys == null || !sys.IsBattle || tag.Serial != sys.EncounterSerial)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }
        }

        NPC.ai[1]++;
        float t = NPC.ai[1];
        PortentsKind kind = Kind;
        PortentsTheme pal = PortentsPalette.For(kind);

        if (kind == PortentsKind.BloodMoon && TryGetParent(out NPC parent))
        {
            float ang = t * 0.024f + Slot * (MathHelper.TwoPi / 3f);
            Vector2 desired = parent.Center + new Vector2(MathF.Cos(ang) * 168f, MathF.Sin(ang) * 86f - 18f);
            NPC.velocity = (desired - NPC.Center) * 0.14f;
        }
        else
        {
            NPC.velocity = new Vector2(0f, MathF.Sin(t * 0.06f + Slot * 1.4f) * 0.55f);
        }

        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, pal.Accent.ToVector3() * 0.52f);
    }

    private bool TryGetParent(out NPC parent)
    {
        parent = null;
        int idx = ParentIndex;
        if ((uint)idx >= Main.maxNPCs) return false;
        NPC candidate = Main.npc[idx];
        if (!candidate.active || candidate.type != ModContent.NPCType<PortentsAnomalyNpc>()) return false;
        parent = candidate;
        return true;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        PortentsTheme pal = PortentsPalette.For(Kind);
        if (NPC.life <= 0)
        {
            BattleEffects.Burst(NPC.Center, pal.Accent, 18, 6.2f);
            BattleEffects.Play("Shield", NPC.Center, 0.72f, 0.18f);
        }
        else
        {
            BattleEffects.Sparks(NPC.Center, DustID.TintableDustLighted, 3, 2.5f, 0.85f);
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        PortentsKind kind = Kind;
        PortentsTheme pal = PortentsPalette.For(kind);
        Vector2 c = NPC.Center;
        float t = Main.GameUpdateCount * 0.06f + Slot;
        float pulse = 0.5f + 0.5f * MathF.Sin(t * 1.8f);

        // Energy tether to parent anomaly
        if (TryGetParent(out NPC parent))
        {
            ArsenalFx.PixelLine(c, parent.Center, pal.Mid * 0.38f, 4f);
            Vector2 packet = Vector2.Lerp(c, parent.Center, (Main.GameUpdateCount % 48) / 48f);
            ArsenalFx.PixelRect(packet, 6f, 6f, MathHelper.PiOver4, pal.Accent * 0.85f);
        }

        // Distinct 2x2 pixel-art node silhouette
        float rot = kind == PortentsKind.DungeonRuin ? MathHelper.PiOver4 : 0f;
        ArsenalFx.PixelRect(c, 28f, 28f, rot, pal.Ink);
        ArsenalFx.PixelRect(c, 22f, 22f, rot, pal.Shadow);
        ArsenalFx.PixelRect(c, 14f, 14f, rot + MathHelper.PiOver4, pal.Mid);
        ArsenalFx.PixelRect(c, 8f, 8f, rot, pal.Accent * (0.75f + 0.25f * pulse * BattleEffects.Flash));
        BattleEffects.Ring(c, 22f + pulse * 2f, pal.Accent * 0.65f, 2f, 12);

        if (NPC.life < NPC.lifeMax)
        {
            float ratio = Math.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
            ArsenalFx.PixelBar(c - new Vector2(0f, 26f), ratio, pal.Mid, pal.Accent, false, 16f);
        }

        return false;
    }
}

/// <summary>
/// Unified zero-tile-damage projectile for Portents telegraphed hazards, friendly counterplay
/// stabilizer/surge zones, and world-space Omen countdown sigils.
/// ai[0] modes:
///   0 = Blood Eclipse Lance (vertical lane)
///   1 = Spatial Fold Pulse (expanding diamond wave; mitigated by PortentsSurgeBuff)
///   2 = Bio-Spore Bomb (drifting spore sac -> caustic burst)
///   3 = Orbital Drop Strike (vertical gold-crimson targeting column)
///   4 = Stabilizer / Counter-Battery Surge Zone (friendly buff ring)
///   5 = Omen Countdown Sigil (non-damaging world-space omen indicator)
/// </summary>
public sealed class PortentsHazardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private int Mode => (int)Projectile.ai[0];
    private int Age => (int)Projectile.localAI[0];

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 110;
    }

    public override void AI()
    {
        int age = (int)Projectile.localAI[0]++;
        int mode = Mode;

        if (age == 0)
        {
            switch (mode)
            {
                case 0: // Blood Eclipse Lance: 72 warn + 24 strike
                    Projectile.timeLeft = 96;
                    break;
                case 1: // Spatial Fold Pulse: 66 warn + 22 strike
                    Projectile.timeLeft = 88;
                    break;
                case 2: // Bio-Spore Bomb: 60 drift + 18 burst
                    Projectile.timeLeft = 78;
                    break;
                case 3: // Orbital Drop Strike: 78 warn + 22 strike
                    Projectile.timeLeft = 100;
                    break;
                case 4: // Friendly Stabilizer / Counter-Battery Surge Zone
                    Projectile.hostile = false;
                    Projectile.friendly = false;
                    Projectile.damage = 0;
                    Projectile.timeLeft = 320;
                    break;
                case 5: // World-space Omen Countdown Sigil
                    Projectile.hostile = false;
                    Projectile.friendly = false;
                    Projectile.damage = 0;
                    Projectile.timeLeft = 1200;
                    break;
            }
        }

        if (mode == 2)
        {
            if (age < 60)
                Projectile.velocity *= 0.965f;
            else
                Projectile.velocity = Vector2.Zero;
        }
        else if (mode == 5)
        {
            var sys = ModContent.GetInstance<PortentsSystem>();
            if (sys == null || sys.Phase != PortentsPhase.Omen)
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = sys.Anchor;
            Projectile.timeLeft = Math.Max(Projectile.timeLeft, 30);
        }
        else if (mode == 4)
        {
            // Grant PortentsSurgeBuff to players standing inside the friendly Stabilizer / Surge ring
            const float radiusSq = 126f * 126f;
            if (Main.netMode != NetmodeID.Server)
            {
                Player lp = Main.LocalPlayer;
                if (lp is { active: true, dead: false, ghost: false } && lp.DistanceSQ(Projectile.Center) <= radiusSq)
                    lp.AddBuff(ModContent.BuffType<PortentsSurgeBuff>(), 180);
            }
            else if (age % 12 == 0)
            {
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!p.dead && !p.ghost && p.DistanceSQ(Projectile.Center) <= radiusSq)
                        p.AddBuff(ModContent.BuffType<PortentsSurgeBuff>(), 180);
                }
            }
        }

        // One-shot impact sound & particles at exact strike activation tick
        if (!Main.dedServ)
        {
            int strikeTick = StrikeStartTick(mode);
            if (strikeTick > 0 && age == strikeTick)
            {
                PortentsTheme pal = PortentsPalette.For(mode);
                string cue = mode switch
                {
                    0 => "Strike",
                    1 => "Warp",
                    2 => "Burst",
                    _ => "Overload"
                };
                BattleEffects.Play(cue, Projectile.Center, 0.72f);
                BattleEffects.Kick(Projectile.Center, mode == 3 ? 6f : 4f, 1100f);
                BattleEffects.Burst(Projectile.Center, pal.Accent, 14, 5.5f);
            }
        }
    }

    private static int StrikeStartTick(int mode) => mode switch
    {
        0 => 72,
        1 => 66,
        2 => 60,
        3 => 78,
        _ => -1
    };

    private bool IsStriking()
    {
        int start = StrikeStartTick(Mode);
        return start > 0 && Age >= start;
    }

    public override bool? CanDamage()
    {
        if (Mode >= 4) return false;
        return IsStriking() ? null : false;
    }

    public override bool CanHitPlayer(Player target)
    {
        if (!IsStriking()) return false;
        if (Mode == 1 && target.GetModPlayer<PortentsPlayer>().SpatialShielded)
            return false;
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsStriking()) return false;
        Vector2 c = Projectile.Center;
        switch (Mode)
        {
            case 0: // Blood Eclipse Lance vertical column
                return targetHitbox.Intersects(new Rectangle((int)c.X - 24, (int)c.Y - 310, 48, 620));

            case 1: // Spatial Fold expanding ring (annulus/disc up to 310px)
                {
                    float prog = Math.Clamp((Age - 66) / 22f, 0f, 1f);
                    float r = 70f + prog * 240f;
                    Vector2 closest = new(
                        Math.Clamp(c.X, targetHitbox.Left, targetHitbox.Right),
                        Math.Clamp(c.Y, targetHitbox.Top, targetHitbox.Bottom));
                    float d = Vector2.Distance(c, closest);
                    return d <= r && d >= Math.Max(0f, r - 64f);
                }

            case 2: // Bio-Spore Bomb burst disc
                {
                    Vector2 closest = new(
                        Math.Clamp(c.X, targetHitbox.Left, targetHitbox.Right),
                        Math.Clamp(c.Y, targetHitbox.Top, targetHitbox.Bottom));
                    return Vector2.DistanceSquared(c, closest) <= 106f * 106f;
                }

            case 3: // Orbital Drop Strike vertical column
                return targetHitbox.Intersects(new Rectangle((int)c.X - 34, (int)c.Y - 360, 68, 720));

            default:
                return false;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        switch (Mode)
        {
            case 0:
                target.AddBuff(BuffID.Bleeding, 150);
                break;
            case 1:
                target.AddBuff(BuffID.BrokenArmor, 120);
                break;
            case 2:
                target.AddBuff(BuffID.Poisoned, 150);
                break;
            case 3:
                target.AddBuff(BuffID.OnFire, 150);
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        int mode = Mode;
        int age = Age;
        Vector2 c = Projectile.Center;
        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;

        switch (mode)
        {
            case 0: // Blood Eclipse Lance
            case 3: // Orbital Drop Strike
                {
                    PortentsTheme pal = PortentsPalette.For(mode == 0 ? PortentsKind.BloodMoon : PortentsKind.BossEscalation);
                    int warnTicks = mode == 0 ? 72 : 78;
                    float halfW = mode == 0 ? 24f : 34f;
                    float halfH = mode == 0 ? 310f : 360f;
                    Vector2 top = c - Vector2.UnitY * halfH;
                    Vector2 bot = c + Vector2.UnitY * halfH;

                    if (age < warnTicks)
                    {
                        float p = age / (float)warnTicks;
                        float edge = halfW * (1.35f - 0.35f * p);
                        Color lineCol = Color.Lerp(pal.Mid, pal.Accent, p);
                        ArsenalFx.PixelLine(top - Vector2.UnitX * edge, bot - Vector2.UnitX * edge, lineCol * (0.55f + 0.35f * p), 2f);
                        ArsenalFx.PixelLine(top + Vector2.UnitX * edge, bot + Vector2.UnitX * edge, lineCol * (0.55f + 0.35f * p), 2f);
                        BattleEffects.Sight(c, Math.Max(14f, edge + 10f - p * 14f), pal.Accent * 0.85f, age * 0.05f);
                        if (!reduced)
                            ArsenalFx.PixelLine(top, bot, pal.Shadow * (0.14f + 0.16f * p), halfW * 1.8f);
                    }
                    else
                    {
                        float fade = Math.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
                        float w = halfW * 2f * (0.45f + 0.55f * fade);
                        ArsenalFx.PixelLine(top, bot, pal.Ink * (0.85f * fade), w + 6f);
                        ArsenalFx.PixelLine(top, bot, pal.Shadow * (0.95f * fade), w);
                        ArsenalFx.PixelLine(top, bot, pal.Accent * (fade * (0.68f + 0.32f * flash)), MathF.Max(4f, w * 0.52f));
                        ArsenalFx.PixelLine(top, bot, Color.White * (fade * flash * 0.85f), MathF.Max(2f, w * 0.22f));
                    }
                    break;
                }

            case 1: // Spatial Fold Pulse
                {
                    PortentsTheme pal = PortentsPalette.DungeonRuin;
                    if (age < 66)
                    {
                        float p = age / 66f;
                        float r = 310f * (1f - p * 0.15f);
                        ArsenalFx.ShockRing(c, r, pal.Shadow, pal.Mid, 2f, 8, 0.38f + 0.42f * p);
                        ArsenalFx.ShockRing(c, 50f + p * 260f, pal.Mid, pal.Accent, 2f, 4, 0.65f);
                    }
                    else
                    {
                        float prog = Math.Clamp((age - 66) / 22f, 0f, 1f);
                        float fade = 1f - prog * 0.7f;
                        float r = 70f + prog * 240f;
                        ArsenalFx.ShockRing(c, r, pal.Ink, pal.Accent, 8f, 16, fade);
                        ArsenalFx.ShockRing(c, MathF.Max(12f, r - 12f), pal.Mid, Color.White, 4f, 8, fade * flash);
                    }
                    break;
                }

            case 2: // Bio-Spore Bomb
                {
                    PortentsTheme pal = PortentsPalette.JungleHive;
                    if (age < 60)
                    {
                        float p = age / 60f;
                        float r = 24f + p * 82f;
                        BattleEffects.Ring(c, r, pal.Accent * (0.45f + 0.45f * p), 2f, 16);
                        ArsenalFx.PixelRect(c, 20f, 20f, age * 0.08f, pal.Ink);
                        ArsenalFx.PixelRect(c, 14f, 14f, age * 0.08f, pal.Shadow);
                        ArsenalFx.PixelRect(c, 8f, 8f, -age * 0.08f, pal.Accent);
                    }
                    else
                    {
                        float fade = Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
                        float r = 106f * (0.55f + 0.45f * (1f - fade));
                        ArsenalFx.ShockRing(c, r, pal.Ink, pal.Accent, 8f, 18, fade);
                        ArsenalFx.ShockRing(c, r * 0.62f, pal.Shadow, pal.Mid, 4f, 12, fade * 0.85f);
                    }
                    break;
                }

            case 4: // Friendly Stabilizer / Surge Zone
                {
                    int themeKind = (int)Projectile.ai[1] == 3 ? 3 : 1;
                    PortentsTheme pal = PortentsPalette.For(themeKind);
                    float fade = Math.Clamp(Math.Min(age / 16f, Projectile.timeLeft / 32f), 0f, 1f);
                    float spin = Main.GameUpdateCount * 0.03f;
                    ArsenalFx.ShockRing(c, 122f, pal.Ink, pal.Accent, 4f, 20, fade * 0.88f);
                    BattleEffects.Ring(c, 92f, pal.Mid * (fade * 0.55f), 2f, 12, spin);
                    ArsenalFx.PixelRect(c, 14f, 14f, spin, pal.Ink * fade);
                    ArsenalFx.PixelRect(c, 8f, 8f, spin, pal.Accent * fade);
                    break;
                }

            case 5: // World-space Omen Countdown Sigil
                {
                    var sys = ModContent.GetInstance<PortentsSystem>();
                    if (sys == null || sys.ActiveKind < 0) return false;
                    PortentsTheme pal = PortentsPalette.For(sys.ActiveKind);
                    float progress = sys.OmenDuration > 0
                        ? Math.Clamp(1f - sys.Timer / (float)sys.OmenDuration, 0f, 1f)
                        : 0.5f;
                    float spin = Main.GameUpdateCount * 0.035f;
                    float outerR = MathHelper.Lerp(118f, 44f, progress);
                    ArsenalFx.ShockRing(c, outerR, pal.Ink, pal.Accent, 4f, 16, 0.85f);
                    BattleEffects.Sight(c, 34f, pal.Mid * 0.9f, -spin);
                    ArsenalFx.PixelRect(c, 18f, 18f, MathHelper.PiOver4 + spin, pal.Ink);
                    ArsenalFx.PixelRect(c, 10f, 10f, MathHelper.PiOver4 + spin, pal.Accent * (0.7f + 0.3f * flash));
                    break;
                }
        }

        return false;
    }
}
