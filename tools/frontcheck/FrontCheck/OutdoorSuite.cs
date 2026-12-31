using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Warhammer40kMod.Common.Chapters;

namespace FrontCheck;

// Verify the route a player can use directly from chat, on the generated world's
// original surface. This mode neither flattens the map nor forces a camera.
public sealed partial class SingleFrontLab
{
    private Vector2 _spawnFeet;
    private int _candidate, _acceptedDX, _towerL, _towerR, _surfaceHeight;
    private int[] _groundProfile;
    private bool _sawA, _sawC;

    private void Chat(string verb)
    {
        if (!FrontHelpers.RunWh40kCommand(Pilot, verb, out var replies))
            throw new InvalidOperationException("Command not found: " + verb);
        Guard.Log("quick_command", new { verb, replies, phase = ChapterApi.Scene.Phase.ToString(), dx = _acceptedDX });
    }

    private bool HasIssuedKit()
    {
        string[] suit = { "AstartesHelmet", "AstartesBreastplate", "AstartesGreaves" };
        string[] pack = { "Chainsword", "Bolter", "ThunderHammer", "DreadnoughtCore", "KnightCore",
            "DropFlare", "AirstrikePod", "OrbitalTargeter" };
        int Count(string name) => Pilot.inventory.Concat(Pilot.armor)
            .Where(it => !it.IsAir && it.type == Resolve(name)).Sum(it => it.stack);
        return Enumerable.Range(0, 3).All(i => Pilot.armor[i].type == Resolve(suit[i]) && Count(suit[i]) == 1)
            && pack.All(id => Count(id) == 1) && Count("BoltRound") == 500;
    }

