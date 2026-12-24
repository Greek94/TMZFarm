namespace MainCore.Shared.Notifications;

public record AttackDetected(string AccountName, string VillageName, int NewAttacks, int IncomingAttacks, bool PlaySound) : INotification;
