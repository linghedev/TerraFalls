using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed class EnvoysEmissary : ModNPC
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public int FactionId => Math.Clamp((int)MathF.Round(NPC.ai[0]), 0, EnvoysCatalog.Count - 1);

    private float _idleTimer;
    private float _salute;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.ActsLikeTownNPC[Type] = false;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 48;
        NPC.damage = 0;
        NPC.defense = 999;
        NPC.lifeMax = 500;
        NPC.knockBackResist = 0f;
        NPC.friendly = true;
        NPC.immortal = true;
        NPC.dontTakeDamage = true;
        NPC.dontTakeDamageFromHostiles = true;
        NPC.chaseable = false;
        NPC.lavaImmune = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.npcSlots = 0f;
        NPC.HitSound = null;
        NPC.DeathSound = null;
        for (int i = 0; i < NPC.buffImmune.Length; i++)
            NPC.buffImmune[i] = true;
    }

    public override bool NeedSaving() => false;
    public override bool CheckActive() => false;
    public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;
    public override bool CanGoToStatue(bool toKingStatue) => false;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override bool? CanBeHitByItem(Player player, Item item) => false;
    public override bool? CanBeHitByProjectile(Projectile projectile) => false;

    public override void ModifyTypeName(ref string typeName)
    {
        if (NPC.IsABestiaryIconDummy) return;
        int f = (int)MathF.Round(NPC.ai[0]);
        if ((uint)f < EnvoysCatalog.Count)
            typeName = Words.Text("Ascension.Envoys.DisplayTitle",
                EnvoysCatalog.CharName(f), Conquest.Faction(f));
    }

    public override bool CanChat() => !NPC.IsABestiaryIconDummy && (uint)(int)MathF.Round(NPC.ai[0]) < EnvoysCatalog.Count;

    public override string GetChat()
    {
        int f = FactionId;
        Player p = Main.LocalPlayer;
        int rank = Conquest.Rank(p, f);
        EnvoysSystem sys = EnvoysSystem.Instance;
        byte prog = sys != null ? sys.GetProgress(p, f) : (byte)0;

        if (rank == 0)
        {
            return Words.Text("Ascension.Envoys.Chat.Intro",
                Words.Text($"Ascension.Envoys.Story.{f:D2}"),
                Words.Text($"Ascension.Envoys.Mission.{f:D2}"));
        }

        if (rank == 1)
        {
            bool ready = EnvoysCatalog.IsObjectiveMet(p, f, prog, out bool favBlocked);
            string hint = EnvoysCatalog.FormatActiveHint(p, f, prog);
            if (ready)
                return Words.Text("Ascension.Envoys.Chat.Ready",
                    Words.Text($"Ascension.Envoys.Mission.{f:D2}"), hint);
            if (favBlocked)
                return Words.Text("Ascension.Envoys.Chat.Active",
                    Words.Text($"Ascension.Envoys.Mission.{f:D2}"),
                    Words.Text("Ascension.Envoys.Hint.Unfavorite"));
            return Words.Text("Ascension.Envoys.Chat.Active",
                Words.Text($"Ascension.Envoys.Mission.{f:D2}"), hint);
        }

        if (rank == 2)
        {
            if (Mobilization.TrialRequirement(f) is string requirement) return Words.Text(requirement);
            return Words.Text("Ascension.Envoys.Chat.Trial",
                Words.Text($"Ascension.Envoys.TrialLead.{f:D2}"), f);
        }

        return Words.Text($"Ascension.Envoys.Epilogue.{f:D2}");
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        int f = FactionId;
        int rank = Conquest.Rank(Main.LocalPlayer, f);
        EnvoysSystem sys = EnvoysSystem.Instance;
        byte prog = sys != null ? sys.GetProgress(Main.LocalPlayer, f) : (byte)0;

        switch (rank)
        {
            case 0:
                button = Words.Text("Ascension.Envoys.Btn.Accept");
                button2 = Words.Text("Ascension.Envoys.Btn.Story");
                break;
            case 1:
                bool ready = EnvoysCatalog.IsObjectiveMet(Main.LocalPlayer, f, prog, out _);
                button = Words.Text(ready ? "Ascension.Envoys.Btn.TurnIn" : "Ascension.Envoys.Btn.Check");
                button2 = Words.Text("Ascension.Envoys.Btn.Hint");
                break;
            case 2:
                button = Words.Text(Mobilization.TrialRequirement(f)==null ? "Ascension.Envoys.Btn.Trial" : "Ascension.Envoys.Btn.Check");
                button2 = Words.Text("Ascension.Envoys.Btn.TrialInfo");
                break;
            default:
                button = Words.Text("Ascension.Envoys.Btn.Epilogue");
                button2 = Words.Text("Ascension.Envoys.Btn.Recap");
                break;
        }
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        int f = FactionId;
        Player p = Main.LocalPlayer;
        int rank = Conquest.Rank(p, f);
        EnvoysSystem sys = EnvoysSystem.Instance;

        if (rank==2 && Mobilization.TrialRequirement(f) is string gate)
        {
            Main.npcChatText=Words.Text(gate);
            return;
        }
        if (!firstButton)
        {
            // Secondary local dialogue button (story / detailed hint / trial guide / recap)
            Main.npcChatText = rank switch
            {
                0 => Words.Text($"Ascension.Envoys.Story.{f:D2}"),
                1 => Words.Text("Ascension.Envoys.Chat.DetailHint",
                    Words.Text($"Ascension.Envoys.Mission.{f:D2}"),
                    sys != null ? sys.Status(p, f) : ""),
                2 => Words.Text("Ascension.Envoys.TrialInstruct",
                    EnvoysCatalog.CharName(f), Conquest.Faction(f), f),
                _ => Words.Text("Ascension.Envoys.Chat.Recap",
                    Words.Text($"Ascension.Envoys.Story.{f:D2}"),
                    Words.Text($"Ascension.Envoys.Return.{f:D2}"))
            };
            return;
        }

        // Primary button
        if (rank == 2)
        {
            if (Conquest.Busy)
            {
                Main.npcChatText = Words.Text("Ascension.Envoys.TrialBusy", f);
                return;
            }
            if (Conquest.Module(3) == null)
            {
                Main.npcChatText = Words.Text("Ascension.Envoys.TrialInstruct",
                    EnvoysCatalog.CharName(f), Conquest.Faction(f), f);
                return;
            }
            Main.npcChatText = Words.Text($"Ascension.Envoys.TrialLead.{f:D2}");
            Conquest.Send(3, 0, f);
            return;
        }

        // Ranks 0, 1, 3 -> Channel 2 Action 0 Value f
        Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, f);
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.npcChatText = GetChat();
    }

    public override void AI()
    {
        int f = (int)MathF.Round(NPC.ai[0]);
        if ((uint)f >= EnvoysCatalog.Count)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) NPC.active = false;
            return;
        }

        Vector2 post = Conquest.Post(f);
        if (post != Vector2.Zero)
        {
            NPC.Bottom = post;
            NPC.velocity = Vector2.Zero;
        }

        // Face nearest active player within 560px
        float bestSq = 560f * 560f;
        Player nearest = null;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player pl = Main.player[i];
            if (pl == null || !pl.active) continue;
            float dSq = pl.DistanceSQ(NPC.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearest = pl;
            }
        }
        if (nearest != null)
            NPC.direction = nearest.Center.X >= NPC.Center.X ? 1 : -1;
        else if (NPC.direction == 0)
            NPC.direction = (f % 2 == 0) ? 1 : -1;
        NPC.spriteDirection = NPC.direction;

        _idleTimer++;
        bool close = nearest != null && bestSq <= 165f * 165f;
        _salute = MathHelper.Lerp(_salute, close ? 1f : 0f, 0.14f);

        // Capped subtle faction glow & ambient particle on clients only
        if (!Main.dedServ && Main.LocalPlayer is { active: true } lp && lp.DistanceSQ(NPC.Center) < 620f * 620f)
        {
            Color accent = EnvoysCatalog.GetPalette(f).Accent;
            Lighting.AddLight(NPC.Center - new Vector2(0f, 16f), accent.ToVector3() * 0.22f);

            if (!BattleEffects.Reduced && Main.GameUpdateCount % 36 == (ulong)(f % 36))
            {
                EnvoysBackStyle back = EnvoysCatalog.All[f].Back;
                if (back is EnvoysBackStyle.BrazierHalo or EnvoysBackStyle.WarpAura or EnvoysBackStyle.SporeChimney or EnvoysBackStyle.OrbitingOrb)
                {
                    var d = Dust.NewDustPerfect(
                        NPC.Center + new Vector2(-NPC.direction * 14f, -24f),
                        DustID.TintableDustLighted,
                        new Vector2(0f, -0.55f),
                        40, accent, 0.85f);
                    d.noGravity = true;
                }
            }
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return false;
        int f = FactionId;
        Player local = Main.LocalPlayer;
        int rank = local != null && local.active ? Conquest.Rank(local, f) : 0;
        EnvoysSystem sys = EnvoysSystem.Instance;
        byte prog = (rank == 1 && sys != null && local != null) ? sys.GetProgress(local, f) : (byte)0;
        bool ready = rank == 1 && local != null && EnvoysCatalog.IsObjectiveMet(local, f, prog, out _);
        float dist = local != null && local.active ? local.Distance(NPC.Center) : 9999f;

        EnvoysArt.DrawEmissary(
            spriteBatch,
            screenPos,
            NPC.Bottom,
            f,
            NPC.direction == 0 ? 1 : NPC.direction,
            _idleTimer,
            _salute,
            drawColor,
            rank,
            ready,
            dist);
        return false;
    }
}
