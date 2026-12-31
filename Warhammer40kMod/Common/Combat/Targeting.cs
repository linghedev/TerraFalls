using Microsoft.Xna.Framework;
using Terraria;

namespace Warhammer40kMod.Common.Combat;

internal static class Targeting
{
    // Selection happens once on the owning peer. The indices travel in Projectile.ai.
    internal static (int first, int second) Pair(Vector2 from, Vector2 heading, float range, int trial = 0)
    {
        int first = -1, second = -1;
        float a = float.MaxValue, b = float.MaxValue;
        foreach (var n in Main.ActiveNPCs)
        {
            if (trial != 0 && n.GetGlobalNPC<BattleOrigin>().Trial != trial) continue;
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            Vector2 delta = n.Center - from;
            float d = delta.Length();
            if (d > range || d < 8) continue;
            float cosine = Vector2.Dot(delta / d, heading);
            if (cosine < .2f || !Collision.CanHitLine(from,1,1,n.position,n.width,n.height)) continue;
            float score = d * (.35f + (1 - cosine));
            if (score < a)
            {
                second = first;
                b = a;
                first = n.whoAmI;
                a = score;
            }
            else if (score < b)
            {
                second = n.whoAmI;
                b = score;
            }
        }
        return (first, second);
    }

    internal static bool Hits(Rectangle target, Vector2 from, Vector2 to, float width)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), from, to, width, ref distance);
    }

    internal static Vector2 End(Vector2 from, Vector2 aim, float length)
    {
        // Avoid beams damaging through solid terrain.
        for (float d = 8; d <= length; d += 8)
        {
            Vector2 pos = from + aim * d;
            if (Collision.SolidCollision(pos - Vector2.One, 2, 2))
                return pos - aim * 4;
        }
        return from + aim * length;
    }
}
