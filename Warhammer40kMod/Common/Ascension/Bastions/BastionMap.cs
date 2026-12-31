using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader.IO;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Authoritative runtime registry of Bastion landmark arrival coordinates (<see cref="Site"/>)
/// and individual faction chamber arrival coordinates (<see cref="Post"/>) in world feet pixels.
/// Returns <see cref="Vector2.Zero"/> whenever a site or post is absent in the current world.
/// Parent routes <c>Conquest.Site</c> and <c>Conquest.Post</c> here.
/// </summary>
public static class BastionMap
{
    public const int SiteCount = 5;
    public const int PostCount = 34;

    // Exact shared contract Home map for factions 0..33 -> site 0..4:
    // 0 Gothic City, 1 Ornate Cathedral, 2 Factory Works, 3 Organic Underground Hive, 4 Spatial Underground Tomb.
    internal static readonly int[] HomeSite =
    [
        1, 0, 3, 0, 1, 2, 0, 2, 4, 1,
        2, 4, 3, 3, 4, 0, 1, 4, 1, 1,
        3, 2, 4, 3, 0, 0, 1, 2, 2, 3,
        3, 4, 2, 4
    ];

    internal static readonly int[][] SiteFactions =
    [
        [1, 3, 6, 15, 24, 25],
        [0, 4, 9, 16, 18, 19, 26],
        [5, 7, 10, 21, 27, 28, 32],
        [2, 12, 13, 20, 23, 29, 30],
        [8, 11, 14, 17, 22, 31, 33]
    ];

    private static readonly Vector2[] _sites = new Vector2[SiteCount];
    private static readonly Vector2[] _posts = new Vector2[PostCount];
    private static readonly Rectangle[] _bounds = new Rectangle[SiteCount];
    private static byte _siteMask;
    private static byte _skyMask;

    /// <summary>
    /// Returns the world pixel position at feet for landmark site <paramref name="s"/> (0..4),
    /// or <see cref="Vector2.Zero"/> if absent or out of range.
    /// </summary>
    public static Vector2 Site(int s)
    {
        if ((uint)s >= SiteCount || (_siteMask & (1 << s)) == 0)
            return Vector2.Zero;
        Vector2 v = _sites[s];
        return ValidFeet(v) ? v : Vector2.Zero;
    }

    /// <summary>
    /// Returns the world pixel position at feet for faction post <paramref name="f"/> (0..33),
    /// or <see cref="Vector2.Zero"/> if absent or out of range.
    /// </summary>
    public static Vector2 Post(int f)
    {
        if ((uint)f >= PostCount)
            return Vector2.Zero;
        int home = HomeSite[f];
        if ((_siteMask & (1 << home)) == 0)
            return Vector2.Zero;
        Vector2 v = _posts[f];
        return ValidFeet(v) ? v : Vector2.Zero;
    }

    public static bool HasSite(int s) => (uint)s < SiteCount && (_siteMask & (1 << s)) != 0 && ValidFeet(_sites[s]);

    public static bool HasPost(int f) => Post(f) != Vector2.Zero;

    public static bool IsSkyVariant(int s) => (uint)s < SiteCount && (_skyMask & (1 << s)) != 0 && HasSite(s);

    public static Rectangle Bounds(int s) => HasSite(s) ? _bounds[s] : Rectangle.Empty;

    public static int HomeOf(int f) => (uint)f < PostCount ? HomeSite[f] : -1;

    public static int PlacedSiteCount
    {
        get
        {
            int count = 0;
            for (int s = 0; s < SiteCount; s++)
                if (HasSite(s)) count++;
            return count;
        }
    }

    public static int PlacedPostCount
    {
        get
        {
            int count = 0;
            for (int f = 0; f < PostCount; f++)
                if (HasPost(f)) count++;
            return count;
        }
    }

    internal static void Clear()
    {
        Array.Clear(_sites);
        Array.Clear(_posts);
        Array.Clear(_bounds);
        _siteMask = 0;
        _skyMask = 0;
    }

