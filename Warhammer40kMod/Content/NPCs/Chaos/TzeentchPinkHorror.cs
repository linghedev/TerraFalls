using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Chaos;

public class TzeentchPinkHorror : ModNPC
{
    private int _castTimer;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 42;
        NPC.damage = 26;
        NPC.defense = 8;
        NPC.lifeMax = 135;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
        NPC.value = Item.buyPrice(silver: 6);
        NPC.knockBackResist = 0.55f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        NPC.TargetClosest(true);
        Player target = Main.player[NPC.target];
        if (!target.active || target.dead)
            return;

        _castTimer++;
        float dist = Vector2.Distance(NPC.Center, target.Center);
        if (_castTimer >= 105 && dist < 420f && Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            _castTimer = 0;
            SoundEngine.PlaySound(SoundID.Item20 with { Pitch = 0.2f, Volume = 0.65f }, NPC.Center);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 vel = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction) * 8.5f;
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    vel,
                    ModContent.ProjectileType<WarpFlameProjectile>(),
                    15,
                    1.5f,
                    Main.myPlayer
                );
            }
        }

        if (Main.rand.NextBool(6))
        {
            int d = Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Shadowflame, 0f, -0.6f, 80, Color.HotPink, 0.95f);
            Main.dust[d].noGravity = true;
        }
    }

    public override void OnKill() => Split();

    internal void Split()
    {
        // Classic Tzeentch Split: a slain Pink Horror divides into 2 Blue Horrors!
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int blueType = ModContent.NPCType<TzeentchBlueHorror>();
        for (int i = -1; i <= 1; i += 2)
        {
            int idx = NPC.NewNPC(NPC.GetSource_Death(), (int)NPC.Center.X + i * 14, (int)NPC.Center.Y, blueType);
            if (idx >= 0 && idx < Main.maxNPCs)
            {
                Main.npc[idx].velocity = new Vector2(i * 3.2f, -4.2f);
                Main.npc[idx].netUpdate = true;
            }
        }
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life <= 0)
        {
            for (int i = 0; i < 18; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(4f, 4f);
                int d = Dust.NewDust(NPC.Center, 8, 8, DustID.Shadowflame, vel.X, vel.Y, 60, Color.HotPink, 1.35f);
                Main.dust[d].noGravity = true;
            }
        }
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.14 + 0.14;
        NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneHallow)
            return 0.12f;
        if (spawnInfo.Player.ZoneCorrupt || spawnInfo.Player.ZoneCrimson)
            return 0.06f;
        if (!Main.dayTime && spawnInfo.Player.ZoneOverworldHeight)
            return 0.06f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 2, 1, 2));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheHallow,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.TzeentchPinkHorror"),
        ]);
    }
}
