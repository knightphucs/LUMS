# Đối chiếu SRS ↔ code ↔ test (LUMS – Nhóm 14)

Nguồn SRS: `SRS_Nhom14_ULMS.pdf` (mục 3 và 4). Trạng thái code được đối chiếu trên `main` tại commit `33164e1` (đã gồm PR #45), cập nhật ngày 19/12/2026.
Test tự động trên working tree (21/12/2026, đã gồm các thay đổi Sprint 5 chưa nằm trong commit `33164e1`): **427 đạt / 0 lỗi** (`dotnet test`). Các chức năng Đăng ký, Quên mật khẩu và Xuất Excel đã có trong cây mã nguồn của `main`; không còn ghi là đang chờ merge.

> Lưu ý số lượng: SRS mục 3 có **21 FR** (MOD-00: 7, MOD-01: 5, MOD-02: 5, MOD-03: 4), không phải 23. Bảng dưới liệt kê đủ 21 FR + 6 NFR.

Cách đọc kết luận: **Đủ** = code và test phủ ràng buộc SRS · **Một phần** = phủ ý chính, thiếu một ràng buộc · **Thiếu** = chưa có · **Lệch** = làm khác SRS.

## 1. Yêu cầu chức năng

| FR | Điều kiện/ngoại lệ trong SRS | Nơi cài đặt | Test | Kết luận |
|---|---|---|---|---|
| FR-00-01 Đăng nhập | Sai quá 5 lần → khóa 15 phút; chuyển hướng theo vai trò | `AuthService.cs:41-72` (`LockoutEnd`), `AuthPolicy.cs:7-10`, `AccountController.cs:37` | `AuthServiceTests`: `Login_FiveWrongAttempts_LocksAccountFor15Minutes`, `Login_DuringLockout_…`, `Login_After15Minutes_…` | **Đủ** |
| FR-00-02 Đăng ký | Tạo tài khoản ở trạng thái "Chờ xác nhận"; từ chối MSSV/Email trùng | `RegisterViewModel.cs`, `Views/Account/Register.cshtml`, luồng xử lý đăng ký trong `AccountService`; chức năng duyệt tài khoản ở `/Admin/Accounts` | Bộ test hiện tại: 334 đạt / 0 lỗi; cần kiểm tay trọn luồng đăng ký → chờ xác nhận → Admin duyệt | **Đủ về chức năng trên main; luồng duyệt đầu-cuối cần kiểm tay** |
| FR-00-03 Quên mật khẩu | Email/MSSV không tồn tại không làm lộ thông tin; token đặt lại có hạn và chỉ dùng một lần | `PasswordResetService`, `DataProtectionResetTokenProtector`, `PasswordResetController` (`/Account/ForgotPassword`, `/Account/ResetPassword`), API `/api/auth/forgot-password`, `/api/auth/reset-password`. Token hết hạn sau 30 phút, dùng một lần, không đổi schema | `PasswordResetServiceTests`, `DataProtectionResetTokenProtectorTests` (13 test theo báo cáo PR của Phúc) | **Đủ về luồng đặt lại; chưa gửi email thật** (Development hiển thị liên kết demo) |
| FR-00-04 Đổi mật khẩu | Sai mật khẩu hiện tại / hai lần nhập không khớp bị từ chối; lưu dạng băm | `ProfileService.cs:96`, `ProfileApiController` | `ProfileServiceTests` (17 test) | **Đủ** |
| FR-00-05 Hồ sơ cá nhân | Không tự đổi MSSV/Vai trò | `ProfileService.cs:49` (`UpdateProfileAsync` chỉ nhận họ tên, email, SĐT) | `ProfileServiceTests` | **Đủ** |
| FR-00-06 Đăng xuất | Hủy phiên; Back không xem lại trang | `AccountController.cs:84`, `Program.cs:129-138` (`Cache-Control: no-store` cho phản hồi đã đăng nhập) | Không có test tự động | **Đủ** (chỉ kiểm tay, xem mục 3) |
| FR-00-07 RBAC | Không đủ quyền → trang 403; truy cập trái phép ghi SystemLog | `Program.cs:51,66-69,192` (`OnRedirectToAccessDenied` → `LogUnauthorizedAccessAsync`), `[Authorize(Roles=…)]` tại `AdminController.cs:12`, `StaffController.cs:12`, `ReaderController.cs:10` | `AccessLogServiceTests` (6 test) | **Đủ** (đã kiểm chạy thật, mục 3) |
| FR-01-01 Tra cứu OPAC | Không có kết quả → thông báo trống | `BookService.cs:33`, `Views/Books/Index.cshtml:48` | `BookServiceTests` (40 test) | **Đủ** |
| FR-01-02 Chi tiết sách | Sách đã bị gỡ → thông báo lỗi | `BooksController.cs:82-88` (404 kèm thông báo riêng) | `BookServiceTests` | **Đủ** |
| FR-01-03 Sách đang mượn | Có phạt tồn đọng → banner cảnh báo | `LoanService.GetActiveLoansAsync` (`:45`), `Views/Reader/MyLoans.cshtml:13` (banner); **mới:** lịch sử `LoanService.GetHistoryAsync` (`:77`), `Views/Reader/History.cshtml` | `LoanServiceTests.GetActiveLoansAsync_*`, `LoanListServiceTests` | **Đủ** |
| FR-01-04 Gia hạn | Không gia hạn khi quá hạn hoặc có người khác đặt trước; +1 lần, **tối đa 2 lần** (`Loan.MaxRenewals`); hạn mới theo cấu hình | `Loan.cs:28-47` (`GetRenewBlockedReason`, `Renew`), `LoanService.RenewAsync` (`:131-145`) | `LoanServiceTests.RenewAsync_*` (9 test, gồm `WhenOverdue_Throws`, `WhenAnotherReaderReserved_…`, `UsesUpdatedPolicyImmediately`), `LoanTests` | **Đủ** |
| FR-01-05 Đặt trước | Độc giả chỉ đặt khi không còn bản sao sẵn sàng; giới hạn `MaxReservations`; người đứng đầu hàng được chuyển sang trạng thái sẵn sàng nhận sách; Thủ thư xem được lượt đặt trước tại quầy | Phía Độc giả: `ReservationService.EvaluateAsync` (`:151-195`), `ReservationQueue.cs:38-51`, `ExpireOverdueHoldsAsync` và `ReservationHoldExpiryWorker`. Phía Thủ thư: `Views/Staff/Circulation.cshtml` hiển thị `Model.ReaderReservations` sau khi tra cứu độc giả, gồm trạng thái/vị trí hàng chờ và hạn nhận sách khi có | `ReservationServiceTests`, `ReservationHoldExpiryTests` (4 test); PR #45 bổ sung phần xem lượt đặt trước ở màn hình Mượn/Trả của Thủ thư | **Đủ về luồng đặt trước và tra cứu tại quầy**; kênh thông báo: trạng thái hiển thị trên web và thông báo trong ứng dụng (`NotificationService`, chuông), **chưa có email/push** (lệch có chủ đích). Sprint 5 bổ sung: trần `MaxReservations` = 10, lượt của tài khoản bị khóa tự hủy khi đến lượt (có nhật ký), bản sao mới phục vụ hàng chờ (`BookService.AddCopiesAsync`) |
| FR-02-01 Mượn sách | Từ chối khi đạt số sách tối đa hoặc còn phạt chưa thanh toán; Sprint 5: không mượn bản thứ hai của cùng đầu sách (`ApplySingleCopyPerTitleRuleAsync`) | `LoanService.cs:415-432` (khóa/chờ xác nhận, `MaxBooksPerReader`, phạt cũ, phạt trễ trong cùng giao dịch), `:583-592` | `CheckOutAsync_WhenReaderReachedMaxBooks_…`, `…HasUnpaidFine_…`, `…KeepsOverdueBook_…` | **Đủ** (bug phạt quá hạn đã có test) |
| FR-02-02 Trả sách | Có người đặt trước → "Đang giữ chỗ" | `LoanService.cs:256-290` (`DangGiuCho`), `:537` | `CheckInAsync_WhenReservationPending_HoldsCopyForFirstReader`, `ProcessCirculationAsync_ReturningTwoCopies…` | **Đủ** |
| FR-02-03 Đầu sách & bản sao | ISBN đã tồn tại → gợi ý gộp | `BookService.cs:78,161-198` (ném lỗi kèm id đầu sách đã có) | `CreateBook_DuplicateIsbn_ThrowsWithExistingIdAndDoesNotSave`, `CreateBook_InvalidIsbn_…` | **Đủ** |
| FR-02-04 Phạt & mất/hỏng | SRS yêu cầu khi chưa có mức phạt mặc định thì Thủ thư nhập tay và cần Admin xác nhận | `FineService.RecordIncidentAsync` (`:52-100`), `ToPreview` (`:208-222`); `PolicyConfiguration.cs:13-29` duy trì mức mặc định cho Hỏng/Mất. Thủ thư có thể điều chỉnh số tiền trong giới hạn `0 < tiền ≤ 10.000.000`; không có bước Admin xác nhận | `FineServiceTests` (16 test), `GetIncidentPreviewAsync_NoPolicy_UsesDefaultFees` | **Lệch có chủ đích**: hệ thống luôn có mức phí mặc định để đơn giản hóa quy trình; Thủ thư được điều chỉnh mức phí, không triển khai bước Admin xác nhận |
| FR-02-05 Xuất dữ liệu | Excel kiểm kê và PDF biên lai; không có dữ liệu phù hợp thì thông báo rõ ràng. Sprint 4 mở rộng: Excel lịch sử mượn (Độc giả), khoản quá hạn (Thủ thư), nhật ký hệ thống (Admin), báo cáo hoạt động (Admin) qua `ExportService`/`ListExcelExporter`/`ReportExcelExporter`; lịch hạn trả `.ics` (`DueCalendar`) | PDF biên lai: `FineService.GetPaidFineAsync`; Excel kiểm kê: `InventoryExportService`, `BookInventoryExcelExporter` (ClosedXML), `SpreadsheetText.Neutralize`, `StaffController.ExportBooks`, API `GET /api/staff/books/export` | Test PDF; `InventoryExportServiceTests`, `BookInventoryExcelExporterTests` (14 test, gồm kiểm tra payload formula injection theo báo cáo PR của Phúc) | **Đủ trên main** |
| FR-03-01 Quản lý tài khoản | Không tự khóa/hạ quyền Admin đang đăng nhập; ghi SystemLog khi thay đổi | `AccountService` (`EnsureSelfAccess`, `LogAndSaveAsync`), `AdminController`, `Views/Admin/Accounts.cshtml`, `_AccountDialog.cshtml`, `AdminAccountsApiController`; giao diện hỗ trợ tạo, sửa, khóa, mở khóa và duyệt tài khoản | `AccountServiceTests` (các test chặn tự khóa/tự hạ quyền và kiểm tra ghi nhật ký; báo cáo PR của Phúc) | **Đủ trên main** |
| FR-03-02 Cấu hình quy định | Giá trị âm/rỗng bị từ chối; áp dụng ngay | `PolicyService.cs:32-86` (kiểm từng trường, ≤0 bị từ chối) | `PolicyServiceTests` (8 test), `RenewAsync_UsesUpdatedPolicyImmediately` | **Đủ** |
| FR-03-03 Dashboard | Không có dữ liệu → biểu đồ trống và có ghi chú; thẻ/cột/hàng điều hướng tới danh sách chi tiết | `DashboardService.cs:36-70` (trả dữ liệu 8 tháng, tháng không có dữ liệu = 0); `Views/Admin/_MonthlyChart.cshtml` hiển thị ghi chú khi cả giai đoạn không có lượt mượn; các thẻ thống kê, cột biểu đồ và hàng tài khoản là liên kết tới trang chi tiết | Theo báo cáo PR của Phúc: đã kiểm tra liên kết và số liệu biểu đồ với DB demo; chưa có test tự động riêng cho `DashboardService`, chưa kiểm ghi chú với DB hoàn toàn rỗng | **Đủ về hiện thực; còn thiếu kiểm thử tình huống DB rỗng** |
| FR-03-04 Nhật ký hệ thống | Lọc theo thời gian **và tài khoản thực hiện** | **Mới:** `SystemLogService`, `SystemLogRepository.SearchAsync`, `Views/Admin/SystemLog.cshtml` (lọc từ ngày/đến ngày + từ khóa khớp hành động **hoặc tên tài khoản**) | `SystemLogServiceTests` (5 test); chạy thật: lọc "Nguyễn Văn A" trả đúng dòng của tài khoản đó | **Đủ** (lọc tài khoản qua ô từ khóa, chưa có ô chọn tài khoản riêng); Sprint 5: xuất Excel theo bộ lọc (`ExportService.ExportSystemLogAsync`) |

## 2. Yêu cầu phi chức năng

| NFR | Yêu cầu | Hiện trạng | Kết luận |
|---|---|---|---|
| NFR-01 | OPAC ≤ 2 giây với ≥ 500 đầu sách | DB demo `LumsDb` có 513 đầu sách trong `dbo.DAU_SACH` (đã xác nhận bằng `SELECT COUNT(*)`). Đo request tìm kiếm OPAC `GET /Books?keyword=...` qua Chrome DevTools Network; 5 từ khóa, mỗi từ khóa đo 5 lần và ghi giá trị trung bình: An toàn thông tin 48 ms (1 kết quả); Cấu trúc dữ liệu 36 ms (1); Cơ sở dữ liệu 50 ms (1); Giáo trình mẫu 51 ms (500); Nguyễn Văn 55 ms (67). Trung bình của 5 giá trị trung bình là 48 ms; chậm nhất 55 ms. | **Đạt theo số liệu đo trên môi trường local** |
| NFR-02 | Băm mật khẩu, RBAC, chống SQLi/XSS | Mật khẩu băm (`AuthService.cs:46`, `ProfileService`), RBAC bằng `[Authorize]`, EF Core tham số hóa, Razor mã hóa HTML, CSRF bật toàn cục (đã kiểm: POST thiếu token trả 400) | **Đủ** |
| NFR-03 | Responsive 375–1440 px | Đã đo ở 375 px bằng Chrome (mobile emulation). Phát hiện và sửa 2 lỗi **có sẵn** làm trang tràn ngang: (1) thanh phân trang `nowrap` ở `/Staff/Books` (52 trang → 1211 px) → `flex-wrap: wrap`; (2) lưới layout Độc giả dùng `1fr` nên thanh điều hướng 535 px kéo cả trang rộng ra (ảnh hưởng mọi trang Độc giả, kể cả History) → `minmax(0, 1fr)`. Sau sửa: Dashboard, Accounts (+ dialog tạo/sửa), SystemLog, Staff/Loans, Staff/Books, Reader/History, MyLoans, Reservations, ForgotPassword đều `scrollWidth = 375` | **Đạt** ở 375 px (chưa kiểm Safari/Edge) |
| NFR-04 | Giao dịch mượn/trả không mất dữ liệu khi lỗi tạm thời | `LoanService.cs:471-515`: một lần `SaveChangesAsync` cho cả giao dịch (nguyên tử, kèm SystemLog); `AccountService` dùng `ExecuteSerializableAsync`. **Không có** retry khi lỗi tạm thời (`EnableRetryOnFailure` chưa bật) | **Một phần**: không mất/ghi dở dữ liệu nhờ nguyên tử, chưa tự thử lại |
| NFR-05 | Kiến trúc module hóa | Web → Core ← Infrastructure; `DependencyInjection.cs` mỗi lớp | **Đủ** |
| NFR-06 | Convention, tách MVC / OPAC–Quản trị | Theo `CLAUDE.md`: một type một file, interface tách riêng | **Đủ** |

## 3. Kiểm tay và kiểm thử đã thực hiện

Kết quả tự động trên working tree ngày 21/12/2026: **427 đạt / 0 lỗi / 0 bỏ qua** (19/12/2026: 334) (`dotnet test`). Các kiểm thử thủ công dưới đây được tổng hợp từ báo cáo Sprint 4 của Phúc và các lần kiểm tra được ghi nhận trong nhóm.

| Mục | Kết quả |
|---|---|
| Đăng nhập Admin / Thủ thư / Độc giả | Đạt (chuyển hướng đúng vai trò) |
| Dashboard: liên kết thẻ "đang mượn", "quá hạn", "tiền phạt", "tài khoản" | Đạt (có `href`, số trang đích khớp: 7 / 7; 114 = 7 + 107) |
| Dashboard: từng cột biểu đồ | Đạt (tháng 5→12: 9, 12, 16, 20, 11, 15, 25, 0 khớp trang đích; tháng 0 hiện "Không có khoản mượn phù hợp") |
| Dashboard: dòng tài khoản, "+ Tạo mới", ba dòng RBAC, "Xem toàn bộ nhật ký" | Đạt về liên kết (`?edit=`, `?create=true`, `?role=`, `/Admin/SystemLog`); chưa bấm chuột thật |
| `/Staff/Loans`: lọc trạng thái, từ khóa, tháng | Đạt (200, số liệu khớp). Chưa kiểm phân trang giữ bộ lọc trên giao diện |
| `ExpireHolds`: Thủ thư POST có token | Đạt (302); thiếu token → 400; Độc giả → bị chặn |
| `/Staff/Circulation` – FR-01-05 phía Thủ thư | PR #45: sau khi tra cứu độc giả, màn hình quầy hiển thị các lượt đặt trước của độc giả, trạng thái hàng chờ và hạn nhận sách khi có |
| Quên mật khẩu – FR-00-03 | Theo báo cáo PR của Phúc: hoàn tất luồng quên → liên kết demo → đặt mật khẩu mới; liên kết đã dùng hoặc token bị sửa bị từ chối; API thiếu CSRF trả 400. Chưa gửi email thật |
| Xuất Excel – FR-02-05 | Theo báo cáo PR của Phúc: endpoint trả file XLSX đúng content-type/tên file; bộ lọc được giữ khi không có dữ liệu; API không có dữ liệu trả 409; có kiểm tra payload formula injection |
| `/Reader/History` | Đạt (200, lấy theo `User.GetAccountId()`); Thủ thư/Admin vào bị chuyển hướng |
| `/Admin/Accounts`: lỗi từng ô khi tạo rỗng, dialog tự mở lại | Đạt |
| Khóa / mở khóa tài khoản | Đạt (nhật ký ghi "Khóa/Mở khóa tài khoản #n"); nút khóa không xuất hiện cho chính Admin |
| Thủ thư/Độc giả vào URL Admin → 403 + SystemLog | Đạt ("Truy cập trái phép: /Admin/Accounts", … kèm tên người dùng) |
| Bước D (trình duyệt thật): bấm cột biểu đồ tháng 5 | Đạt (tới `/Staff/Loans?year=2026&month=5`, 9 khoản = số trên cột) |
| Bước D: phân trang giữ bộ lọc | Đạt (liên kết trang giữ `status`, `year`, `month`; form lọc giữ `year`/`month` ở ô ẩn) |
| Bước D: tạo tài khoản hợp lệ, sửa (đổi sang Giảng viên), khóa, mở khóa | Đạt; nhật ký ghi "Khóa/Mở khóa tài khoản #1002"; tài khoản khóa đăng nhập báo "Tài khoản đã bị khóa", mở khóa thì đăng nhập được |
| Bước D: nút "Giải phóng giữ chỗ quá hạn" | Đạt (báo "Không có lượt giữ chỗ nào quá hạn" vì worker đã xử lý dữ liệu cũ ở lần chạy đầu) |
| Bước D: `/Reader/History` với Độc giả 22300123 | Đạt (38 lượt, có cả "Đã trả" và "Quá hạn N ngày"); Độc giả mới 0 lượt hiển thị "0 lượt" |
| NFR-01 – tìm kiếm OPAC | Đã đo 5 từ khóa, mỗi từ khóa 5 lần; DB có 513 đầu sách. Trung bình từng từ khóa: 36–55 ms; tất cả dưới 2.000 ms (chi tiết ở mục 2) |
| Bước D: 375 px | Đạt sau khi sửa 2 lỗi có sẵn (xem NFR-03) |
| **Chưa kiểm** | Luồng đầu-cuối đăng ký → tài khoản "Chờ xác nhận" → Admin duyệt bằng giao diện; ghi chú biểu đồ khi database hoàn toàn rỗng; Safari/Edge. NFR-01 đã được đo lại (xem mục 2) |

## 4. Điểm còn cần nhóm thống nhất

1. **NFR-04:** giao dịch mượn/trả đã dùng một lần `SaveChangesAsync` để bảo đảm tính nguyên tử; phần tự động thử lại khi gặp lỗi tạm thời chưa được bật (`EnableRetryOnFailure`). Nếu muốn đáp ứng đầy đủ yêu cầu retry, cần quyết định và thay đổi cấu hình hạ tầng ở nhánh/phần việc được phân công; bản cập nhật tài liệu này không thay đổi backend.

## 5. Lệch SRS có chủ đích (chỉ ghi nhận)

- **Chức năng ngoài SRS (Sprint 5):** trung tâm thông báo + nhắc hạn (`LoanReminderWorker`), báo cáo hoạt động Admin, bảng *Việc hôm nay* của Thủ thư, duyệt tài khoản hàng loạt, xuất lịch `.ics`. Test: `NotificationServiceTests`, `ReminderServiceTests`, `ReportServiceTests`, `StaffTaskServiceTests`, `ExportServiceTests`, `AccountServiceTests` (nhóm `ApproveManyAsync`), `CompositionRootTests` (kiểm tra đăng ký DI). Đã chạy thử trên app thật với CSDL tạm; chưa kiểm trên Safari/Edge.

- **Kiến trúc giao diện:** SRS mô tả React/Tailwind; nhóm chọn ASP.NET Core MVC + Razor theo phạm vi Chuyên đề 3.
- **FR-01-05 – kênh thông báo:** khi lượt đặt trước đến lượt, hệ thống chuyển trạng thái sang "Sẵn sàng nhận sách", hiển thị trên trang Đặt trước / màn hình Mượn-Trả của Thủ thư và gửi thông báo trong ứng dụng. Chưa tích hợp email hoặc push notification.
- **FR-02-04 – phạt mất/hỏng:** SRS yêu cầu Admin xác nhận trong trường hợp không có mức phạt mặc định. Hệ thống hiện duy trì mức mặc định và cho phép Thủ thư điều chỉnh số tiền trong giới hạn nghiệp vụ; không triển khai bước Admin xác nhận. Đây là **lệch có chủ đích** của phạm vi hiện tại.
