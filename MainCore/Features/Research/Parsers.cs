using System.Text.RegularExpressions;

namespace MainCore.Features.Research;

/// <summary>Town Hall and Smithy use the same layout: one block per research and one table with what is running.</summary>
public static partial class Parsers
{
    /// <summary>Time left of everything that is running in the open building.</summary>
    public static async Task<List<TimeSpan>> GetRunningResearches(this IPage page)
    {
        var values = await page.Locator("table.under_progress tbody td.dur .timer")
            .EvaluateAllAsync<string[]>("nodes => nodes.map(node => node.getAttribute('value') || '')");
        return [.. values.Select(x => TimeSpan.FromSeconds(int.TryParse(x, out var seconds) ? Math.Max(0, seconds) : 0))];
    }

    /// <summary>Green buttons only: there is none when resources are missing, and gold ones must never be matched.</summary>
    public static ILocator GetCelebrationButton(this IPage page, CelebrationEnums celebration)
    {
        var id = celebration == CelebrationEnums.Great ? 2 : 1;
        return page.Locator($"div.research .cta button.green:not(.gold):not(.disabled)[onclick*='action=celebration&do={id}&']");
    }

    /// <summary>The normal button, not the purple one with a video.</summary>
    public static ILocator GetImproveButton(this IPage page, TroopEnums troop)
        => page.GetImproveRow(troop).Locator(".cta button.green:not(.gold):not(.disabled)");

    /// <summary>Level including running upgrades, or null when the troop is not researched.</summary>
    public static async Task<int?> GetImproveLevel(this IPage page, TroopEnums troop)
    {
        var level = page.GetImproveRow(troop).Locator(".title .level");
        if (await level.CountAsync() == 0) return null;

        // "Level 10" or "Level 10 + 1", with invisible direction marks
        var numbers = NumberRegex().Matches(await level.First.InnerTextAsync());
        return numbers.Count == 0 ? null : numbers.Sum(x => int.Parse(x.Value));
    }

    private static ILocator GetImproveRow(this IPage page, TroopEnums troop)
        => page.Locator($"div.research:has(.title img.unit.u{(int)troop})");

    [GeneratedRegex("[0-9]+")]
    private static partial Regex NumberRegex();
}
