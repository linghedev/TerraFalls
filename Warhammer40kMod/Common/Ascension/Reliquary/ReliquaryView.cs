using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class ReliquaryView : ModSystem
{
    private static int _hoveredNode = -1;
    private static int _hoveredFlux = -1;
    private static int _nearestNode = -1;
    private static int _nearestFlux = -1;
    private static int _cueFlashTicks;
    private static Vector2 _cueFlashPos;
    private static Color _cueFlashColor;

    public override void Load()
    {
        ReliquarySystem.OnClientCue = HandleCue;
    }

    public override void Unload()
    {
        ReliquarySystem.OnClientCue = null;
        _hoveredNode = -1;
        _hoveredFlux = -1;
        _nearestNode = -1;
        _nearestFlux = -1;
        _cueFlashTicks = 0;
    }

    public override void OnWorldUnload()
    {
        _hoveredNode = -1;
        _hoveredFlux = -1;
        _nearestNode = -1;
        _nearestFlux = -1;
        _cueFlashTicks = 0;
    }

    // =========================================================================
    // Audio & Particle Cues (respects ReduceFlashes, CameraImpulse & dedServ)
    // =========================================================================
    private static void HandleCue(ReliquaryCue cue, Vector2 pos, byte param)
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return;
        bool near = pos == Vector2.Zero || Main.LocalPlayer.DistanceSQ(pos) <= 2600f * 2600f;
        if (!near) return;

        Color accent = ReliquaryData.SiteAccent(ReliquarySystem.Instance?.SiteId ?? 0);
        _cueFlashPos = pos;
        _cueFlashColor = accent;
        _cueFlashTicks = 18;

        switch (cue)
        {
            case ReliquaryCue.Start:
                BattleEffects.Play("Ready", pos, 0.72f, -0.08f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 28f, accent, 16, 4.6f);
                break;

            case ReliquaryCue.Clue:
                BattleEffects.Play("Blink", pos, 0.48f, 0.18f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 32f, accent, 8, 2.8f);
                break;

            case ReliquaryCue.BellToll:
                float bellPitch = param switch { 0 => -0.34f, 1 => 0.0f, _ => 0.30f };
                BattleEffects.Play("Toll", pos, 0.88f, bellPitch, 3);
                BattleEffects.Kick(pos, 4.2f, 1400f);
                BattleEffects.Burst(pos - Vector2.UnitY * 44f, ReliquaryData.SiteAccent(0), 20, 5.4f);
                break;

            case ReliquaryCue.BellWrong:
                BattleEffects.Play("Alarm", pos, 0.48f, -0.32f, 2);
                BattleEffects.Sparks(pos - Vector2.UnitY * 32f, DustID.Torch, 6, 3f);
                break;

            case ReliquaryCue.FlameDraw:
                BattleEffects.Play("Melta", pos, 0.56f, 0.16f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 34f, ReliquaryData.SiteAccent(1), 12, 3.8f);
                break;

            case ReliquaryCue.CenserLit:
                BattleEffects.Play("Honours", pos, 0.74f, 0.08f, 2);
                BattleEffects.Kick(pos, 3.4f, 1200f);
                BattleEffects.Burst(pos - Vector2.UnitY * 42f, ReliquaryData.SiteAccent(1), 22, 5.4f);
                break;

            case ReliquaryCue.FaithDrain:
                BattleEffects.Play("Rift", pos, 0.42f, -0.22f, 2);
                BattleEffects.Sparks(pos, DustID.Shadowflame, 6, 3.2f);
                break;

            case ReliquaryCue.BreakerSwitch:
                BattleEffects.Play("Servo", pos, 0.68f, param >= 2 ? 0.18f : -0.05f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 34f, ReliquaryData.SiteAccent(2), 14, 4.2f);
                break;

            case ReliquaryCue.GridFault:
                BattleEffects.Play("Overload", pos, 0.74f, -0.10f, 2);
                BattleEffects.Kick(pos, 3.2f, 1200f);
                BattleEffects.Burst(pos - Vector2.UnitY * 36f, Color.OrangeRed, 16, 4.8f);
                break;

            case ReliquaryCue.GridArc:
                BattleEffects.Play("Gauss", pos, 0.54f, 0.12f, 2);
                break;

            case ReliquaryCue.EggHit:
                BattleEffects.Play("Chitin", pos, 0.46f, 0.14f, 3);
                BattleEffects.Sparks(pos - Vector2.UnitY * 26f, DustID.CursedTorch, 5, 3.4f);
                break;

            case ReliquaryCue.EggPurged:
                BattleEffects.Play("Burst", pos, 0.72f, -0.08f, 2);
                BattleEffects.Kick(pos, 3.8f, 1200f);
                BattleEffects.Burst(pos - Vector2.UnitY * 28f, ReliquaryData.SiteAccent(3), 22, 5.5f);
                break;

            case ReliquaryCue.EggHatch:
                BattleEffects.Play("Roar", pos, 0.65f, 0.12f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 24f, Color.OrangeRed, 16, 4.6f);
                break;

            case ReliquaryCue.GateFold:
                BattleEffects.Play("Warp", pos, 0.70f, 0.20f, 2);
                BattleEffects.Play("Blink", pos, 0.55f, 0.10f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 32f, ReliquaryData.SiteAccent(4), 20, 5.2f);
                break;

            case ReliquaryCue.GateUnlock:
                BattleEffects.Play("Lock", pos, 0.76f, 0.14f, 2);
                BattleEffects.Kick(pos, 3.6f, 1400f);
                BattleEffects.Burst(pos - Vector2.UnitY * 36f, Color.Gold, 18, 4.8f);
                break;

            case ReliquaryCue.ReanimStart:
                BattleEffects.Play("Gauss", pos, 0.62f, -0.18f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 26f, ReliquaryData.SiteAccent(4), 12, 3.6f);
                break;

            case ReliquaryCue.ReanimCountered:
                BattleEffects.Play("Shield", pos, 0.82f, 0.24f, 2);
                BattleEffects.Play("Split", pos, 0.66f, 0.18f, 2);
                BattleEffects.Kick(pos, 5.0f, 1400f);
                BattleEffects.Burst(pos - Vector2.UnitY * 26f, Color.Gold, 24, 6.0f);
                _cueFlashColor = Color.Gold;
                break;

            case ReliquaryCue.ReanimComplete:
                BattleEffects.Play("Warp", pos, 0.64f, -0.24f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 26f, ReliquaryData.SiteAccent(4), 16, 4.6f);
                break;

            case ReliquaryCue.PylonHit:
                BattleEffects.Play("Gauss", pos, 0.45f, 0.22f, 3);
                BattleEffects.Sparks(pos - Vector2.UnitY * 34f, DustID.CursedTorch, 6, 3.4f);
                break;

            case ReliquaryCue.PylonShattered:
                BattleEffects.Play("Strike", pos, 0.84f, -0.16f, 2);
                BattleEffects.Kick(pos, 5.8f, 1500f);
                BattleEffects.Burst(pos - Vector2.UnitY * 38f, ReliquaryData.SiteAccent(4), 26, 6.2f);
                break;

            case ReliquaryCue.CacheUnlocked:
                BattleEffects.Play("Honours", pos, 0.80f, 0.04f, 2);
                BattleEffects.Kick(pos, 4.0f, 1500f);
                BattleEffects.Burst(pos - Vector2.UnitY * 30f, Color.Gold, 24, 5.6f);
                break;

            case ReliquaryCue.CacheOpened:
                BattleEffects.Play("Victory", pos, 0.82f, 0.0f, 2);
                BattleEffects.Burst(pos - Vector2.UnitY * 30f, Color.Gold, 28, 6.2f);
                break;

            case ReliquaryCue.Withdraw:
                BattleEffects.Play("Defeat", pos, 0.55f, 0.05f, 2);
                break;
        }
    }

    // =========================================================================
    // Safe, Zero-Conflict Hover + Right-Click Interaction & Ambient Lighting
    // =========================================================================
    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return;
        if (_cueFlashTicks > 0) _cueFlashTicks--;

        var sys = ReliquarySystem.Instance;
        if (sys == null || !sys.Active)
        {
            _hoveredNode = -1;
            _hoveredFlux = -1;
            _nearestNode = -1;
            _nearestFlux = -1;
            return;
        }

        Player p = Main.LocalPlayer;
        Vector2 mouse = Main.MouseWorld;
        float reachSq = ReliquaryData.InteractRange * ReliquaryData.InteractRange;

        _hoveredNode = -1;
        _hoveredFlux = -1;
        _nearestNode = -1;
        _nearestFlux = -1;

        float bestHoverSq = 56f * 56f;
        float bestNearSq = reachSq;

        // Check active Tomb Reanimation Fluxes first (highest priority to counter!)
        if (sys.SiteId == (int)ReliquarySite.Tomb)
        {
            for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
            {
                if (!sys.Fluxes[f].Active) continue;
                Vector2 c = sys.Fluxes[f].Position - Vector2.UnitY * 26f;
                float dPlayer = Vector2.DistanceSquared(p.Center, c);
                if (dPlayer <= reachSq && dPlayer < bestNearSq)
                {
                    bestNearSq = dPlayer;
                    _nearestFlux = f;
                }
                if (dPlayer <= reachSq)
                {
                    float dMouse = Vector2.DistanceSquared(mouse, c);
                    if (dMouse < bestHoverSq)
                    {
                        bestHoverSq = dMouse;
                        _hoveredFlux = f;
                    }
                }
            }
        }

        bestNearSq = reachSq;
        for (int i = 0; i < sys.NodeCount; i++)
        {
            ref readonly var n = ref sys.Nodes[i];
            Vector2 c = n.Position - Vector2.UnitY * 28f;

            // Ambient object lighting & capped sparks for nearby nodes
            if (Vector2.DistanceSquared(p.Center, c) <= 1350f * 1350f)
            {
                EmitNodeAmbience(sys, in n, i);
            }

            if (!sys.IsNodeActionable(i)) continue;
            float dPlayer = Vector2.DistanceSquared(p.Center, c);
            if (dPlayer > reachSq) continue;

            if (dPlayer < bestNearSq)
            {
                bestNearSq = dPlayer;
                _nearestNode = i;
            }

            if (_hoveredFlux < 0)
            {
                float dMouse = Vector2.DistanceSquared(mouse, c);
                if (dMouse < bestHoverSq)
                {
                    bestHoverSq = dMouse;
                    _hoveredNode = i;
                }
            }
        }

        // Deliberate fresh Right-Click directly over a highlighted world object (zero hotkey conflict!)
        bool uiFree = !Main.playerInventory && !p.mouseInterface && !Main.drawingPlayerChat &&
            !Main.mapFullscreen && !Main.ingameOptionsWindow && !p.dead && !p.ghost;
        if (uiFree && Main.mouseRight && Main.mouseRightRelease &&
            (_hoveredFlux >= 0 || _hoveredNode >= 0))
        {
            var rp = p.GetModPlayer<ReliquaryPlayer>();
            if (rp.InteractCooldown <= 0)
            {
                rp.InteractCooldown = 12;
                int val = _hoveredFlux >= 0 ? 0 : _hoveredNode + 1;
                Conquest.Send(ReliquaryData.ChannelId, ReliquaryData.ActionInteract, val);
            }
        }
    }

    private static void EmitNodeAmbience(ReliquarySystem sys, in ReliquaryNode n, int index)
    {
        float flash = BattleEffects.Flash;
        Color accent = ReliquaryData.SiteAccent(sys.SiteId);
        bool lit = n.Kind switch
        {
            ReliquaryNodeKind.CathedralBrazier => true,
            ReliquaryNodeKind.CathedralCenser => n.State == 1,
            ReliquaryNodeKind.CityBell => n.State == 1 || n.Param == sys.AuxTimer,
            ReliquaryNodeKind.WorksBreaker => n.State >= 1,
            ReliquaryNodeKind.WorksStabilizer => n.State >= 1,
            ReliquaryNodeKind.HiveClutch => n.State < 3,
            ReliquaryNodeKind.TombGate => n.State == 1,
            ReliquaryNodeKind.TombPylon => n.State == 0,
            ReliquaryNodeKind.Cache => n.State == 1,
            _ => true
        };
        if (!lit) return;

        Color lightCol = (n.Kind == ReliquaryNodeKind.WorksBreaker && n.State == 2) ? Color.OrangeRed : accent;
        Lighting.AddLight(n.Position - Vector2.UnitY * 32f, lightCol.ToVector3() * (0.58f * flash));

        ulong mod = (ulong)(BattleEffects.Reduced ? 36 : 18);
        if ((Main.GameUpdateCount + (ulong)(index * 7)) % mod != 0) return;

        int dust = sys.SiteId switch
        {
            0 => DustID.GoldFlame,
            1 => DustID.Torch,
            2 => n.State == 2 ? DustID.Torch : DustID.Electric,
            3 => DustID.CursedTorch,
            _ => DustID.CursedTorch
        };
        BattleEffects.Sparks(n.Position - Vector2.UnitY * 32f, dust, 1, 1.4f, 0.9f, -Vector2.UnitY * 0.8f);
    }

    // =========================================================================
    // 2x2 Coarse-Pixel World Object Renderer (PostDrawTiles)
    // =========================================================================
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return;

        var sys = ReliquarySystem.Instance;
        var rp = Main.LocalPlayer.GetModPlayer<ReliquaryPlayer>();
        bool hasPersonalAnchor = rp.FoldAnchorTicks > 0;
        bool hasAdventure = sys != null && sys.Active;
        if (!hasAdventure && !hasPersonalAnchor) return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            float time = (Main.GameUpdateCount % 100000) * 0.06f;

            // Personal Folding-Space Tesseract Anchor (always visible to owner when placed)
            if (hasPersonalAnchor)
                DrawPersonalFoldAnchor(sb, rp.FoldAnchorPos, rp.FoldAnchorTicks / 960f, time);

            if (!hasAdventure) return;

            DrawSiteConnectors(sb, sys, time);
            DrawHazards(sb, sys, time);

            // Draw all landmark world objects
            for (int i = 0; i < sys.NodeCount; i++)
            {
                if (Main.LocalPlayer.DistanceSQ(sys.Nodes[i].Position) > 1950f * 1950f) continue;
                DrawNode(sb, sys, i, time);
            }

            // Draw active Tomb Reanimation Fluxes + source Pylon tether beams
            if (sys.SiteId == (int)ReliquarySite.Tomb)
            {
                DrawTombGuardianTethers(sys, time);
                for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
                {
                    if (!sys.Fluxes[f].Active) continue;
                    DrawReanimFlux(sb, sys, f, time);
                }
            }

            // Crisp one-shot cue shock ring
            if (_cueFlashTicks > 0 && _cueFlashPos != Vector2.Zero)
            {
                float progress = 1f - _cueFlashTicks / 18f;
                float fade = _cueFlashTicks / 18f;
                BattleEffects.Ring(_cueFlashPos - Vector2.UnitY * 28f, 18f + progress * 54f,
                    _cueFlashColor * (fade * 0.8f), 3f, 20);
            }
        }
        finally
        {
            sb.End();
        }
    }

    private static void DrawSiteConnectors(SpriteBatch sb, ReliquarySystem sys, float time)
    {
        switch (sys.SiteId)
        {
            case (int)ReliquarySite.City:
            {
                // Draw glowing golden Watch-Route path chevrons toward the next required bell!
                if (sys.Phase == ReliquaryPhase.Active && sys.AuxValue > 0 && sys.AuxTimer is >= 1 and <= 2)
                {
                    int prevIdx = -1, nextIdx = -1;
                    for (int i = 0; i < sys.NodeCount; i++)
                    {
                        if (sys.Nodes[i].Kind != ReliquaryNodeKind.CityBell) continue;
                        if (sys.Nodes[i].Param == sys.AuxTimer - 1) prevIdx = i;
                        if (sys.Nodes[i].Param == sys.AuxTimer) nextIdx = i;
                    }
                    if (prevIdx >= 0 && nextIdx >= 0)
                    {
                        Vector2 a = sys.Nodes[prevIdx].Position - Vector2.UnitY * 40f;
                        Vector2 b = sys.Nodes[nextIdx].Position - Vector2.UnitY * 40f;
                        Color gold = ReliquaryData.SiteAccent(0);
                        BattleEffects.Line(a, b, gold * 0.25f, 4f);
                        int steps = Math.Clamp((int)(Vector2.Distance(a, b) / 110f), 3, 14);
                        float shift = (time * 0.35f) % 1f;
                        for (int k = 0; k < steps; k++)
                        {
                            float u = (k + shift) / steps;
                            if (u > 0.98f) continue;
                            Vector2 pt = Vector2.Lerp(a, b, u);
                            BoxWorld(sb, pt.X, pt.Y, 8f, 8f, ReliquaryData.InkDark * 0.85f);
                            BoxWorld(sb, pt.X, pt.Y, 4f, 4f, gold);
                        }
                    }
                }
                break;
            }

            case (int)ReliquarySite.Works:
            {
                // Draw visible overhead Power Network conduits between Dynamo, Breakers, and Stabilizer!
                for (int i = 0; i < sys.NodeCount; i++)
                {
                    ref readonly var n = ref sys.Nodes[i];
                    if (n.LinkIndex < 0 || n.LinkIndex >= sys.NodeCount) continue;
                    if (n.Kind is not (ReliquaryNodeKind.WorksBreaker or ReliquaryNodeKind.WorksStabilizer)) continue;

                    Vector2 a = n.Position - Vector2.UnitY * 44f;
                    Vector2 b = sys.Nodes[n.LinkIndex].Position - Vector2.UnitY * 44f;
                    bool energized = n.State >= 1;
                    bool fault = n.State == 2 && n.Kind == ReliquaryNodeKind.WorksBreaker;
                    Color wireCol = fault ? Color.OrangeRed : energized ? ReliquaryData.SiteAccent(2) : ReliquaryData.IronMid;

                    BattleEffects.Line(a, b, ReliquaryData.InkDark * 0.85f, 6f);
                    BattleEffects.Line(a, b, wireCol * (energized ? 0.85f : 0.45f), 2f);

                    if (energized)
                    {
                        float pulseU = (time * 0.45f + i * 0.27f) % 1f;
                        Vector2 p = Vector2.Lerp(a, b, pulseU);
                        BoxWorld(sb, p.X, p.Y, 10f, 10f, ReliquaryData.InkDark);
                        BoxWorld(sb, p.X, p.Y, 6f, 6f, fault ? Color.OrangeRed : Color.White);
                    }
                }
                break;
            }

            case (int)ReliquarySite.Tomb:
            {
                // When hovering or standing near an active Folding-Space Gate, preview its spatial fold link!
                int previewGate = _hoveredNode >= 0 ? _hoveredNode : _nearestNode;
                if (previewGate >= 0 && previewGate < sys.NodeCount &&
                    sys.Nodes[previewGate].Kind == ReliquaryNodeKind.TombGate &&
                    sys.Nodes[previewGate].State == 1)
                {
                    int dest = sys.Nodes[previewGate].LinkIndex;
                    if (dest >= 0 && dest < sys.NodeCount)
                    {
                        Vector2 a = sys.Nodes[previewGate].Position - Vector2.UnitY * 36f;
                        Vector2 b = sys.Nodes[dest].Position - Vector2.UnitY * 36f;
                        Color col = sys.Nodes[previewGate].Param == 0 ? ReliquaryData.SiteAccent(4) : Color.Gold;
                        BattleEffects.Line(a, b, col * 0.35f, 2f);
                    }
                }
                break;
            }
        }
    }

    private static void DrawTombGuardianTethers(ReliquarySystem sys, float time)
    {
        if (sys.Phase != ReliquaryPhase.Active) return;
        Color gauss = ReliquaryData.SiteAccent(4);
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.TryGetGlobalNPC<ReliquaryUnit>(out var unit) || unit.RunSerial != sys.Serial) continue;
            int pylon = unit.LinkNode;
            if (pylon < 0 || pylon >= sys.NodeCount || sys.Nodes[pylon].State != 0) continue;
            if (Main.LocalPlayer.DistanceSQ(npc.Center) > 1400f * 1400f) continue;

            Vector2 from = sys.Nodes[pylon].Position - Vector2.UnitY * 46f;
            Vector2 to = npc.Center;
            BattleEffects.Line(from, to, gauss * 0.24f, 2f);
            float u = (time * 0.4f + npc.whoAmI * 0.13f) % 1f;
            Vector2 dot = Vector2.Lerp(from, to, u);
            BattleEffects.Ring(dot, 3f, gauss * 0.65f, 2f, 6);
        }
    }

    private static void DrawHazards(SpriteBatch sb, ReliquarySystem sys, float time)
    {
        for (int h = 0; h < ReliquaryData.MaxHazards; h++)
        {
            ref readonly var hz = ref sys.Hazards[h];
            if (!hz.Active) continue;
            if (Main.LocalPlayer.DistanceSQ(hz.Start) > 1600f * 1600f) continue;

            if (hz.Kind == 1)
            {
                // Cathedral Warp Cinder Pool: crisp violet/ink warning patch on floor
                float pulse = 0.72f + 0.28f * MathF.Sin(time * 2.4f + h);
                BoxWorld(sb, hz.Start.X, hz.Start.Y - 4f, 112f, 10f, ReliquaryData.InkDark * 0.92f);
                BoxWorld(sb, hz.Start.X, hz.Start.Y - 4f, 104f, 6f, new Color(118, 42, 168) * (0.85f * pulse));
                BoxWorld(sb, hz.Start.X, hz.Start.Y - 6f, 72f, 2f, new Color(214, 134, 255) * (0.8f * BattleEffects.Flash));
            }
            else if (hz.Kind == 2)
            {
                // Works Conduit Arc Sweep: telegraphed amber warning -> snapping electric bolt
                bool firing = hz.TicksLeft <= 24;
                if (firing)
                {
                    ArsenalFx.JaggedBolt(hz.Start, hz.End, ReliquaryData.SiteAccent(2), Color.White,
                        5f, 12f, h * 31 + (int)(Main.GameUpdateCount / 2), 8, 1f);
                }
                else
                {
                    float warn = 0.45f + 0.45f * MathF.Sin(time * 4f);
                    BattleEffects.Line(hz.Start, hz.End, Color.Orange * (0.55f * warn), 3f);
                }
            }
        }
    }

    private static void DrawNode(SpriteBatch sb, ReliquarySystem sys, int idx, float time)
    {
        ref readonly var n = ref sys.Nodes[idx];
        Vector2 p = n.Position;
        Color accent = ReliquaryData.SiteAccent(sys.SiteId);
        Color secondary = ReliquaryData.SiteSecondary(sys.SiteId);
        bool hovered = _hoveredNode == idx;
        bool inReach = _nearestNode == idx || (sys.IsNodeActionable(idx) &&
            Vector2.DistanceSquared(Main.LocalPlayer.Center, p - Vector2.UnitY * 28f) <= ReliquaryData.InteractRange * ReliquaryData.InteractRange);

        switch (n.Kind)
        {
            case ReliquaryNodeKind.Clue:
                DrawClueLectern(sb, p, accent, time);
                break;

            case ReliquaryNodeKind.CityBell:
                DrawCityBell(sb, p, in n, sys.AuxTimer == n.Param && n.State == 0, time);
                break;

            case ReliquaryNodeKind.CathedralBrazier:
                DrawBrazier(sb, p, true, 1f, time);
                break;

            case ReliquaryNodeKind.CathedralCenser:
                DrawCenser(sb, p, n.State == 1, n.Timer / 60f, time);
                break;

            case ReliquaryNodeKind.WorksDynamo:
                DrawWorksDynamo(sb, p, sys.ObjectiveCount, sys.ObjectiveGoal, sys.AuxValue, time);
                break;

            case ReliquaryNodeKind.WorksBreaker:
                DrawWorksBreaker(sb, p, n.State, time);
                break;

            case ReliquaryNodeKind.WorksStabilizer:
                DrawWorksStabilizer(sb, p, n.State, sys.AuxValue, time);
                break;

            case ReliquaryNodeKind.HiveClutch:
                DrawHiveClutch(sb, p, in n, sys.AuxValue == idx, time);
                break;

            case ReliquaryNodeKind.TombGate:
                DrawTombGate(sb, p, in n, time);
                break;

            case ReliquaryNodeKind.TombPhasePrism:
                DrawTombPhasePrism(sb, p, n.State == 1, time);
                break;

            case ReliquaryNodeKind.TombPylon:
                DrawTombPylon(sb, p, in n, time);
                break;

            case ReliquaryNodeKind.Cache:
                DrawReliquaryCache(sb, p, n.State, accent, secondary, time);
                break;
        }

        // Crisp readable interaction bracket when in reach or hovered
        if (sys.IsNodeActionable(idx) && (inReach || hovered))
        {
            Color bCol = hovered ? Color.Gold : accent * 0.85f;
            float r = hovered ? 32f + MathF.Sin(time * 2.6f) * 2f : 28f;
            BattleEffects.Sight(p - Vector2.UnitY * 32f, r, bCol, time * 0.4f);
        }
    }

    // -------------------------------------------------------------------------
    // Bespoke 2x2 Pixel-Art World Object Sprites (Zero Allocations)
    // -------------------------------------------------------------------------

    private static void DrawClueLectern(SpriteBatch sb, Vector2 p, Color accent, float time)
    {
        float bob = MathF.Sin(time * 1.6f) * 2f;
        // Stone pedestal
        BoxWorld(sb, p.X, p.Y - 12f, 24f, 24f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 12f, 20f, 20f, ReliquaryData.IronDark);
        BoxWorld(sb, p.X, p.Y - 24f, 28f, 8f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 24f, 24f, 4f, ReliquaryData.IronBright);
        // Illuminated tome / slate
        BoxWorld(sb, p.X, p.Y - 34f + bob, 20f, 12f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 34f + bob, 16f, 8f, accent);
        BoxWorld(sb, p.X, p.Y - 34f + bob, 6f, 4f, Color.White);
    }

    private static void DrawCityBell(SpriteBatch sb, Vector2 p, in ReliquaryNode n, bool isNext, float time)
    {
        Color gold = ReliquaryData.SiteAccent(0);
        Color bellBody = n.Param switch
        {
            0 => new Color(184, 118, 52),
            1 => new Color(138, 152, 174),
            _ => gold
        };
        float swing = n.Timer > 0 ? MathF.Sin(n.Timer * 0.45f) * 6f : 0f;

        // Belfry iron frame (tall readable silhouette)
        BoxWorld(sb, p.X - 20f, p.Y - 32f, 8f, 64f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X + 20f, p.Y - 32f, 8f, 64f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X - 20f, p.Y - 32f, 4f, 60f, ReliquaryData.IronMid);
        BoxWorld(sb, p.X + 20f, p.Y - 32f, 4f, 60f, ReliquaryData.IronMid);
        BoxWorld(sb, p.X, p.Y - 62f, 52f, 10f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 62f, 48f, 6f, ReliquaryData.IronBright);

        // Hanging Watch-Bell
        float bx = p.X + swing;
        BoxWorld(sb, bx, p.Y - 42f, 24f, 22f, ReliquaryData.InkDark);
        BoxWorld(sb, bx, p.Y - 32f, 32f, 12f, ReliquaryData.InkDark);
        BoxWorld(sb, bx, p.Y - 42f, 20f, 18f, bellBody);
        BoxWorld(sb, bx, p.Y - 32f, 28f, 8f, bellBody);
        BoxWorld(sb, bx - 4f, p.Y - 42f, 6f, 12f, Color.Lerp(bellBody, Color.White, 0.45f));
        // Clapper
        BoxWorld(sb, bx + swing * 0.4f, p.Y - 24f, 8f, 8f, ReliquaryData.InkDark);
        BoxWorld(sb, bx + swing * 0.4f, p.Y - 24f, 4f, 4f, n.State == 1 ? Color.White : gold);

        // Sequence pips (I, II, III) above frame
        int pips = n.Param + 1;
        float startX = p.X - (pips - 1) * 5f;
        for (int k = 0; k < pips; k++)
        {
            Color pipCol = n.State == 1 ? TacticalChrome.ReadyMint : isNext ? gold : ReliquaryData.IronBright;
            BoxWorld(sb, startX + k * 10f, p.Y - 76f, 6f, 12f, ReliquaryData.InkDark);
            BoxWorld(sb, startX + k * 10f, p.Y - 76f, 2f, 8f, pipCol);
        }

        if (isNext)
            BattleEffects.Ring(p - Vector2.UnitY * 40f, 28f + MathF.Sin(time * 2.5f) * 4f, gold * 0.78f, 2f, 18);
    }

    private static void DrawBrazier(SpriteBatch sb, Vector2 p, bool lit, float intensity, float time)
    {
        Color amber = ReliquaryData.SiteAccent(1);
        // Wide stone & gold altar bowl
        BoxWorld(sb, p.X, p.Y - 12f, 32f, 24f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 12f, 28f, 20f, ReliquaryData.IronDark);
        BoxWorld(sb, p.X, p.Y - 26f, 44f, 12f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 26f, 40f, 8f, new Color(172, 122, 42));
        BoxWorld(sb, p.X, p.Y - 28f, 32f, 4f, new Color(242, 198, 86));

        if (lit)
        {
            float flicker = MathF.Sin(time * 4.5f) * 4f;
            BoxWorld(sb, p.X, p.Y - 44f, 26f, 24f + flicker, ReliquaryData.SiteSecondary(1) * 0.9f);
            BoxWorld(sb, p.X, p.Y - 46f, 18f, 20f - flicker * 0.5f, amber);
            BoxWorld(sb, p.X, p.Y - 42f, 8f, 14f, Color.LightGoldenrodYellow * BattleEffects.Flash);
        }
    }

    private static void DrawCenser(SpriteBatch sb, Vector2 p, bool lit, float progress, float time)
    {
        Color amber = ReliquaryData.SiteAccent(1);
        // Gothic arched stand
        BoxWorld(sb, p.X, p.Y - 30f, 12f, 60f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 30f, 8f, 56f, ReliquaryData.IronDark);
        BoxWorld(sb, p.X, p.Y - 58f, 30f, 8f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 58f, 26f, 4f, new Color(210, 162, 62));

        // Censer vessel
        BoxWorld(sb, p.X, p.Y - 40f, 24f, 20f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 40f, 20f, 16f, lit ? new Color(220, 166, 60) : ReliquaryData.IronMid);
        BoxWorld(sb, p.X, p.Y - 40f, 10f, 8f, lit ? amber : ReliquaryData.IronDark);

        if (lit)
        {
            float h = 28f + MathF.Sin(time * 4.8f + p.X * 0.02f) * 6f;
            BoxWorld(sb, p.X, p.Y - 62f - h * 0.35f, 16f, h, amber * 0.92f);
            BoxWorld(sb, p.X, p.Y - 58f - h * 0.25f, 8f, h * 0.6f, Color.White * BattleEffects.Flash);
        }
        else if (progress > 0.02f)
        {
            DrawWorldBar(sb, p - Vector2.UnitY * 72f, 44f, progress, amber);
        }
    }

    private static void DrawWorksDynamo(SpriteBatch sb, Vector2 p, int mw, int goal, int syncPct, float time)
    {
        Color cyan = ReliquaryData.SiteAccent(2);
        Color copper = ReliquaryData.SiteSecondary(2);
        // Heavy turbine base & twin coils
        BoxWorld(sb, p.X, p.Y - 28f, 52f, 56f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 28f, 48f, 52f, ReliquaryData.IronDark);
        BoxWorld(sb, p.X - 14f, p.Y - 32f, 12f, 36f, copper);
        BoxWorld(sb, p.X + 14f, p.Y - 32f, 12f, 36f, copper);
        // Central energized plasma core
        float ratio = goal > 0 ? MathHelper.Clamp(mw / (float)goal, 0f, 1f) : 0f;
        Color coreCol = ratio >= 1f ? cyan : Color.Lerp(ReliquaryData.IronMid, cyan, ratio);
        BoxWorld(sb, p.X, p.Y - 32f, 14f, 38f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 32f, 10f, 32f, coreCol);
        if (ratio > 0.1f)
            BoxWorld(sb, p.X, p.Y - 32f + MathF.Sin(time * 5f) * 6f, 6f, 8f, Color.White * BattleEffects.Flash);

        DrawWorldBar(sb, p - Vector2.UnitY * 66f, 56f, syncPct > 0 ? syncPct / 100f : ratio, cyan);
    }

    private static void DrawWorksBreaker(SpriteBatch sb, Vector2 p, byte state, float time)
    {
        Color cyan = ReliquaryData.SiteAccent(2);
        bool on = state >= 1;
        bool fault = state == 2;
        Color lamp = fault ? (MathF.Sin(time * 7f) > 0 ? Color.OrangeRed : Color.Gold)
            : on ? cyan : ReliquaryData.IronDark;

        BoxWorld(sb, p.X, p.Y - 24f, 28f, 48f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 24f, 24f, 44f, ReliquaryData.IronMid);
        // Copper lever arm (up when energized, down when off)
        float leverY = on ? p.Y - 34f : p.Y - 14f;
        BoxWorld(sb, p.X + 16f, leverY, 12f, 6f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X + 16f, leverY, 8f, 2f, ReliquaryData.SiteSecondary(2));
        // Status bulb
        BoxWorld(sb, p.X, p.Y - 40f, 14f, 14f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 40f, 10f, 10f, lamp);

        if (fault)
            BattleEffects.Ring(p - Vector2.UnitY * 36f, 24f + MathF.Sin(time * 6f) * 5f, Color.OrangeRed, 3f, 14);
    }

    private static void DrawWorksStabilizer(SpriteBatch sb, Vector2 p, byte state, int syncPct, float time)
    {
        Color cyan = ReliquaryData.SiteAccent(2);
        Color accent = state switch
        {
            3 => TacticalChrome.ReadyMint,
            2 => cyan,
            1 => Color.Gold,
            _ => ReliquaryData.IronMid
        };

        BoxWorld(sb, p.X, p.Y - 28f, 40f, 56f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 28f, 36f, 52f, ReliquaryData.IronDark);
        BoxWorld(sb, p.X, p.Y - 36f, 24f, 24f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 36f, 20f, 20f, accent);
        BoxWorld(sb, p.X, p.Y - 36f, 8f, 8f, Color.White * (state >= 1 ? 0.9f : 0.25f));

        if (state == 2)
        {
            DrawWorldBar(sb, p - Vector2.UnitY * 66f, 54f, syncPct / 100f, cyan);
            BattleEffects.Ring(p - Vector2.UnitY * 36f, 26f + MathF.Sin(time * 3.5f) * 4f, cyan * 0.8f, 2f, 18);
        }
    }

    private static void DrawHiveClutch(SpriteBatch sb, Vector2 p, in ReliquaryNode n, bool maturing, float time)
    {
        Color acid = ReliquaryData.SiteAccent(3);
        Color chitin = ReliquaryData.SiteSecondary(3);
        Color bone = new(224, 206, 166);

        if (n.State == 3)
        {
            // Purged cracked shell remnant
            BoxWorld(sb, p.X, p.Y - 6f, 36f, 12f, ReliquaryData.InkDark);
            BoxWorld(sb, p.X, p.Y - 6f, 30f, 8f, chitin * 0.55f);
            return;
        }

        float pulse = maturing ? 1f + 0.12f * MathF.Sin(time * 5.2f) : 1f + 0.04f * MathF.Sin(time * 1.8f);
        // Chitin nest mound
        BoxWorld(sb, p.X, p.Y - 12f, 44f, 24f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 12f, 40f, 20f, chitin);
        // Three pulsing eggs
        for (int e = -1; e <= 1; e++)
        {
            float ex = p.X + e * 12f;
            float eh = (e == 0 ? 34f : 24f) * pulse;
            BoxWorld(sb, ex, p.Y - 14f - eh * 0.4f, 16f, eh, ReliquaryData.InkDark);
            BoxWorld(sb, ex, p.Y - 14f - eh * 0.4f, 12f, eh - 4f, bone);
            BoxWorld(sb, ex, p.Y - 14f - eh * 0.42f, 6f, eh * 0.5f, maturing ? acid : acid * 0.72f);
        }

        // HP bar + Maturing hatch timer bar
        if (n.MaxHp > 0)
            DrawWorldBar(sb, p - Vector2.UnitY * 58f, 48f, n.Hp / (float)n.MaxHp, acid);

        if (maturing)
        {
            float hatchRatio = MathHelper.Clamp(n.Timer / (float)(26 * 60), 0f, 1f);
            DrawWorldBar(sb, p - Vector2.UnitY * 68f, 48f, hatchRatio, Color.OrangeRed);
            BattleEffects.Ring(p - Vector2.UnitY * 26f, 30f + MathF.Sin(time * 4.2f) * 5f,
                Color.OrangeRed * 0.82f, 2.5f, 18);
        }
    }

    private static void DrawTombGate(SpriteBatch sb, Vector2 p, in ReliquaryNode n, float time)
    {
        bool open = n.State == 1;
        Color obsidian = new(24, 42, 38);
        Color runeCol = !open ? new Color(184, 126, 44) : n.Param == 0 ? ReliquaryData.SiteAccent(4) : Color.Gold;

        // Towering Necron Monolith Gate Arch (68px tall, iconic silhouette!)
        BoxWorld(sb, p.X - 22f, p.Y - 34f, 12f, 68f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X + 22f, p.Y - 34f, 12f, 68f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X - 22f, p.Y - 34f, 8f, 64f, obsidian);
        BoxWorld(sb, p.X + 22f, p.Y - 34f, 8f, 64f, obsidian);
        // Lintel crown
        BoxWorld(sb, p.X, p.Y - 68f, 60f, 12f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 68f, 56f, 8f, obsidian);
        BoxWorld(sb, p.X, p.Y - 68f, 44f, 2f, runeCol);
        // Pillar runes
        BoxWorld(sb, p.X - 22f, p.Y - 46f, 2f, 28f, runeCol);
        BoxWorld(sb, p.X + 22f, p.Y - 46f, 2f, 28f, runeCol);

        // Folding-Space Dimensional Aperture
        if (open)
        {
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * 3.8f + n.Param);
            BoxWorld(sb, p.X, p.Y - 32f, 32f, 56f, ReliquaryData.SiteSecondary(4) * (0.78f * shimmer));
            BoxWorld(sb, p.X, p.Y - 32f, 20f, 48f, runeCol * (0.65f * shimmer * BattleEffects.Flash));
            // Vertical tessellated fold-scan bars
            float scanY = p.Y - 8f - ((time * 22f) % 48f);
            BoxWorld(sb, p.X, scanY, 26f, 4f, Color.White * (0.75f * BattleEffects.Flash));
        }
        else
        {
            // Phase-locked horizontal seal bars
            BoxWorld(sb, p.X, p.Y - 32f, 32f, 52f, ReliquaryData.InkDark * 0.75f);
            BoxWorld(sb, p.X, p.Y - 22f, 30f, 4f, runeCol);
            BoxWorld(sb, p.X, p.Y - 42f, 30f, 4f, runeCol);
        }

        // Pair Glyph Badge above lintel: Pair 0 = Diamond, Pair 1 = Gold Chevron
        float gy = p.Y - 82f;
        BoxWorld(sb, p.X, gy, 14f, 14f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, gy, 8f, 8f, runeCol);
        if (n.Param == 1)
            BoxWorld(sb, p.X, gy, 4f, 4f, Color.White);
    }

    private static void DrawTombPhasePrism(SpriteBatch sb, Vector2 p, bool aligned, float time)
    {
        Color col = aligned ? ReliquaryData.SiteAccent(4) : Color.Gold;
        float bob = MathF.Sin(time * 2.4f) * 3f;
        BoxWorld(sb, p.X, p.Y - 14f, 24f, 28f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 14f, 20f, 24f, new Color(24, 42, 38));
        // Floating prism crystal
        BoxWorld(sb, p.X, p.Y - 42f + bob, 18f, 22f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 42f + bob, 14f, 18f, col);
        BoxWorld(sb, p.X, p.Y - 42f + bob, 6f, 10f, Color.White * BattleEffects.Flash);
        if (!aligned)
            BattleEffects.Ring(p - Vector2.UnitY * 42f, 22f + MathF.Sin(time * 3f) * 3f, Color.Gold * 0.8f, 2f, 14);
    }

    private static void DrawTombPylon(SpriteBatch sb, Vector2 p, in ReliquaryNode n, float time)
    {
        Color obsidian = new(24, 42, 38);
        Color gauss = ReliquaryData.SiteAccent(4);

        if (n.State != 0)
        {
            // Shattered obelisk stump
            BoxWorld(sb, p.X, p.Y - 10f, 34f, 20f, ReliquaryData.InkDark);
            BoxWorld(sb, p.X, p.Y - 10f, 28f, 16f, obsidian * 0.65f);
            return;
        }

        // Intact Reanimation Crypt Obelisk
        BoxWorld(sb, p.X, p.Y - 32f, 32f, 64f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 32f, 26f, 60f, obsidian);
        // Glowing gauss conduit core
        BoxWorld(sb, p.X, p.Y - 34f, 10f, 44f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 34f, 6f, 40f, gauss);
        BoxWorld(sb, p.X, p.Y - 34f, 2f, 36f, Color.White * BattleEffects.Flash);
        // Floating capstone
        float capY = p.Y - 74f + MathF.Sin(time * 2.8f + n.Param) * 3f;
        BoxWorld(sb, p.X, capY, 18f, 12f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, capY, 14f, 8f, gauss);

        if (n.MaxHp > 0)
            DrawWorldBar(sb, p - Vector2.UnitY * 88f, 52f, n.Hp / (float)n.MaxHp, gauss);
    }

    private static void DrawReanimFlux(SpriteBatch sb, ReliquarySystem sys, int fluxIdx, float time)
    {
        ref readonly var flux = ref sys.Fluxes[fluxIdx];
        Vector2 p = flux.Position;
        Color gauss = ReliquaryData.SiteAccent(4);
        bool hovered = _hoveredFlux == fluxIdx;
        float progress = 1f - MathHelper.Clamp(flux.TicksLeft / (float)Math.Max(1, (int)flux.MaxTicks), 0f, 1f);

        // Live emerald Gauss tether beam connecting Source Pylon -> Reanimating Flux!
        int src = flux.SourcePylonNode;
        if (src >= 0 && src < sys.NodeCount)
        {
            Vector2 pylonTop = sys.Nodes[src].Position - Vector2.UnitY * 56f;
            Vector2 fluxCore = p - Vector2.UnitY * 26f;
            BattleEffects.Beam(pylonTop, fluxCore, gauss, 4f, 0.85f);
            float pulseU = (time * 0.9f + fluxIdx * 0.25f) % 1f;
            Vector2 bead = Vector2.Lerp(pylonTop, fluxCore, pulseU);
            BoxWorld(sb, bead.X, bead.Y, 10f, 10f, ReliquaryData.InkDark);
            BoxWorld(sb, bead.X, bead.Y, 6f, 6f, Color.White);
        }

        // Vertical emerald resurrection beam & spinning counter reticle
        Vector2 center = p - Vector2.UnitY * 26f;
        BoxWorld(sb, center.X, center.Y - 12f, 18f, 68f, gauss * (0.28f * BattleEffects.Flash));
        BoxWorld(sb, center.X, center.Y, 22f, 22f, ReliquaryData.InkDark);
        BoxWorld(sb, center.X, center.Y, 16f, 16f, gauss);
        BoxWorld(sb, center.X, center.Y, 8f, 8f, Color.White);

        // High-contrast gold-cyan COUNTER ring (readable even at ReduceFlashes!)
        Color ringCol = hovered ? Color.White : Color.Gold;
        BattleEffects.Sight(center, 34f - progress * 10f, ringCol, time * 1.4f);
        BattleEffects.Ring(center, 26f, gauss * 0.85f, 2.5f, 16);

        // Countdown bar (amber-red filling up!) + Flux HP bar
        DrawWorldBar(sb, p - Vector2.UnitY * 62f, 52f, 1f - progress, Color.Gold);
        if (flux.MaxHp > 0)
            DrawWorldBar(sb, p - Vector2.UnitY * 70f, 52f, flux.Hp / (float)flux.MaxHp, gauss);
    }

    private static void DrawReliquaryCache(SpriteBatch sb, Vector2 p, byte state, Color accent, Color secondary, float time)
    {
        // State: 0 = sealed, 1 = unlocked ready to open!, 2 = opened
        bool unlocked = state == 1;
        bool opened = state == 2;

        if (unlocked)
        {
            // Radiant beacon beam behind the unlocked cache
            float pulse = 0.72f + 0.28f * MathF.Sin(time * 3.2f);
            BoxWorld(sb, p.X, p.Y - 72f, 22f, 140f, accent * (0.24f * pulse * BattleEffects.Flash));
            BoxWorld(sb, p.X, p.Y - 72f, 10f, 140f, Color.White * (0.22f * pulse * BattleEffects.Flash));
        }

        // Heavy gothic reliquary coffer
        BoxWorld(sb, p.X, p.Y - 16f, 44f, 32f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 16f, 40f, 28f, state == 0 ? ReliquaryData.IronDark : secondary);
        // Gold-trimmed bands
        BoxWorld(sb, p.X - 12f, p.Y - 16f, 4f, 28f, unlocked ? Color.Gold : ReliquaryData.IronBright);
        BoxWorld(sb, p.X + 12f, p.Y - 16f, 4f, 28f, unlocked ? Color.Gold : ReliquaryData.IronBright);
        // Lid / Lock clasp
        float lidLift = opened ? -8f : 0f;
        BoxWorld(sb, p.X, p.Y - 28f + lidLift, 46f, 10f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 28f + lidLift, 42f, 6f, unlocked ? Color.Gold : ReliquaryData.IronMid);
        // Center seal jewel
        BoxWorld(sb, p.X, p.Y - 18f, 10f, 10f, ReliquaryData.InkDark);
        BoxWorld(sb, p.X, p.Y - 18f, 6f, 6f, opened ? Color.White : unlocked ? accent : Color.OrangeRed);

        if (unlocked)
            BattleEffects.Ring(p - Vector2.UnitY * 22f, 34f + MathF.Sin(time * 3.5f) * 4f, Color.Gold * 0.85f, 2.5f, 20);
    }

    private static void DrawPersonalFoldAnchor(SpriteBatch sb, Vector2 feet, float ratio, float time)
    {
        Color gauss = ReliquaryData.SiteAccent(4);
        Vector2 c = feet - Vector2.UnitY * 22f;
        BoxWorld(sb, c.X, c.Y, 16f, 28f, ReliquaryData.InkDark);
        BoxWorld(sb, c.X, c.Y, 10f, 22f, gauss * 0.85f);
        BoxWorld(sb, c.X, c.Y, 4f, 12f, Color.White * BattleEffects.Flash);
        BattleEffects.Ring(c, 18f + MathF.Sin(time * 3f) * 2f, gauss * 0.8f, 2f, 14, 0f, MathHelper.TwoPi * ratio);
    }

    private static void BoxWorld(SpriteBatch sb, float cx, float cy, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || color.A == 0) return;
        float sw = MathF.Max(2f, MathF.Floor((w + 1f) * 0.5f) * 2f);
        float sh = MathF.Max(2f, MathF.Floor((h + 1f) * 0.5f) * 2f);
        float sx = MathF.Floor((cx - sw * 0.5f) * 0.5f) * 2f - Main.screenPosition.X;
        float sy = MathF.Floor((cy - sh * 0.5f) * 0.5f) * 2f - Main.screenPosition.Y;
        sb.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy), new Rectangle(0, 0, 1, 1),
            color, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    private static void DrawWorldBar(SpriteBatch sb, Vector2 center, float width, float ratio, Color fill)
    {
        float clamped = MathHelper.Clamp(ratio, 0f, 1f);
        BoxWorld(sb, center.X, center.Y, width + 4f, 8f, ReliquaryData.InkDark);
        BoxWorld(sb, center.X, center.Y, width, 4f, new Color(18, 20, 28));
        float fw = width * clamped;
        if (fw >= 2f)
            BoxWorld(sb, center.X - (width - fw) * 0.5f, center.Y, fw, 4f, fill);
    }

    // =========================================================================
    // Compact Gothic Exploration HUD
    // =========================================================================
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Reliquary tracker", DrawHud, InterfaceScaleType.UI));
    }

    private static bool DrawHud()
    {
        var sys = ReliquarySystem.Instance;
        if (sys == null || !sys.Active || Main.gameMenu || Main.hideUI || Main.playerInventory ||
            Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow ||
            !BattleEffects.Options.ShowCampaignGuide ||
            Main.LocalPlayer.dead || Main.LocalPlayer.ghost ||
            ModContent.GetInstance<ManualSystem>()?.Open == true ||
            ModContent.GetInstance<DebugPanelSystem>()?.Open == true ||
            ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        int sw = Main.screenWidth, sh = Main.screenHeight;
        if (sw < 420 || sh < 310) return true;

        Color accent = ReliquaryData.SiteAccent(sys.SiteId);
        bool away = sys.AwayTicks > 0;
        string siteName = Words.Text("Ascension.Reliquary." + ReliquaryData.SiteKey(sys.SiteId));
        string headline = Words.Text(sys.IsReplay ? "Ascension.Reliquary.HudTitleReplay" : "Ascension.Reliquary.HudTitle", siteName);
        string status = away
            ? Words.Text("Ascension.Reliquary.HudReturn", Math.Max(1, (ReliquaryData.WithdrawalTicks - sys.AwayTicks + 59) / 60))
            : sys.ActiveObjectiveLine();

        string prompt = BuildInteractPrompt(sys);
        bool hasPrompt = !string.IsNullOrEmpty(prompt);

        int width = Math.Clamp(sw / 4 + 28, 272, 360);
        int height = hasPrompt ? 82 : 66;
        int x = 16;
        int y = BattleControls.Top(sh);

        SpriteBatch sb = Main.spriteBatch;
        Color borderCol = away ? Color.OrangeRed : sys.Phase == ReliquaryPhase.CacheReady ? Color.Gold : accent;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, height), borderCol);

        int left = x + 14;
        int inner = width - 28;
        TacticalChrome.FittedText(sb, headline, new Vector2(left, y + 16), TacticalChrome.GoldText, inner, 17, 0.84f);
        TacticalChrome.FittedText(sb, status, new Vector2(left, y + 36), borderCol, inner, 16, 0.78f);

        float barRatio = sys.Phase switch
        {
            ReliquaryPhase.CacheReady or ReliquaryPhase.Cleared => 1f,
            _ when sys.SiteId == 2 && sys.ObjectiveCount >= sys.ObjectiveGoal => sys.AuxValue / 100f,
            _ => sys.ObjectiveGoal > 0 ? MathHelper.Clamp(sys.ObjectiveCount / (float)sys.ObjectiveGoal, 0f, 1f) : 0f
        };
        PanelInk.Bar(sb, new Rectangle(left, y + 48, inner, 6), barRatio, borderCol);

        if (hasPrompt)
            TacticalChrome.FittedText(sb, prompt, new Vector2(left, y + 66), TacticalChrome.Parchment, inner, 15, 0.72f);

        return true;
    }

    private static string BuildInteractPrompt(ReliquarySystem sys)
    {
        if (_hoveredFlux >= 0 || _nearestFlux >= 0)
            return Words.Text("Ascension.Reliquary.PromptCounter");

        int idx = _hoveredNode >= 0 ? _hoveredNode : _nearestNode;
        if (idx < 0 || idx >= sys.NodeCount) return "";

        return sys.Nodes[idx].Kind switch
        {
            ReliquaryNodeKind.Clue => Words.Text("Ascension.Reliquary.PromptClue"),
            ReliquaryNodeKind.CityBell => Words.Text("Ascension.Reliquary.PromptBell", sys.Nodes[idx].Param + 1),
            ReliquaryNodeKind.CathedralBrazier => Words.Text("Ascension.Reliquary.PromptBrazier"),
            ReliquaryNodeKind.CathedralCenser => Words.Text(sys.Nodes[idx].State == 1 ? "Ascension.Reliquary.PromptBrazier" : "Ascension.Reliquary.PromptCenser"),
            ReliquaryNodeKind.WorksDynamo => Words.Text("Ascension.Reliquary.PromptDynamo"),
            ReliquaryNodeKind.WorksBreaker => Words.Text(sys.Nodes[idx].State == 2 ? "Ascension.Reliquary.PromptFault" : "Ascension.Reliquary.PromptBreaker"),
            ReliquaryNodeKind.WorksStabilizer => Words.Text("Ascension.Reliquary.PromptStabilizer"),
            ReliquaryNodeKind.HiveClutch => Words.Text("Ascension.Reliquary.PromptClutch"),
            ReliquaryNodeKind.TombGate => Words.Text(sys.Nodes[idx].State == 1 ? "Ascension.Reliquary.PromptGate" : "Ascension.Reliquary.PromptGateLocked"),
            ReliquaryNodeKind.TombPhasePrism => Words.Text("Ascension.Reliquary.PromptPrism"),
            ReliquaryNodeKind.TombPylon => Words.Text("Ascension.Reliquary.PromptPylon"),
            ReliquaryNodeKind.Cache => Words.Text("Ascension.Reliquary.PromptCache"),
            _ => ""
        };
    }
}

