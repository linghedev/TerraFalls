using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

// Opt-in, zero-allocation-per-frame timing companion for AtlasCheck QA runs.
// Writes sanitized frame-times.json under Check._root; never mutates game state or fails observations.
public sealed partial class Check
{
    private const int FlInitMinTick = 60;
    private const int FlInitMinDraw = 75;
    private const double FlTrimThresholdMs = 50.0;
    private const double FlTargetTickMs = 1000.0 / 60.0;
    private const double FlCatchupShortMs = 5.0;

    private const int FlMainCap = 16384;
    private const int FlIdleCap = 8192;
    private const int FlOutlierCap = 512;
    private const int FlSpanCap = 8192;
    private const int FlFightCap = 24;
    private const int FlFightSampleCap = 4096;
    private const int FlTopGapCap = 12;

    private static readonly double FlTicksToMs = 1000.0 / Stopwatch.Frequency;

    private bool _flActive;
    private bool _flBusy;
    private bool _flPrevDrawCaptured;
    private bool _flCapturePendingUpdate;
    private bool _flPostStillDrawAdjacent;

    private long _flStartTs;
    private long _flLastDrawTs;
    private long _flLastUpdateTs;

    private int _flDrawCount;
    private int _flUpdateCount;
    private int _flPausedDraws;
    private int _flNonMonotonic;

    private int _flUpdatesSinceDraw;
    private int _flDrawsSinceUpdate;
    private int _flPaired1To1Draws;
    private int _flMultiUpdateDraws;
    private int _flZeroUpdateDraws;

    private int _flStillScheduledDraws;
    private int _flStillConsecutive;
    private int _flStillBackToBack;
    private int _flStillMaxBurst;
    private int _flStillPeakQueueDepth;
    private int _flPostStillUpdateWindow;
    private int _flPostStillCatchupShortUpdates;

    private int _flFightChannel;
    private int _flFightSlot = -1;
    private int _flFightCount;
    private int _flFightOverflow;
    private int[] _flChannelSeq;
    private FlFight[] _flFights;

    private FlStore _flDrawRaw;
    private FlStore _flDrawSteady;
    private FlStore _flDrawInit;
    private FlStore _flDrawStill;
    private FlStore _flDrawBusy;
    private FlStore _flDrawIdle;

    private FlStore _flUpdateRaw;
    private FlStore _flUpdateSteady;
    private FlStore _flUpdateInit;
    private FlStore _flUpdateStill;
    private FlStore _flUpdateBusy;
    private FlStore _flUpdateIdle;

    private FlStore _flSpanUpdateToDraw;
    private FlStore _flSpanDrawToUpdate;

    private FlGap[] _flDrawTopGaps;
    private FlGap[] _flUpdateTopGaps;
    private int _flDrawTopGapCount;
    private int _flUpdateTopGapCount;

