using Auction.RealtimeApi.Models;

namespace Auction.RealtimeApi.Services;

/// <summary>
/// Kho dữ liệu dùng chung cho các endpoint REST và tác vụ nền, được bảo vệ bằng khóa lock.
/// Đảm bảo nguyên tắc: cập nhật dữ liệu trước khi phát thông báo SignalR.
/// </summary>
public sealed class AuctionStore
{
    private readonly object _gate = new();
    private readonly List<AuctionEntity> _auctions = new();

    public AuctionStore()
    {
        SeedData();
    }

    private void SeedData()
    {
        var now = DateTimeOffset.UtcNow;

        var auction1Id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var auction1 = new AuctionEntity
        {
            Id = auction1Id,
            Title = "MacBook Pro 16 inch M3 Max (2024)",
            Description = "Chip M3 Max 16-core, RAM 64GB, SSD 2TB, Fullbox chính hãng bảo hành 12 tháng.",
            ImageUrl = "https://images.unsplash.com/photo-1517336714731-489689fd1ca8?w=800",
            StartingPrice = 65_000_000,
            CurrentPrice = 70_000_000,
            StepPrice = 1_000_000,
            CurrentWinner = "TranMinhTuan",
            StartTime = now.AddHours(-2),
            EndTime = now.AddHours(4),
            Status = AuctionStatus.Active,
            CreatedAt = now.AddHours(-2),
            UpdatedAt = now.AddMinutes(-15),
            Bids =
            [
                new BidEntity
                {
                    Id = Guid.Parse("a1111111-1111-1111-1111-111111111101"),
                    AuctionId = auction1Id,
                    Bidder = "NguyenVanAn",
                    Amount = 66_000_000,
                    BidTime = now.AddMinutes(-45),
                    IsAccepted = true,
                    Reason = "Hop le"
                },
                new BidEntity
                {
                    Id = Guid.Parse("a1111111-1111-1111-1111-111111111102"),
                    AuctionId = auction1Id,
                    Bidder = "TranMinhTuan",
                    Amount = 70_000_000,
                    BidTime = now.AddMinutes(-15),
                    IsAccepted = true,
                    Reason = "Hop le"
                }
            ]
        };

        var auction2Id = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var auction2 = new AuctionEntity
        {
            Id = auction2Id,
            Title = "iPhone 16 Pro Max 512GB Titan Sa Mạc",
            Description = "Phiên bản VN/A mới nguyên seal, kích hoạt bảo hành điện tử chính hãng.",
            ImageUrl = "https://images.unsplash.com/photo-1592750475338-74b7b21085ab?w=800",
            StartingPrice = 28_000_000,
            CurrentPrice = 29_500_000,
            StepPrice = 500_000,
            CurrentWinner = "LeThuHa",
            StartTime = now.AddHours(-1),
            EndTime = now.AddHours(2),
            Status = AuctionStatus.Active,
            CreatedAt = now.AddHours(-1),
            UpdatedAt = now.AddMinutes(-10),
            Bids =
            [
                new BidEntity
                {
                    Id = Guid.Parse("b2222222-2222-2222-2222-222222222201"),
                    AuctionId = auction2Id,
                    Bidder = "LeThuHa",
                    Amount = 29_500_000,
                    BidTime = now.AddMinutes(-10),
                    IsAccepted = true,
                    Reason = "Hop le"
                }
            ]
        };

        var auction3Id = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var auction3 = new AuctionEntity
        {
            Id = auction3Id,
            Title = "Sony Alpha A7 IV + Lens 24-70mm GM II",
            Description = "Combo máy ảnh Mirrorless Full-Frame 33MP kèm ống kính G-Master thế hệ 2.",
            ImageUrl = "https://images.unsplash.com/photo-1516035069371-29a1b244cc32?w=800",
            StartingPrice = 75_000_000,
            CurrentPrice = 75_000_000,
            StepPrice = 2_000_000,
            CurrentWinner = null,
            StartTime = now.AddMinutes(-30),
            EndTime = now.AddHours(6),
            Status = AuctionStatus.Active,
            CreatedAt = now.AddMinutes(-30),
            UpdatedAt = now.AddMinutes(-30)
        };

        var auction4Id = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var auction4 = new AuctionEntity
        {
            Id = auction4Id,
            Title = "Apple Watch Ultra 2 Titanium GPS + Cellular",
            Description = "Phiên đấu giá đã kết thúc (dùng để kiểm thử đặt giá cho phiên đã đóng).",
            ImageUrl = "https://images.unsplash.com/photo-1434493789847-2f02dc6ca35d?w=800",
            StartingPrice = 15_000_000,
            CurrentPrice = 18_500_000,
            StepPrice = 500_000,
            CurrentWinner = "PhamQuocBao",
            Winner = "PhamQuocBao",
            StartTime = now.AddDays(-2),
            EndTime = now.AddHours(-1),
            Status = AuctionStatus.Ended,
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddHours(-1),
            Bids =
            [
                new BidEntity
                {
                    Id = Guid.Parse("d4444444-4444-4444-4444-444444444401"),
                    AuctionId = auction4Id,
                    Bidder = "PhamQuocBao",
                    Amount = 18_500_000,
                    BidTime = now.AddHours(-2),
                    IsAccepted = true,
                    Reason = "Hop le"
                }
            ]
        };

        _auctions.AddRange([auction1, auction2, auction3, auction4]);
    }

