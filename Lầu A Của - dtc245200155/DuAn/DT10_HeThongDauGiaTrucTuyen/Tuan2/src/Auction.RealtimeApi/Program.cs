using Auction.RealtimeApi.Hubs;
using Auction.RealtimeApi.Models;
using Auction.RealtimeApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Dang ky dich vu SignalR (phai dat truoc builder.Build())
builder.Services.AddSignalR();
builder.Services.AddSingleton<AuctionStore>();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseCors("AllowAll");
app.MapHealthChecks("/health");

// 1. GET / : Thông tin dịch vụ
app.MapGet("/", () => Results.Ok(new ServiceInfoDto(
    "Auction.RealtimeApi",
    "2.0.0",
    "running",
    "De tai 10 - He thong dau gia truc tuyen (Tuan 2 - REST + SignalR)",
    DateTimeOffset.UtcNow)));

// 2. GET /auctions : Danh sách các phiên đấu giá
app.MapGet("/auctions", (string? status, AuctionStore store) =>
{
    AuctionStatus? parsedStatus = null;
    if (!string.IsNullOrWhiteSpace(status))
    {
        if (!Enum.TryParse<AuctionStatus>(status, true, out var s))
        {
            return Results.BadRequest(new ApiError(ApiErrorCodes.InvalidAuctionData,
                $"Trang thai '{status}' khong hop le (chi chap nhan: Pending, Active, Ended)."));
        }
        parsedStatus = s;
    }
    return Results.Ok(store.GetAll(parsedStatus));
});

// 3. GET /auctions/{id} : Chi tiết một phiên đấu giá
app.MapGet("/auctions/{id:guid}", (Guid id, AuctionStore store) =>
{
    var auction = store.GetById(id);
    return auction is null
        ? Results.NotFound(new ApiError(ApiErrorCodes.AuctionNotFound, $"Khong tim thay phien dau gia {id}."))
        : Results.Ok(auction);
});

// 4. POST /auctions : Tạo phiên đấu giá mới
app.MapPost("/auctions", (CreateAuctionRequest request, AuctionStore store) =>
{
    var (created, error) = store.CreateAuction(request);
    if (error is not null || created is null)
    {
        return Results.BadRequest(error);
    }
    return Results.Created($"/auctions/{created.Id}", created);
});

// 5. POST /auctions/{id}/bids : Đặt giá mới
app.MapPost("/auctions/{id:guid}/bids", (Guid id, PlaceBidRequest request, AuctionStore store) =>
{
    var (bid, _, error, statusCode) = store.PlaceBid(id, request);
    if (error is not null || bid is null)
    {
        return statusCode == 404 ? Results.NotFound(error) : Results.BadRequest(error);
    }
    return Results.Created($"/auctions/{id}/bids/{bid.Id}", bid);
});

// 6. GET /auctions/{id}/bids : Lịch sử trả giá của phiên
app.MapGet("/auctions/{id:guid}/bids", (Guid id, AuctionStore store) =>
{
    var bids = store.GetBids(id);
    return bids is null
        ? Results.NotFound(new ApiError(ApiErrorCodes.AuctionNotFound, $"Khong tim thay phien dau gia {id}."))
        : Results.Ok(bids);
});

// 7. GET /auctions/{id}/bids/{bidId} : Chi tiết 1 lượt trả giá
app.MapGet("/auctions/{id:guid}/bids/{bidId:guid}", (Guid id, Guid bidId, AuctionStore store) =>
{
    var auction = store.GetById(id);
    if (auction is null)
    {
        return Results.NotFound(new ApiError(ApiErrorCodes.AuctionNotFound, $"Khong tim thay phien dau gia {id}."));
    }
    var bid = store.GetBidById(id, bidId);
    return bid is null
        ? Results.NotFound(new ApiError(ApiErrorCodes.BidNotFound, $"Khong tim thay luot dat gia {bidId}."))
        : Results.Ok(bid);
});

// 8. POST /auctions/{id}/end : Kết thúc phiên đấu giá và chốt người thắng
app.MapPost("/auctions/{id:guid}/end", (Guid id, AuctionStore store) =>
{
    var (ended, error, statusCode) = store.EndAuction(id);
    if (error is not null || ended is null)
    {
        return statusCode == 404 ? Results.NotFound(error) : Results.BadRequest(error);
    }
    return Results.Ok(ended);
});

// Anh xa SignalR Hub tai /hubs/auction
app.MapHub<AuctionHub>("/hubs/auction");

app.Run();