    private void FrameInit()
    {
        try
        {
            _flActive = false;
            if (Main.dedServ || string.IsNullOrEmpty(_root) || _ended)
                return;
            if (Env("FRAMES") == "0")
                return;

            _flBusy = false;
            _flPrevDrawCaptured = false;
            _flCapturePendingUpdate = false;
            _flPostStillDrawAdjacent = false;

            _flStartTs = _entered ? Stopwatch.GetTimestamp() : 0;
            _flLastDrawTs = 0;
            _flLastUpdateTs = 0;

            _flDrawCount = 0;
            _flUpdateCount = 0;
            _flPausedDraws = 0;
            _flNonMonotonic = 0;

            _flUpdatesSinceDraw = 0;
            _flDrawsSinceUpdate = 0;
            _flPaired1To1Draws = 0;
            _flMultiUpdateDraws = 0;
            _flZeroUpdateDraws = 0;

            _flStillScheduledDraws = 0;
            _flStillConsecutive = 0;
            _flStillBackToBack = 0;
            _flStillMaxBurst = 0;
            _flStillPeakQueueDepth = 0;
            _flPostStillUpdateWindow = 0;
            _flPostStillCatchupShortUpdates = 0;

            _flFightChannel = 0;
            _flFightSlot = -1;
            _flFightCount = 0;
            _flFightOverflow = 0;
            _flChannelSeq = new int[64];
            _flFights = new FlFight[FlFightCap];
            for (int i = 0; i < FlFightCap; i++)
                _flFights[i] = new FlFight(FlFightSampleCap, 0xA341316Cu + (uint)(i * 7919));

            _flDrawRaw = new FlStore(FlMainCap, 0x12345671u);
            _flDrawSteady = new FlStore(FlMainCap, 0x12345673u);
            _flDrawInit = new FlStore(FlOutlierCap, 0x12345675u);
            _flDrawStill = new FlStore(FlOutlierCap, 0x12345677u);
            _flDrawBusy = new FlStore(FlMainCap, 0x12345679u);
            _flDrawIdle = new FlStore(FlIdleCap, 0x1234567Bu);

            _flUpdateRaw = new FlStore(FlMainCap, 0x23456781u);
            _flUpdateSteady = new FlStore(FlMainCap, 0x23456783u);
            _flUpdateInit = new FlStore(FlOutlierCap, 0x23456785u);
            _flUpdateStill = new FlStore(FlOutlierCap, 0x23456787u);
            _flUpdateBusy = new FlStore(FlMainCap, 0x23456789u);
            _flUpdateIdle = new FlStore(FlIdleCap, 0x2345678Bu);

            _flSpanUpdateToDraw = new FlStore(FlSpanCap, 0x34567891u);
            _flSpanDrawToUpdate = new FlStore(FlSpanCap, 0x34567893u);

            _flDrawTopGaps = new FlGap[FlTopGapCap];
            _flUpdateTopGaps = new FlGap[FlTopGapCap];
            _flDrawTopGapCount = 0;
            _flUpdateTopGapCount = 0;

            _flActive = true;
        }
        catch
        {
            _flActive = false;
        }
    }

    private void FrameUpdate()
    {
        if (!_flActive || !_entered || _ended || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer)
            return;

        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_flStartTs == 0) _flStartTs = now;
            if (Main.gamePaused)
            {
                _flLastUpdateTs = now;
                return;
            }

            _flUpdateCount++;
            FlRefreshActivity();

            bool captureSpanned = _flCapturePendingUpdate;
            _flCapturePendingUpdate = false;

            if (_flLastUpdateTs > 0)
            {
                long delta = now - _flLastUpdateTs;
                if (delta < 0)
                {
                    _flNonMonotonic++;
                }
                else
                {
                    double ms = delta * FlTicksToMs;
                    _flUpdateRaw.Add(ms);

                    if (captureSpanned)
                    {
                        _flUpdateStill.Add(ms);
                        _flPostStillUpdateWindow = 6;
                    }
                    else if (Tick <= FlInitMinTick)
                    {
                        _flUpdateInit.Add(ms);
                    }
                    else
                    {
                        bool postStillAdj = _flPostStillUpdateWindow > 0;
                        if (postStillAdj)
                        {
                            _flPostStillUpdateWindow--;
                            if (ms < FlCatchupShortMs)
                                _flPostStillCatchupShortUpdates++;
                        }

                        _flUpdateSteady.Add(ms);
                        if (_flBusy) _flUpdateBusy.Add(ms);
                        else _flUpdateIdle.Add(ms);

                        if (_flFightSlot >= 0)
                            _flFights[_flFightSlot].UpdateSteady.Add(ms);

                        if (ms >= FlTrimThresholdMs)
                            FlRecordGap(_flUpdateTopGaps, ref _flUpdateTopGapCount, ms, Tick, _flUpdateCount, _flFightChannel, _flFightSlot, _flBusy, postStillAdj);
                    }
                }
            }

            if (!captureSpanned && Tick > FlInitMinTick && _flDrawCount > FlInitMinDraw && _flDrawsSinceUpdate >= 1 && _flLastDrawTs > 0 && now >= _flLastDrawTs)
                _flSpanDrawToUpdate.Add((now - _flLastDrawTs) * FlTicksToMs);

