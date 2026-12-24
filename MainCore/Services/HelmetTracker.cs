using System.Collections.Concurrent;

namespace MainCore.Services;

/// <summary>Remembers the helmets of each hero for a while, so the inventory is not opened before every training.</summary>
[RegisterSingleton<HelmetTracker>]
public sealed class HelmetTracker
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(3);

    private readonly ConcurrentDictionary<AccountId, (DateTime ReadAt, List<HeroItemEnums> Owned, HeroItemEnums Worn)> _known = [];

    public void Set(AccountId accountId, List<HeroItemEnums> owned, HeroItemEnums worn) => _known[accountId] = (DateTime.Now, owned, worn);

    /// <summary>True when the hero is known to own none of these helmets, or to wear the best of them already.</summary>
    public bool IsNothingToDo(AccountId accountId, IReadOnlyCollection<HeroItemEnums> helmets)
    {
        if (!_known.TryGetValue(accountId, out var known) || DateTime.Now - known.ReadAt > Lifetime) return false;

        var best = Best(known.Owned, helmets);
        return best == HeroItemEnums.None || best == known.Worn;
    }

    /// <summary>The highest tier, None when none is owned.</summary>
    public static HeroItemEnums Best(IEnumerable<HeroItemEnums> owned, IReadOnlyCollection<HeroItemEnums> helmets)
        => owned.Where(helmets.Contains).DefaultIfEmpty(HeroItemEnums.None).Max();
}
