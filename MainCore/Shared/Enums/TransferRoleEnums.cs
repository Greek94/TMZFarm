namespace MainCore.Shared.Enums;

public enum TransferRoleEnums
{
    None,

    /// <summary>Sends what it holds above its keep percent to the emptiest receiver.</summary>
    Supplier,

    /// <summary>Is filled up to its fill percent.</summary>
    Receiver,

    /// <summary>Shares with the other balance villages until they are about equally full.</summary>
    Balance,
}