    public List<AuctionResponse> GetAll(AuctionStatus? statusFilter)
    {
        lock (_gate)
        {
            IEnumerable<AuctionEntity> query = _auctions;
            if (statusFilter.HasValue)
            {
                query = query.Where(a => a.Status == statusFilter.Value);
            }
            return query.OrderByDescending(a => a.CreatedAt).Select(a => a.ToDto()).ToList();
        }
    }

    public AuctionResponse? GetById(Guid id)
    {
        lock (_gate)
        {
            return _auctions.FirstOrDefault(a => a.Id == id)?.ToDto();
        }
    }

    public List<BidResponse>? GetBids(Guid auctionId)
    {
        lock (_gate)
        {
            var auction = _auctions.FirstOrDefault(a => a.Id == auctionId);
            if (auction is null) return null;
            return auction.Bids.OrderByDescending(b => b.BidTime).Select(b => b.ToDto()).ToList();
        }
    }

    public BidResponse? GetBidById(Guid auctionId, Guid bidId)
    {
        lock (_gate)
        {
            var auction = _auctions.FirstOrDefault(a => a.Id == auctionId);
            return auction?.Bids.FirstOrDefault(b => b.Id == bidId)?.ToDto();
        }
    }

    public (AuctionResponse? Created, ApiError? Error) CreateAuction(CreateAuctionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return (null, new ApiError(ApiErrorCodes.InvalidAuctionData, "Ten san pham dau gia khong duoc de trong."));
        }
        if (request.StartingPrice <= 0)
        {
            return (null, new ApiError(ApiErrorCodes.InvalidAuctionData, "Gia khoi diem phai lon hon 0."));
        }
        if (request.StepPrice <= 0)
        {
            return (null, new ApiError(ApiErrorCodes.InvalidAuctionData, "Buoc gia phai lon hon 0."));
        }
        if (request.EndTime <= request.StartTime)
        {
            return (null, new ApiError(ApiErrorCodes.InvalidAuctionData, "Thoi gian ket thuc phai sau thoi gian bat dau."));
        }

        var now = DateTimeOffset.UtcNow;
        var initialStatus = request.StartTime > now ? AuctionStatus.Pending : AuctionStatus.Active;
        if (request.EndTime <= now)
        {
            initialStatus = AuctionStatus.Ended;
        }

