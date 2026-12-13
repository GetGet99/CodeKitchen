using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Application.Events;

public sealed class KitchenEventPublisher : IKitchenEventPublisher, IKitchenEvents
{
    private readonly ConcurrentDictionary<Guid, Channel<KitchenEvent>> _subscribers = new();

    public void Publish(KitchenEvent evt)
    {
        foreach (var subscriber in _subscribers.Values)
        {
            subscriber.Writer.TryWrite(evt);
        }
    }

    public void Complete()
    {
        foreach (var subscriber in _subscribers.Values)
        {
            subscriber.Writer.TryComplete();
        }
    }

    public async IAsyncEnumerable<KitchenEvent> ReadAllAsync([EnumeratorCancellation] CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<KitchenEvent>(new BoundedChannelOptions(256)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
        _subscribers[id] = channel;

        try
        {
            await foreach (var evt in channel.Reader.ReadAllAsync(ct))
            {
                yield return evt;
            }
        }
        finally
        {
            _subscribers.TryRemove(id, out _);
        }
    }
}
