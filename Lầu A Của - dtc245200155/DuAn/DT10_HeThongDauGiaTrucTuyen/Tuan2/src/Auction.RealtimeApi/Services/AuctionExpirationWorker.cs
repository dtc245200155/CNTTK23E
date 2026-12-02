using Auction.RealtimeApi.Hubs;
using Auction.RealtimeApi.Models;
using Microsoft.AspNetCore.SignalR;

namespace Auction.RealtimeApi.Services;

/// <summary>
/// Tác vụ nền định kỳ kiểm tra các phiên đấu giá đã hết hạn để tự động chốt người thắng
/// và phát sự kiện AuctionEnded qua IHubContext tới đúng nhóm đang theo dõi phiên đó.
/// </summary>
public sealed class AuctionExpirationWorker : BackgroundService
{
    private readonly AuctionStore _store;
    private readonly IHubContext<AuctionHub> _hubContext;

    public AuctionExpirationWorker(AuctionStore store, IHubContext<AuctionHub> hubContext)
    {
        _store = store;
        _hubContext = hubContext;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

                // ① Luu truoc: cap nhat trang thai Ended duoi lock
                var closedAuctions = _store.CloseExpiredAuctions();
                foreach (var auction in closedAuctions)
                {
                    var groupName = AuctionGroups.ForAuction(auction.Id);
                    var msg = new AuctionEndedMessage(
                        auction.Id,
                        auction.Title,
                        auction.CurrentPrice,
                        auction.Winner,
                        auction.UpdatedAt);

                    Console.WriteLine($"[Worker][Push] {groupName} -> AuctionEnded (Winner: {auction.Winner ?? "Khong co"})");

                    // ② Day sau: chi gui toi nhom dang theo doi phien nay
                    await _hubContext.Clients.Group(groupName)
                        .SendAsync("AuctionEnded", msg, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Worker] Loi kiem tra phien het han: {ex.Message}");
            }
        }
    }
}
