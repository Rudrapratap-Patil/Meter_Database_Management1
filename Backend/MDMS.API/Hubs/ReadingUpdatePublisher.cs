using MDMS.Application.BillingContracts;
using Microsoft.AspNetCore.SignalR;

namespace MDMS.API.Hubs;

public sealed class ReadingUpdatePublisher(IHubContext<MeterUpdatesHub> hub) : IReadingUpdatePublisher
{
    public async Task PublishAsync(int meterId, string meterNumber, int customerId, int zoneId, DateTime timestampUtc,
        decimal registerKwh, decimal consumptionKwh, CancellationToken ct)
    {
        var update = new
        {
            meterId, meterNumber, zoneId, timestampUtc, registerKwh, consumptionKwh
        };
        await hub.Clients.Group($"zone:{zoneId}").SendAsync("readingUpdated", update, ct);
        await hub.Clients.Group($"customer:{customerId}").SendAsync("readingUpdated", update, ct);
    }
}
