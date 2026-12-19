using System.Collections.Generic;
using Photon.Realtime;
using Steamworks;
using UnityEngine;

using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
/// <summary>
/// The picture shown for a player (1.20 fixes, item 25). Today that is their Steam profile
/// avatar; <see cref="CosmeticAvatarResolver"/> is the hook for the unlockable cosmetic avatars
/// planned later: when it returns a sprite, that wins over the Steam picture.
/// </summary>
public static class PlayerAvatars
{
    /// <summary>Future cosmetic avatars: return a sprite for this player, or null for the Steam one.</summary>
    public static System.Func<Player, Sprite> CosmeticAvatarResolver;

    private static readonly Dictionary<ulong, Sprite> SteamCache = new Dictionary<ulong, Sprite>();

    /// <summary>The avatar to draw for a player, or null while it is not available (yet).</summary>
    public static Sprite For(Player player)
    {
        if (player == null)
        {
            return null;
        }

        Sprite cosmetic = CosmeticAvatarResolver != null ? CosmeticAvatarResolver(player) : null;
        if (cosmetic != null)
        {
            return cosmetic;
        }

        string sid = MatchSession.SidOf(player);
        if (sid == null || !sid.StartsWith("steam:") || !ulong.TryParse(sid.Substring(6), out ulong steamId))
        {
            return null;
        }
        return SteamAvatar(steamId);
    }

    /// <summary>The Steam avatar for a Steam ID; asks Steam to fetch it when it is not cached.</summary>
    public static Sprite SteamAvatar(ulong steamId)
    {
        if (SteamCache.TryGetValue(steamId, out Sprite cached) && cached != null)
        {
            return cached;
        }

        try
        {
            if (!SteamManager.Initialized)
            {
                return null;
            }

            CSteamID id = new CSteamID(steamId);
            int handle = SteamFriends.GetLargeFriendAvatar(id);
            if (handle == -1 || handle == 0)
            {
                // Not downloaded yet (a player who is not a friend): request it; callers retry.
                SteamFriends.RequestUserInformation(id, false);
                return null;
            }

            if (!SteamUtils.GetImageSize(handle, out uint width, out uint height) || width == 0 || height == 0)
            {
                return null;
            }

            byte[] rgba = new byte[width * height * 4];
            if (!SteamUtils.GetImageRGBA(handle, rgba, rgba.Length))
            {
                return null;
            }

            // Steam's rows run top to bottom; Unity's textures bottom to top.
            byte[] flipped = new byte[rgba.Length];
            int stride = (int)width * 4;
            for (int y = 0; y < height; y++)
            {
                System.Buffer.BlockCopy(rgba, y * stride, flipped, ((int)height - 1 - y) * stride, stride);
            }

            Texture2D texture = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false);
            texture.LoadRawTextureData(flipped);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "SteamAvatar_" + steamId;
            SteamCache[steamId] = sprite;
            return sprite;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PlayerAvatars] Steam avatar failed: " + e.Message);
            return null;
        }
    }

    /// <summary>This player's Steam display name, or null when Steam is not running.</summary>
    public static string SteamDisplayName()
    {
        try
        {
            return SteamManager.Initialized ? SteamFriends.GetPersonaName() : null;
        }
        catch (System.Exception)
        {
            return null;
        }
    }
}

}
