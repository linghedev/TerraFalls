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

public class TzeentchBlueHorror : ModNPC
{
    private int _castTimer;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 24;
        NPC.height = 32;
        NPC.damage = 18;
        NPC.defense = 5;
        NPC.lifeMax = 55;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
        NPC.value = Item.buyPrice(silver: 2);
        NPC.knockBackResist = 0.7f;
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
        if (_castTimer >= 130 && Vector2.Distance(NPC.Center, target.Center) < 340f)
        {
            _castTimer = 0;
            SoundEngine.PlaySound(SoundID.Item20 with { Pitch = 0.45f, Volume = 0.5f }, NPC.Center);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 vel = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction) * 7.5f;
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    vel,
                    ModContent.ProjectileType<WarpFlameProjectile>(),
                    11,
                    1f,
                    Main.myPlayer
                );
            }
        }
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter += Math.Abs(NPC.velocity.X) * 0.16 + 0.15;
        NPC.frame.Y = ((int)NPC.frameCounter % 4) * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 3, 1, 1));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.TzeentchBlueHorror"),
        ]);
    }
}
