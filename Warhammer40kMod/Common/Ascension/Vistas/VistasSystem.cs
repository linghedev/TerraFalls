using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only atmospheric and architectural enhancement driver for the 5 real landmarks.
/// Coordinates smoothly with Conquest static API, WarAtlas.Visible, BattleOptions, and VistasConfig.
/// Performs zero tile scans, zero world generation, and zero gameplay mutations.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VistasSystem : ModSystem
{
    internal static readonly VistasRuntime Runtime = new();

    private int _spawnCursor;
    private int _rngState = 1337;

    public override void OnWorldLoad()
    {
        Runtime.EnsureFactionsIndexed();
        Runtime.Reset(enteredWorld: true);
        ResetSky();
    }

    public override void OnWorldUnload()
    {
        Runtime.Reset();
        ResetSky();
    }

    public override void ClearWorld()
    {
        Runtime.Reset();
        ResetSky();
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            Main.QueueMainThreadAction(() => { Facades.Unload(); Foundations.Unload(); });
        Runtime.Reset();
        ResetSky();
    }

    private static void ResetSky()
    {
        if (!Main.dedServ)
            VistasScene.ResetSky();
    }

    internal static bool IsHeavySkyConflict()
        => TheatreSky.Intensity > 0.05f || ChapterEffects.InRange || Crusade.World.Theatre != Front.None;

    private static bool DetectBattleActive()
    {
        if (Conquest.Busy || Crusade.World.Theatre != Front.None
            || ChapterEffects.InRange || TheatreSky.CommanderIndex >= 0)
            return true;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.boss)
                return true;
        }
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;

        if (Main.gameMenu)
        {
            if (Runtime.ActiveWeight > 0f || Runtime.ToastSite >= 0 || Runtime.WayfinderAlpha > 0f)
            {
                Runtime.Reset();
                ResetSky();
            }
            return;
        }

        if (Main.gamePaused)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active)
            return;

        Runtime.EnsureFactionsIndexed();
        Runtime.AnimTick++;

        if (Runtime.WorldEnterGraceTicks > 0)
            Runtime.WorldEnterGraceTicks--;

        // 1. Battle detection & smooth atmospheric calming
        bool battle = DetectBattleActive();
        Runtime.BattleActive = battle;
        float targetCalm = battle ? 0.22f : 1f;
        Runtime.BattleCalm = MathHelper.Lerp(Runtime.BattleCalm, targetCalm, battle ? 0.08f : 0.03f);

        // 2. Smooth proximity transitions for all 5 real landmarks (bounded O(34), zero tile scans)
        UpdateSiteWeights(player);

        // 3. Minimalist Discovery Toast lifecycle (suppressed/dismissed cleanly in battles)
        UpdateDiscoveryToast(player);

        // 4. Wayfinder direction & progress cache + smooth fade
        UpdateWayfinder(player);

        // 5. Capped ambient particles & subtle localized lighting
        if (VistasOptions.AtmosphericsEnabled && VistasOptions.IntensityScale > 0.01f)
            UpdateParticles(player);
        else
            ClearActiveParticles();

        if ((VistasOptions.AtmosphericsEnabled || VistasOptions.MarkersEnabled) && VistasOptions.IntensityScale > 0.01f)
            EmitLocalizedLighting();
    }

    private static void UpdateSiteWeights(Player player)
    {
        float maxWeight = 0f;
        int dominant = -1;
        int inside = -1;
        float closestInsideDist = float.MaxValue;

        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 sitePos = Conquest.Site(s);
            if (sitePos == Vector2.Zero)
            {
                Runtime.SiteWeights[s] = Math.Max(0f, Runtime.SiteWeights[s] - 0.025f);
                continue;
            }

            // Effective distance accounts for both landmark anchor and its chamber posts
            float bestDist = Vector2.Distance(player.Center, sitePos);
            int[] factions = Runtime.SiteFactions[s];
            for (int i = 0; i < factions.Length; i++)
            {
                Vector2 postPos = Conquest.Post(factions[i]);
                if (postPos == Vector2.Zero) continue;
                float pd = Vector2.Distance(player.Center, postPos) + 220f;
                if (pd < bestDist) bestDist = pd;
            }

            float target = 1f - MathHelper.Clamp((bestDist - VistasRuntime.InnerRadius) / (VistasRuntime.OuterRadius - VistasRuntime.InnerRadius), 0f, 1f);
            float cur = Runtime.SiteWeights[s];
            float step = target > cur ? 0.022f : 0.016f;
            float next = MathF.Abs(target - cur) <= step ? target : cur + MathF.Sign(target - cur) * step;
            Runtime.SiteWeights[s] = next;

            if (next > maxWeight)
            {
                maxWeight = next;
                dominant = s;
            }

            if (bestDist <= VistasRuntime.DiscoveryRadius && bestDist < closestInsideDist)
            {
                closestInsideDist = bestDist;
                inside = s;
            }
        }

        // Track when the player leaves a landmark so return whispers never spam near thresholds
        if (Runtime.InsideSite >= 0 && Runtime.InsideSite != inside)
            Runtime.LastLeftTick[Runtime.InsideSite] = Runtime.AnimTick;

        Runtime.ActiveWeight = maxWeight;
        Runtime.DominantSite = maxWeight > 0.015f ? dominant : -1;
        Runtime.InsideSite = inside;
    }

    private static void UpdateDiscoveryToast(Player player)
    {
        if (Runtime.BattleActive || !VistasOptions.ToastEnabled || player.dead || player.ghost)
        {
            if (Runtime.HasActiveToast)
            {
                Runtime.ToastSite = -1;
                Runtime.ToastTick = 0;
            }
            return;
        }

        if (Runtime.HasActiveToast)
        {
            Runtime.ToastTick++;
            if (Runtime.ToastTick >= Runtime.ToastDuration)
            {
                Runtime.ToastSite = -1;
                Runtime.ToastTick = 0;
            }
        }

        int inside = Runtime.InsideSite;
        if (inside < 0 || Runtime.SiteWeights[inside] < 0.25f || Runtime.WorldEnterGraceTicks > 0)
            return;

        byte bit = (byte)(1 << inside);
        bool firstVisit = (Runtime.DiscoveredMask & bit) == 0;
        bool eligibleReturn = !firstVisit && (Runtime.AnimTick - Runtime.LastLeftTick[inside]) >= VistasRuntime.ReturnToastCooldown;

        if (!firstVisit && !eligibleReturn)
            return;

        // Avoid re-triggering while already showing this exact site's toast
        if (Runtime.HasActiveToast && Runtime.ToastSite == inside)
            return;

        Runtime.DiscoveredMask |= bit;
        Runtime.ToastSite = inside;
        Runtime.ToastTick = 1;
        Runtime.ToastDuration = firstVisit ? VistasRuntime.ToastDurationFirst : VistasRuntime.ToastDurationReturn;
        Runtime.ToastIsFirst = firstVisit;
    }

    private static void UpdateWayfinder(Player player)
    {
        var mode = VistasOptions.Compass;
        bool wantVisible = false;
        VistasWayfinderSnapshot snap = default;

        if (mode != VistasCompassMode.Off && !Runtime.BattleActive && !player.dead && !player.ghost)
        {
            int placedSites = 0;
            for (int s = 0; s < Conquest.Sites; s++)
                if (Conquest.Site(s) != Vector2.Zero) placedSites++;

            snap.PlacedSites = placedSites;
            snap.TotalClearedAll = Conquest.Count(player);

            if (placedSites > 0)
            {
                int inside = Runtime.InsideSite;
                if (inside >= 0)
                {
                    PopulateInsideWayfinder(player, inside, ref snap);
                    wantVisible = true;
                }
                else
                {
                    // Find nearest site (preferring incomplete landmarks in Always mode)
                    int bestSite = -1;
                    float bestDist = float.MaxValue;
                    bool foundIncomplete = false;
                    float maxSearch = mode == VistasCompassMode.Always ? float.MaxValue : VistasRuntime.ApproachRadius;

                    for (int s = 0; s < Conquest.Sites; s++)
                    {
                        Vector2 sitePos = Conquest.Site(s);
                        if (sitePos == Vector2.Zero) continue;
                        float d = Vector2.Distance(player.Center, sitePos);
                        if (d > maxSearch) continue;

                        CountSiteSeals(player, s, out int cleared, out int total);
                        bool incomplete = cleared < total;

                        if (mode == VistasCompassMode.Always)
                        {
                            if (incomplete && !foundIncomplete)
                            {
                                foundIncomplete = true;
                                bestDist = d;
                                bestSite = s;
                            }
                            else if (incomplete == foundIncomplete && d < bestDist)
                            {
                                bestDist = d;
                                bestSite = s;
                            }
                        }
                        else if (d < bestDist)
                        {
                            bestDist = d;
                            bestSite = s;
                        }
                    }

                    if (bestSite >= 0)
                    {
                        CountSiteSeals(player, bestSite, out int cleared, out int total);
                        snap.HasData = true;
                        snap.InsideLandmark = false;
                        snap.Site = bestSite;
                        snap.TargetFaction = -1;
                        snap.TargetPos = Conquest.Site(bestSite);
                        snap.ClearedInSite = cleared;
                        snap.TotalInSite = total;
                        snap.AllSiteCleared = total > 0 && cleared >= total;
                        wantVisible = true;
                    }
                }
            }
        }

        if (Runtime.HasActiveToast || Runtime.WorldEnterGraceTicks > 0 || WarAtlas.Visible)
            wantVisible = false;

        Runtime.Wayfinder = snap;
        float step = wantVisible ? 0.08f : -0.10f;
        Runtime.WayfinderAlpha = MathHelper.Clamp(Runtime.WayfinderAlpha + step, 0f, 1f);
    }

    private static void PopulateInsideWayfinder(Player player, int site, ref VistasWayfinderSnapshot snap)
    {
        int[] factions = Runtime.SiteFactions[site];
        int cleared = 0;
        int atFaction = -1;
        float bestAtDist = float.MaxValue;
        int nearestUncleared = -1;
        Vector2 nearestUnclearedPos = Vector2.Zero;
        float bestUnclearedDist = float.MaxValue;

        for (int i = 0; i < factions.Length; i++)
        {
            int f = factions[i];
            int rank = Conquest.Rank(player, f);
            if (rank >= 3) cleared++;

            Vector2 post = Conquest.Post(f);
            if (post == Vector2.Zero) continue;

            float d = Vector2.Distance(player.Center, post);
            if (d <= 200f && d < bestAtDist)
            {
                bestAtDist = d;
                atFaction = f;
            }

            if (rank < 3 && d < bestUnclearedDist)
            {
                bestUnclearedDist = d;
                nearestUncleared = f;
                nearestUnclearedPos = post;
            }
        }

        snap.HasData = true;
        snap.InsideLandmark = true;
        snap.Site = site;
        snap.ClearedInSite = cleared;
        snap.TotalInSite = factions.Length;
        snap.AllSiteCleared = factions.Length > 0 && cleared >= factions.Length;
        snap.AtPost = atFaction >= 0;
        snap.ActivePostFaction = atFaction;
        snap.TargetFaction = nearestUncleared;
        snap.TargetPos = nearestUncleared >= 0 ? nearestUnclearedPos : Conquest.Site(site);
    }

    private static void CountSiteSeals(Player player, int site, out int cleared, out int total)
    {
        int[] factions = Runtime.SiteFactions[site];
        total = factions.Length;
        cleared = 0;
        for (int i = 0; i < factions.Length; i++)
            if (Conquest.Rank(player, factions[i]) >= 3) cleared++;
    }

    // =========================================================================
    // Capped Ambient Particle Simulation
    // =========================================================================

    private float NextRand()
    {
        uint x = (uint)_rngState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _rngState = (int)(x == 0 ? 2463534242u : x);
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    private static void ClearActiveParticles()
    {
        var pool = Runtime.Particles;
        for (int i = 0; i < pool.Length; i++)
            pool[i].Active = false;
    }

    private void UpdateParticles(Player player)
    {
        var pool = Runtime.Particles;
        int activeCount = 0;

        for (int i = 0; i < pool.Length; i++)
        {
            ref VistasParticle p = ref pool[i];
            if (!p.Active) continue;

            p.Life += 1f;
            if (p.Life >= p.MaxLife)
            {
                p.Active = false;
                continue;
            }

            // Gentle, landmark-specific particle motion
            switch (p.Kind)
            {
                case VistasParticleKind.CityEmber:
                    p.Pos.X += p.Vel.X + MathF.Sin(p.Phase + p.Life * 0.08f) * 0.35f;
                    p.Pos.Y += p.Vel.Y;
                    break;

                case VistasParticleKind.CathedralMote:
                    p.Pos.X += p.Vel.X + MathF.Sin(p.Phase + p.Life * 0.04f) * 0.16f;
                    p.Pos.Y += p.Vel.Y;
                    break;

                case VistasParticleKind.WorksSteam:
                    p.Pos += p.Vel;
                    p.Vel.X *= 0.996f;
                    p.Vel.Y *= 0.994f;
                    break;

                case VistasParticleKind.HiveSpore:
                    p.Pos.X += p.Vel.X + MathF.Sin(p.Phase + p.Life * 0.06f) * 0.42f;
                    p.Pos.Y += p.Vel.Y + MathF.Cos(p.Phase + p.Life * 0.05f) * 0.18f;
                    break;

                case VistasParticleKind.TombGlyph:
                    // Crisp calm vertical ascent
                    p.Pos.Y += p.Vel.Y;
                    break;

                default:
                    p.Pos += p.Vel;
                    break;
            }

            activeCount++;
        }

        if (Runtime.ActiveWeight <= 0.03f)
            return;

        int budget = Runtime.ActiveParticleBudget;
        int toSpawn = Math.Min(VistasOptions.LowEffects ? 2 : 4, Math.Max(0, budget - activeCount));
        if (toSpawn <= 0) return;

        for (int k = 0; k < toSpawn; k++)
        {
            int site = PickWeightedSite();
            if (site < 0) break;
            SpawnParticleForSite(site, player);
        }
    }

    private int PickWeightedSite()
    {
        float sum = 0f;
        for (int s = 0; s < Conquest.Sites; s++)
            if (Runtime.SiteWeights[s] > 0.04f) sum += Runtime.SiteWeights[s];
        if (sum <= 0.001f) return -1;

        float roll = NextRand() * sum;
        float acc = 0f;
        for (int s = 0; s < Conquest.Sites; s++)
        {
            float w = Runtime.SiteWeights[s];
            if (w <= 0.04f) continue;
            acc += w;
            if (roll <= acc) return s;
        }
        return Runtime.DominantSite;
    }

    private void SpawnParticleForSite(int site, Player player)
    {
        var pool = Runtime.Particles;
        int slot = -1;
        for (int attempt = 0; attempt < pool.Length; attempt++)
        {
            int idx = (_spawnCursor + attempt) % pool.Length;
            if (!pool[idx].Active)
            {
                slot = idx;
                _spawnCursor = (idx + 1) % pool.Length;
                break;
            }
        }
        if (slot < 0) return;

        float viewX = Main.screenPosition.X;
        float viewY = Main.screenPosition.Y;
        float viewW = Math.Max(640f, Main.screenWidth);
        float viewH = Math.Max(420f, Main.screenHeight);
        Vector2 sitePos = Conquest.Site(site);

        ref VistasParticle p = ref pool[slot];
        p = default;
        p.Active = true;
        p.Site = (byte)site;
        p.Phase = NextRand() * MathHelper.TwoPi;
        p.Variant = (byte)(NextRand() * 6f);

        switch (site)
        {
            case 0: // Gothic City — storm rain streaks + drifting warm embers
                if (NextRand() < 0.68f)
                {
                    p.Kind = VistasParticleKind.CityRain;
                    p.Pos = new Vector2(viewX - 80f + NextRand() * (viewW + 240f), viewY - 30f - NextRand() * 80f);
                    p.Vel = new Vector2(-2.1f - NextRand() * 0.9f, 9.2f + NextRand() * 3.4f);
                    p.MaxLife = 44f + NextRand() * 32f;
                    p.Size = 2f;
                }
                else
                {
                    p.Kind = VistasParticleKind.CityEmber;
                    p.Pos = new Vector2(viewX + NextRand() * viewW, viewY + viewH * (0.45f + NextRand() * 0.55f));
                    p.Vel = new Vector2(-0.35f + NextRand() * 0.85f, -0.75f - NextRand() * 0.85f);
                    p.MaxLife = 95f + NextRand() * 75f;
                    p.Size = 2f;
                    p.Variant = (byte)(NextRand() < 0.65f ? 0 : 1);
                }
                break;

            case 1: // Ornate Cathedral — golden sunlit dust & incense motes
                p.Kind = VistasParticleKind.CathedralMote;
                p.Pos = new Vector2(viewX + NextRand() * viewW, viewY + NextRand() * viewH);
                p.Vel = new Vector2(0.18f + NextRand() * 0.24f, 0.22f + NextRand() * 0.30f);
                p.MaxLife = 120f + NextRand() * 90f;
                p.Size = 2f;
                p.Variant = (byte)(NextRand() < 0.55f ? 0 : 1);
                break;

            case 2: // Factory Works — billowing crane steam puffs & occasional forge sparks
                if (NextRand() < 0.78f)
                {
                    p.Kind = VistasParticleKind.WorksSteam;
                    bool fromVent = sitePos != Vector2.Zero && Vector2.DistanceSquared(player.Center, sitePos) < 920f * 920f && NextRand() < 0.55f;
                    if (fromVent)
                    {
                        float side = NextRand() < 0.5f ? -138f : 138f;
                        p.Pos = new Vector2(sitePos.X + side + (NextRand() - 0.5f) * 14f, sitePos.Y - 96f);
                    }
                    else
                    {
                        p.Pos = new Vector2(viewX + NextRand() * viewW, viewY + viewH * (0.35f + NextRand() * 0.55f));
                    }
                    p.Vel = new Vector2(0.45f + NextRand() * 0.55f, -0.58f - NextRand() * 0.45f);
                    p.MaxLife = 90f + NextRand() * 65f;
                    p.Size = 10f + NextRand() * 8f;
                }
                else
                {
                    p.Kind = VistasParticleKind.WorksSpark;
                    p.Pos = new Vector2(viewX + NextRand() * viewW, viewY + viewH * (0.55f + NextRand() * 0.45f));
                    p.Vel = new Vector2((NextRand() - 0.5f) * 1.2f, -1.2f - NextRand() * 1.0f);
                    p.MaxLife = 45f + NextRand() * 35f;
                    p.Size = 2f;
                }
                break;

            case 3: // Organic Underground Hive — drifting bioluminescent alien spores
                p.Kind = VistasParticleKind.HiveSpore;
                p.Pos = new Vector2(viewX + NextRand() * viewW, viewY + viewH * (0.20f + NextRand() * 0.80f));
                p.Vel = new Vector2((NextRand() - 0.5f) * 0.35f, -0.30f - NextRand() * 0.42f);
                p.MaxLife = 115f + NextRand() * 90f;
                p.Size = NextRand() < 0.35f ? 4f : 2f;
                p.Variant = (byte)(NextRand() < 0.62f ? 0 : 1);
                break;

            default: // Spatial Underground Tomb — rising geometric emerald tomb glyphs
                p.Kind = VistasParticleKind.TombGlyph;
                p.Pos = new Vector2(viewX + 40f + NextRand() * (viewW - 80f), viewY + viewH * (0.28f + NextRand() * 0.65f));
                p.Vel = new Vector2(0f, -0.24f - NextRand() * 0.22f);
                p.MaxLife = 110f + NextRand() * 85f;
                p.Size = 10f;
                break;
        }
    }

    // =========================================================================
    // Subtle Localized Lighting & Ambient Palette Shift
    // =========================================================================

    private static void EmitLocalizedLighting()
    {
        float scale = VistasOptions.IntensityScale * Runtime.BattleCalm * (VistasOptions.LowEffects ? 0.45f : 0.72f);
        if (scale <= 0.02f) return;

        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float maxDistSq = 1180f * 1180f;

        // Entrance signposts
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 site = Conquest.Site(s);
            if (site == Vector2.Zero || Vector2.DistanceSquared(camCenter, site) > maxDistSq) continue;

            ref readonly VistasTheme t = ref VistasPalette.Get(s);
            Vector3 rgb = t.Accent.ToVector3() * (0.48f * scale);
            Lighting.AddLight(site + new Vector2(-44f, -78f), rgb);
        }

        // Nearby faction post sconces
        if (!VistasOptions.MarkersEnabled) return;
        for (int f = 0; f < Conquest.Factions; f++)
        {
            Vector2 post = Conquest.Post(f);
            if (post == Vector2.Zero || Vector2.DistanceSquared(camCenter, post) > maxDistSq) continue;

            Vector3 rgb = Conquest.Tint(f).ToVector3() * (0.30f * scale);
            Lighting.AddLight(post + new Vector2(0f, -72f), rgb);
        }
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.dedServ || Main.gameMenu || !VistasOptions.SkyEnabled || IsHeavySkyConflict())
            return;

        int s = Runtime.DominantSite;
        if (s < 0) return;

        float k = Runtime.SiteWeights[s] * Runtime.BattleCalm * VistasOptions.IntensityScale;
        if (k <= 0.015f) return;

        ref readonly VistasTheme t = ref VistasPalette.Get(s);
        float tileAmt = (VistasOptions.LowEffects ? 0.10f : 0.16f) * k;
        float bgAmt = (VistasOptions.LowEffects ? 0.18f : 0.30f) * k;

        tileColor = Color.Lerp(tileColor, Color.Lerp(tileColor, t.TileTint, 0.58f), tileAmt);
        backgroundColor = Color.Lerp(backgroundColor, t.BgTint, bgAmt);
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (!VistasOptions.AtmosphericsEnabled && !VistasOptions.MarkersEnabled) return;
        if (Runtime.ActiveWeight <= 0.01f && !AnyLandmarkNearCamera()) return;

        SpriteBatch sb = Main.spriteBatch;
        // PostDrawTiles runs outside Terraria's tile SpriteBatch; self-contained PointClamp world batch.
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (VistasOptions.AtmosphericsEnabled)
            {
                float opacity = VistasOptions.IntensityScale * (Runtime.BattleActive ? .66f : 1f);
                for (int s = 0; s < Conquest.Sites; s++)
                {
                    Vector2 feet = Conquest.Site(s);
                    if (feet == Vector2.Zero) continue;
                    if (s < 2) Facades.Draw(sb, s, feet, opacity);
                    else Foundations.Draw(sb, s, feet, opacity);
                }
            }
            VistasWorldArt.Draw(sb, Runtime);
        }
        finally
        {
            sb.End();
        }
    }

    private static bool AnyLandmarkNearCamera()
    {
        Vector2 cam = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float maxSq = 1480f * 1480f;
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 pos = Conquest.Site(s);
            if (pos != Vector2.Zero && Vector2.DistanceSquared(cam, pos) <= maxSq)
                return true;
        }
        return false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        int insertAt = index < 0 ? layers.Count : index;
        layers.Insert(insertAt, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Vistas HUD",
            () => VistasHud.Draw(Main.spriteBatch, Runtime),
            InterfaceScaleType.UI));
    }
}
