using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Content.NPCs.Tyranids;

public class TyranidHormagaunt : ModNPC
{
    private int _pounceCooldown;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 34;
        NPC.damage = 30;
        NPC.defense = 9;
        NPC.lifeMax = 115;
        NPC.HitSound = SoundID.NPCHit31;
        NPC.DeathSound = SoundID.NPCDeath34;
        NPC.value = Item.buyPrice(silver: 4, copper: 50);
        NPC.knockBackResist = 0.55f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.spriteDirection = NPC.direction;
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X * 1.055f, -4.9f, 4.9f);

        if (_pounceCooldown > 0)
            _pounceCooldown--;

        Player target = Main.player[NPC.target];
        if (target.active && !target.dead && NPC.velocity.Y == 0f && _pounceCooldown <= 0)
        {
            float dist = Vector2.Distance(NPC.Center, target.Center);
            if (dist > 65f && dist < 240f)
            {
                NPC.velocity.X = Math.Sign(target.Center.X - NPC.Center.X) * 7.2f;
                NPC.velocity.Y = -6.8f;
                _pounceCooldown = 80;
                NPC.netUpdate = true;
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 120);
    }

    public override void FindFrame(int frameHeight)
    {
        if (NPC.velocity.Y != 0f)
        {
            NPC.frame.Y = 3 * frameHeight;
            return;
        }

        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.2 + 0.12;
        // The raised scythes on frame 3 signal a leap. Alternate ground strides through frame 0.
        int step = (int)NPC.frameCounter % 4;
        NPC.frame.Y = (step == 3 ? 2 : step % 2) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneJungle)
            return 0.15f;
        if (!Main.dayTime && spawnInfo.Player.ZoneOverworldHeight)
            return 0.08f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<TyranidChitin>(), 1, 1, 3));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Jungle,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.TyranidHormagaunt"),
        ]);
    }
}
