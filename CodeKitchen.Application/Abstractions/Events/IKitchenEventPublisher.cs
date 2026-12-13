using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Application.Abstractions.Events;

public interface IKitchenEventPublisher
{
    void Publish(KitchenEvent evt);

    void Complete();
}
