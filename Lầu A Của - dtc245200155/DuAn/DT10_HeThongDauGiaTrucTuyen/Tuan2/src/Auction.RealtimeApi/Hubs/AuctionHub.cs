using Microsoft.AspNetCore.SignalR;

namespace Auction.RealtimeApi.Hubs;

public static class AuctionGroups
{
    public static string ForAuction(Guid auctionId) => ForAuction(auctionId.ToString());
    public static string ForAuction(string auctionId) => $"auction:{auctionId.Trim().ToLowerInvariant()}";
}

/// <summary>
/// SignalR Hub mỏng chỉ quản lý kết nối và nhóm theo dõi từng phiên đấu giá (auction:{id}).
/// Mọi nghiệp vụ tạo phiên, kiểm tra giá, kết thúc phiên nằm ở REST API và tác vụ nền.
/// </summary>
public sealed class AuctionHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var shortId = Context.ConnectionId[..Math.Min(8, Context.ConnectionId.Length)];
        Console.WriteLine($"[Hub] + {shortId} ket noi");
        await Clients.All.SendAsync("SystemMessage", $"Client {shortId} da ket noi den AuctionHub.");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var shortId = Context.ConnectionId[..Math.Min(8, Context.ConnectionId.Length)];
        Console.WriteLine($"[Hub] - {shortId} ngat ket noi");
        await Clients.All.SendAsync("SystemMessage", $"Client {shortId} da ngat ket noi.");
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Đưa kết nối hiện tại vào nhóm auction:{auctionId} để nhận cập nhật riêng của phiên đó.
    /// </summary>
    public async Task WatchAuction(string auctionId)
    {
        if (string.IsNullOrWhiteSpace(auctionId)) return;

        var groupName = AuctionGroups.ForAuction(auctionId);
        var shortId = Context.ConnectionId[..Math.Min(8, Context.ConnectionId.Length)];

        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        Console.WriteLine($"[Hub] {shortId} theo doi {groupName}");

        // Chi gui xac nhan cho nguoi goi (Clients.Caller)
        await Clients.Caller.SendAsync("WatchedAuction", $"Da tham gia nhom {groupName}");
        // Thong bao cho thanh vien trong nhom (Clients.Group)
        await Clients.Group(groupName).SendAsync("GroupMessage", $"{shortId} da tham gia theo doi {groupName}");
    }

    /// <summary>
    /// Rời khỏi nhóm theo dõi phiên đấu giá.
    /// </summary>
    public async Task StopWatchingAuction(string auctionId)
    {
        if (string.IsNullOrWhiteSpace(auctionId)) return;

        var groupName = AuctionGroups.ForAuction(auctionId);
        var shortId = Context.ConnectionId[..Math.Min(8, Context.ConnectionId.Length)];

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        Console.WriteLine($"[Hub] {shortId} ngung theo doi {groupName}");

        await Clients.Caller.SendAsync("StoppedWatchingAuction", $"Da roi nhom {groupName}");
    }
}
