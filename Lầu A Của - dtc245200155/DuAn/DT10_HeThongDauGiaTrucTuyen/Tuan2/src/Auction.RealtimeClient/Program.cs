using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;

var apiBaseUrl = args.Length > 0 && !args[0].StartsWith("--")
    ? args[0].TrimEnd('/')
    : "http://localhost:5000";
var bidderName = args.Length > 1 && !args[1].StartsWith("--")
    ? args[1]
    : "Bidder_An";

var isInteractive = args.Contains("--interactive", StringComparer.OrdinalIgnoreCase);
var isWatchOnly = args.Contains("--watch", StringComparer.OrdinalIgnoreCase);
var wrongHub = args.Contains("--wrong-hub", StringComparer.OrdinalIgnoreCase);
var wrongEvent = args.Contains("--wrong-event", StringComparer.OrdinalIgnoreCase);
var lateWatch = args.Contains("--late-watch", StringComparer.OrdinalIgnoreCase);
var endDemo = args.Contains("--end-demo", StringComparer.OrdinalIgnoreCase);

var hubPath = wrongHub ? "/hub/auction" : "/hubs/auction";
var bidEventName = wrongEvent ? "BidAccept" : "BidAccepted";

// Kenh 1: REST HttpClient
using var http = new HttpClient { BaseAddress = new Uri(apiBaseUrl) };

// Kenh 2: SignalR HubConnection voi WithAutomaticReconnect
await using var connection = new HubConnectionBuilder()
    .WithUrl($"{apiBaseUrl}{hubPath}")
    .WithAutomaticReconnect()
    .Build();

Guid? watchedAuctionId = null;
var bidReceivedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var endedReceivedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var trackedNotifications = new ConcurrentDictionary<Guid, TaskCompletionSource>();

// ② Dang ky ham lang nghe su kien TRUOC khi StartAsync()
connection.On<string>("WatchedAuction", msg =>
    Console.WriteLine($"[SignalR][Caller] {msg}"));

connection.On<string>("GroupMessage", msg =>
    Console.WriteLine($"[SignalR][Group] {msg}"));

connection.On<string>("SystemMessage", msg =>
    Console.WriteLine($"[SignalR][System] {msg}"));

connection.On<AuctionCreatedMessage>("AuctionCreated", m =>
    Console.WriteLine($"[SignalR][All] Phien moi: {m.Title} (Gia khoi diem: {m.StartingPrice:N0} VND)"));

connection.On<BidAcceptedMessage>(bidEventName, m =>
{
    var time = DateTime.Now.ToString("HH:mm:ss");
    Console.WriteLine($"[SignalR][BidAccepted] Phien {m.AuctionId.ToString()[..8]}... -> {m.Bidder} tra {m.NewPrice:N0} VND (Tong luot: {m.TotalBids}) luc {time}");
    bidReceivedTcs.TrySetResult();
    if (trackedNotifications.TryGetValue(m.AuctionId, out var tcs))
    {
        tcs.TrySetResult();
    }
});

connection.On<AuctionEndedMessage>("AuctionEnded", m =>
{
    var time = DateTime.Now.ToString("HH:mm:ss");
    Console.WriteLine($"[SignalR][AuctionEnded] Phien {m.AuctionId.ToString()[..8]}... ket thuc luc {time} | Winner: {m.Winner ?? "Khong co"} | Gia chot: {m.FinalPrice:N0} VND");
    endedReceivedTcs.TrySetResult();
});

// Vong doi ket noi & xu ly khi dut mang (Cau hoi 3: Push de nhanh, REST de chac)
connection.Reconnecting += ex =>
{
    Console.WriteLine($"[Lifecycle] Mat ket noi ({ex?.Message ?? "server restart"}). Dang ket noi lai...");
    return Task.CompletedTask;
};

connection.Reconnected += async newConnectionId =>
{
    var shortId = newConnectionId?[..Math.Min(8, newConnectionId.Length)] ?? "unknown";
    Console.WriteLine($"[Lifecycle] Da ket noi lai thanh cong! ConnectionId moi: {shortId}");

    if (watchedAuctionId.HasValue)
    {
        // ConnectionId moi khong con trong nhom cu -> phai WatchAuction lai va goi REST dong bo
        await connection.InvokeAsync("WatchAuction", watchedAuctionId.Value.ToString());
        var sync = await http.GetFromJsonAsync<AuctionResponse>($"/auctions/{watchedAuctionId.Value}");
        Console.WriteLine($"[REST][Dong bo sau reconnect] Gia hien tai: {sync?.CurrentPrice:N0} VND | Trang thai: {sync?.StatusName}");
    }
};