    internal static void RegisterSite(int s, Vector2 siteFeet, Rectangle bounds, bool skyVariant, ReadOnlySpan<Vector2> postFeetByFaction)
    {
        if ((uint)s >= SiteCount || !ValidFeet(siteFeet))
            return;

        _sites[s] = siteFeet;
        _bounds[s] = bounds;
        _siteMask |= (byte)(1 << s);
        if (skyVariant) _skyMask |= (byte)(1 << s);
        else _skyMask &= (byte)~(1 << s);

        int[] factions = SiteFactions[s];
        for (int i = 0; i < factions.Length; i++)
        {
            int f = factions[i];
            if ((uint)f < (uint)postFeetByFaction.Length && ValidFeet(postFeetByFaction[f]))
                _posts[f] = postFeetByFaction[f];
        }
    }

    internal static bool OverlapsAnyPlaced(Rectangle candidate, int padding)
    {
        Rectangle padded = new(
            candidate.X - padding,
            candidate.Y - padding,
            candidate.Width + padding * 2,
            candidate.Height + padding * 2);

        for (int s = 0; s < SiteCount; s++)
        {
            if (!HasSite(s) || _bounds[s].IsEmpty)
                continue;
            if (padded.Intersects(_bounds[s]))
                return true;
        }
        return false;
    }

    internal static bool ValidFeet(Vector2 feet)
    {
        if (feet == Vector2.Zero || !float.IsFinite(feet.X) || !float.IsFinite(feet.Y))
            return false;
        int tx = (int)(feet.X / 16f);
        int ty = (int)(feet.Y / 16f);
        return WorldGen.InWorld(tx, ty, 18);
    }

    internal static void SaveTo(TagCompound tag)
    {
        if (_siteMask == 0)
            return;

        float[] sx = new float[SiteCount];
        float[] sy = new float[SiteCount];
        int[] bx = new int[SiteCount];
        int[] by = new int[SiteCount];
        int[] bw = new int[SiteCount];
        int[] bh = new int[SiteCount];
        for (int s = 0; s < SiteCount; s++)
        {
            sx[s] = _sites[s].X;
            sy[s] = _sites[s].Y;
            bx[s] = _bounds[s].X;
            by[s] = _bounds[s].Y;
            bw[s] = _bounds[s].Width;
            bh[s] = _bounds[s].Height;
        }

        float[] px = new float[PostCount];
        float[] py = new float[PostCount];
        for (int f = 0; f < PostCount; f++)
        {
            px[f] = _posts[f].X;
            py[f] = _posts[f].Y;
        }

        tag["bastionVer"] = 1;
        tag["bastionSiteMask"] = (int)_siteMask;
        tag["bastionSkyMask"] = (int)_skyMask;
        tag["bastionSiteX"] = sx;
        tag["bastionSiteY"] = sy;
        tag["bastionPostX"] = px;
        tag["bastionPostY"] = py;
        tag["bastionBx"] = bx;
        tag["bastionBy"] = by;
        tag["bastionBw"] = bw;
        tag["bastionBh"] = bh;
    }

