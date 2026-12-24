using MainCore.Features.Login;
using MainCore.Features.AddFarm;

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

using Splat;

namespace MainCore.Services;

[RegisterSingleton<RxQueue>]
public class RxQueue
{
    private readonly Signal<INotification> _notifications = new();
    private readonly ConnectableSignal<INotification> _connectableObservable;

    private readonly IDbContextFactory<AppDbContext> _contextFactory;

    public RxQueue(IDbContextFactory<AppDbContext> contextFactory)
    {
        _contextFactory = contextFactory;

        _connectableObservable = _notifications.ObserveOn(RxSchedulers.TaskpoolScheduler).Publish();
        _connectableObservable.Connect();
    }

    public void Enqueue(INotification notification)
    {
        _notifications.OnNext(notification);
    }

    public void Setup()
    {
        RegisterHandler<AccountInit>(AccountInitHandler);
        RegisterHandler<VillageTaskAdded>(VillageTaskAddedHandler);
    }

    private void AccountInitHandler(AccountInit notification)
    {
        var accountId = notification.AccountId;
        using var context = _contextFactory.CreateDbContext();
        var taskManager = Locator.Current.GetService<TaskManager>()!;

        taskManager.Add(new LoginTask.Task(accountId), first: true);

        // Goes on with what was left when the app was closed
        if (context.IsAddFarmEnable(accountId))
        {
            taskManager.Add(new AddFarmTask.Task(accountId));
        }
    }

    private void VillageTaskAddedHandler(VillageTaskAdded notification)
    {
        using var context = _contextFactory.CreateDbContext();
        notification.Task.SetVillageName(context);
    }

    public void RegisterHandler<T>(Action<T> handleAction) where T : INotification
    {
        _connectableObservable.OfType<T>().Subscribe(handleAction);
    }

    public void RegisterCommand<T>(ReactiveCommand<T, RxVoid> command) where T : INotification
    {
        GetObservable<T>().InvokeCommand(command);
    }

    public IObservable<T> GetObservable<T>() where T : INotification
    {
        return _connectableObservable.OfType<T>();
    }
}