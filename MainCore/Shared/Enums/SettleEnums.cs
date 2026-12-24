namespace MainCore.Shared.Enums;

public enum SettleModeEnums
{
    None,

    /// <summary>Everything but the last press.</summary>
    Preview,
    Send,
}

/// <summary>Wood-clay-iron-crop fields of a valley. The numbers are those of the game's map.</summary>
public enum ValleyEnums
{
    /// <summary>Only the given coordinates.</summary>
    None,
    V3339,
    V3456,
    V4446,
    V4536,
    V5346,
    V11115,
    V4437,
    V3447,
    V4347,
    V3546,
    V4356,
    V5436,
    Any,
}
