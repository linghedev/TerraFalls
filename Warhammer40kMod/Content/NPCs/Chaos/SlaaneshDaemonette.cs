using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Content.NPCs.Chaos;

public class SlaaneshDaemonette : ModNPC
{
    private int _dashCooldown;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 46;
        NPC.damage = 34;
        NPC.defense = 8;
        NPC.lifeMax = 130;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
        NPC.value = Item.buyPrice(silver: 6);
        NPC.knockBackResist = 0.6f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        // Blindingly fast graceful sprint
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X * 1.06f, -5.2f, 5.2f);

        if (_dashCooldown > 0)
            _dashCooldown--;

        Player target = Main.player[NPC.target];
        if (target.active && !target.dead && NPC.velocity.Y == 0f && _dashCooldown <= 0)
        {
            float dist = Vector2.Distance(NPC.Center, target.Center);
            if (dist > 60f && dist < 260f)
            {
                NPC.velocity.X = Math.Sign(target.Center.X - NPC.Center.X) * 7.4f;
                NPC.velocity.Y = -5.6f;
                _dashCooldown = 75;
                NPC.netUpdate = true;
            }
        }

        if (Main.rand.NextBool(6))
        {
            int d = Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.PinkTorch, 0f, 0f, 90, default, 0.9f);
            Main.dust[d].noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(BuffID.BrokenArmor, 180);
    }

    public override void FindFrame(int frameHeight)
    {
        if (NPC.velocity.Y != 0f)
        {
            NPC.frame.Y = 3 * frameHeight;
            return;
        }

        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.18 + 0.12;
        NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneHallow)
            return 0.12f;
        if (!Main.dayTime && spawnInfo.Player.ZoneDesert)
            return 0.09f;
        if (!Main.dayTime && spawnInfo.Player.ZoneOverworldHeight)
            return 0.05f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 1, 1, 2));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheHallow,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.SlaaneshDaemonette"),
        ]);
    }
}
