using System;

namespace PanicAtThePond.Shop
{
/// <summary>
/// Holds this player's current Salty Shop. The UI reads only from here. Every player has their own
/// rotation (client, 1.21), so it is worked out locally and never replaced by a host's.
/// </summary>
public static class SaltShopClientState
{
    private static SaltShopState current;

    /// <summary>Raised whenever the shop state changes so open UI can rebuild.</summary>
    public static event Action OnShopStateChanged;

    public static SaltShopState GetCurrent()
    {
        if (current == null || DateTime.UtcNow >= current.WindowEndUtc)
        {
            current = SaltShopService.ResolveCurrentShop();
        }

        return current;
    }

    /// <summary>Drops the current rotation (window over, or the clock changed) so it is worked out again.</summary>
    public static void Invalidate()
    {
        current = null;
        OnShopStateChanged?.Invoke();
    }

    /// <summary>True once the shown rotation's window is over.</summary>
    public static bool IsExpired(DateTime utcNow)
    {
        return current != null && utcNow >= current.WindowEndUtc;
    }
}

}