    // Only occupied structural cells and wall IDs. Grass, plants, liquids and
    // daylight are free to update as in normal play. Covers a 97 by 49 tile window.
    private int[] ReadStructure()
    {
        var cells = new int[97 * 49];
        for (int x = _arenaX - 48, i = 0; x <= _arenaX + 48; x++)
            for (int y = _arenaY - 32; y <= _arenaY + 16; y++)
            {
                var tile = Main.tile[x, y];
                int solid = tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType])
                    ? 1 | (int)tile.Slope << 1 | (tile.IsHalfBlock ? 16 : 0) : 0;
                cells[i++] = (tile.WallType << 8) | solid;
            }
        return cells;
    }

    private void SetNearbyPoint()
    {
        // If spawn is too steep, test spots every four tiles on either side.
        // Only the probe player in this disposable copy is repositioned.
        while (++_candidate <= 24)
        {
            int dx = ((_candidate + 1) / 2) * (_candidate % 2 == 1 ? 4 : -4);
            int x = (int)_spawnFeet.X / 16 + dx;
            for (int j = -14; j <= 16; j++)
            {
                int y = (int)_spawnFeet.Y / 16 + j;
                if (!WorldGen.InWorld(x, y, 65) || !WorldGen.SolidTile(x, y)) continue;
                Vector2 ground = new(x * 16 + 8, y * 16);
                if (Collision.SolidCollision(ground - new Vector2(12, 50), 24, 50) ||
                    Collision.WetCollision(ground - new Vector2(12, 50), 24, 50)) continue;
                _acceptedDX = dx;
                Pilot.Bottom = ground;
                Pilot.fallStart = y;
                Pilot.velocity = Vector2.Zero;
                return;
            }
        }
        throw new InvalidOperationException("No suitable surface within 48 tiles of spawn.");
    }

    private void TickOutdoors()
    {
        ResetControls();
        _aimWorld = Pilot.Center + new Vector2(160, 24);
        if (_tick > 3100 || Pilot.dead)
        {
            FailAndExit("outdoors_interrupted", Pilot.dead ? "defeated" : "timed out");
            return;
        }
        if (_tick == 1)
        {
            Guard.RegisterTestAid("Fresh fixture at natural spawn, scripted commands, minimap hidden. If rejected, scan nearby ground without tile edits.");
            Main.mapStyle = 0;
            Main.hideUI = false;
            SetStage("outside_kit");
        }
        if (_stage == "outside_kit")
        {
            if (_stageTick == 35)
            {
                _spawnFeet = Pilot.Bottom;
                Guard.RecordCheck("natural_new_character", ChapterApi.Victories == 0 &&
                    ChapterApi.Scene.Story == Chapter.None && Pilot.armor.Take(3).All(it => it.IsAir),
                    $"at spawn, y={_spawnFeet.Y / 16}, life={Pilot.statLife}");
                Chat("b");
                Guard.RecordCheck("quick_b_complete", HasIssuedKit(), "3 armor slots, 8 gear items, 500 bolts");
            }
            if (_stageTick == 57) Guard.RequestStill("natural_b_donning");
            if (_stageTick == 112)
            {
                Chat("b");
                Guard.RecordCheck("quick_b_repeat", HasIssuedKit(), "no duplicate gear and no surplus ammunition");
                Chat("ui");
            }
            if (_stageTick == 129) Guard.RequestStill("natural_o_controls");
            if (_stageTick == 145) Chat("ui");
            if (_stageTick == 158) Chat("fronts");
            if (_stageTick == 174) Guard.RequestStill("natural_field_manual");
            if (_stageTick == 192)
            {
                Chat("guide");
                SetStage("outside_find");
            }
            return;
        }
        if (_stage == "outside_find")
        {
            if (_stageTick % 18 != 0) return;
            _arenaX = (int)Pilot.Bottom.X / 16;
            _arenaY = (int)(Pilot.Bottom.Y + 2) / 16;
            if (!WorldGen.InWorld(_arenaX, _arenaY, 65)) throw new InvalidOperationException("Out of world bounds");
            _groundProfile = ReadStructure();
            Chat("a");
            var scene = ChapterApi.Scene;
            if (scene.Story == Chapter.None)
            {
                SetNearbyPoint();
                return;
            }
            _towerL = (int)(scene.Left.Y - scene.Center.Y);
            _towerR = (int)(scene.Right.Y - scene.Center.Y);
            _surfaceHeight = (int)(scene.Center.Y / 16);
            Guard.RecordCheck("natural_a_omen", scene is { Story: Chapter.Vigil, Phase: Act.Omen, Practice: true } &&
                scene.Left.X < scene.Center.X && scene.Center.X < scene.Right.X,
                $"offset={_acceptedDX}, relative post heights={_towerL}/{_towerR}px");
            SetStage("outside_a");
            return;
        }
        var s = ChapterApi.Scene;
        if (_stage == "outside_a")
        {
            if (_stageTick == 67) Guard.RequestStill("natural_a_windows");
            if (_stageTick == 326) Guard.RequestStill("natural_a_eye");
            if (_stageTick == 450) Guard.RequestStill("natural_a_tower");
            if (_stageTick == 625)
            {
                _sawA = s is { Story: Chapter.Vigil, Phase: Act.Omen, Practice: true };
                Chat("a");
                Guard.RecordCheck("natural_a_skip", _sawA && ChapterApi.Scene.Phase == Act.Siege, "repeat A during opening");
            }
            if (_stageTick == 666)
            {
                Chat("stop");
                Guard.RecordCheck("natural_a_stop", ChapterApi.Scene.Story == Chapter.None && ChapterApi.Victories == 0, "no credit");
                SetStage("outside_c");
            }
            return;
        }
        if (_stage == "outside_c")
        {
            if (_stageTick == 38)
            {
                Chat("c");
                Guard.RecordCheck("natural_c_omen", ChapterApi.Scene is { Story: Chapter.Brood, Phase: Act.Omen, Practice: true }, "same natural site");
            }
            if (_stageTick == 242) Guard.RequestStill("natural_c_fleet");
            if (_stageTick == 598) Guard.RequestStill("natural_c_outpost");
            if (_stageTick == 618)
            {
                _sawC = s is { Story: Chapter.Brood, Phase: Act.Omen, Practice: true };
                Chat("c");
                var battle = ChapterApi.Scene;
                Guard.RecordCheck("natural_c_skip", _sawC && battle.Phase == Act.Siege &&
                    battle.LeftLife > 0 && battle.RightLife > 0, "both posts live");
            }
            if (_stageTick == 725) Guard.RequestStill("natural_c_siege");
            if (_stageTick == 756)
            {
                Chat("stop");
                Guard.RecordCheck("natural_c_stop", ChapterApi.Scene.Story == Chapter.None && ChapterApi.Victories == 0, "no credit");
            }
            if (_stageTick == 815) Guard.RequestStill("natural_return");
            if (_stageTick >= 851 && !Guard.HasPendingStills)
            {
                int changed = ReadStructure().Zip(_groundProfile, (x, y) => x != y ? 1 : 0).Sum();
                Guard.RecordCheck("natural_topology", changed == 0, $"sampled={_groundProfile.Length}, changed={changed}");
                Guard.RecordCheck("natural_return", ChapterApi.Scene is { Story: Chapter.None, Phase: Act.Idle }
                    && ChapterApi.Victories == 0 && ChapterApi.GazeTarget == -1 && HasIssuedKit(), "idle, gear retained, no chapter records");
                Guard.WriteResult(true, "Surface route finished", new
                {
                    offsetTiles = _acceptedDX, candidates = _candidate + 1, surfaceY = _surfaceHeight,
                    leftPostOffsetPixels = _towerL, rightPostOffsetPixels = _towerR,
                    topologyCells = _groundProfile.Length, changed, victories = ChapterApi.Victories
                });
                Main.instance.Exit();
            }
        }
    }
}
