namespace MainCore.Shared.Enums;

public enum CelebrationEnums
{
    None,
    Small,
    Great,

    /// <summary>Small only when a great one cannot be held right now.</summary>
    GreatOrSmall,
}