        var entity = new AuctionEntity
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            ImageUrl = string.IsNullOrWhiteSpace(request.ImageUrl)
                ? "https://images.unsplash.com/photo-1523275335684-37898b6baf30?w=800"
                : request.ImageUrl.Trim(),
            StartingPrice = request.StartingPrice,
            CurrentPrice = request.StartingPrice,
            StepPrice = request.StepPrice,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = initialStatus,
            CreatedAt = now,
            UpdatedAt = now
        };

        lock (_gate)
        {
            _auctions.Add(entity);
            return (entity.ToDto(), null);
        }
    }

    public (BidResponse? Bid, AuctionResponse? UpdatedAuction, ApiError? Error, int StatusCode) PlaceBid(Guid auctionId, PlaceBidRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Bidder))
        {
            return (null, null, new ApiError(ApiErrorCodes.BidRejected, "Ten nguoi tra gia (Bidder) khong duoc de trong."), 400);
        }
        if (request.Amount <= 0)
        {
            return (null, null, new ApiError(ApiErrorCodes.BidRejected, "Muc gia tra phai lon hon 0."), 400);
        }

        lock (_gate)
        {
            var auction = _auctions.FirstOrDefault(a => a.Id == auctionId);
            if (auction is null)
            {
                return (null, null, new ApiError(ApiErrorCodes.AuctionNotFound, $"Khong tim thay phien dau gia {auctionId}."), 404);
            }

            var now = DateTimeOffset.UtcNow;
            if (auction.Status == AuctionStatus.Ended || auction.EndTime <= now)
            {
                if (auction.Status != AuctionStatus.Ended)
                {
                    auction.Status = AuctionStatus.Ended;
                    auction.Winner = auction.CurrentWinner;
                    auction.UpdatedAt = now;
                }
                return (null, null, new ApiError(ApiErrorCodes.AuctionEnded, "Phien dau gia da ket thuc, khong the dat gia."), 400);
            }

            if (auction.Status == AuctionStatus.Pending && auction.StartTime > now)
            {
                return (null, null, new ApiError(ApiErrorCodes.AuctionNotStarted, "Phien dau gia chua bat dau."), 400);
            }

            var hasBids = auction.Bids.Any(b => b.IsAccepted);
            var minAllowed = hasBids ? auction.CurrentPrice + auction.StepPrice : auction.StartingPrice;
            if (request.Amount < minAllowed)
            {
                return (null, null, new ApiError(
                    ApiErrorCodes.BidRejected,
                    $"Muc gia {request.Amount:N0} khong hop le. Gia toi thieu la {minAllowed:N0}.",
                    $"CurrentPrice={auction.CurrentPrice}, StepPrice={auction.StepPrice}"), 400);
            }

            var bid = new BidEntity
            {
                Id = Guid.NewGuid(),
                AuctionId = auction.Id,
                Bidder = request.Bidder.Trim(),
                Amount = request.Amount,
                BidTime = now,
                IsAccepted = true,
                Reason = "Hop le"
            };

            // Cap nhat du lieu truoc khi phat thong bao SignalR
            auction.Bids.Add(bid);
            auction.CurrentPrice = bid.Amount;
            auction.CurrentWinner = bid.Bidder;
            auction.Status = AuctionStatus.Active;
            auction.UpdatedAt = now;

            return (bid.ToDto(), auction.ToDto(), null, 201);
        }
    }

    public (AuctionResponse? EndedAuction, ApiError? Error, int StatusCode) EndAuction(Guid auctionId)
    {
        lock (_gate)
        {
            var auction = _auctions.FirstOrDefault(a => a.Id == auctionId);
            if (auction is null)
            {
                return (null, new ApiError(ApiErrorCodes.AuctionNotFound, $"Khong tim thay phien dau gia {auctionId}."), 404);
            }
            if (auction.Status == AuctionStatus.Ended)
            {
                return (null, new ApiError(ApiErrorCodes.AuctionEnded, "Phien dau gia nay da ket thuc truoc do."), 400);
            }

            var now = DateTimeOffset.UtcNow;
            auction.Status = AuctionStatus.Ended;
            auction.Winner = auction.CurrentWinner;
            auction.EndTime = now;
            auction.UpdatedAt = now;

            return (auction.ToDto(), null, 200);
        }
    }

    public List<AuctionResponse> CloseExpiredAuctions()
    {
        var closed = new List<AuctionResponse>();
        var now = DateTimeOffset.UtcNow;

        lock (_gate)
        {
            foreach (var auction in _auctions.Where(a => a.Status == AuctionStatus.Active && a.EndTime <= now))
            {
                auction.Status = AuctionStatus.Ended;
                auction.Winner = auction.CurrentWinner;
                auction.UpdatedAt = now;
                closed.Add(auction.ToDto());
            }
        }

        return closed;
    }
}