connection.Closed += ex =>
{
    Console.WriteLine($"[Lifecycle] Ket noi SignalR da dong. {(ex is not null ? $"Ly do: {ex.Message}" : string.Empty)}");
    return Task.CompletedTask;
};

// ③ Mo ket noi SignalR
try
{
    await connection.StartAsync();
    var shortConn = connection.ConnectionId?[..Math.Min(8, connection.ConnectionId.Length)] ?? "";
    Console.WriteLine($"Da ket noi SignalR ({apiBaseUrl}{hubPath}). ConnectionId: {shortConn}");
}
catch (Exception ex)
{
    Console.WriteLine($"[LOI KET NOI SIGNALR] {ex.GetType().Name}: {ex.Message}");
    return;
}

if (isInteractive)
{
    await RunInteractiveMenuAsync();
    return;
}

// ① REST: Lay danh sach phien dau gia dang mo
var auctions = await http.GetFromJsonAsync<List<AuctionResponse>>("/auctions?status=Active");
var target = auctions?.FirstOrDefault();
if (target is null)
{
    Console.WriteLine("Khong co phien dau gia nao dang mo.");
    return;
}

watchedAuctionId = target.Id;
Console.WriteLine($"Chon phien dau gia: {target.Id} | {target.Title}");
Console.WriteLine($"Trang thai REST ban dau: {target.StatusName} | Gia hien tai: {target.CurrentPrice:N0} VND | Buoc gia: {target.StepPrice:N0} VND");

if (isWatchOnly)
{
    await connection.InvokeAsync("WatchAuction", target.Id.ToString());
    Console.WriteLine($"[{bidderName}] Dang theo doi realtime phien {target.Id}... Nhan Enter de thoat.");
    Console.ReadLine();
    await connection.InvokeAsync("StopWatchingAuction", target.Id.ToString());
    return;
}

if (!lateWatch)
{
    // ③ Dang ky vao nhom auction:{id} TRUOC khi dat gia de khong lo thong bao
    await connection.InvokeAsync("WatchAuction", target.Id.ToString());
}

// ② REST: Dat gia moi hop le (POST /auctions/{id}/bids)
var bidAmount = target.TotalBids > 0
    ? target.CurrentPrice + target.StepPrice
    : target.StartingPrice;

Console.WriteLine($"[{bidderName}] Dang gui POST /auctions/{target.Id}/bids voi gia {bidAmount:N0} VND...");
var bidResponse = await http.PostAsJsonAsync(
    $"/auctions/{target.Id}/bids",
    new PlaceBidRequest(bidderName, bidAmount));

if (bidResponse.StatusCode != HttpStatusCode.Created)
{
    var err = await bidResponse.Content.ReadFromJsonAsync<ApiError>();
    Console.WriteLine($"Loi dat gia ({(int)bidResponse.StatusCode}): [{err?.Code}] {err?.Message}");
    return;
}

var createdBid = await bidResponse.Content.ReadFromJsonAsync<BidResponse>();
var location = bidResponse.Headers.Location?.ToString();
Console.WriteLine($"Da tao luot tra gia: {createdBid!.Id} (201 Created, Location: {location})");

if (lateWatch)
{
    Console.WriteLine("[Thi nghiem Watch muon] Cho 2 giay sau khi POST moi goi WatchAuction...");
    await Task.Delay(TimeSpan.FromSeconds(2));
    await connection.InvokeAsync("WatchAuction", target.Id.ToString());
}

// ④ Cho thong bao SignalR BidAccepted (toi da 5 giay)
Console.WriteLine("Dang cho thong bao BidAccepted tu SignalR...");
var completed = await Task.WhenAny(bidReceivedTcs.Task, Task.Delay(TimeSpan.FromSeconds(5)));
if (completed != bidReceivedTcs.Task)
{
    Console.WriteLine("Qua thoi gian cho thong bao BidAccepted tu SignalR (hoac vao nhom muon / sai ten su kien).");
}

if (endDemo)
{
    Console.WriteLine($"Dang ket thuc phien {target.Id} qua POST /auctions/{target.Id}/end...");
    var endResp = await http.PostAsync($"/auctions/{target.Id}/end", null);
    Console.WriteLine($"POST /end status: {(int)endResp.StatusCode} {endResp.StatusCode}");
    await Task.WhenAny(endedReceivedTcs.Task, Task.Delay(TimeSpan.FromSeconds(5)));
}

// ⑤ Quy tac vang: Goi lai REST GET de xac nhan trang thai chinh thuc tu nguon su that
var latest = await http.GetFromJsonAsync<AuctionResponse>($"/auctions/{target.Id}");
Console.WriteLine($"Trang thai doc lai bang REST: {latest?.StatusName} | Gia hien tai: {latest?.CurrentPrice:N0} VND | Dan dau: {latest?.CurrentWinner} | UpdatedAt: {latest?.UpdatedAt:HH:mm:ss}");

