using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Contracts.Api;

public interface IKitchenSession : IAsyncDisposable
{
    IKitchenSetupApi Setup { get; }

    IOrderBoardApi Board { get; }

    IOrderApi Orders { get; }

    IBenchApi Benches { get; }

    ILogbookApi Logbook { get; }

    IGitRefsApi Refs { get; }

    IWorkspaceApi Workspace { get; }

    IOperationApi Operations { get; }

    IChatApi Chat { get; }

    IOrderTerminalApi Terminals { get; }

    IKitchenEvents Events { get; }

    IKitchenActivationApi Activation { get; }

}
