using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Content.NPCs.Chaos;

public class NurglePlaguebearer : ModNPC
{
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 32;
        NPC.height = 48;
        NPC.damage = 28;
        NPC.defense = 18;
        NPC.lifeMax = 240;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = Item.buyPrice(silver: 7);
        NPC.knockBackResist = 0.18f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        // Lumbering, inexorable plague march
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, -1.75f, 1.75f);

        if (Main.rand.NextBool(5))
        {
            int d = Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GreenFairy, 0f, -0.4f, 110, Color.YellowGreen, 0.9f);
            Main.dust[d].noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(BuffID.Poisoned, 240);
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.12 + 0.08;
        NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneCorrupt)
            return 0.14f;
        if (spawnInfo.Player.ZoneJungle)
            return 0.07f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 1, 1, 2));
        npcLoot.Add(ItemDropRule.Common(ItemID.RottenChunk, 2, 1, 2));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheCorruption,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Jungle,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.NurglePlaguebearer"),
        ]);
    }
}
