using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap`>
            <PageHeading Title="Orders" Description="Order status, chat status, headers, and order cards across the sample matrix." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OrderStatusLabel — every status" />
                foreach (var card in `StatusCards`; `card.Number`) {
                    <OrderStatusLabel Status=`card.Status` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OrderChatStatusLabel — every activity" />
                foreach (var status in `ChatStatuses`; `status.Activity`) {
                    <OrderChatStatusLabel Status=`status` />
                }
                <OrderChatStatusLabel Status=`UnavailableStatus` />
                foreach (var status in `ChatStatuses`) {
                    <ActiveOrderCard Card=`FirstActiveCard` ChatStatus=`status`
                                     OpenRequested+=`OnOpenAsync`
                                     WorkspaceRequested+=`OnWorkspaceAsync`
                                     ServeRequested+=`OnServeAsync`
                                     AbandonRequested+=`OnAbandonAsync` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatSessionRow — representative session states" />
                foreach (var session in `SessionRows`; `session.Id`) {
                    <ChatSessionRow Session=`session` OpenRequested+=`OnSessionRowOpenAsync` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OrderCardHeader" />
                foreach (var card in `StatusCards`; `card.Number`) {
                    <OrderCardHeader Card=`card` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="PlannedOrderCard — startable and blocked" />
                <WrapPanel>
                    <PlannedOrderCard Card=`PlannedStartable` CanStart=true
                                      OpenRequested+=`OnOpenAsync`
                                      StartRequested+=`OnStartAsync`
                                      StartWithBaseRequested+=`OnStartWithBaseAsync`
                                      AbandonRequested+=`OnAbandonPlannedAsync` />
                    <PlannedOrderCard Card=`PlannedBlocked` CanStart=false
                                      OpenRequested+=`OnOpenAsync`
                                      StartRequested+=`OnStartAsync`
                                      StartWithBaseRequested+=`OnStartWithBaseAsync`
                                      AbandonRequested+=`OnAbandonPlannedAsync` />
                </WrapPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ActiveOrderCard — healthy, dirty, no bench, diagnostic" />
                <WrapPanel>
                    foreach (var card in `ActiveCards`; `card.Number`) {
                        <ActiveOrderCard Card=`card` ChatStatus=`CardChatStatus`
                                         OpenRequested+=`OnOpenAsync`
                                         WorkspaceRequested+=`OnWorkspaceAsync`
                                         ServeRequested+=`OnServeAsync`
                                         AbandonRequested+=`OnAbandonAsync` />
                    }
                </WrapPanel>
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class OrdersSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;

    private readonly IReadOnlyList<OrderCard> StatusCards = GallerySampleData.OrderCardsByStatus();
    private readonly IReadOnlyList<OrderChatStatus> ChatStatuses = GallerySampleData.ChatStatuses();
    private readonly IReadOnlyList<OrderCard> ActiveCards = GallerySampleData.ActiveCards();
    private readonly OrderCard PlannedStartable = GallerySampleData.PlannedCards()[0];
    private readonly OrderCard PlannedBlocked = GallerySampleData.PlannedCards()[1];
    private readonly OrderChatStatus UnavailableStatus = GallerySampleData.UnavailableChatStatus();
    private readonly OrderChatStatus CardChatStatus = new(OrderChatActivity.SessionsIdle, false, null);
    private readonly OrderCard FirstActiveCard = GallerySampleData.ActiveCards()[0];
    private readonly IReadOnlyList<ChatSessionSummary> SessionRows =
    [
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Idle, "row-idle"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Working, "row-working"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.NeedsPermission, "row-permission"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.NeedsQuestion, "row-question"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Failed, "row-failed"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Unavailable, "row-unavailable"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Closed, "row-closed"),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Idle, "row-unrestorable", historyReplay: false, resume: true),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Idle, "row-neither", historyReplay: false, resume: false)
    ];

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private Task OnSessionRowOpenAsync(string sessionId)
    {
        log.Add($"Orders.ChatSessionRowOpened '{sessionId}'");
        return Task.CompletedTask;
    }

    private Task OnOpenAsync(long number)
    {
        log.Add($"Orders.OpenRequested #{number:D3}");
        return Task.CompletedTask;
    }

    private Task OnStartAsync(long number)
    {
        log.Add($"Orders.StartRequested #{number:D3}");
        return Task.CompletedTask;
    }

    private Task OnStartWithBaseAsync(long number)
    {
        log.Add($"Orders.StartWithBaseRequested #{number:D3}");
        return Task.CompletedTask;
    }

    private Task OnAbandonPlannedAsync(long number)
    {
        log.Add($"Orders.AbandonPlannedRequested #{number:D3}");
        return Task.CompletedTask;
    }

    private Task OnWorkspaceAsync(BenchRef bench, WorkspaceTarget target)
    {
        log.Add($"Orders.WorkspaceRequested bench {bench.Number:D2} {target}");
        return Task.CompletedTask;
    }

    private Task OnServeAsync(OrderCard card)
    {
        log.Add($"Orders.ServeRequested #{card.Number:D3}");
        return Task.CompletedTask;
    }

    private Task OnAbandonAsync(OrderCard card)
    {
        log.Add($"Orders.AbandonRequested #{card.Number:D3}");
        return Task.CompletedTask;
    }
}
