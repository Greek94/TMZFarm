using System.Collections.Concurrent;

namespace MainCore.Services;

/// <summary>
/// Remembers the last known number of incoming attacks per village, so each attack is reported once.
/// Kept in memory only: after a restart, attacks still on their way are reported again.
/// </summary>
[RegisterSingleton<AttackTracker>]
public sealed class AttackTracker
{
    private readonly ConcurrentDictionary<(AccountId, VillageId), int> _known = [];

    /// <returns>How many attacks are new since the last update.</returns>
    public int Update(AccountId accountId, VillageId villageId, int incomingAttacks)
    {
        var key = (accountId, villageId);
        var before = _known.GetValueOrDefault(key);

        if (incomingAttacks <= 0)
        {
            _known.TryRemove(key, out _);
            return 0;
        }

        _known[key] = incomingAttacks;
        return Math.Max(0, incomingAttacks - before);
    }

    public void Forget(AccountId accountId, VillageId villageId)
    {
        _known.TryRemove((accountId, villageId), out _);
    }
}
