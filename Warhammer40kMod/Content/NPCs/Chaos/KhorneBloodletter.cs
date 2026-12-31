using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Content.NPCs.Chaos;

public class KhorneBloodletter : ModNPC
{
    private int _leapCooldown;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 48;
        NPC.damage = 38;
        NPC.defense = 10;
        NPC.lifeMax = 155;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath2;
        NPC.value = Item.buyPrice(silver: 6);
        NPC.knockBackResist = 0.45f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X * 1.035f, -4.4f, 4.4f);

        if (_leapCooldown > 0)
            _leapCooldown--;

        Player target = Main.player[NPC.target];
        if (target.active && !target.dead && NPC.velocity.Y == 0f && _leapCooldown <= 0)
        {
            float dist = Vector2.Distance(NPC.Center, target.Center);
            if (dist > 70f && dist < 240f)
            {
                NPC.velocity.X = Math.Sign(target.Center.X - NPC.Center.X) * 6.2f;
                NPC.velocity.Y = -6.5f;
                _leapCooldown = 95;
                NPC.netUpdate = true;
            }
        }

        if (Main.rand.NextBool(6))
        {
            int d = Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.CrimsonTorch, 0f, -0.5f, 90, default, 0.9f);
            Main.dust[d].noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 150);
    }

    public override void FindFrame(int frameHeight)
    {
        if (NPC.velocity.Y != 0f)
        {
            NPC.frame.Y = 3 * frameHeight;
            return;
        }

        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.16 + 0.12;
        NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneCrimson)
            return 0.14f;
        if (spawnInfo.Player.ZoneUnderworldHeight)
            return 0.12f;
        if (Main.bloodMoon && spawnInfo.Player.ZoneOverworldHeight)
            return 0.14f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 1, 1, 2));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<CeramiteScrap>(), 4, 1, 2));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheCrimson,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheUnderworld,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.KhorneBloodletter"),
        ]);
    }
}