async Task RunInteractiveMenuAsync()
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine($"=== CONSOLE CLIENT ({bidderName}) ===");
        Console.WriteLine("1. Xem danh sach phien dau gia (GET /auctions)");
        Console.WriteLine("2. Tham gia theo doi phien (WatchAuction -> auction:{id})");
        Console.WriteLine("3. Dat gia moi (POST /auctions/{id}/bids)");
        Console.WriteLine("4. Xem lich su dat gia (GET /auctions/{id}/bids)");
        Console.WriteLine("5. Ket thuc phien dau gia (POST /auctions/{id}/end)");
        Console.WriteLine("6. Ngung theo doi phien (StopWatchingAuction)");
        Console.WriteLine("0. Thoat");
        Console.Write("Chon: ");
        var choice = Console.ReadLine()?.Trim();

        try
        {
            switch (choice)
            {
                case "1":
                    var list = await http.GetFromJsonAsync<List<AuctionResponse>>("/auctions");
                    if (list is not null)
                    {
                        foreach (var a in list)
                        {
                            Console.WriteLine($"- {a.Id} | [{a.StatusName}] {a.Title} | Gia: {a.CurrentPrice:N0} | Buoc: {a.StepPrice:N0} | Dan dau: {a.CurrentWinner ?? "-"}");
                        }
                    }
                    break;
                case "2":
                    Console.Write("Nhap Auction ID: ");
                    if (Guid.TryParse(Console.ReadLine()?.Trim(), out var watchId))
                    {
                        watchedAuctionId = watchId;
                        await connection.InvokeAsync("WatchAuction", watchId.ToString());
                    }
                    break;
                case "3":
                    var bidTarget = watchedAuctionId;
                    if (!bidTarget.HasValue)
                    {
                        Console.Write("Nhap Auction ID: ");
                        if (Guid.TryParse(Console.ReadLine()?.Trim(), out var parsed)) bidTarget = parsed;
                    }
                    if (!bidTarget.HasValue) break;
                    Console.Write("Nhap so tien dat gia: ");
                    if (decimal.TryParse(Console.ReadLine()?.Trim(), out var amt))
                    {
                        var resp = await http.PostAsJsonAsync($"/auctions/{bidTarget}/bids", new PlaceBidRequest(bidderName, amt));
                        Console.WriteLine($"HTTP {(int)resp.StatusCode} {resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}");
                    }
                    break;
                case "4":
                    if (watchedAuctionId.HasValue)
                    {
                        var bids = await http.GetFromJsonAsync<List<BidResponse>>($"/auctions/{watchedAuctionId}/bids");
                        if (bids is not null)
                        {
                            foreach (var b in bids)
                            {
                                Console.WriteLine($"- {b.BidTime:HH:mm:ss} | {b.Bidder} | {b.Amount:N0} VND");
                            }
                        }
                    }
                    break;
                case "5":
                    if (watchedAuctionId.HasValue)
                    {
                        var resp = await http.PostAsync($"/auctions/{watchedAuctionId}/end", null);
                        Console.WriteLine($"HTTP {(int)resp.StatusCode}: {await resp.Content.ReadAsStringAsync()}");
                    }
                    break;
                case "6":
                    if (watchedAuctionId.HasValue)
                    {
                        await connection.InvokeAsync("StopWatchingAuction", watchedAuctionId.Value.ToString());
                        watchedAuctionId = null;
                    }
                    break;
                case "0":
                    return;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Loi] {ex.Message}");
        }
    }
}

record PlaceBidRequest(string Bidder, decimal Amount);

record AuctionResponse(
    Guid Id,
    string Title,
    string Description,
    string ImageUrl,
    decimal StartingPrice,
    decimal CurrentPrice,
    decimal StepPrice,
    string? CurrentWinner,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    int Status,
    string StatusName,
    string? Winner,
    int TotalBids,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

record BidResponse(
    Guid Id,
    Guid AuctionId,
    string Bidder,
    decimal Amount,
    DateTimeOffset BidTime,
    bool IsAccepted,
    string? Reason
);

record BidAcceptedMessage(
    Guid AuctionId,
    Guid BidId,
    string Bidder,
    decimal NewPrice,
    int TotalBids,
    DateTimeOffset UpdatedAt
);

record AuctionEndedMessage(
    Guid AuctionId,
    string Title,
    decimal FinalPrice,
    string? Winner,
    DateTimeOffset UpdatedAt
);

record AuctionCreatedMessage(
    Guid AuctionId,
    string Title,
    decimal StartingPrice,
    DateTimeOffset EndTime,
    DateTimeOffset UpdatedAt
);

record ApiError(string Code, string Message, string? Details = null);
