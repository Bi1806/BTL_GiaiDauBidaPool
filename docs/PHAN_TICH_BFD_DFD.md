# PHÂN TÍCH CHỨC NĂNG HỆ THỐNG - POOL TOURNAMENT MANAGEMENT

## 1. Tổng quan dự án
- **Tên hệ thống:** Pool Tournament Management (Hệ thống quản lý giải đấu bida Pool)
- **Nền tảng:** Desktop App (C# WinForms, .NET 10, `net10.0-windows`)
- **CSDL/Backend:** Supabase (PostgreSQL) thông qua `supabase-csharp` + PostgREST
- **Các thư viện chính:** `supabase-csharp`, `Microsoft.IdentityModel.JsonWebTokens`, `System.IdentityModel.Tokens.Jwt`
- **Mục tiêu:** Số hóa nghiệp vụ tổ chức giải đấu bida: quản lý cơ thủ, giải đấu, bàn đấu, bốc thăm/chia bảng, lịch/trận đấu, cập nhật kết quả, xếp hạng và thống kê.

> Ghi chú: README đề cập MySQL, nhưng mã nguồn hiện tại kết nối Supabase (PostgreSQL). File SQL trong `docs/create_database.sql` được viết theo PostgreSQL/Supabase để khớp với dự án thực tế.

---

## 2. Sơ đồ BFD (Business Function Diagram / Sơ đồ phân rã chức năng)

```mermaid
flowchart TB
    R[HỆ THỐNG QUẢN LÝ GIẢI ĐẤU BIDA POOL]

    R --> A[1. Quản lý xác thực & tài khoản]
    R --> B[2. Quản lý cơ thủ]
    R --> C[3. Quản lý giải đấu]
    R --> D[4. Quản lý đăng ký tham gia giải]
    R --> E[5. Quản lý bốc thăm & thể thức thi đấu]
    R --> F[6. Quản lý trận đấu & kết quả]
    R --> G[7. Quản lý bàn bida]
    R --> H[8. Thống kê & báo cáo]

    A --> A1[1.1 Đăng nhập]
    A --> A2[1.2 Kiểm tra tài khoản/mật khẩu]
    A --> A3[1.3 Quên mật khẩu / gửi OTP qua email]
    A --> A4[1.4 Xác thực OTP & đặt lại mật khẩu]
    A --> A5[1.5 Đăng xuất]

    B --> B1[2.1 Xem danh sách cơ thủ]
    B --> B2[2.2 Thêm cơ thủ]
    B --> B3[2.3 Cập nhật thông tin cơ thủ]
    B --> B4[2.4 Xóa cơ thủ]
    B --> B5[2.5 Tìm kiếm cơ thủ]
    B --> B6[2.6 Quản lý trạng thái/hạng cơ thủ]

    C --> C1[3.1 Xem danh sách giải đấu]
    C --> C2[3.2 Tạo giải đấu mới]
    C --> C3[3.3 Cập nhật thông tin giải đấu]
    C --> C4[3.4 Xóa giải đấu]
    C --> C5[3.5 Xem chi tiết giải đấu]
    C --> C6[3.6 Quản lý trạng thái giải đấu\n(draft/ongoing/completed/cancelled)]

    D --> D1[4.1 Thêm cơ thủ vào giải đấu]
    D --> D2[4.2 Xem danh sách cơ thủ tham gia]
    D --> D3[4.3 Quản lý số lượng tham gia tối đa]

    E --> E1[5.1 Bốc thăm chia bảng vòng bảng (snake)]
    E --> E2[5.2 Sinh lịch vòng tròn (round-robin)]
    E --> E3[5.3 Tạo nhánh knockout trực tiếp]
    E --> E4[5.4 Tạo nhánh knockout từ top bảng]
    E --> E5[5.5 Hủy bốc thăm / reset draw]

    F --> F1[6.1 Xem danh sách trận đấu theo giải/vòng]
    F --> F2[6.2 Cập nhật tỉ số trực tiếp (live score)]
    F --> F3[6.3 Chốt kết quả trận đấu (race-to-9)]
    F --> F4[6.4 Tự động xác định người thắng/thua]
    F --> F5[6.5 Tự động đẩy người thắng vào vòng sau (knockout)]
    F --> F6[6.6 Tính bảng xếp hạng vòng bảng\n(điểm, hiệu số, số trận thắng)]
    F --> F7[6.7 Đồng bộ thống kê group_players]

    G --> G1[7.1 Xem danh sách/tổng quan bàn bida]
    G --> G2[7.2 Thêm/Cập nhật/Xóa bàn bida]
    G --> G3[7.3 Tìm kiếm/lọc bàn theo trạng thái]
    G --> G4[7.4 Gán bàn cho trận đấu]
    G --> G5[7.5 Tự động xếp bàn cho trận chờ]
    G --> G6[7.6 Giải phóng bàn khi trận kết thúc]
    G --> G7[7.7 Chuyển trạng thái bảo trì/kích hoạt]

    H --> H1[8.1 Xem thống kê giải đấu/trận đấu/cơ thủ]
    H --> H2[8.2 Xuất báo cáo Excel]
    H --> H3[8.3 Xuất báo cáo PDF]
```

---

## 3. Sơ đồ DFD mức ngữ cảnh (Context Diagram)

```mermaid
flowchart LR
    Admin[Quản trị viên / Nhân viên]
    Email[Hệ thống Email SMTP\nGmail]
    System((HỆ THỐNG\nQUẢN LÝ GIẢI ĐẤU\nBIDA POOL))

    Admin -->|Thông tin đăng nhập| System
    Admin -->|Yêu cầu khôi phục mật khẩu / OTP| System
    Admin -->|Thông tin cơ thủ (thêm/sửa/xóa/tìm kiếm)| System
    Admin -->|Thông tin giải đấu (tạo/sửa/xóa/trạng thái)| System
    Admin -->|Danh sách cơ thủ tham gia giải| System
    Admin -->|Yêu cầu bốc thăm/chia bảng/tạo nhánh đấu| System
    Admin -->|Thông tin bàn bida / yêu cầu gán bàn| System
    Admin -->|Tỉ số trận đấu / xác nhận kết quả| System
    Admin -->|Yêu cầu xem thống kê/xuất báo cáo| System

    System -->|Kết quả đăng nhập / phân quyền / thông báo| Admin
    System -->|Danh sách cơ thủ, giải đấu, bàn đấu| Admin
    System -->|Kết quả bốc thăm, bảng đấu, nhánh đấu| Admin
    System -->|Lịch trận, trạng thái bàn, tỉ số, bảng xếp hạng| Admin
    System -->|Báo cáo/thống kê (màn hình, Excel, PDF)| Admin

    System -->|Email chứa mã OTP| Email
    Email -->|Trạng thái gửi email| System
```

### Mô tả tác nhân và luồng dữ liệu chính

| Tác nhân | Vai trò | Luồng dữ liệu |
|---|---|---|
| Quản trị viên / Nhân viên | Người sử dụng hệ thống desktop | Cung cấp dữ liệu quản lý; nhận kết quả hiển thị/báo cáo |
| Hệ thống Email SMTP (Gmail) | Dịch vụ bên ngoài gửi OTP | Nhận yêu cầu gửi OTP từ hệ thống, trả kết quả gửi |

### Các kho dữ liệu (ngầm trong hệ thống, triển khai trên Supabase/PostgreSQL)
- `users`: tài khoản đăng nhập.
- `players`: hồ sơ cơ thủ.
- `tournaments`: thông tin giải đấu.
- `tournament_participants`: đăng ký tham gia giải.
- `groups`, `group_players`: bảng đấu và thống kê vòng bảng.
- `matches`: trận đấu, tỉ số, trạng thái, vòng đấu.
- `tables`: bàn bida và trạng thái sử dụng.

---

## 4. Mô tả chức năng chính (tóm tắt)

1. **Xác thực:** Đăng nhập bằng tài khoản trong bảng `users`; hỗ trợ quên mật khẩu bằng OTP gửi qua Gmail SMTP (`EmailService`).
2. **Quản lý cơ thủ:** CRUD cơ thủ (`players`), tìm kiếm, theo dõi hạng/trạng thái.
3. **Quản lý giải đấu:** CRUD giải đấu (`tournaments`), theo dõi trạng thái `draft/ongoing/completed/cancelled`.
4. **Đăng ký tham gia:** Gắn cơ thủ vào giải (`tournament_participants`), kiểm tra số lượng.
5. **Bốc thăm & chia bảng:** Chia cơ thủ theo kiểu snake vào các bảng, sinh lịch round-robin; hỗ trợ knockout trực tiếp hoặc lấy top bảng vào nhánh knockout.
6. **Quản lý trận đấu/kết quả:** Cập nhật tỉ số live, luật race-to-9, chốt người thắng, tự động đẩy vào vòng sau, cập nhật bảng xếp hạng.
7. **Quản lý bàn bida:** CRUD bàn, lọc/tìm kiếm, gán bàn thủ công/tự động, giải phóng bàn, bảo trì/kích hoạt.
8. **Thống kê/báo cáo:** Tổng hợp dữ liệu và xuất Excel/PDF.

---

## 5. Quy tắc nghiệp vụ nổi bật (từ mã nguồn)
- Trận đấu Pool **race-to-9**: người thắng phải đạt đúng 9, người còn lại < 9, không hòa.
- Điểm vòng bảng: thắng **3 điểm**, thua 0.
- Xếp hạng vòng bảng: Điểm > Hiệu số ván > Số trận thắng > Tên.
- Một cơ thủ không được thi đấu 2 trận `ongoing` cùng lúc.
- Khi trận bắt đầu: bàn chuyển `in_use` và gắn `current_match_id`.
- Khi trận kết thúc/giải phóng: bàn về `available`, bỏ `current_match_id`.
- Khi tạo nhánh knockout từ vòng bảng: chỉ cho phép khi tất cả trận vòng bảng đã hoàn tất.

---

## 6. Cập nhật Giai đoạn 1 — Chức năng Lịch thi đấu (đã triển khai)
- Menu "Lịch thi đấu" đã kích hoạt (`MainForm.btnSchedule_Click` → `ScheduleForm`).
- `ScheduleForm`: xem lịch theo giải, chọn trận → xếp giờ bắt đầu/thời lượng/bàn, bỏ lịch, tự động xếp lịch cơ bản.
- `TournamentService`: bổ sung `GetScheduleRowsAsync`, `ValidateScheduleAsync`, `ScheduleMatchAsync`, `ClearScheduleAsync`, `AutoScheduleAsync`.
- Kiểm tra chặn: trùng bàn, trùng cơ thủ, trùng khung giờ (overlap); cảnh báo thứ tự vòng đấu; không cho xếp trận đã `completed`/`ongoing`; trận phải đủ 2 cơ thủ.
- Cột mới: `scheduled_end_time`, `estimated_minutes` trong `matches` (xem `docs/03_schedule_phase1.sql` và `docs/create_database.sql`).
- Lưu ý: phải chạy migration `docs/03_schedule_phase1.sql` trên Supabase trước khi chạy ứng dụng để model `MatchModel` khớp schema.

### 7. Giai đoạn 2 — Cấu hình lịch thi đấu theo giải (đã triển khai)
- `ScheduleForm`: thêm nút **"Cấu hình lịch"** mở hộp thoại `ScheduleConfigDialog` cho từng giải:
  - Giờ mở / đóng cửa trong ngày (mặc định `08:00`–`22:00`, bước 30 phút).
  - Thời lượng mặc định 1 trận (15–300 phút, mặc định `45`).
  - Nghỉ giữa 2 trận trên cùng bàn (`break_minutes`, 0–120 phút, mặc định `5`).
  - Nghỉ tối thiểu giữa 2 trận của cùng 1 cơ thủ (`min_rest_minutes`, 0–240 phút, mặc định `15`).
  - Ghi đè ngày bắt đầu xếp lịch (`schedule_start_date`; nếu bỏ tick thì dùng `start_date` của giải).
- `TournamentModel`: bổ sung 6 cột cấu hình lịch; `TournamentService`: `ScheduleConfig`, `ValidateConfig`, `GetScheduleConfigAsync`, `SaveScheduleConfigAsync`, `AutoScheduleCoreAsync`.
- **Tự động xếp lịch** Giai đoạn 2 dùng cấu hình lưu trên giải: chỉ xếp trong khung giờ mở/đóng, không vượt quá `end_date`, tôn trọng thời lượng/nghỉ bàn/nghỉ cơ thủ, vẫn chặn trùng bàn/cơ thủ liên giải và giữ thứ tự vòng đấu.
- **Xếp thủ công**: khi chọn giải, thời lượng tự động lấy theo cấu hình giải; giờ nằm ngoài khung giờ mở/đóng hoặc ngoài ngày bắt đầu–kết thúc của giải bị **chặn** (`WINDOW`), xung đột cứng `TABLE`/`PLAYER` cũng bị chặn; chỉ cảnh báo mềm (`*_WARN`) cho phép người dùng cân nhắc rồi xác nhận.
- Migration: `docs/04_schedule_phase2.sql` (chạy sau `03_schedule_phase1.sql` trong Supabase SQL Editor).

### 8. Giai đoạn 3 — Bộ tab theo thời gian và xuất lịch nâng cao
- `ScheduleForm`: `TabControl` gồm đúng 3 tab **"Tất cả"**, **"Vừa diễn ra"**, **"Sắp diễn ra"**; nút **"Xuất lịch ▾"** với menu CSV / HTML / ICS. Mỗi tab là một bảng (`DataGridView`) với đúng các cột thiết kế, không có cột trống thừa.
- `ScheduleExportService` (`PoolTournament/Services/ScheduleExportService.cs`):
  - **CSV (UTF-8 BOM)** mở đúng tiếng Việt trong Excel.
  - **HTML** có CSS in ấn, nhóm theo ngày, kèm ghi chú cấu hình giải; có thể mở ngay trong trình duyệt.
  - **ICS (iCalendar)** nhập vào Google Calendar / Outlook.
  - Phạm vi xuất: đúng danh sách của tab đang xem (Tất cả / Vừa diễn ra / Sắp diễn ra) theo bộ lọc hiện tại.

### 9. Bổ sung dữ liệu thời gian, tìm kiếm/lọc và phân loại theo thời gian
- **Bổ sung thời gian cho trận đã có đủ 2 cơ thủ + bàn + trạng thái `ongoing`/`completed` nhưng thiếu `scheduled_time`**:
  - `TournamentService.BackfillPlayedMatchTimesAsync()` chạy tự động khi mở màn hình Lịch thi đấu: chỉ tìm slot **hợp lệ** (trong khung giờ & ngày giải, có nghỉ bàn ≥ 7 phút, nghỉ cơ thủ ≥ 45 phút, không trùng bàn/cơ thủ kể cả liên giải); không còn dựng giờ tùy tiện ngoài khung giờ.
  - `TournamentService.NormalizeScheduleWindowAsync()` chạy cùng lúc tải lại trang: tự đưa các trận đang nằm ngoài khung giờ/ngày giải về slot gần nhất hợp lệ.
  - `AssignTableAsync` (bắt đầu trận) và `UpdateMatchResultAsync` (chốt trận) khi suy thời gian thực tế cũng kẹt trong khung giờ/ngày của giải (`LiveInferredSlotAsync`).
  - Script DB tương ứng: `docs/05_backfill_match_times.sql` (không tạo giờ giả; dọn lịch ngoài khung để ứng dụng xếp lại).
- **Thanh tìm kiếm**: từ khóa khớp tên cơ thủ 1, cơ thủ 2 hoặc tên giải đấu (không phân biệt hoa thường).
- **Bộ lọc**: theo vòng (`GROUP`, `KO_16`, `KO_8`, `KO_4`, `KO_2`), số trận, bàn, trạng thái (`Chờ`, `Đang đấu`, `Xong`, **`Chưa xếp lịch`**), và thời gian diễn ra (`Mọi thời gian` / `Theo ngày` / `Theo năm` / `Khoảng thời gian` từ–đến). Áp dụng cho cả 3 tab.
- **3 tab theo thời gian** (tự làm mới mỗi 60 giây, nhấp đúp để chọn trận trên tab Tất cả):
  - **Tất cả**: toàn bộ trận thỏa bộ lọc.
  - **Vừa diễn ra**: trận đã diễn ra trong **5 tiếng trước** (đã xong hoặc đang trong khung giờ thi đấu) + trận **Đang diễn ra** (`ongoing`).
  - **Sắp diễn ra**: trận bắt đầu trong **5 tiếng tiếp theo**.
- **Chưa có xem trước khi chốt cho «Tự động xếp lịch»**: hiện vẫn hỏi xác nhận rồi ghi thẳng vào DB (chưa làm theo yêu cầu tạm hoãn).

### 10. Hỗ trợ xếp lịch thủ công & giao diện Lịch thi đấu
- **Chọn bàn trước**: `ScheduleSlotFinder`/`SuggestSlotForTableAsync` tự đề xuất giờ **gần nhất so với hiện tại** mà vẫn nằm trong ngày bắt đầu–kết thúc và khung giờ của giải, cách trận trước/trận sau trên bàn ~7–10 phút (tối thiểu `max(break_minutes, 7)`), nghỉ cơ thủ ≥ `max(min_rest_minutes, duration)` (mặc định 45 phút), không trùng lịch kể cả liên giải.
- **Nhất quán múi giờ**: `FromDbLocal`/`ToDbUtc` chuẩn hóa `DateTimeKind` trả về từ PostgREST (`DateTimeStyles.AdjustToUniversal`, `Unspecified` nhưng đã là giờ +07) để mọi phép so sánh khung giờ, hiển thị lịch và lưu DB không bị lệch 7 tiếng.
- **Sửa sau khi đề xuất**: nếu người dùng đổi giờ dẫn đến 2 trận liên tiếp / không đủ thời gian nghỉ (kể cả liên giải), `ValidateScheduleAsync` phát sinh `REST_WARN`, `TABLE_REST_WARN` và hỏi xác nhận để cân nhắc sắp xếp lại trước khi lưu.
- **Chọn thời gian trước**: chặn ngay nếu trùng lịch cơ thủ/bàn, ngoài khung giờ mở/đóng hoặc ngoài ngày bắt đầu–kết thúc giải (`WINDOW`, `TABLE`, `PLAYER`, `TABLE_STATUS`); nếu thiếu thời gian nghỉ thì cảnh báo để cân nhắc; sau đó `FindFeasibleTablesAsync` tìm các bàn khả thi và mở `TableChoiceDialog` để người dùng chọn bàn.
- **Nút & giao diện**: «Tải lại» chỉ tải lại dữ liệu khi nhấn (không reload định kỳ), mặc định nền xanh navi, rơ chuột xanh dương, khi nhấn thêm viền sáng; «Nhập tỉ số» nền xanh lá đậm chữ trắng (popup đồng nhất tông Midnight Navy & font Segoe UI với form lịch); «Xuất lịch» nền xanh dương chữ trắng. Các ô datetime «Bắt đầu» và «Thời gian» hiển thị đủ `dd/MM/yyyy HH:mm:ss`; các dropdown «Bàn», «Vòng», «Trạng thái», «Giải đấu» và ô «Cơ thủ» khớp độ rộng với cột tương ứng trong bảng. `ScheduleConfigDialog` tách dòng tiêu đề và tên giải cố định chiều cao (`AutoEllipsis`), nhãn các ô cấu hình không tự xuống dòng nên không bị khuất dù tên giải dài hay ngắn.
