namespace MainCore.Features.Login;

public static class SitterExtension
{
    /// <summary>Name of the avatar to play, or null when the account plays its own avatar.</summary>
    public static string? GetSitterAvatar(this AppDbContext context, AccountId accountId)
    {
        if (!context.BooleanByName(accountId, AccountSettingEnums.PlayAsSitter)) return null;

        return context.Accounts
            .Where(x => x.Id == accountId.Value)
            .Select(x => x.Username)
            .FirstOrDefault()?.Trim();
    }

    /// <summary>False while a sitter account still shows another avatar: nothing there belongs to this account.</summary>
    public static async Task<bool> IsPlayingAvatar(this IPage page, string? sitterAvatar)
    {
        if (sitterAvatar is null) return true;
        return IsSameAvatar(await page.GetPlayerName(), sitterAvatar);
    }

    public static bool IsSameAvatar(string name, string other) =>
        string.Equals(name.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase);
}
