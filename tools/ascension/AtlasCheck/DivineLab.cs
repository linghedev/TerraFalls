using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Chapters;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int DivineChannelBrass = 14;
    private const int DivineChannelOrchard = 15;
    private const int DivineChannelRefraction = 16;
    private const int DivineChannelVelvet = 17;

    private IEnumerable<int> TestDivine()
    {
        Vector2 field = OpenField();
        int startIdx = Offset > 0 ? Offset : 0;
        int endIdx = Limit > 0 ? Math.Min(4, startIdx + Limit) : 4;

        Log("divine_start", new
        {
            mode = Mode,
            offset = Offset,
            limit = Limit,
            startIdx,
            endIdx,
            clean = Conquest.Clean(P),
            fieldX = MathF.Round(field.X, 1),
            fieldY = MathF.Round(field.Y, 1),
            dayTime = Main.dayTime
        });

        bool envOk = field != Vector2.Zero && Conquest.Clean(P);
        Checkpoint("divine_env_ready", envOk,
            envOk ? $"field=({field.X:0},{field.Y:0})" : $"field={field} clean={Conquest.Clean(P)}");
        if (!envOk)
            yield break;

        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        for (int idx = startIdx; idx < endIdx; idx++)
        {
            foreach (int w in DivineWaitIdle(field, 240))
                yield return w;

            Move(field);
            ClearFoes();
            for (int i = 0; i < 4; i++) yield return 1;

            IEnumerable<int> run = idx switch
            {
                0 => DivineRunBrass(field),
                1 => DivineRunOrchard(field),
                2 => DivineRunRefraction(field),
                3 => DivineRunVelvet(field),
                _ => Array.Empty<int>()
            };

            foreach (int w in run)
                yield return w;
        }

        foreach (int w in DivineWaitIdle(field, 240))
            yield return w;

        Checkpoint("divine_suite_clean_exit", !Conquest.Busy && !Conquest.NewBattle,
            $"busy={Conquest.Busy} newBattle={Conquest.NewBattle}");
        Log("divine_complete", new
        {
            tick = Tick,
            wonBrass = Conquest.Won(8),
            wonOrchard = Conquest.Won(9),
            wonRefraction = Conquest.Won(10),
            wonVelvet = Conquest.Won(11),
            busy = Conquest.Busy
        });
    }

    // =========================================================================
    // 0: Channel 14 - Brass (Crucible of Brass, Win Bit 8, Gate Bit 2)
    // =========================================================================
    private IEnumerable<int> DivineRunBrass(Vector2 field)
    {
        const int ch = DivineChannelBrass;
        const int winBit = BrassExpedition.WinBit;
        const int gateBit = BrassExpedition.GateBit;

        Expedition mod = Conquest.Module(ch);
        if (mod == null)
        {
            Checkpoint("brass_module_present", false, "Conquest.Module(14) is null");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        // Public API start
        for (int attempt = 0; attempt < 3 && !mod.IsBattle; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !mod.IsBattle; w++) yield return 1;
        }

        int bossType = ModContent.NPCType<BrassAvatar>();
        NPC boss = null;
        for (int w = 0; w < 40 && boss == null; w++)
        {
            boss = DivineFindNpc(bossType);
            yield return 1;
        }

        bool started = mod.IsBattle && boss != null;
        Checkpoint("brass_started", started,
            $"isBattle={mod.IsBattle} bossFound={boss != null} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        Vector2 center = field;
        // Stage tracker derived purely from public NPC state (dontTakeDamage & HP ratio):
        // 0=Intro, 1=P1, 12=T2, 2=P2, 23=T3, 3=P3, 34=T4, 4=P4, 5=Defeat/Restoring
        int stage = 0;
        int stageTick = 0;
        bool shotIntro = false, shotP1 = false, shotT2 = false, shotP2 = false;
        bool shotT3 = false, shotP3 = false, shotT4 = false, shotP4Gun = false, shotP4Broad = false, shotDefeat = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool focusTriggered = false, sawSkySword = false, broadsideSent = false, sawBroadsideProj = false;
        int strikeCd = 0;
        int focusCd = 0;
        int broadsideCd = 0;

        const int maxTicks = 7800;
        for (int t = 0; t < maxTicks && mod.IsBattle; t++)
        {
            stageTick++;
            if (strikeCd > 0) strikeCd--;
            if (focusCd > 0) focusCd--;
            if (broadsideCd > 0) broadsideCd--;

            if (boss == null || !boss.active || boss.type != bossType)
                boss = DivineFindNpc(bossType);

            if (boss == null)
            {
                // Boss finished defeat animation and entered Restoring phase
                stage = 5;
                yield return 1;
                continue;
            }

            float hp = boss.life / (float)Math.Max(1, boss.lifeMax);

            // Detect stage transitions via public boss state
            if (stage == 0 && !boss.dontTakeDamage)
            {
                stage = 1;
                stageTick = 0;
                sawP1 = true;
                Log("brass_phase", new { stage = "P1", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 1 && boss.dontTakeDamage && hp <= 0.74f)
            {
                stage = 12;
                stageTick = 0;
                Log("brass_phase", new { stage = "T2", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 12 && !boss.dontTakeDamage)
            {
                stage = 2;
                stageTick = 0;
                sawP2 = true;
                Log("brass_phase", new { stage = "P2", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 2 && boss.dontTakeDamage && hp <= 0.47f)
            {
                stage = 23;
                stageTick = 0;
                Log("brass_phase", new { stage = "T3", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 23 && !boss.dontTakeDamage)
            {
                stage = 3;
                stageTick = 0;
                sawP3 = true;
                Log("brass_phase", new { stage = "P3", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 3 && boss.dontTakeDamage && hp <= 0.22f)
            {
                stage = 34;
                stageTick = 0;
                Log("brass_phase", new { stage = "T4", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 34 && !boss.dontTakeDamage)
            {
                stage = 4;
                stageTick = 0;
                sawP4 = true;
                Log("brass_phase", new { stage = "P4", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 4 && boss.dontTakeDamage && boss.life <= 1)
            {
                stage = 5;
                stageTick = 0;
                Log("brass_phase", new { stage = "Defeat", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }

            // Phase-specific voluntary movement, interaction, stills, and legal strikes
            switch (stage)
            {
                case 0: // Intro (540t)
                    if (stageTick == 1) Move(center);
                    if (!shotIntro && stageTick >= 290)
                    {
                        shotIntro = true;
                        Still("divine_14_brass_intro");
                    }
                    break;

                case 1: // Phase I Duel
                    if (stageTick % 24 == 1)
                    {
                        float duelX = MathHelper.Clamp(boss.Center.X + (boss.Center.X >= center.X ? -170f : 170f),
                            center.X - 340f, center.X + 340f);
                        Move(new Vector2(duelX, center.Y));
                    }
                    if (!shotP1 && stageTick >= 95)
                    {
                        shotP1 = true;
                        Still("divine_14_brass_p1");
                    }
                    if (!focusTriggered && stageTick >= 115 && focusCd == 0)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 110;
                        if (P.GetModPlayer<BrassPlayer>().IsClashFocusActive)
                            focusTriggered = true;
                    }
                    if (stageTick >= 110 && strikeCd == 0)
                    {
                        if (Strike(boss, 3400)) strikeCd = 10;
                    }
                    break;

                case 12: // Transition -> P2
                    if (!shotT2 && stageTick >= 55)
                    {
                        shotT2 = true;
                        Still("divine_14_brass_t2");
                    }
                    break;

                case 2: // Phase II Shatter + Refuge Ward & Slag Tide
                    // Voluntarily shelter inside the left Steel-Gold Refuge Ward (center.X - 310)
                    if (stageTick == 1 || stageTick % 40 == 0)
                        Move(new Vector2(center.X - 310f, center.Y));
                    if (!shotP2 && stageTick >= 220)
                    {
                        shotP2 = true;
                        Still("divine_14_brass_p2_refuge");
                    }
                    if (stageTick >= 240 && strikeCd == 0)
                    {
                        if (Strike(boss, 3400)) strikeCd = 10;
                    }
                    break;

                case 23: // Transition -> P3
                    if (stageTick == 1) Move(center);
                    if (!shotT3 && stageTick >= 65)
                    {
                        shotT3 = true;
                        Still("divine_14_brass_t3");
                    }
                    break;

                case 3: // Phase III Towering Sky Engine + Giant Sky-Sword
                    if (stageTick % 30 == 1)
                    {
                        float rx = (stageTick / 60) % 2 == 0 ? center.X + 260f : center.X - 260f;
                        Move(new Vector2(rx, center.Y));
                    }
                    if (!sawSkySword && DivineHasModProjectile("BrassSkySwordProj"))
                        sawSkySword = true;
                    if (!shotP3 && (sawSkySword || stageTick >= 300))
                    {
                        shotP3 = true;
                        Still("divine_14_brass_p3_sky");
                    }
                    if (stageTick >= 280 && focusCd == 0)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 120;
                        if (P.GetModPlayer<BrassPlayer>().IsClashFocusActive)
                            focusTriggered = true;
                    }
                    if (shotP3 && stageTick >= 320 && strikeCd == 0)
                    {
                        if (Strike(boss, 3400)) strikeCd = 10;
                    }
                    break;

                case 34: // Transition -> P4 (Gunline arrives at PhaseTick 120 during 175t transition)
                    if (stageTick == 1) Move(new Vector2(center.X - BrassExpedition.GunlineFlankOffset, center.Y));
                    if (!shotT4 && stageTick >= 135)
                    {
                        shotT4 = true;
                        Still("divine_14_brass_t4");
                    }
                    break;

                case 4: // Phase IV Final Stand + Allied Gunline Banner Rally & Broadside
                    // Rally inside Allied Gunline Banner Zone (center.X - 376) to charge Full Broadside
                    if (stageTick == 1 || stageTick % 25 == 0)
                        Move(new Vector2(center.X - BrassExpedition.GunlineFlankOffset, center.Y));
                    if (!shotP4Gun && stageTick >= 45)
                    {
                        shotP4Gun = true;
                        Still("divine_14_brass_p4_gunline");
                    }
                    // Issue Action 2 (Gunline Broadside Order) once rallied (the charging rate also depends on banner distance)
                    if (!sawBroadsideProj && stageTick >= 75 && broadsideCd == 0)
                    {
                        Conquest.Send(ch, 2);
                        broadsideSent = true;
                        broadsideCd = 70;
                    }
                    if (broadsideSent && DivineHasModProjectile("BrassGunlineSalvoProj", broadside: true))
                    {
                        sawBroadsideProj = true;
                        if (!shotP4Broad)
                        {
                            shotP4Broad = true;
                            Still("divine_14_brass_p4_broadside");
                        }
                    }
                    if ((shotP4Broad || stageTick >= 240) && strikeCd == 0)
                    {
                        if (Strike(boss, 3800)) strikeCd = 9;
                    }
                    break;

                case 5: // Staged Defeat (210t)
                    if (!shotDefeat && stageTick >= 65)
                    {
                        shotDefeat = true;
                        Still("divine_14_brass_defeat");
                    }
                    break;
            }

            yield return 1;
        }

        // Handle timeout fallback cleanly if still active
        if (mod.IsBattle)
        {
            Log("brass_timeout", new { stage, stageTick, status = Conquest.Status(ch, P) });
            Still("divine_14_brass_timeout");
            // Move outside ArenaRadius (1760) to allow natural withdrawal cleanup
            Move(new Vector2(MathHelper.Clamp(center.X + 2400f, 1600f, Main.maxTilesX * 16f - 1600f), center.Y));
            for (int w = 0; w < 650 && mod.IsBattle; w++) yield return 1;
            Move(center);
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(center);
        for (int i = 0; i < 4; i++) yield return 1;
        Still("divine_14_brass_restored");
        for (int i = 0; i < 2; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Brass");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("BrassAnvilHeart");

        Checkpoint("brass_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} focus={focusTriggered} skySword={sawSkySword}");
        Checkpoint("brass_gunline_broadside", broadsideSent && sawBroadsideProj,
            $"sent={broadsideSent} salvoSeen={sawBroadsideProj}");
        Checkpoint("brass_won", wonNow, $"wonBefore={wonBefore} wonNow={wonNow}");
        Checkpoint("brass_relic", hasRelic, $"BrassAnvilHeart={hasRelic}");
        Checkpoint("brass_cleanup", !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"isBattle={mod.IsBattle} busy={Conquest.Busy} leftovers={leftovers}");
        Log("brass_summary", new
        {
            wonNow, hasRelic, focusTriggered, sawSkySword, broadsideSent, sawBroadsideProj, leftovers
        });
    }

    // =========================================================================
    // 1: Channel 15 - Orchard (OrchardColossus, Win Bit 9, Gate Bit 3)
    // =========================================================================
    private IEnumerable<int> DivineRunOrchard(Vector2 field)
    {
        const int ch = DivineChannelOrchard;
        const int winBit = OrchardSystem.WinBit;
        const int gateBit = OrchardSystem.RequiredGateBit;

        Expedition mod = Conquest.Module(ch);
        OrchardSystem sys = OrchardSystem.Instance;
        if (mod == null || sys == null)
        {
            Checkpoint("orchard_module_present", false, "OrchardSystem unavailable");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.Active; w++) yield return 1;
        }

        bool started = sys.Active && mod.IsBattle;
        Checkpoint("orchard_started", started,
            $"active={sys.Active} stage={sys.Stage} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int bossType = ModContent.NPCType<OrchardColossus>();
        int podType = ModContent.NPCType<OrchardHeartPod>();
        bool shotIntro = false, shotP1 = false, shotT2 = false, shotP2 = false;
        bool shotT3 = false, shotP3 = false, shotT4 = false, shotP4Allies = false, shotP4Over = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool purgedManual = false, brokePod = false, sawExposed = false, sawSkyBreath = false;
        byte lastPhase = 0;
        OrchardStage lastStage = OrchardStage.Idle;
        int strikeCd = 0;

        const int maxTicks = 7800;
        for (int t = 0; t < maxTicks && sys.Active; t++)
        {
            if (strikeCd > 0) strikeCd--;

            if (sys.Stage != lastStage || sys.Phase != lastPhase)
            {
                lastStage = sys.Stage;
                lastPhase = sys.Phase;
                Log("orchard_state", new
                {
                    stage = sys.Stage.ToString(),
                    phase = (int)sys.Phase,
                    annih = sys.AnnihilationTicks,
                    status = Conquest.Status(ch, P)
                });
            }

            if (sys.ExposedTicks > 0) sawExposed = true;
            if (sys.Phase >= 3 && sys.BreathState is OrchardBreath.Inhale or OrchardBreath.Exhale)
                sawSkyBreath = true;

            NPC boss = DivineFindNpc(bossType);
            NPC pod = DivineFindNpc(podType);

            if (sys.Stage == OrchardStage.Intro)
            {
                if (sys.Tick == 1) Move(sys.Center);
                if (!shotIntro && sys.Tick >= 280)
                {
                    shotIntro = true;
                    Still("divine_15_orchard_intro");
                }
            }
            else if (sys.Stage == OrchardStage.Transition)
            {
                Move(sys.Center);
                if (sys.Phase == 1 && !shotT2 && sys.Tick >= 65)
                {
                    shotT2 = true;
                    Still("divine_15_orchard_t2");
                }
                else if (sys.Phase == 2 && !shotT3 && sys.Tick >= 65)
                {
                    shotT3 = true;
                    Still("divine_15_orchard_t3");
                }
                else if (sys.Phase == 3 && !shotT4 && sys.Tick >= 75)
                {
                    shotT4 = true;
                    Still("divine_15_orchard_t4");
                }
            }
            else if (sys.Stage == OrchardStage.Combat)
            {
                switch (sys.Phase)
                {
                    case 1:
                        sawP1 = true;
                        if (sys.Tick % 30 == 1) Move(sys.Center);
                        if (!shotP1 && sys.Tick >= 85)
                        {
                            shotP1 = true;
                            Still("divine_15_orchard_p1");
                        }
                        if (shotP1 && strikeCd == 0)
                        {
                            if (pod != null && Strike(pod, 4000)) { brokePod = true; strikeCd = 8; }
                            else if (boss != null && Strike(boss, 4000)) strikeCd = 9;
                        }
                        break;

                    case 2:
                        sawP2 = true;
                        // Shelter at whichever brazier is currently lit
                        Vector2 safeBrazier = sys.RightBrazierLit ? sys.RightBrazier : sys.LeftBrazier;
                        if (sys.Tick == 1 || sys.Tick % 35 == 0) Move(safeBrazier);

                        if (!shotP2 && sys.Tick >= 105)
                        {
                            shotP2 = true;
                            Still("divine_15_orchard_p2_refuge");
                        }
                        if (shotP2 && !purgedManual && sys.PurgeCooldown == 0 && sys.Tick >= 130)
                        {
                            Move(safeBrazier);
                            Conquest.Send(ch, 1);
                            purgedManual = true;
                        }
                        if (shotP2 && strikeCd == 0)
                        {
                            if (pod != null)
                            {
                                Move(new Vector2(pod.Center.X, sys.Center.Y));
                                if (Strike(pod, 4000)) { brokePod = true; strikeCd = 8; }
                            }
                            else if (boss != null && Strike(boss, 4000))
                            {
                                strikeCd = 9;
                            }
                        }
                        break;

                    case 3:
                        sawP3 = true;
                        Vector2 litP3 = sys.LeftBrazierLit ? sys.LeftBrazier : sys.RightBrazier;
                        if (sys.Tick % 30 == 1) Move(litP3);

                        if (!shotP3 && (sawSkyBreath || sys.Tick >= 175))
                        {
                            shotP3 = true;
                            Still("divine_15_orchard_p3_sky");
                        }
                        if (shotP3 && strikeCd == 0)
                        {
                            if (pod != null)
                            {
                                Move(new Vector2(pod.Center.X, sys.Center.Y));
                                if (Strike(pod, 4000)) { brokePod = true; strikeCd = 8; }
                            }
                            else if (boss != null && Strike(boss, 4000))
                            {
                                strikeCd = 9;
                            }
                        }
                        break;

                    default: // Phase 4: Allies + Medic + Flamer Overload + Annihilation Timer
                        sawP4 = true;
                        // Stand at Center where the Apothecary Medic deploys
                        if (sys.Tick == 1 || sys.Tick % 28 == 0) Move(sys.Center);

                        if (!shotP4Allies && sys.Tick >= 65)
                        {
                            shotP4Allies = true;
                            Still("divine_15_orchard_p4_allies");
                        }
                        // Trigger Flamethrower Overload via breaking a Heart Pod or Action 1 near Medic
                        if (shotP4Allies && !shotP4Over)
                        {
                            if (pod != null && strikeCd == 0)
                            {
                                Move(new Vector2(pod.Center.X, sys.Center.Y));
                                if (Strike(pod, 4000)) { brokePod = true; strikeCd = 8; }
                            }
                            else if (sys.PurgeCooldown == 0 && sys.Tick >= 95)
                            {
                                Move(sys.Center);
                                Conquest.Send(ch, 1);
                                purgedManual = true;
                            }
                            if (sys.ExposedTicks > 0 || sys.Tick >= 145)
                            {
                                shotP4Over = true;
                                Still("divine_15_orchard_p4_overload");
                            }
                        }
                        else if (shotP4Over && strikeCd == 0 && boss != null)
                        {
                            if (Strike(boss, 4200)) strikeCd = 9;
                        }
                        break;
                }
            }
            else if (sys.Stage == OrchardStage.Victory)
            {
                if (!shotVictory && sys.Tick >= 55)
                {
                    shotVictory = true;
                    Still("divine_15_orchard_victory");
                }
            }

            yield return 1;
        }

        if (sys.Active)
        {
            Log("orchard_timeout", new { stage = sys.Stage.ToString(), phase = (int)sys.Phase, tick = sys.Tick });
            Still("divine_15_orchard_timeout");
            Conquest.Send(ch, 2);
            for (int w = 0; w < 240 && sys.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;
        Still("divine_15_orchard_restored");
        for (int i = 0; i < 2; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Orchard");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("OrchardCenserRelic");

        Checkpoint("orchard_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} skyBreath={sawSkyBreath}");
        Checkpoint("orchard_pod_counterplay", brokePod || purgedManual || sawExposed,
            $"pod={brokePod} purge={purgedManual} exposed={sawExposed}");
        Checkpoint("orchard_won", wonNow, $"wonBefore={wonBefore} wonNow={wonNow}");
        Checkpoint("orchard_relic", hasRelic, $"OrchardCenserRelic={hasRelic}");
        Checkpoint("orchard_cleanup", !sys.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.Active} busy={Conquest.Busy} leftovers={leftovers}");
        Log("orchard_summary", new
        {
            wonNow, hasRelic, brokePod, purgedManual, sawExposed, sawSkyBreath, leftovers
        });
    }

    // =========================================================================
    // 2: Channel 16 - Refraction (RefractionAvatar, Win Bit 10, Gate Chapter A)
    // =========================================================================
    private IEnumerable<int> DivineRunRefraction(Vector2 field)
    {
        const int ch = DivineChannelRefraction;
        const int winBit = RefractionSystem.WinBit;

        Expedition mod = Conquest.Module(ch);
        RefractionSystem sys = RefractionSystem.Current;
        if (mod == null || sys == null)
        {
            Checkpoint("refraction_module_present", false, "RefractionSystem unavailable");
            yield break;
        }

        // Ephemeral SP prereq fixture via ChapterWorld.World.LoadWorldData("chapterWins") - explicitly disclosed
        DivineEnsureChapterA(ch);
        Checkpoint("refraction_prereq_unlocked", RefractionSystem.Unlocked,
            $"chapterVictories=0x{ChapterWorld.World.Victories:X2}");
        if (!RefractionSystem.Unlocked)
            yield break;

        bool wonBefore = Conquest.Won(winBit);
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.State.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.State.Active; w++) yield return 1;
        }

        bool started = sys.State.Active && mod.IsBattle;
        Checkpoint("refraction_started", started,
            $"active={sys.State.Active} stage={sys.State.Stage} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int bossType = ModContent.NPCType<RefractionAvatar>();
        bool shotIntro = false, shotP1 = false, shotT2 = false, shotP2Neg = false, shotP2Inv = false;
        bool shotT3 = false, shotP3Astro = false, shotP3Reflect = false;
        bool shotT4 = false, shotP4Relays = false, shotP4Counter = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool sawNegSpace = false, sawInverted = false, sawReflect = false, sawCounterFire = false;
        RefractionStage lastStage = RefractionStage.Idle;
        int strikeCd = 0;
        int focusCd = 0;
        int dyingTicks = 0;

        const int maxTicks = 9000;
        for (int t = 0; t < maxTicks && sys.State.Active; t++)
        {
            if (strikeCd > 0) strikeCd--;
            if (focusCd > 0) focusCd--;

            RefractionSnapshot s = sys.State;
            if (s.Stage != lastStage)
            {
                lastStage = s.Stage;
                Log("refraction_stage", new
                {
                    stage = s.Stage.ToString(),
                    stageTick = s.StageTick,
                    status = Conquest.Status(ch, P)
                });
            }

            NPC boss = DivineFindNpc(bossType);

            switch (s.Stage)
            {
                case RefractionStage.Intro:
                    if (s.StageTick == 1) Move(s.Anchor);
                    if (!shotIntro && s.StageTick >= 470)
                    {
                        shotIntro = true;
                        Still("divine_16_refraction_intro");
                    }
                    break;

                case RefractionStage.Phase1:
                    sawP1 = true;
                    if (s.StageTick % 30 == 1) Move(s.Anchor);
                    if (!shotP1 && s.StageTick >= 85)
                    {
                        shotP1 = true;
                        Still("divine_16_refraction_p1");
                    }
                    // Shatter FoldNode whenever one spawns to crack Avatar's Prism Ward
                    NPC fold = DivineFindRefractionNode(s.Serial, RefractionNodeKind.FoldNode);
                    if (fold != null && strikeCd == 0)
                    {
                        Move(DivineCenterToFeet(fold.Center));
                        if (Strike(fold, 4000)) strikeCd = 8;
                    }
                    else if (shotP1 && boss != null && strikeCd == 0)
                    {
                        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                        if (hp > 0.755f && Strike(boss, 3200)) strikeCd = 10;
                    }
                    break;

                case RefractionStage.Phase2:
                    sawP2 = true;
                    if (s.TransitionTick > 0)
                    {
                        if (!shotT2 && s.StageTick >= 65)
                        {
                            shotT2 = true;
                            Still("divine_16_refraction_t2");
                        }
                        break;
                    }

                    // Voluntarily shelter inside the Negative Space cutout (where Keystone sits!)
                    if (!s.PuzzleInverted && s.KeystonePos != Vector2.Zero)
                    {
                        Move(DivineCenterToFeet(s.KeystonePos));
                        if (s.IsInsideNegativeSpace(P.Center))
                            sawNegSpace = true;

                        if (!shotP2Neg && s.PuzzleTick >= 95)
                        {
                            shotP2Neg = true;
                            Still("divine_16_refraction_p2_negspace");
                        }

                        if (shotP2Neg && strikeCd == 0)
                        {
                            NPC ks = DivineFindRefractionNode(s.Serial, RefractionNodeKind.Keystone);
                            if (ks != null && Strike(ks, 4000)) strikeCd = 8;
                            else if (focusCd == 0)
                            {
                                Conquest.Send(ch, 1);
                                focusCd = 60;
                            }
                        }
                    }
                    else if (s.PuzzleInverted)
                    {
                        sawInverted = true;
                        if (!shotP2Inv)
                        {
                            shotP2Inv = true;
                            Still("divine_16_refraction_p2_inverted");
                        }
                    }

                    if ((shotP2Inv || s.StageTick >= 340) && boss != null && strikeCd == 0)
                    {
                        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                        if (hp > 0.505f && Strike(boss, 3200)) strikeCd = 10;
                    }
                    break;

                case RefractionStage.Phase3:
                    sawP3 = true;
                    if (s.TransitionTick > 0)
                    {
                        if (!shotT3 && s.StageTick >= 65)
                        {
                            shotT3 = true;
                            Still("divine_16_refraction_t3");
                        }
                        break;
                    }

                    // Position right at Prism Anchor A to guide & bend the Astrolabe Sky Beam into the boss!
                    if (s.PrismAnchorA != Vector2.Zero)
                        Move(DivineCenterToFeet(s.PrismAnchorA));

                    if (!shotP3Astro && (s.SkyBeamTick >= 85 || s.StageTick >= 310))
                    {
                        shotP3Astro = true;
                        Still("divine_16_refraction_p3_astrolabe");
                    }

                    if (s.SkyBeamTick is >= 92 and <= 116 && focusCd == 0)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 90;
                    }

                    if (s.AstrolabeStagger > 0)
                    {
                        sawReflect = true;
                        if (!shotP3Reflect)
                        {
                            shotP3Reflect = true;
                            Still("divine_16_refraction_p3_reflect");
                        }
                    }

                    if ((shotP3Reflect || s.StageTick >= 350) && boss != null && strikeCd == 0)
                    {
                        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                        if (hp > 0.255f && Strike(boss, 3200)) strikeCd = 10;
                    }
                    break;

                case RefractionStage.Phase4:
                    sawP4 = true;
                    if (s.TransitionTick > 0)
                    {
                        if (!shotT4 && s.StageTick >= 65)
                        {
                            shotT4 = true;
                            Still("divine_16_refraction_t4");
                        }
                        break;
                    }

                    if (s.CounterFireTick > 0)
                    {
                        sawCounterFire = true;
                        Move(s.Anchor);
                        if (!shotP4Counter)
                        {
                            shotP4Counter = true;
                            Still("divine_16_refraction_p4_counterfire");
                        }
                    }
                    else if (s.AnnihilationTicks > 0 && s.ChargedRelayCount < 3)
                    {
                        // Charge each Allied Orbital Prism Pylon (0 -> 1 -> 2) voluntarily
                        int targetSlot = s.RelayCharge0 < 100f ? 0 : s.RelayCharge1 < 100f ? 1 : 2;
                        Vector2 pylon = s.GetRelayPos(targetSlot);
                        Move(DivineCenterToFeet(pylon));

                        if (!shotP4Relays && s.StageTick >= 195)
                        {
                            shotP4Relays = true;
                            Still("divine_16_refraction_p4_relays");
                        }

                        // Shatter Disruptor jamming this pylon if present
                        NPC disruptor = DivineFindRefractionNode(s.Serial, RefractionNodeKind.Disruptor);
                        if (disruptor != null && strikeCd == 0)
                        {
                            if (Strike(disruptor, 4000)) strikeCd = 8;
                        }

                        // Use Action 1 Focus (+28% surge) whenever off cooldown
                        if (focusCd == 0)
                        {
                            Conquest.Send(ch, 1);
                            focusCd = 190;
                        }
                    }

                    // Once Counter-Convergence has fired (or in burn window), finish Avatar cleanly!
                    if (sawCounterFire && boss != null && !boss.dontTakeDamage && strikeCd == 0)
                    {
                        if (Strike(boss, 3800)) strikeCd = 9;
                    }
                    else if (boss != null && boss.life <= 1 && boss.dontTakeDamage)
                    {
                        dyingTicks++;
                        if (!shotVictory && dyingTicks >= 55)
                        {
                            shotVictory = true;
                            Still("divine_16_refraction_victory");
                        }
                    }
                    break;

                case RefractionStage.OutroWon:
                    if (!shotVictory && s.StageTick >= 40)
                    {
                        shotVictory = true;
                        Still("divine_16_refraction_victory");
                    }
                    break;
            }

            yield return 1;
        }

        if (sys.State.Active)
        {
            Log("refraction_timeout", new { stage = sys.State.Stage.ToString(), tick = sys.State.StageTick });
            Still("divine_16_refraction_timeout");
            Conquest.Send(ch, 2);
            for (int w = 0; w < 260 && sys.State.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;
        Still("divine_16_refraction_restored");
        for (int i = 0; i < 2; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Refraction");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("RefractionLens");

        Checkpoint("refraction_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4}");
        Checkpoint("refraction_p2_invert", sawNegSpace && sawInverted,
            $"negSpace={sawNegSpace} inverted={sawInverted}");
        Checkpoint("refraction_p3_reflect", sawReflect, $"astrolabeReflected={sawReflect}");
        Checkpoint("refraction_p4_counterfire", sawCounterFire, $"relayCounterFire={sawCounterFire}");
        Checkpoint("refraction_won", wonNow, $"wonBefore={wonBefore} wonNow={wonNow}");
        Checkpoint("refraction_relic", hasRelic, $"RefractionLens={hasRelic}");
        Checkpoint("refraction_cleanup", !sys.State.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.State.Active} busy={Conquest.Busy} leftovers={leftovers}");
        Log("refraction_summary", new
        {
            wonNow, hasRelic, sawNegSpace, sawInverted, sawReflect, sawCounterFire, leftovers
        });
    }

    // =========================================================================
    // 3: Channel 17 - Velvet (VelvetCantorNpc, Win Bit 11, Gate Bit 4)
    // =========================================================================
    private IEnumerable<int> DivineRunVelvet(Vector2 field)
    {
        const int ch = DivineChannelVelvet;
        const int winBit = 11;
        const int gateBit = 4;

        Expedition mod = Conquest.Module(ch);
        VelvetSystem sys = VelvetSystem.Instance;
        if (mod == null || sys == null)
        {
            Checkpoint("velvet_module_present", false, "VelvetSystem unavailable");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.Active; w++) yield return 1;
        }

        bool started = sys.Active && mod.IsBattle;
        Checkpoint("velvet_started", started,
            $"active={sys.Active} phase={sys.Phase} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int resType = ModContent.NPCType<VelvetResonatorNpc>();
        int shackleType = ModContent.NPCType<VelvetShackleNpc>();
        bool shotIntroPulse = false, shotIntroBoss = false, shotP1 = false;
        bool shotT2 = false, shotP2Alcove = false, shotP2Res = false;
        bool shotT3 = false, shotP3Rose = false;
        bool shotT4Lance = false, shotP4Beacon = false, shotP4Grand = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool alcoveProtected = false, brokeResonator = false, sawGrandStrike = false;
        VelvetPhase lastPhase = VelvetPhase.Idle;
        int strikeCd = 0;
        int focusCd = 0;

        const int maxTicks = 8400;
        for (int t = 0; t < maxTicks && sys.Active; t++)
        {
            if (strikeCd > 0) strikeCd--;
            if (focusCd > 0) focusCd--;

            if (sys.Phase != lastPhase)
            {
                lastPhase = sys.Phase;
                Log("velvet_phase", new
                {
                    phase = sys.Phase.ToString(),
                    seals = (int)sys.SealsBroken,
                    countdown = sys.CountdownTicks,
                    status = Conquest.Status(ch, P)
                });
            }

            NPC boss = sys.Boss;

            switch (sys.Phase)
            {
                case VelvetPhase.Intro:
                    if (sys.PhaseTick == 1) Move(sys.ArenaCenter);
                    if (!shotIntroPulse && sys.PhaseTick >= 245)
                    {
                        shotIntroPulse = true;
                        Still("divine_17_velvet_intro_pulse");
                    }
                    if (!shotIntroBoss && sys.PhaseTick >= 485)
                    {
                        shotIntroBoss = true;
                        Still("divine_17_velvet_intro_boss");
                    }
                    break;

                case VelvetPhase.Phase1:
                    sawP1 = true;
                    if (sys.PhaseTick % 30 == 1) Move(sys.ArenaCenter);
                    if (!shotP1 && sys.PhaseTick >= 90)
                    {
                        shotP1 = true;
                        Still("divine_17_velvet_p1");
                    }
                    if (shotP1 && boss != null && strikeCd == 0)
                    {
                        if (Strike(boss, 4200)) strikeCd = 9;
                    }
                    break;

                case VelvetPhase.ToPhase2:
                    if (sys.PhaseTick == 1) Move(sys.LeftAlcove);
                    if (!shotT2 && sys.PhaseTick >= 90)
                    {
                        shotT2 = true;
                        Still("divine_17_velvet_t2");
                    }
                    break;

                case VelvetPhase.Phase2:
                    sawP2 = true;
                    // Voluntarily shelter inside the Left Acoustic Refuge Alcove
                    if (!shotP2Alcove)
                    {
                        Move(sys.LeftAlcove);
                        if (sys.IsProtectedByAlcove(P.Center)) alcoveProtected = true;
                        if (sys.PhaseTick >= 100)
                        {
                            shotP2Alcove = true;
                            Still("divine_17_velvet_p2_alcove");
                        }
                    }

                    // Hunt the Resonator Organ Pipe core to cancel Organ Choir Surge and stagger Cantor!
                    NPC res = DivineFindByIndexOrType(sys.ResonatorNpcIndex, resType);
                    if (res != null)
                    {
                        Move(new Vector2(res.Center.X, sys.ArenaCenter.Y));
                        if (!shotP2Res)
                        {
                            shotP2Res = true;
                            Still("divine_17_velvet_p2_resonator");
                        }
                        else if (strikeCd == 0)
                        {
                            if (Strike(res, 4000)) { brokeResonator = true; strikeCd = 8; }
                        }
                        if (focusCd == 0)
                        {
                            Conquest.Send(ch, 1);
                            focusCd = 250;
                        }
                    }
                    else if (shotP2Alcove && boss != null && strikeCd == 0)
                    {
                        if (sys.PhaseTick % 35 == 0) Move(sys.LeftAlcove);
                        // Hold boss above Phase 3 threshold until the Phase 2 Resonator spawns & is countered
                        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                        if (brokeResonator || sys.PhaseTick >= 280 || hp > 0.54f)
                        {
                            if (Strike(boss, 4200)) strikeCd = 9;
                        }
                    }
                    break;

                case VelvetPhase.ToPhase3:
                    if (sys.PhaseTick == 1) Move(sys.ArenaCenter);
                    if (!shotT3 && sys.PhaseTick >= 95)
                    {
                        shotT3 = true;
                        Still("divine_17_velvet_t3");
                    }
                    break;

                case VelvetPhase.Phase3:
                    sawP3 = true;
                    if (sys.PhaseTick % 35 == 1)
                    {
                        float rx = (sys.PhaseTick / 70) % 2 == 0 ? sys.ArenaCenter.X - 180f : sys.ArenaCenter.X + 180f;
                        Move(new Vector2(rx, sys.ArenaCenter.Y));
                    }
                    if (!shotP3Rose && sys.PhaseTick >= 155)
                    {
                        shotP3Rose = true;
                        Still("divine_17_velvet_p3_rose");
                    }
                    if (shotP3Rose && boss != null && strikeCd == 0)
                    {
                        if (Strike(boss, 4200)) strikeCd = 9;
                    }
                    break;

                case VelvetPhase.ToPhase4:
                    if (sys.PhaseTick == 1) Move(sys.ArenaCenter);
                    if (!shotT4Lance && sys.LanceArrived && sys.PhaseTick >= 115)
                    {
                        shotT4Lance = true;
                        Still("divine_17_velvet_t4_lance");
                    }
                    break;

                case VelvetPhase.Phase4:
                    sawP4 = true;
                    if (sys.AegisActive)
                    {
                        if (sys.BeaconActive)
                        {
                            // Stand inside the Allied Silencer Beacon radius (112px) to charge the Null-Seal!
                            Move(new Vector2(sys.BeaconPos.X, sys.ArenaCenter.Y));

                            if (!shotP4Beacon && sys.BeaconCharge >= 12f)
                            {
                                shotP4Beacon = true;
                                Still("divine_17_velvet_p4_beacon");
                            }
                            else
                            {
                                NPC shackle = DivineFindByIndexOrType(sys.ShackleNpcIndex, shackleType);
                                if (shackle != null && strikeCd == 0)
                                {
                                    if (Strike(shackle, 4000)) strikeCd = 8;
                                }
                                if (focusCd == 0)
                                {
                                    Conquest.Send(ch, 1);
                                    focusCd = 245;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (sys.GrandStrikeFired)
                        {
                            sawGrandStrike = true;
                            if (!shotP4Grand && sys.GrandStrikeTick >= 15)
                            {
                                shotP4Grand = true;
                                Move(sys.ArenaCenter);
                                Still("divine_17_velvet_p4_grandstrike");
                            }
                        }
                        if (sys.GrandStrikeTick >= 24 && boss != null && strikeCd == 0)
                        {
                            if (Strike(boss, 4500)) strikeCd = 8;
                        }
                    }
                    break;

                case VelvetPhase.Won:
                    if (!shotVictory && sys.PhaseTick >= 45)
                    {
                        shotVictory = true;
                        Still("divine_17_velvet_victory");
                    }
                    break;
            }

            yield return 1;
        }

        if (sys.Active)
        {
            Log("velvet_timeout", new { phase = sys.Phase.ToString(), seals = (int)sys.SealsBroken, tick = sys.PhaseTick });
            Still("divine_17_velvet_timeout");
            Conquest.Send(ch, 2);
            for (int w = 0; w < 240 && sys.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;
        Still("divine_17_velvet_restored");
        for (int i = 0; i < 2; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Velvet");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("VelvetSilencerDiapason");

        Checkpoint("velvet_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} alcove={alcoveProtected}");
        Checkpoint("velvet_resonator_counterplay", brokeResonator || alcoveProtected,
            $"resonatorBroken={brokeResonator} alcoveProtected={alcoveProtected}");
        Checkpoint("velvet_grand_strike", sawGrandStrike, $"grandStrike={sawGrandStrike}");
        Checkpoint("velvet_won", wonNow, $"wonBefore={wonBefore} wonNow={wonNow}");
        Checkpoint("velvet_relic", hasRelic, $"VelvetSilencerDiapason={hasRelic}");
        Checkpoint("velvet_cleanup", !sys.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.Active} busy={Conquest.Busy} leftovers={leftovers}");
        Log("velvet_summary", new
        {
            wonNow, hasRelic, alcoveProtected, brokeResonator, sawGrandStrike, leftovers
        });
    }

    // =========================================================================
    // Shared Public-API Helpers
    // =========================================================================

    private void DivineEnsurePrereqBit(int channel, int bit, Vector2 where)
    {
        if (Conquest.Won(bit)) return;
        Conquest.Win(bit, where);
        Log("prereq_fixture", new
        {
            channel,
            kind = "Conquest.Win",
            bit,
            wonAfter = Conquest.Won(bit),
            note = "Prereq setup via public Conquest.Win; final win bit is earned by actual combat."
        });
    }

    private void DivineEnsureChapterA(int channel)
    {
        int before = ChapterWorld.World.Victories;
        if ((before & 1) != 0) return;

        // Disclosed ephemeral SP fixture: Chapter A (Vigil) clear bit via public LoadWorldData("chapterWins")
        ChapterWorld.World.LoadWorldData(new TagCompound { ["chapterWins"] = before | 1 });
        Log("prereq_fixture", new
        {
            channel,
            kind = "ChapterWorld.World.LoadWorldData",
            tag = "chapterWins",
            before,
            after = (int)ChapterWorld.World.Victories,
            note = "Ephemeral SP fixture only; not a natural Chapter A playthrough."
        });
    }

    private IEnumerable<int> DivineWaitIdle(Vector2 field, int maxTicks)
    {
        for (int i = 0; i < maxTicks && Conquest.Busy; i++)
        {
            if (i % 60 == 0) Move(field);
            yield return 1;
        }
    }

    private Vector2 DivineCenterToFeet(Vector2 center) =>
        new(center.X, center.Y + P.height * 0.5f);

    private static NPC DivineFindNpc(int npcType)
    {
        if (npcType <= 0) return null;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == npcType)
                return n;
        }
        return null;
    }

    private static NPC DivineFindByIndexOrType(int index, int npcType)
    {
        if ((uint)index < Main.maxNPCs)
        {
            NPC n = Main.npc[index];
            if (n.active && n.type == npcType)
                return n;
        }
        return DivineFindNpc(npcType);
    }

    private static NPC DivineFindRefractionNode(ushort serial, RefractionNodeKind kind)
    {
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is RefractionPrismNodeNpc node && node.EncounterSerial == serial && node.Kind == kind)
                return n;
        }
        return null;
    }

    private static bool DivineHasModProjectile(string projName, bool broadside = false)
    {
        if (!ModLoader.TryGetMod("Warhammer40kMod", out Mod wh)) return false;
        if (!wh.TryFind(projName, out ModProjectile mp)) return false;
        int type = mp.Type;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            // Ordinary supporting shots share the projectile type but never shatter armor.
            if (p.type == type && (!broadside || p.ai[0] >= 1f))
                return true;
        }
        return false;
    }

    private bool DivineHasItem(string itemName)
    {
        if (!ModLoader.TryGetMod("Warhammer40kMod", out Mod wh)) return false;
        if (!wh.TryFind(itemName, out ModItem mi)) return false;
        int type = mi.Type;

        for (int i = 0; i < P.inventory.Length; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == type && it.stack > 0)
                return true;
        }
        for (int i = 0; i < P.armor.Length; i++)
        {
            Item it = P.armor[i];
            if (it != null && !it.IsAir && it.type == type)
                return true;
        }
        foreach (Item it in Main.ActiveItems)
        {
            if (it.type == type && it.stack > 0)
                return true;
        }
        return false;
    }

    private static int DivineCountLeftovers(string modulePrefix)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC != null
                && n.ModNPC.GetType().Namespace == "Warhammer40kMod.Common.Ascension"
                && n.ModNPC.GetType().Name.StartsWith(modulePrefix, StringComparison.Ordinal))
            {
                count++;
            }
        }
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile != null
                && p.hostile
                && p.ModProjectile.GetType().Namespace == "Warhammer40kMod.Common.Ascension"
                && p.ModProjectile.GetType().Name.StartsWith(modulePrefix, StringComparison.Ordinal))
            {
                count++;
            }
        }
        return count;
    }
}