            _flLastUpdateTs = now;
            _flUpdatesSinceDraw++;
            _flDrawsSinceUpdate = 0;
        }
        catch
        {
            // Never throw into Check.PreUpdatePlayers or fail QA observations.
        }
    }

    private void FrameDraw()
    {
        if (!_flActive || !_entered || _ended || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer)
            return;

        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_flStartTs == 0) _flStartTs = now;
            if (Main.gamePaused)
            {
                _flPausedDraws++;
                _flLastDrawTs = now;
                _flUpdatesSinceDraw = 0;
                _flDrawsSinceUpdate = 0;
                return;
            }

            _flDrawCount++;
            bool prevCaptured = _flPrevDrawCaptured;

            if (_flLastDrawTs > 0)
            {
                long delta = now - _flLastDrawTs;
                if (delta < 0)
                {
                    _flNonMonotonic++;
                }
                else
                {
                    double ms = delta * FlTicksToMs;
                    _flDrawRaw.Add(ms);

                    if (prevCaptured)
                    {
                        _flDrawStill.Add(ms);
                        if (_flFightSlot >= 0)
                        {
                            _flFights[_flFightSlot].StillReadbackDraws++;
                            _flFights[_flFightSlot].StillReadbackDrawMs += ms;
                        }
                        _flPostStillDrawAdjacent = true;
                    }
                    else if (Tick < FlInitMinTick || _flDrawCount <= FlInitMinDraw)
                    {
                        _flDrawInit.Add(ms);
                        _flPostStillDrawAdjacent = false;
                    }
                    else
                    {
                        bool postStillAdj = _flPostStillDrawAdjacent;
                        _flPostStillDrawAdjacent = false;

                        _flDrawSteady.Add(ms);
                        if (_flBusy) _flDrawBusy.Add(ms);
                        else _flDrawIdle.Add(ms);

                        if (_flFightSlot >= 0)
                            _flFights[_flFightSlot].DrawSteady.Add(ms);

                        if (ms >= FlTrimThresholdMs)
                            FlRecordGap(_flDrawTopGaps, ref _flDrawTopGapCount, ms, Tick, _flDrawCount, _flFightChannel, _flFightSlot, _flBusy, postStillAdj);

                        if (_flUpdatesSinceDraw == 1)
                        {
                            _flPaired1To1Draws++;
                            if (_flLastUpdateTs > 0 && now >= _flLastUpdateTs)
                                _flSpanUpdateToDraw.Add((now - _flLastUpdateTs) * FlTicksToMs);
                        }
                        else if (_flUpdatesSinceDraw > 1)
                        {
                            _flMultiUpdateDraws++;
                        }
                        else
                        {
                            _flZeroUpdateDraws++;
                        }
                    }
                }
            }

            // FrameDraw runs immediately before Check.Capture(_captures.Dequeue()).
            int queued = _captures.Count;
            if (queued > 0)
            {
                _flPrevDrawCaptured = true;
                _flCapturePendingUpdate = true;
                _flStillScheduledDraws++;
                _flStillConsecutive++;
                if (_flStillConsecutive > 1) _flStillBackToBack++;
                if (_flStillConsecutive > _flStillMaxBurst) _flStillMaxBurst = _flStillConsecutive;
                if (queued > _flStillPeakQueueDepth) _flStillPeakQueueDepth = queued;
            }
            else
            {
                _flPrevDrawCaptured = false;
                _flStillConsecutive = 0;
            }

            _flLastDrawTs = now;
            _flUpdatesSinceDraw = 0;
            _flDrawsSinceUpdate++;
        }
        catch
        {
            // Never throw into Check.Frame or fail QA observations.
        }
    }

    private void FrameFinish()
    {
        if (!_flActive)
            return;
        _flActive = false;

        try
        {
            if (string.IsNullOrEmpty(_root) || !Directory.Exists(_root))
                return;

            if (_flFightSlot >= 0)
            {
                _flFights[_flFightSlot].EndTick = Tick;
                _flFightSlot = -1;
            }

            long endTs = Stopwatch.GetTimestamp();
            double wallSec = _flStartTs > 0 && endTs >= _flStartTs ? (endTs - _flStartTs) / (double)Stopwatch.Frequency : 0.0;
            double drawsPerUpdate = _flUpdateSteady.Count > 0 ? (double)_flDrawSteady.Count / _flUpdateSteady.Count : 0.0;

            var episodes = new object[_flFightCount];
            for (int i = 0; i < _flFightCount; i++)
            {
                FlFight f = _flFights[i];
                episodes[i] = new
                {
                    key = FlFightKey(f),
                    channel = f.Channel,
                    channelName = FlChannelName(f.Channel),
                    occurrence = f.Occurrence,
                    bossNpc = FlResolveBossName(f.BossNpcType, f.BossModName),
                    startTick = f.StartTick,
                    endTick = f.EndTick,
                    durationTicks = Math.Max(0, f.EndTick - f.StartTick),
                    stillReadbackDraws = f.StillReadbackDraws,
                    stillReadbackDrawMs = FlRound(f.StillReadbackDrawMs),
                    drawSteady = FlBuildSummary(f.DrawSteady, includeThresholds: true),
                    updateSteady = FlBuildSummary(f.UpdateSteady, includeThresholds: true)
                };
            }

            var report = new
            {
                schemaVersion = 1,
                run = new
                {
                    mode = FlSanitize(Mode, "unknown"),
                    offset = Offset,
                    limit = Limit,
                    ticks = Tick,
                    updateSamplesObserved = _flUpdateCount,
                    drawFramesObserved = _flDrawCount,
                    wallSec = FlRound(wallSec),
                    stillsEnabled = Env("STILLS") != "0",
                    stillsScheduledInDraw = _flStillScheduledDraws,
                    highResolutionStopwatch = Stopwatch.IsHighResolution,
                    targetTickMs = FlRound(FlTargetTickMs),
                    initCutoffs = new { minTick = FlInitMinTick, minDrawIndex = FlInitMinDraw },
                    steadyTrimThresholdMs = FlTrimThresholdMs,
                    pausedDrawFrames = _flPausedDraws,
                    nonMonotonicSamples = _flNonMonotonic
                },
                cadence = new
                {
                    steadyDraws = _flDrawSteady.Count,
                    steadyUpdates = _flUpdateSteady.Count,
                    drawsPerUpdate = FlRound(drawsPerUpdate),
                    paired1To1Draws = _flPaired1To1Draws,
                    multiUpdateDraws = _flMultiUpdateDraws,
                    zeroUpdateDraws = _flZeroUpdateDraws,
                    postStillCatchupShortUpdates = _flPostStillCatchupShortUpdates
                },
                draw = new
                {
                    rawAll = FlBuildSummary(_flDrawRaw, includeThresholds: true),
                    steadyState = FlBuildSteadySection(_flDrawSteady, _flDrawTopGaps, _flDrawTopGapCount),
                    steadyStateTrimmed = FlBuildTrimmedSummary(_flDrawSteady),
                    disclosedExclusions = new
                    {
                        init = FlBuildSummary(_flDrawInit, includeThresholds: false),
                        stillReadback = FlBuildStillDrawSummary(_flDrawStill)
                    }
                },
                update = new
                {
                    rawAll = FlBuildSummary(_flUpdateRaw, includeThresholds: true),
                    steadyState = FlBuildSteadySection(_flUpdateSteady, _flUpdateTopGaps, _flUpdateTopGapCount),
                    steadyStateTrimmed = FlBuildTrimmedSummary(_flUpdateSteady),
                    disclosedExclusions = new
                    {
                        init = FlBuildSummary(_flUpdateInit, includeThresholds: false),
                        stillReadback = FlBuildSummary(_flUpdateStill, includeThresholds: false)
                    }
                },
                activity = new
                {
                    basis = "Conquest.Busy over steady-state intervals (excludes init and stillReadback; includes ordinary stutters)",
                    drawBusy = FlBuildSummary(_flDrawBusy, includeThresholds: true),
                    drawIdle = FlBuildSummary(_flDrawIdle, includeThresholds: true),
                    updateBusy = FlBuildSummary(_flUpdateBusy, includeThresholds: true),
                    updateIdle = FlBuildSummary(_flUpdateIdle, includeThresholds: true)
                },
                loopSpanEstimate = new
                {
                    basis = "Coarse 1:1 steady-state hook-to-hook wall gap proxy (PreUpdatePlayers->OnPostDraw vs OnPostDraw->PreUpdatePlayers); NOT a CPU/GPU profiler",
                    preUpdateToPostDrawMs = FlBuildSummary(_flSpanUpdateToDraw, includeThresholds: false),
                    postDrawToPreUpdateMs = FlBuildSummary(_flSpanDrawToUpdate, includeThresholds: false)
                },
                fights = new
                {
                    recorded = _flFightCount,
                    overflowDropped = _flFightOverflow,
                    cap = FlFightCap,
                    episodes
                },
                interpretationLimits = new[]
                {
                    "Wall draw and update intervals are measured via Stopwatch.GetTimestamp() at Check.Frame (Main.OnPostDraw) and Check.PreUpdatePlayers(); they do not separate CPU, GPU, GC, shader compilation, or OS scheduling time.",
                    "VSync, display refresh rate, frame skip, window focus, and Terraria fixed-timestep catch-up shape wall intervals; a ~16.67ms cadence can reflect pacing rather than CPU headroom.",
                    "stillReadback intervals directly span Check.Capture() synchronous GPU back-buffer readback and PNG writes; they are disclosed separately rather than hidden, while immediate post-capture frames remain in steadyState (tagged with postStillAdjacent on >=50ms gaps).",
                    "steadyStateTrimmed excludes >=50ms steady-state gaps solely to show baseline pacing; ordinary stutters are never removed from rawAll or steadyState and are itemized in longGaps.",
                    "loopSpanEstimate only splits 1:1 steady frames between PreUpdatePlayers and OnPostDraw; early-update work before PreUpdatePlayers and Present/VSync stalls sit in postDrawToPreUpdateMs, so it is not true CPU busy vs idle time.",
                    "When a sample store exceeds its fixed capacity, percentiles (p50/p95/p99) use deterministic reservoir sampling while count, mean, min, worst, and threshold counts remain exact across 100% of intervals.",
                    "QA fixture aids (invulnerability, HP/mana restore, natural spawn suppression, controlled actions, isolated saves) mean results characterize QA harness runs, not general player hardware or multiplayer."
                }
            };

            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(_root, "frame-times.json"), json);
        }
        catch
        {
            // Never fail QA run or throw during Complete().
        }
        finally
        {
            _flFights = null;
            _flChannelSeq = null;
            _flDrawRaw = _flDrawSteady = _flDrawInit = _flDrawStill = _flDrawBusy = _flDrawIdle = null;
            _flUpdateRaw = _flUpdateSteady = _flUpdateInit = _flUpdateStill = _flUpdateBusy = _flUpdateIdle = null;
            _flSpanUpdateToDraw = _flSpanDrawToUpdate = null;
            _flDrawTopGaps = _flUpdateTopGaps = null;
        }
    }

    private void FlRefreshActivity()
    {
        int activeChannel = 0;
        for (int ch = 1; ch < 64; ch++)
        {
            Expedition mod = Conquest.Module(ch);
            if (mod != null && mod.IsBattle)
            {
                activeChannel = ch;
                break;
            }
        }

        bool busy = activeChannel != 0 || Conquest.Busy;
        _flBusy = busy;

        if (!busy)
        {
            if (_flFightSlot >= 0)
            {
                _flFights[_flFightSlot].EndTick = Tick;
                _flFightSlot = -1;
            }
            _flFightChannel = 0;
            return;
        }

        int fightChannel = activeChannel != 0 ? activeChannel : -1;
        if (fightChannel != _flFightChannel)
        {
            if (_flFightSlot >= 0)
                _flFights[_flFightSlot].EndTick = Tick;

            _flFightChannel = fightChannel;
            if (_flFightCount < FlFightCap)
            {
                int slot = _flFightCount++;
                int seqKey = fightChannel > 0 && fightChannel < 64 ? fightChannel : 0;
                int occ = ++_flChannelSeq[seqKey];
                FlFight f = _flFights[slot];
                f.Channel = fightChannel;
                f.Occurrence = occ;
                f.StartTick = Tick;
                f.EndTick = Tick;
                f.BossNpcType = 0;
                f.BossModName = null;
                f.StillReadbackDraws = 0;
                f.StillReadbackDrawMs = 0.0;
                _flFightSlot = slot;
            }
            else
            {
                _flFightOverflow++;
                _flFightSlot = -1;
            }
        }
        else if (_flFightSlot >= 0)
        {
            _flFights[_flFightSlot].EndTick = Tick;
        }

        if (_flFightSlot >= 0 && _flFights[_flFightSlot].BossNpcType == 0 && (Tick & 7) == 0)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (n != null && n.active && n.boss)
                {
                    _flFights[_flFightSlot].BossNpcType = n.type;
                    _flFights[_flFightSlot].BossModName = n.ModNPC != null ? n.ModNPC.Name : null;
                    break;
                }
            }
        }
    }

    private static void FlRecordGap(FlGap[] list, ref int count, double ms, int tick, int index, int channel, int fightSlot, bool busy, bool postStillAdj)
    {
        if (count < list.Length)
        {
            list[count++] = new FlGap
            {
                Ms = ms,
                Tick = tick,
                Index = index,
                Channel = channel,
                FightSlot = fightSlot,
                Busy = busy,
                PostStillAdjacent = postStillAdj
            };
            return;
        }

        int minIdx = 0;
        double minMs = list[0].Ms;
        for (int i = 1; i < list.Length; i++)
        {
            if (list[i].Ms < minMs)
            {
                minMs = list[i].Ms;
                minIdx = i;
            }
        }

        if (ms > minMs)
        {
            list[minIdx] = new FlGap
            {
                Ms = ms,
                Tick = tick,
                Index = index,
                Channel = channel,
                FightSlot = fightSlot,
                Busy = busy,
                PostStillAdjacent = postStillAdj
            };
        }
    }

    private object FlBuildSummary(FlStore s, bool includeThresholds)
    {
        s.SortInPlace();
        double mean = s.Count > 0 ? s.TotalMs / s.Count : 0.0;
        double min = s.Count > 0 ? s.MinMs : 0.0;
        double p50 = FlPercentile(s.Samples, s.Stored, 0.50);
        double p95 = FlPercentile(s.Samples, s.Stored, 0.95);
        double p99 = FlPercentile(s.Samples, s.Stored, 0.99);

        if (!includeThresholds)
        {
            return new
            {
                count = s.Count,
                stored = s.Stored,
                capped = s.Capped,
                sampling = s.Capped ? "deterministic-reservoir" : "exact-all",
                totalMs = FlRound(s.TotalMs),
                meanMs = FlRound(mean),
                minMs = FlRound(min),
                p50Ms = FlRound(p50),
                p95Ms = FlRound(p95),
                p99Ms = FlRound(p99),
                worstMs = FlRound(s.MaxMs)
            };
        }

        return new
        {
            count = s.Count,
            stored = s.Stored,
            capped = s.Capped,
            sampling = s.Capped ? "deterministic-reservoir" : "exact-all",
            totalMs = FlRound(s.TotalMs),
            meanMs = FlRound(mean),
            minMs = FlRound(min),
            p50Ms = FlRound(p50),
            p95Ms = FlRound(p95),
            p99Ms = FlRound(p99),
            worstMs = FlRound(s.MaxMs),
            over20ms = s.Over20,
            over33_3ms = s.Over33_3,
            over50ms = s.Over50,
            over100ms = s.Over100,
            over250ms = s.Over250
        };
    }

    private object FlBuildSteadySection(FlStore s, FlGap[] gaps, int gapCount)
    {
        s.SortInPlace();
        double mean = s.Count > 0 ? s.TotalMs / s.Count : 0.0;
        double min = s.Count > 0 ? s.MinMs : 0.0;

        // Sort top gaps descending by Ms (once at finish).
        for (int i = 1; i < gapCount; i++)
        {
            FlGap key = gaps[i];
            int j = i - 1;
            while (j >= 0 && gaps[j].Ms < key.Ms)
            {
                gaps[j + 1] = gaps[j];
                j--;
            }
            gaps[j + 1] = key;
        }

        var topGaps = new object[gapCount];
        for (int i = 0; i < gapCount; i++)
        {
            FlGap g = gaps[i];
            string fightLabel = g.FightSlot >= 0 && g.FightSlot < _flFightCount
                ? FlFightKey(_flFights[g.FightSlot])
                : (g.Busy ? FlChannelName(g.Channel) : "idle");
            topGaps[i] = new
            {
                ms = FlRound(g.Ms),
                tick = g.Tick,
                index = g.Index,
                busy = g.Busy,
                fight = fightLabel,
                postStillAdjacent = g.PostStillAdjacent
            };
        }

        double longGapTotalMs = Math.Max(0.0, s.TotalMs - s.TrimmedTotalMs);
        double longGapPct = s.Count > 0 ? (100.0 * s.Over50) / s.Count : 0.0;

        return new
        {
            count = s.Count,
            stored = s.Stored,
            capped = s.Capped,
            sampling = s.Capped ? "deterministic-reservoir" : "exact-all",
            totalMs = FlRound(s.TotalMs),
            meanMs = FlRound(mean),
            minMs = FlRound(min),
            p50Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.50)),
            p95Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.95)),
            p99Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.99)),
            worstMs = FlRound(s.MaxMs),
            over20ms = s.Over20,
            over33_3ms = s.Over33_3,
            over50ms = s.Over50,
            over100ms = s.Over100,
            over250ms = s.Over250,
            longGaps = new
            {
                thresholdMs = FlTrimThresholdMs,
                count = s.Over50,
                pctOfSteady = FlRound(longGapPct, 2),
                totalMs = FlRound(longGapTotalMs),
                worstMs = s.Over50 > 0 ? FlRound(s.MaxMs) : 0.0,
                topWorst = topGaps
            }
        };
    }

    private object FlBuildTrimmedSummary(FlStore s)
    {
        s.SortInPlace();
        int trimmedStored = 0;
        while (trimmedStored < s.Stored && s.Samples[trimmedStored] < (float)FlTrimThresholdMs)
            trimmedStored++;

        double mean = s.TrimmedCount > 0 ? s.TrimmedTotalMs / s.TrimmedCount : 0.0;
        double min = s.TrimmedCount > 0 ? s.MinMs : 0.0;
        int excludedCount = s.Count - s.TrimmedCount;
        double excludedTotalMs = Math.Max(0.0, s.TotalMs - s.TrimmedTotalMs);
        double excludedPct = s.Count > 0 ? (100.0 * excludedCount) / s.Count : 0.0;

        return new
        {
            trimThresholdMs = FlTrimThresholdMs,
            note = "Excludes steady-state gaps >= 50ms solely to show baseline pacing; see untrimmed steadyState and longGaps for full stutter accounting.",
            count = s.TrimmedCount,
            stored = trimmedStored,
            capped = s.Capped,
            totalMs = FlRound(s.TrimmedTotalMs),
            meanMs = FlRound(mean),
            minMs = FlRound(min),
            p50Ms = FlRound(FlPercentile(s.Samples, trimmedStored, 0.50)),
            p95Ms = FlRound(FlPercentile(s.Samples, trimmedStored, 0.95)),
            p99Ms = FlRound(FlPercentile(s.Samples, trimmedStored, 0.99)),
            worstMs = FlRound(s.TrimmedMaxMs),
            excludedLongGapCount = excludedCount,
            excludedLongGapPct = FlRound(excludedPct, 2),
            excludedLongGapTotalMs = FlRound(excludedTotalMs),
            excludedLongGapWorstMs = excludedCount > 0 ? FlRound(s.MaxMs) : 0.0
        };
    }

    private object FlBuildStillDrawSummary(FlStore s)
    {
        s.SortInPlace();
        double mean = s.Count > 0 ? s.TotalMs / s.Count : 0.0;
        double min = s.Count > 0 ? s.MinMs : 0.0;

        return new
        {
            count = s.Count,
            stored = s.Stored,
            capped = s.Capped,
            totalMs = FlRound(s.TotalMs),
            meanMs = FlRound(mean),
            minMs = FlRound(min),
            p50Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.50)),
            p95Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.95)),
            p99Ms = FlRound(FlPercentile(s.Samples, s.Stored, 0.99)),
            worstMs = FlRound(s.MaxMs),
            backToBackCount = _flStillBackToBack,
            maxConsecutiveBurst = _flStillMaxBurst,
            peakQueueDepth = _flStillPeakQueueDepth
        };
    }

    private static string FlFightKey(FlFight f) => FlChannelName(f.Channel) + "#" + f.Occurrence;

    private static string FlChannelName(int channel) => channel switch
    {
        1 => "bastions",
        2 => "envoys",
        3 => "trials",
        4 => "watch",
        5 => "broodheart",
        6 => "convoy",
        7 => "apothecary",
        8 => "colossus",
        9 => "reliquary",
        10 => "portents",
        11 => "outriders",
        12 => "scourge",
        13 => "epitaph",
        14 => "brass",
        15 => "orchard",
        16 => "refraction",
        17 => "velvet",
        63 => "star_routes",
        -1 => "other_busy",
        _ => "ch" + channel
    };

    private static string FlResolveBossName(int npcType, string modName)
    {
        if (!string.IsNullOrEmpty(modName))
            return FlSanitize(modName);
        if (npcType > 0 && npcType < NPCID.Count)
            return FlSanitize(NPCID.Search.GetName(npcType));
        return npcType != 0 ? "Npc" + npcType : "";
    }

    private static string FlSanitize(string text, string fallback = "")
    {
        if (string.IsNullOrEmpty(text)) return fallback;
        var sb = new StringBuilder(Math.Min(text.Length, 48));
        for (int i = 0; i < text.Length && sb.Length < 48; i++)
        {
            char c = text[i];
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                sb.Append(c);
        }
        return sb.Length > 0 ? sb.ToString() : fallback;
    }

    private static double FlPercentile(float[] sorted, int count, double p)
    {
        if (count <= 0) return 0.0;
        int idx = (int)Math.Ceiling(p * count) - 1;
        if (idx < 0) idx = 0;
        if (idx >= count) idx = count - 1;
        return sorted[idx];
    }

    private static double FlRound(double value, int digits = 3)
        => double.IsFinite(value) ? Math.Round(value, digits) : 0.0;

    private struct FlGap
    {
        public double Ms;
        public int Tick;
        public int Index;
        public int Channel;
        public int FightSlot;
        public bool Busy;
        public bool PostStillAdjacent;
    }

    private sealed class FlFight
    {
        public int Channel;
        public int Occurrence;
        public int StartTick;
        public int EndTick;
        public int BossNpcType;
        public string BossModName;
        public int StillReadbackDraws;
        public double StillReadbackDrawMs;
        public readonly FlStore DrawSteady;
        public readonly FlStore UpdateSteady;

        public FlFight(int sampleCap, uint seed)
        {
            DrawSteady = new FlStore(sampleCap, seed);
            UpdateSteady = new FlStore(sampleCap, seed ^ 0x5BD1E995u);
        }
    }

    private sealed class FlStore
    {
        public readonly float[] Samples;
        public int Stored;
        private uint _rng;
        private bool _sorted;

        public int Count;
        public double TotalMs;
        public double MinMs;
        public double MaxMs;
        public int Over20;
        public int Over33_3;
        public int Over50;
        public int Over100;
        public int Over250;
        public int TrimmedCount;
        public double TrimmedTotalMs;
        public double TrimmedMaxMs;

        public bool Capped => Count > Samples.Length;

        public FlStore(int capacity, uint seed)
        {
            Samples = new float[capacity];
            _rng = seed == 0u ? 0x9E3779B9u : seed;
            MinMs = double.PositiveInfinity;
        }

        public void Add(double ms)
        {
            if (!double.IsFinite(ms) || ms < 0.0) return;

            _sorted = false;
            Count++;
            TotalMs += ms;
            if (ms < MinMs) MinMs = ms;
            if (ms > MaxMs) MaxMs = ms;

            if (ms >= 20.0) Over20++;
            if (ms >= 33.333333333333336) Over33_3++;
            if (ms >= FlTrimThresholdMs) Over50++;
            else
            {
                TrimmedCount++;
                TrimmedTotalMs += ms;
                if (ms > TrimmedMaxMs) TrimmedMaxMs = ms;
            }
            if (ms >= 100.0) Over100++;
            if (ms >= 250.0) Over250++;

            if (Stored < Samples.Length)
            {
                Samples[Stored++] = (float)ms;
            }
            else if (Samples.Length > 0)
            {
                uint x = _rng;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                _rng = x;
                int idx = (int)(x % (uint)Count);
                if (idx < Samples.Length)
                    Samples[idx] = (float)ms;
            }
        }

        public void SortInPlace()
        {
            if (_sorted || Stored <= 1)
            {
                _sorted = true;
                return;
            }
            Array.Sort(Samples, 0, Stored);
            _sorted = true;
        }
    }
}
