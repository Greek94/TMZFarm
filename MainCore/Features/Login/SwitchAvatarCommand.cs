using System.Text.RegularExpressions;

namespace MainCore.Features.Login;

/// <summary>Switches from the logged-in player to an avatar that player is a sitter for.</summary>
[Handler]
public static partial class SwitchAvatarCommand
{
    public sealed record Command(IChromeBrowser Browser, string Avatar) : ICommand
    {
        public string Name => nameof(SwitchAvatarCommand).Humanize();
    }

    private static async ValueTask<Result> HandleAsync(Command command)
    {
        var (browser, avatar) = command;
        var page = browser.CurrentPage;
        if (await page.IsPlayingAvatar(avatar)) return Result.Ok();

        Result result;
        var entries = page.GetSitterAvatars();

        // The game loads the list only once the menu is open
        if (await entries.CountAsync() == 0)
        {
            result = await browser.Click(page.GetSwitchAvatarButton());
            if (result.IsFailed) return result;

            result = await browser.Wait(entries.First);
            if (result.IsFailed)
            {
                browser.Logger.Warning("The game lists no avatar to sit for {PlayerName}", await page.GetPlayerName());
                return result;
            }
        }

        var names = await entries.Locator(".name").AllTextContentsAsync();
        var index = names.ToList().FindIndex(x => SitterExtension.IsSameAvatar(x, avatar));
        if (index < 0)
        {
            browser.Logger.Warning("Avatar {Avatar} is not in the sitter list: {Avatars}", avatar, string.Join(", ", names.Select(x => x.Trim())));
            return Stop.Error;
        }

        result = await browser.Click(entries.Nth(index));
        if (result.IsFailed) return result;

        var pattern = new Regex($@"^\s*{Regex.Escape(avatar.Trim())}\s*$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        result = await browser.Wait(page.GetPlayerNameLabel().Filter(new() { HasTextRegex = pattern }).First);
        if (result.IsFailed) return result;

        browser.Logger.Information("Playing as sitter of {Avatar}", avatar);
        return Result.Ok();
    }
}
