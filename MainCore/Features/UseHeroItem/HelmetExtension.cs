using System.Text.RegularExpressions;

namespace MainCore.Features.UseHeroItem;

public static partial class HelmetExtension
{
    public static readonly HeroItemEnums[] Experience = [HeroItemEnums.HelmetExperience1, HeroItemEnums.HelmetExperience2, HeroItemEnums.HelmetExperience3];
    public static readonly HeroItemEnums[] Stable = [HeroItemEnums.HelmetCavalry1, HeroItemEnums.HelmetCavalry2, HeroItemEnums.HelmetCavalry3];
    public static readonly HeroItemEnums[] Barracks = [HeroItemEnums.HelmetInfantry1, HeroItemEnums.HelmetInfantry2, HeroItemEnums.HelmetInfantry3];

    /// <summary>The helmets that shorten training in a building, empty when there is none.</summary>
    public static HeroItemEnums[] GetHelmets(this BuildingEnums building) => building switch
    {
        BuildingEnums.Barracks or BuildingEnums.GreatBarracks => Barracks,
        BuildingEnums.Stable or BuildingEnums.GreatStable => Stable,
        _ => [],
    };

    /// <summary>The village where the hero is now, null while it is away: nothing can be worn then.</summary>
    public static async Task<VillageId?> GetHeroVillage(this IPage page)
    {
        var link = page.Locator("div.heroStatus a:has(i.heroHome)");
        if (await link.CountAsync() == 0) return null;

        var match = VillageNumber().Match(await link.First.GetAttributeAsync("href") ?? "");
        return match.Success ? new VillageId(int.Parse(match.Groups[1].Value)) : null;
    }

    public static ILocator GetLoadedInventory(this IPage page) => page.Locator("#heroV2 .inventoryPageWrapper:not(.loading) .heroItems");

    /// <summary>A click puts it on at once: the game does not ask.</summary>
    public static ILocator GetHelmetInBag(this IPage page, HeroItemEnums helmet)
        => page.Locator($"#heroV2 .heroItems .heroItem[data-slot='helmet']:not(.empty):has(.item.item{(int)helmet})");

    public static async Task<(List<HeroItemEnums> Owned, HeroItemEnums Worn)> GetHelmets(this IPage page)
    {
        const string script = """
            items => items.map(item => Number(item.querySelector('.item')?.className.match(/\bitem(\d+)/)?.[1] ?? 0))
            """;
        var worn = await page.Locator("#heroV2 .equipmentSlots .heroItem[data-slot='helmet']:not(.empty)").EvaluateAllAsync<int[]>(script);
        var bag = await page.Locator("#heroV2 .heroItems .heroItem[data-slot='helmet']:not(.empty)").EvaluateAllAsync<int[]>(script);
        return ([.. worn.Concat(bag).Select(x => (HeroItemEnums)x)], (HeroItemEnums)worn.FirstOrDefault());
    }

    [GeneratedRegex(@"[?&;]newdid=(\d+)")]
    private static partial Regex VillageNumber();
}
