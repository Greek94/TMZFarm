namespace MainCore.Features.Research;

public static class ResearchSchedule
{
    /// <summary>Shortly after the first running one is over.</summary>
    public static DateTime After(IReadOnlyCollection<TimeSpan> running)
        => running.Count == 0 ? Retry() : DateTime.Now.Add(running.Min()).AddSeconds(Random.Shared.Next(60, 240));

    public static DateTime Retry() => DateTime.Now.AddMinutes(Random.Shared.Next(30, 61));
}
