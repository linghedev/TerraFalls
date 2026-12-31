using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Chaos;

public class ChaosSpaceMarine : ModNPC
{
    private int _fireTimer;
    private int _burstRemaining;

    public override void SetStaticDefaults()
    {
        // Two stances, each with idle, eight stride frames and a jump.
        Main.npcFrameCount[Type] = 20;
    }

    public override void SetDefaults()
    {
        NPC.width = 34;
        NPC.height = 50;
        NPC.damage = 34;
        NPC.defense = 16;
        NPC.lifeMax = 210;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = Item.buyPrice(silver: 9);
        NPC.knockBackResist = 0.25f;
        NPC.aiStyle = NPCAIStyleID.Fighter;
        AIType = NPCID.Zombie;
    }

    public override void PostAI()
    {
        NPC.TargetClosest(true);
        NPC.spriteDirection = NPC.direction;
        Player target = Main.player[NPC.target];
        if (!target.active || target.dead)
            return;

        float dist = Vector2.Distance(NPC.Center, target.Center);
        bool canSee = Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height);

        if (dist < 460f && canSee)
        {
            _fireTimer++;
            if (!Main.dedServ && (_burstRemaining > 0 || _fireTimer >= 95))
                Lighting.AddLight(NPC.Center, 0.19f, 0.32f, 0.06f);
            if (_burstRemaining > 0 && _fireTimer >= 12)
            {
                FireChaosBolt(target);
                _burstRemaining--;
                _fireTimer = 0;
            }
            else if (_burstRemaining <= 0 && _fireTimer >= 115)
            {
                _burstRemaining = 3;
                _fireTimer = 0;
            }

            if (dist < 280f && _burstRemaining > 0)
                NPC.velocity.X *= 0.86f;
        }
    }

    private void FireChaosBolt(Player target)
    {
        SoundEngine.PlaySound(SoundID.Item36 with { Pitch = -0.45f, Volume = 0.65f }, NPC.Center);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 muzzle = NPC.Center + new Vector2(19 * NPC.spriteDirection, -9);
        if (!Collision.CanHitLine(NPC.Center, 1, 1, muzzle, 1, 1))
            muzzle = NPC.Center;
        Vector2 dir = (target.Center - muzzle).SafeNormalize(Vector2.UnitX * NPC.direction);
        Vector2 vel = dir.RotatedByRandom(0.06f) * 9.5f;
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            muzzle,
            vel,
            ModContent.ProjectileType<ChaosBoltProjectile>(),
            16,
            2f,
            Main.myPlayer
        );
    }

    public override void FindFrame(int frameHeight)
    {
        const int framesPerStance = 10;
        int frame = 0;
        if (NPC.velocity.Y != 0f)
            frame = framesPerStance - 1;
        else if (Math.Abs(NPC.velocity.X) > 0.2f)
        {
            NPC.frameCounter = (NPC.frameCounter + Math.Abs(NPC.velocity.X)) % 32;
            frame = 1 + (int)(NPC.frameCounter / 4);
        }

        // Raise the bolter before the first shot and keep the feet in phase.
        if (_burstRemaining > 0 || _fireTimer >= 95)
            frame += framesPerStance;

        // A code-only hot reload can leave the previous four-frame atlas in memory.
        NPC.frame.Y = frame % Main.npcFrameCount[Type] * frameHeight;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (spawnInfo.PlayerSafe || spawnInfo.Invasion)
            return 0f;

        if (spawnInfo.Player.ZoneUnderworldHeight)
            return 0.10f;
        if (spawnInfo.Player.ZoneCorrupt || spawnInfo.Player.ZoneCrimson)
            return 0.09f;
        if (!Main.dayTime && spawnInfo.Player.ZoneOverworldHeight)
            return 0.06f;

        return 0f;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<CeramiteScrap>(), 1, 2, 4));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<WarpEssence>(), 2, 1, 2));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<BoltRound>(), 3, 12, 24));
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.TheUnderworld,
            new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.ChaosSpaceMarine"),
        ]);
    }
}
