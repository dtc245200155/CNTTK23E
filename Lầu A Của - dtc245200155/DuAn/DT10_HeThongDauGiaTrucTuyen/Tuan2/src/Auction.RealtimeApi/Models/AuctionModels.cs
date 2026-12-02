namespace Auction.RealtimeApi.Models;

public enum AuctionStatus
{
    Pending = 0,
    Active = 1,
    Ended = 2
}

public record ApiError(string Code, string Message, string? Details = null);

public static class ApiErrorCodes
{
    public const string AuctionNotFound = "AUCTION_NOT_FOUND";
    public const string InvalidAuctionData = "INVALID_AUCTION_DATA";
    public const string BidRejected = "BID_REJECTED";
    public const string AuctionEnded = "AUCTION_ENDED";
    public const string AuctionNotStarted = "AUCTION_NOT_STARTED";
    public const string BidNotFound = "BID_NOT_FOUND";
}

public record ServiceInfoDto(
    string Service,
    string Version,
    string Status,
    string Description,
    DateTimeOffset Timestamp
);

public record CreateAuctionRequest(
    string Title,
    string Description,
    string? ImageUrl,
    decimal StartingPrice,
    decimal StepPrice,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime
);

public record PlaceBidRequest(
    string Bidder,
    decimal Amount
);

public record AuctionResponse(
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
    AuctionStatus Status,
    string StatusName,
    string? Winner,
    int TotalBids,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

public record BidResponse(
    Guid Id,
    Guid AuctionId,
    string Bidder,
    decimal Amount,
    DateTimeOffset BidTime,
    bool IsAccepted,
    string? Reason
);

/// <summary>
/// Thông điệp tối thiểu gửi qua SignalR khi có lượt trả giá hợp lệ (Bài 3 - Câu hỏi 3).
/// </summary>
public record BidAcceptedMessage(
    Guid AuctionId,
    Guid BidId,
    string Bidder,
    decimal NewPrice,
    int TotalBids,
    DateTimeOffset UpdatedAt
);

/// <summary>
/// Thông điệp tối thiểu gửi qua SignalR khi phiên đấu giá kết thúc.
/// </summary>
public record AuctionEndedMessage(
    Guid AuctionId,
    string Title,
    decimal FinalPrice,
    string? Winner,
    DateTimeOffset UpdatedAt
);

/// <summary>
/// Thông điệp gửi qua SignalR khi có phiên đấu giá mới được tạo.
/// </summary>
public record AuctionCreatedMessage(
    Guid AuctionId,
    string Title,
    decimal StartingPrice,
    DateTimeOffset EndTime,
    DateTimeOffset UpdatedAt
);

public class AuctionEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public decimal StartingPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal StepPrice { get; set; }
    public string? CurrentWinner { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public AuctionStatus Status { get; set; }
    public string? Winner { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<BidEntity> Bids { get; set; } = new();

    public AuctionResponse ToDto() => new(
        Id,
        Title,
        Description,
        ImageUrl,
        StartingPrice,
        CurrentPrice,
        StepPrice,
        CurrentWinner,
        StartTime,
        EndTime,
        Status,
        Status.ToString(),
        Winner,
        Bids.Count(b => b.IsAccepted),
        CreatedAt,
        UpdatedAt
    );
}

public class BidEntity
{
    public Guid Id { get; set; }
    public Guid AuctionId { get; set; }
    public string Bidder { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTimeOffset BidTime { get; set; }
    public bool IsAccepted { get; set; }
    public string? Reason { get; set; }

    public BidResponse ToDto() => new(
        Id,
        AuctionId,
        Bidder,
        Amount,
        BidTime,
        IsAccepted,
        Reason
    );
}
