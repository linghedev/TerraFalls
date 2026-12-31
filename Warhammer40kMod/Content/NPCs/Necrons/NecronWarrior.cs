using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Necrons;

public class NecronWarrior : ModNPC
{
    private int _fireTimer;
    private bool _hasReanimated;
    private int _reanimateTicks;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 48;
        NPC.damage = 28;
        NPC.defense = 16;
        NPC.lifeMax = 185;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = Item.buyPrice(silver: 8);
        NPC.knockBackResist = 0.2f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_hasReanimated);
        writer.Write(_reanimateTicks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _hasReanimated = reader.ReadBoolean();
        _reanimateTicks = reader.ReadInt32();
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        // Relentless steady metallic march
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, -1.9f, 1.9f);

        // Necron Reanimation Protocols: triggers once when health drops below 30%
        if (!_hasReanimated && NPC.life > 0 && NPC.life < NPC.lifeMax * 0.30f)
        {
            _hasReanimated = true;
            _reanimateTicks = 75;
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.25f, Volume = 0.85f }, NPC.Center);
            NPC.netUpdate = true;
        }

        if (_reanimateTicks > 0)
        {
            _reanimateTicks--;
            NPC.velocity.X *= 0.6f;
            Lighting.AddLight(NPC.Center, 0.1f, 0.95f, 0.35f);

            for (int i = 0; i < 2; i++)
            {
                Vector2 pos = NPC.Center + Main.rand.NextVector2Circular(22f, 28f);
                int d = Dust.NewDust(pos, 4, 4, DustID.CursedTorch, 0f, -1.4f, 60, Color.LimeGreen, 1.25f);
                Main.dust[d].noGravity = true;
            }

            if (_reanimateTicks % 15 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                int heal = Math.Max(6, NPC.lifeMax / 14);
                NPC.life = Math.Min(NPC.lifeMax, NPC.life + heal);
                NPC.HealEffect(heal);
                NPC.netUpdate = true;
            }

            return;
        }

        NPC.TargetClosest(true);
        Player target = Main.player[NPC.target];
        if (!target.active || target.dead)
            return;

        _fireTimer++;
        float dist = Vector2.Distance(NPC.Center, target.Center);
        if (_fireTimer >= 95 && dist < 440f && Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            _fireTimer = 0;
            SoundEngine.PlaySound(SoundID.Item12 with { Pitch = -0.35f, Volume = 0.7f }, NPC.Center);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center + dir * 16f,
                    dir * 10.5f,
                    ModContent.ProjectileType<GaussBeamProjectile>(),
                    17,
                    1.5f,
                    Main.myPlayer
                );
            }
        }
    }

    public override void FindFrame(int frameHeight)
    {
        if (Math.Abs(NPC.velocity.X) > 0.15f)
        {
            NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.14 + 0.08;
            NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
        }
        else
        {
            NPC.frame.Y = 0;
        }
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneDesert || spawnInfo.Player.ZoneUndergroundDesert)
            return 0.11f;
        if (spawnInfo.Player.ZoneRockLayerHeight || spawnInfo.Player.ZoneDirtLayerHeight)
            return 0.09f;
        if (!Main.dayTime && spawnInfo.Player.ZoneOverworldHeight)
            return 0.05f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<NecrodermisShard>(), 1, 1, 3));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<CeramiteScrap>(), 4, 1, 2));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Caverns,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Desert,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.NecronWarrior"),
        ]);
    }
}
