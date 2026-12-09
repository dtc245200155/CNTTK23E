# DỰ ÁN TUẦN 2 – GIAO TIẾP THỜI GIAN THỰC VỚI SIGNALR
### Đề tài 10: Hệ thống đấu giá trực tuyến (`DT10_HeThongDauGiaTrucTuyen`)

---

## 1. Thông tin bài tập

* **Học phần:** Phát triển ứng dụng phân tán (K23.K1.D2.2627.CNTT K23E)
* **Giảng viên hướng dẫn:** TS. Dương Thu Mây
* **Sinh viên thực hiện:** Lầu A Của
* **Mã sinh viên (MSSV):** `dtc245200155`
* **Email:** `DTC245200155@ictu.edu.vn`
* **Đề tài đăng ký:** `10 – Hệ thống đấu giá trực tuyến`
* **Thư mục nộp bài:** `Lầu A Của - dtc245200155/DuAn/DT10_HeThongDauGiaTrucTuyen/Tuan2/`

---

## 2. Mục tiêu Tuần 2

Áp dụng kiến thức **Bài 3 – Giao tiếp thời gian thực với SignalR** vào bài toán **Đề tài 10 (Hệ thống đấu giá trực tuyến)**:

1. Kết hợp chuẩn xác hai kênh giao tiếp: **REST API** (tạo phiên, đặt giá, đọc nguồn sự thật) và **SignalR** (đẩy thông báo thay đổi tức thì).
2. Xây dựng `AuctionHub` mỏng ánh xạ tại `/hubs/auction`, quản lý nhóm theo từng phiên đấu giá (`auction:{id}`) bằng `WatchAuction(auctionId)` và `StopWatchingAuction(auctionId)`.
3. Sử dụng `IHubContext<AuctionHub>` để phát thông điệp từ bên ngoài Hub (trong các endpoint REST và tác vụ nền `AuctionExpirationWorker`), tuân thủ nguyên tắc **cập nhật dữ liệu dưới `lock` trước, đẩy thông báo sau**.
4. Xây dựng máy khách `Auction.RealtimeClient` dùng `HttpClient` + `HubConnectionBuilder` với `WithAutomaticReconnect()`, đăng ký `On<T>` trước `StartAsync()`, dùng `TaskCompletionSource` chờ sự kiện, và đồng bộ lại trạng thái bằng REST sau khi kết nối lại.
5. Kiểm thử đầy đủ các kịch bản HTTP (`requests.http`) và 5 thí nghiệm phân tán.

---

## 3. Cấu trúc thư mục

```text
Tuan2/
├── .gitignore
├── AuctionSystem.Tuan2.slnx
├── Directory.Build.props
├── nuget.config
├── requests.http
├── README.md
└── src/
    ├── Auction.RealtimeApi/                 # Máy chủ REST Minimal API + SignalR Hub (Port 5000)
    │   ├── Auction.RealtimeApi.csproj
    │   ├── Program.cs
    │   ├── appsettings.json
    │   ├── appsettings.Development.json
    │   ├── Properties/
    │   │   └── launchSettings.json
    │   ├── Hubs/
    │   │   └── AuctionHub.cs                # Hub mỏng + AuctionGroups (auction:{id})
    │   ├── Models/
    │   │   └── AuctionModels.cs             # DTOs, ApiError, BidAcceptedMessage, AuctionEndedMessage
    │   ├── Services/
    │   │   ├── AuctionStore.cs              # Kho dữ liệu dùng chung bảo vệ bằng lock
    │   │   └── AuctionExpirationWorker.cs   # Tác vụ nền đóng phiên hết hạn + đẩy AuctionEnded
    │   └── wwwroot/
    │       └── index.html                   # Giao diện Web Client đấu giá realtime
    └── Auction.RealtimeClient/              # Máy khách Console kết hợp HttpClient + HubConnection
        ├── Auction.RealtimeClient.csproj
        └── Program.cs
```

---

## 4. Công nghệ sử dụng

* **Ngôn ngữ & Nền tảng:** C#, .NET 10 SDK
* **Máy chủ:** ASP.NET Core Minimal API + `Microsoft.AspNetCore.SignalR`
* **Máy khách:** `HttpClient` (`System.Net.Http.Json`) + `Microsoft.AspNetCore.SignalR.Client` (`10.0.15`)
* **Giao thức truyền tải SignalR:** `WebSockets` (ưu tiên 1) → `ServerSentEvents` (ưu tiên 2) → `LongPolling` (ưu tiên 3)
* **Công cụ kiểm thử:** .NET CLI, PowerShell, `curl.exe`, `requests.http`

