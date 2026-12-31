using System;
using System.Reflection.Metadata;
using System.Threading;

[assembly: MetadataUpdateHandler(typeof(Warhammer40kMod.Common.DebugHotReload))]

namespace Warhammer40kMod.Common;

internal static class DebugHotReload
{
    private static int _pending;

    // The runtime can call this off the game thread. Touch UI only in UpdateUI.
    public static void UpdateApplication(Type[] updatedTypes)
    {
        if (updatedTypes != null && !Array.Exists(updatedTypes, type =>
            type.Assembly == typeof(DebugHotReload).Assembly)) return;
        Interlocked.Exchange(ref _pending, 1);
    }

    internal static bool Consume() => Interlocked.Exchange(ref _pending, 0) != 0;
}