/// <summary>
/// Displays active Reliquary landmark nodes, Folding-Space Gates, Reanimation Fluxes, and Caches on the map.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ReliquaryMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = ReliquarySystem.Instance;
        if (Main.gameMenu || sys == null || !sys.Active) return;

        Color accent = ReliquaryData.SiteAccent(sys.SiteId);
        for (int i = 0; i < sys.NodeCount; i++)
        {
            ref readonly var n = ref sys.Nodes[i];
            if (n.Kind == ReliquaryNodeKind.None) continue;
            if (n.Kind == ReliquaryNodeKind.HiveClutch && n.State == 3) continue;
            if (n.Kind == ReliquaryNodeKind.TombPylon && n.State != 0) continue;
            if (n.Kind == ReliquaryNodeKind.Cache && n.State == 0) continue;

            string iconKey = n.Kind switch
            {
                ReliquaryNodeKind.CityBell => "Clock",
                ReliquaryNodeKind.CathedralBrazier or ReliquaryNodeKind.CathedralCenser => "Standard",
                ReliquaryNodeKind.WorksDynamo or ReliquaryNodeKind.WorksBreaker or ReliquaryNodeKind.WorksStabilizer => "Relay",
                ReliquaryNodeKind.HiveClutch => "SporeNest",
                ReliquaryNodeKind.TombGate or ReliquaryNodeKind.TombPylon or ReliquaryNodeKind.TombPhasePrism => "Pylon",
                ReliquaryNodeKind.Cache => "Citadel",
                _ => "Relay"
            };

            Texture2D icon = FieldArt.Get(iconKey);
            if (icon == null) continue;
            float size = (Main.mapFullscreen ? 24f : 17f) / Math.Max(1, icon.Height);
            Color tint = n.Kind == ReliquaryNodeKind.Cache ? Color.Gold
                : (n.Kind == ReliquaryNodeKind.WorksBreaker && n.State == 2) ? Color.OrangeRed
                : accent;

            if (context.Draw(icon, n.Position / 16f - Vector2.UnitY, tint,
                new SpriteFrame(1, 1), size, size * 1.2f, Alignment.Bottom).IsMouseOver)
            {
                text = Words.Text("Ascension.Reliquary.MapNode" + n.Kind, sys.FormatNodeLocation(n));
            }
        }

        // Highlight active Tomb Reanimation Fluxes on map!
        if (sys.SiteId == (int)ReliquarySite.Tomb)
        {
            Texture2D wound = FieldArt.Get("Wound");
            if (wound != null)
            {
                float size = (Main.mapFullscreen ? 24f : 18f) / Math.Max(1, wound.Height);
                for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
                {
                    if (!sys.Fluxes[f].Active) continue;
                    if (context.Draw(wound, sys.Fluxes[f].Position / 16f - Vector2.UnitY, Color.Gold,
                        new SpriteFrame(1, 1), size, size * 1.25f, Alignment.Bottom).IsMouseOver)
                    {
                        text = Words.Text("Ascension.Reliquary.MapFlux");
                    }
                }
            }
        }
    }
}