---

## 5. Thiết kế kênh thời gian thực (Khung 4 câu hỏi Bài 3)

| Câu hỏi thiết kế | Thiết kế cho Đề tài 10 (Đấu giá trực tuyến) | Thành phần cài đặt |
| :--- | :--- | :--- |
| **1. Sự kiện nào?** | Khi có lượt trả giá hợp lệ mới (`BidAccepted`), khi phiên kết thúc (`AuctionEnded`), hoặc khi có phiên mới tạo (`AuctionCreated`). | `Program.cs` (`POST /auctions/{id}/bids`, `POST /auctions/{id}/end`), `AuctionExpirationWorker.cs` |
| **2. Gửi cho ai?** | Chỉ gửi tới các client đang theo dõi đúng phiên đấu giá đó qua nhóm `auction:{id}` (riêng tạo phiên mới dùng `Clients.All`). | `Clients.Group(AuctionGroups.ForAuction(id))` trong `IHubContext<AuctionHub>` |
| **3. Gửi kèm gì?** | Dữ liệu tối thiểu để client cập nhật giao diện: `(AuctionId, BidId, Bidder, NewPrice, TotalBids, UpdatedAt)` hoặc `(AuctionId, Title, FinalPrice, Winner, UpdatedAt)`. | `BidAcceptedMessage`, `AuctionEndedMessage`, `AuctionCreatedMessage` |
| **4. Mất kết nối thì sao?** | Tin đẩy lúc đứt mạng bị mất; client dùng `WithAutomaticReconnect()`, khi nối lại sẽ gọi lại `WatchAuction` và gọi REST `GET /auctions/{id}` lấy trạng thái mới nhất. | `connection.Reconnected` + `http.GetFromJsonAsync<AuctionResponse>(...)` |

---

## 6. Các lệnh tạo project (tham khảo tái lập)

```powershell
mkdir Tuan2; cd Tuan2
dotnet new sln -n AuctionSystem.Tuan2
dotnet new web -n Auction.RealtimeApi -o src/Auction.RealtimeApi
dotnet new console -n Auction.RealtimeClient -o src/Auction.RealtimeClient
dotnet sln add src/Auction.RealtimeApi/Auction.RealtimeApi.csproj
dotnet sln add src/Auction.RealtimeClient/Auction.RealtimeClient.csproj
dotnet add src/Auction.RealtimeClient package Microsoft.AspNetCore.SignalR.Client --version 10.0.15
dotnet new gitignore
```

---

## 7. Các lệnh build và chạy từng Terminal

### Build toàn bộ solution
```powershell
cd "Lầu A Của - dtc245200155/DuAn/DT10_HeThongDauGiaTrucTuyen/Tuan2"
dotnet build AuctionSystem.Tuan2.slnx
```

### Chạy hệ thống qua 3 Terminal

**Terminal 1 – Máy chủ (`Auction.RealtimeApi` trên cổng `5000`):**
```powershell
cd "Lầu A Của - dtc245200155/DuAn/DT10_HeThongDauGiaTrucTuyen/Tuan2"
dotnet run --project src/Auction.RealtimeApi --urls http://localhost:5000
```
*(Có thể mở trình duyệt truy cập giao diện Web Client tại: `http://localhost:5000/index.html`)*

**Terminal 2 – Máy khách Bình (ngồi theo dõi phiên đấu giá ở chế độ `--watch`):**
```powershell
cd "Lầu A Của - dtc245200155/DuAn/DT10_HeThongDauGiaTrucTuyen/Tuan2"
dotnet run --project src/Auction.RealtimeClient -- http://localhost:5000 Bidder_Binh --watch
```

**Terminal 3 – Máy khách An (tạo lượt trả giá qua REST, nhận thông báo realtime và chốt phiên):**
```powershell
cd "Lầu A Của - dtc245200155/DuAn/DT10_HeThongDauGiaTrucTuyen/Tuan2"
dotnet run --project src/Auction.RealtimeClient -- http://localhost:5000 Bidder_An --end-demo
```

**Hoặc chạy chế độ menu tương tác (tự chọn phiên, nhập giá, chốt phiên bằng tay):**
```powershell
dotnet run --project src/Auction.RealtimeClient -- http://localhost:5000 Bidder_An --interactive
```

