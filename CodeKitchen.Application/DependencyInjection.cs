using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Events;
using CodeKitchen.Contracts.Api;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenApplication(this IServiceCollection services)
    {
        services.AddSingleton<IKitchenEventPublisher, KitchenEventPublisher>();
        services.AddSingleton<Contracts.Api.IKitchenEvents>(sp => (KitchenEventPublisher)sp.GetRequiredService<IKitchenEventPublisher>());
        services.AddSingleton<IGitMutationGate, SemaphoreGitMutationGate>();

        services.AddSingleton<UseCases.Kitchens.OpenKitchenHandler>();
        services.AddSingleton<UseCases.Git.BaseRefResolver>();
        services.AddSingleton<UseCases.Benches.BenchSafetyChecker>();
        services.AddSingleton<UseCases.Benches.BenchHealthProbe>();
        services.AddSingleton<UseCases.Git.ListRefsQuery>();
        services.AddSingleton<UseCases.Kitchens.SaveKitchenSetupHandler>();
        services.AddSingleton<UseCases.Kitchens.ReconcileKitchenHandler>();
        services.AddSingleton<UseCases.Orders.CreateOrderHandler>();
        services.AddSingleton<UseCases.Orders.StartOrderHandler>();
        services.AddSingleton<UseCases.Orders.FinishOrderHandler>();
        services.AddSingleton<UseCases.Orders.StartTerminalHandler>();
        services.AddSingleton<UseCases.Orders.SavePastedTerminalImageHandler>();
        services.AddSingleton<UseCases.Orders.OrderBoardQuery>();
        services.AddSingleton<UseCases.Orders.OrderDetailsQuery>();
        services.AddSingleton<UseCases.Orders.LogbookQuery>();
        services.AddSingleton<UseCases.Chat.ChatSessionQueries>();
        services.AddSingleton<UseCases.Benches.BenchListQuery>();
        services.AddSingleton<UseCases.Benches.RecheckBenchHandler>();
        services.AddSingleton<UseCases.Benches.RemoveBenchHandler>();
        services.AddSingleton<UseCases.Benches.ReleaseBenchOwnershipHandler>();
        services.AddSingleton<UseCases.Benches.RemoveUnusedBenchesHandler>();
        services.AddSingleton<Operations.OperationJournal>();
        services.AddSingleton<Abstractions.Operations.IOperationJournal, Operations.OperationJournal>();

        services.AddSingleton<IKitchenSession, KitchenSession>();
        return services;
    }
}
