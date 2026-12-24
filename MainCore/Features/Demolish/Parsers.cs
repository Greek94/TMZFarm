using System.Text.RegularExpressions;

namespace MainCore.Features.Demolish;

public static partial class Parsers
{
    /// <summary>Hidden below Main Building level 10 and while a demolition is running.</summary>
    public static ILocator GetDemolishForm(this IPage page) => page.Locator("form.demolish_building");

    public static ILocator GetDemolishSelect(this IPage page) => page.GetDemolishForm().Locator("select#demolish");

    /// <summary>Takes one level down. The gold button beside it removes the whole building and is never used.</summary>
    public static ILocator GetDemolishButton(this IPage page) => page.GetDemolishForm().Locator("button#btn_demolish.green:not(.gold)");

    /// <summary>The level the form shows for a slot ("20 Warehouse 16"), null when the slot is not offered.</summary>
    public static async Task<int?> GetDemolishLevel(this IPage page, int location)
    {
        var option = page.GetDemolishSelect().Locator($"option[value='{location}']");
        if (await option.CountAsync() != 1) return null;

        var match = LastNumber().Match(await option.TextContentAsync() ?? "");
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    [GeneratedRegex(@"\s\D*(\d+)\D*$")]
    private static partial Regex LastNumber();
}