---

## 8. Kết quả chạy thực tế

### 8.1. Kết quả build
```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 8.2. Kết quả chạy End-to-End (Terminal 3 – `Bidder_An`)
```text
Da ket noi SignalR (http://localhost:5000/hubs/auction). ConnectionId: HDKjkHD-
[SignalR][System] Client HDKjkHD- da ket noi den AuctionHub.
Chon phien dau gia: 33333333-3333-3333-3333-333333333333 | Sony Alpha A7 IV + Lens 24-70mm GM II
Trang thai REST ban dau: Active | Gia hien tai: 77,000,000 VND | Buoc gia: 2,000,000 VND
[SignalR][Caller] Da tham gia nhom auction:33333333-3333-3333-3333-333333333333
[SignalR][Group] HDKjkHD- da tham gia theo doi auction:33333333-3333-3333-3333-333333333333
[Bidder_An] Dang gui POST /auctions/33333333-3333-3333-3333-333333333333/bids voi gia 79,000,000 VND...
Da tao luot tra gia: 0cd969ae-6a1b-4ca5-aa99-26d71311304f (201 Created, Location: /auctions/33333333-3333-3333-3333-333333333333/bids/0cd969ae-6a1b-4ca5-aa99-26d71311304f)
Dang cho thong bao BidAccepted tu SignalR...
[SignalR][BidAccepted] Phien 33333333... -> Bidder_An tra 79,000,000 VND (Tong luot: 3) luc 08:27:46
Dang ket thuc phien 33333333-3333-3333-3333-333333333333 qua POST /auctions/33333333-3333-3333-3333-333333333333/end...
POST /end status: 200 OK
[SignalR][AuctionEnded] Phien 33333333... ket thuc luc 08:27:46 | Winner: Bidder_An | Gia chot: 79,000,000 VND
Trang thai doc lai bang REST: Ended | Gia hien tai: 79,000,000 VND | Dan dau: Bidder_An | UpdatedAt: 01:27:46
[Lifecycle] Ket noi SignalR da dong.
```

### 8.3. Kết quả Terminal 2 (`Bidder_Binh --watch`) nhận thông báo realtime từ `Bidder_An`
```text
Da ket noi SignalR (http://localhost:5000/hubs/auction). ConnectionId: 3K1eDahZ
[SignalR][System] Client 3K1eDahZ da ket noi den AuctionHub.
Chon phien dau gia: 33333333-3333-3333-3333-333333333333 | Sony Alpha A7 IV + Lens 24-70mm GM II
Trang thai REST ban dau: Active | Gia hien tai: 77,000,000 VND | Buoc gia: 2,000,000 VND
[SignalR][Caller] Da tham gia nhom auction:33333333-3333-3333-3333-333333333333
[SignalR][Group] 3K1eDahZ da tham gia theo doi auction:33333333-3333-3333-3333-333333333333
[Bidder_Binh] Dang theo doi realtime phien 33333333-3333-3333-3333-333333333333... Nhan Enter de thoat.
[SignalR][System] Client HDKjkHD- da ket noi den AuctionHub.
[SignalR][Group] HDKjkHD- da tham gia theo doi auction:33333333-3333-3333-3333-333333333333
[SignalR][BidAccepted] Phien 33333333... -> Bidder_An tra 79,000,000 VND (Tong luot: 3) luc 08:27:46
[SignalR][AuctionEnded] Phien 33333333... ket thuc luc 08:27:46 | Winner: Bidder_An | Gia chot: 79,000,000 VND
[SignalR][System] Client HDKjkHD- da ngat ket noi.
```

### 8.4. Kết quả kiểm thử vòng đời `WithAutomaticReconnect()` (Tắt & bật lại Server)
```text
Da ket noi SignalR (http://localhost:5000/hubs/auction). ConnectionId: 187jh617
...
[Bidder_Reconnect] Dang theo doi realtime phien 33333333-3333-3333-3333-333333333333... Nhan Enter de thoat.
[Lifecycle] Mat ket noi (The remote party closed the WebSocket connection without completing the close handshake.). Dang ket noi lai...
[Lifecycle] Da ket noi lai thanh cong! ConnectionId moi: KhQTri5b
[SignalR][System] Client KhQTri5b da ket noi den AuctionHub.
[SignalR][Caller] Da tham gia nhom auction:33333333-3333-3333-3333-333333333333
[SignalR][Group] KhQTri5b da tham gia theo doi auction:33333333-3333-3333-3333-333333333333
[REST][Dong bo sau reconnect] Gia hien tai: 75,000,000 VND | Trang thai: Active
```

---

## 9. Kiểm thử `requests.http` (16/16 ca ĐẠT)

| # | Request | Mã mong đợi | Kết quả thực tế |
| :---: | :--- | :---: | :---: |
| 1 | `GET /` | 200 | **PASS (200)** |
| 2 | `GET /health` | 200 | **PASS (200)** |
| 3 | `GET /auctions` | 200 | **PASS (200)** |
| 4 | `GET /auctions?status=Active` | 200 | **PASS (200)** |
| 5 | `POST /auctions` (hợp lệ) | 201 | **PASS (201 + Location)** |
| 6 | `POST /auctions` (dữ liệu sai) | 400 | **PASS (400)** |
| 7 | `POST /auctions/{id}/bids` (hợp lệ) | 201 | **PASS (201 + Location)** |
| 8 | `GET /auctions/{id}` | 200 | **PASS (200)** |
| 9 | `GET /auctions/{id}/bids` | 200 | **PASS (200)** |
| 10 | `POST /auctions/{id}/bids` (giá thấp hơn tối thiểu) | 400 | **PASS (400)** |
| 11 | `POST /auctions/{endedId}/bids` (phiên đã kết thúc) | 400 | **PASS (400)** |
| 12 | `POST /auctions/{missingId}/bids` (không tồn tại) | 404 | **PASS (404)** |
| 13 | `GET /auctions/{missingId}` (không tồn tại) | 404 | **PASS (404)** |
| 14 | `POST /auctions/{id}/end` | 200 | **PASS (200)** |
| 15 | `POST /hubs/auction/negotiate?negotiateVersion=1` | 200 | **PASS (200 + connectionId)** |
| 16 | `POST /hub/auction/negotiate?negotiateVersion=1` (sai đường dẫn) | 404 | **PASS (404)** |

---

## 10. Bảng 5 thí nghiệm phân tán

| # | Thí nghiệm | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích |
| :---: | :--- | :--- | :--- | :--- |
| **1** | **Hai máy khách (`Bidder_An` & `Bidder_Binh`) cùng theo dõi 1 phiên** | Cả hai cùng nhận `BidAccepted` và `AuctionEnded` của phiên đó; tin chỉ gửi trong nhóm `auction:{id}`. | `Bidder_Binh` nhận đủ `[SignalR][BidAccepted] ... 79,000,000 VND` và `[SignalR][AuctionEnded]` ngay khi `Bidder_An` đặt giá và chốt phiên. | Nhóm `auction:{id}` do máy chủ quản lý phân phối đúng thông báo tới mọi client đang theo dõi cùng phiên, tránh lộ dữ liệu sang phiên khác. |
| **2** | **Chạy máy khách khi máy chủ chưa bật** | `StartAsync()` báo lỗi kết nối từ chối, không tự thử lại được. | `[LOI KET NOI SIGNALR] HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:5000)` | `WithAutomaticReconnect()` chỉ khôi phục khi kết nối **đã mở thành công trước đó**; lần bắt tay đầu tiên thất bại sẽ ném exception ngay. |
| **3** | **Sai đường dẫn Hub (`--wrong-hub`: `/hub/auction` thay vì `/hubs/auction`)** | Bước bắt tay negotiate thất bại với HTTP 404. | `[LOI KET NOI SIGNALR] HttpRequestException: Response status code does not indicate success: 404 (Not Found).` | Trước khi mở WebSocket, SignalR gửi `POST .../negotiate`; URL của `WithUrl` bắt buộc khớp từng ký tự với `MapHub`. |
| **4** | **Sai tên sự kiện (`--wrong-event`: `BidAccept` thay vì `BidAccepted`)** | Chương trình không báo lỗi nhưng client không nhận được thông báo giá mới và hết timeout. | Client tạo bid `201 Created` thành công, sau 5 giây in `Qua thoi gian cho thong bao BidAccepted tu SignalR...`, nhưng `GET` REST sau đó vẫn thấy giá đã cập nhật. | Hợp đồng SignalR chiều xuống dựa trên tên chuỗi (`SendAsync` ↔ `On`). Sai tên sự kiện sẽ bị SignalR im lặng bỏ qua; REST là nguồn sự thật chứng minh dữ liệu vẫn đã lưu. |
| **5** | **Vào nhóm muộn (`--late-watch`: chờ 2 giây sau `POST` mới gọi `WatchAuction`)** | Client bỏ lỡ thông báo `BidAccepted` đã phát trước đó, nhưng REST vẫn đọc đúng trạng thái mới. | Client không in `[SignalR][BidAccepted]`, hết 5 giây timeout, rồi `GET /auctions/{id}` vẫn trả về `77,000,000 VND | Dan dau: Bidder_Test`. | SignalR không lưu lại thông điệp cũ để phát bù cho kết nối vào nhóm muộn. Vì vậy cần đăng ký `On` → `StartAsync` → `WatchAuction` trước khi hành động, hoặc đọc lại qua REST. |

---

## 11. Trả lời 3 câu hỏi cốt lõi (Bài 3)

1. **Máy chủ có thể chủ động báo cho máy khách mà không cần máy khách hỏi không?**
   * **Trả lời:** Có. Máy khách mở sẵn một kết nối hai chiều lâu dài tới máy chủ (WebSocket qua thư viện SignalR). Khi có sự kiện đặt giá hợp lệ hoặc kết thúc phiên, máy chủ chủ động đẩy thông điệp xuống nhóm `Clients.Group("auction:{id}").SendAsync(...)`. Khi ở ngoài Hub (như endpoint Minimal API hoặc `AuctionExpirationWorker`), máy chủ dùng `IHubContext<AuctionHub>`.
2. **REST và SignalR chia việc như thế nào?**
   * **Trả lời:**
     * **REST (`Auction.API` endpoints):** Tạo phiên (`POST /auctions`), gửi lượt đặt giá (`POST /auctions/{id}/bids`), kiểm tra tính hợp lệ (`400`/`404`), đọc trạng thái chính thức (`GET /auctions/{id}`) — đóng vai trò **nguồn sự thật (source of truth)**.
     * **SignalR (`/hubs/auction`):** Đăng ký theo dõi nhóm phiên (`WatchAuction`) và đẩy tức thời các thay đổi phát sinh sau đó (`BidAccepted`, `AuctionEnded`) giúp các client cập nhật ngay mà không cần polling lặp lại.
3. **Nếu đứt mạng đúng lúc máy chủ gửi thông báo (ví dụ `BidAccepted` hoặc `AuctionEnded`) thì xử lý thế nào?**
   * **Trả lời:** Gói tin đẩy tại thời điểm đứt mạng sẽ bị mất vì SignalR không lưu hàng đợi gửi lại. Nhờ cấu hình `.WithAutomaticReconnect()`, khi mạng có lại, sự kiện `connection.Reconnected` được kích hoạt với `ConnectionId` mới; máy khách lập tức gọi lại `WatchAuction(id)` để vào lại nhóm và gọi REST `GET /auctions/{id}` để đồng bộ trạng thái chính thức mới nhất (*"Push để nhanh, REST để chắc"*).

---

## 12. Các lỗi gặp phải và cách khắc phục

| Lỗi / Vấn đề gặp phải | Nguyên nhân | Cách khắc phục |
| :--- | :--- | :--- |
| `curl.exe -o $null` báo lỗi `Cannot convert value ... to Int32` trong PowerShell | Trong PowerShell `$null` không truyền xuống argument cho `curl.exe`, khiến body JSON in lẫn vào stdout thay cho `http_code`. | Dùng `-o NUL` trên Windows (`curl.exe -s -o NUL -w "%{http_code}" ...`). |
| `GET /` trả HTML thay vì JSON `ServiceInfoDto` nếu bật `app.UseDefaultFiles()` | `UseDefaultFiles()` tự động ánh xạ `/` về `wwwroot/index.html`. | Dùng `app.UseStaticFiles()` kết hợp `app.MapGet("/", ...)` trả JSON và truy cập Web UI tại `/index.html` (hoặc `/ui`). |
| Sau khi reconnect `ConnectionId` đổi nên không còn nhận tin nhóm `auction:{id}` | Nhóm SignalR gắn với `ConnectionId` cũ đã mất. | Xử lý sự kiện `connection.Reconnected` để tự động gọi lại `WatchAuction` và gọi `GET /auctions/{id}` đồng bộ lại dữ liệu. |