    internal static void LoadFrom(TagCompound tag)
    {
        Clear();
        if (!tag.ContainsKey("bastionSiteMask"))
            return;

        byte rawMask = (byte)(tag.GetInt("bastionSiteMask") & ((1 << SiteCount) - 1));
        byte rawSky = (byte)(tag.GetInt("bastionSkyMask") & rawMask);
        float[] sx = tag.ContainsKey("bastionSiteX") ? tag.Get<float[]>("bastionSiteX") : null;
        float[] sy = tag.ContainsKey("bastionSiteY") ? tag.Get<float[]>("bastionSiteY") : null;
        float[] px = tag.ContainsKey("bastionPostX") ? tag.Get<float[]>("bastionPostX") : null;
        float[] py = tag.ContainsKey("bastionPostY") ? tag.Get<float[]>("bastionPostY") : null;
        int[] bx = tag.ContainsKey("bastionBx") ? tag.Get<int[]>("bastionBx") : null;
        int[] by = tag.ContainsKey("bastionBy") ? tag.Get<int[]>("bastionBy") : null;
        int[] bw = tag.ContainsKey("bastionBw") ? tag.Get<int[]>("bastionBw") : null;
        int[] bh = tag.ContainsKey("bastionBh") ? tag.Get<int[]>("bastionBh") : null;

        if (sx == null || sy == null || sx.Length < SiteCount || sy.Length < SiteCount)
            return;

        for (int s = 0; s < SiteCount; s++)
        {
            if ((rawMask & (1 << s)) == 0)
                continue;
            Vector2 site = new(sx[s], sy[s]);
            if (!ValidFeet(site))
                continue;

            _sites[s] = site;
            _siteMask |= (byte)(1 << s);
            if ((rawSky & (1 << s)) != 0)
                _skyMask |= (byte)(1 << s);

            if (bx != null && by != null && bw != null && bh != null
                && bx.Length > s && by.Length > s && bw.Length > s && bh.Length > s
                && bw[s] > 0 && bh[s] > 0)
            {
                _bounds[s] = new Rectangle(bx[s], by[s], bw[s], bh[s]);
            }
        }

        if (px != null && py != null && px.Length >= PostCount && py.Length >= PostCount)
        {
            for (int f = 0; f < PostCount; f++)
            {
                if ((_siteMask & (1 << HomeSite[f])) == 0)
                    continue;
                Vector2 post = new(px[f], py[f]);
                if (ValidFeet(post))
                    _posts[f] = post;
            }
        }
    }

    internal static void WriteTo(BinaryWriter w)
    {
        w.Write(_siteMask);
        w.Write(_skyMask);
        for (int s = 0; s < SiteCount; s++)
        {
            if ((_siteMask & (1 << s)) == 0)
                continue;
            w.Write(_sites[s].X);
            w.Write(_sites[s].Y);
            w.Write((short)_bounds[s].X);
            w.Write((short)_bounds[s].Y);
            w.Write((ushort)Math.Clamp(_bounds[s].Width, 0, ushort.MaxValue));
            w.Write((ushort)Math.Clamp(_bounds[s].Height, 0, ushort.MaxValue));

            int[] factions = SiteFactions[s];
            for (int i = 0; i < factions.Length; i++)
            {
                int f = factions[i];
                w.Write(_posts[f].X);
                w.Write(_posts[f].Y);
            }
        }
    }

    internal static void ReadFrom(BinaryReader r)
    {
        Clear();
        byte mask = (byte)(r.ReadByte() & ((1 << SiteCount) - 1));
        byte sky = (byte)(r.ReadByte() & mask);

        for (int s = 0; s < SiteCount; s++)
        {
            if ((mask & (1 << s)) == 0)
                continue;
            Vector2 site = new(r.ReadSingle(), r.ReadSingle());
            int bx = r.ReadInt16();
            int by = r.ReadInt16();
            int bw = r.ReadUInt16();
            int bh = r.ReadUInt16();

            int[] factions = SiteFactions[s];
            Vector2[] localPosts = new Vector2[factions.Length];
            for (int i = 0; i < factions.Length; i++)
                localPosts[i] = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (!ValidFeet(site))
                continue;

            _sites[s] = site;
            _bounds[s] = bw > 0 && bh > 0 ? new Rectangle(bx, by, bw, bh) : Rectangle.Empty;
            _siteMask |= (byte)(1 << s);
            if ((sky & (1 << s)) != 0)
                _skyMask |= (byte)(1 << s);

            for (int i = 0; i < factions.Length; i++)
            {
                if (ValidFeet(localPosts[i]))
                    _posts[factions[i]] = localPosts[i];
            }
        }
    }
}
