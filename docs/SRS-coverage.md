# Đối chiếu SRS ↔ code ↔ test (LUMS – Nhóm 14)

Nguồn SRS: `SRS_Nhom14_ULMS.pdf` (mục 3 và 4). Trạng thái code: nhánh `feature/dashboard-navigation-phuc` (dựa trên `origin/main` sau PR #31), ngày 14/12/2026.
Test tự động: **268 đạt / 0 lỗi** trên nhánh này; nhánh `feature/FR-02-05-excel-phuc` có 264 (+14 test Excel, nền `main`) và `feature/FR-00-03-forgot-password-phuc` có 277 (+13 test quên mật khẩu). Hai nhánh sau độc lập với nhau, chưa merge.

> Lưu ý số lượng: SRS mục 3 có **21 FR** (MOD-00: 7, MOD-01: 5, MOD-02: 5, MOD-03: 4), không phải 23. Bảng dưới liệt kê đủ 21 FR + 6 NFR.

Cách đọc kết luận: **Đủ** = code và test phủ ràng buộc SRS · **Một phần** = phủ ý chính, thiếu một ràng buộc · **Thiếu** = chưa có · **Lệch** = làm khác SRS.

## 1. Yêu cầu chức năng

| FR | Điều kiện/ngoại lệ trong SRS | Nơi cài đặt | Test | Kết luận |
|---|---|---|---|---|
| FR-00-01 Đăng nhập | Sai quá 5 lần → khóa 15 phút; chuyển hướng theo vai trò | `AuthService.cs:41-72` (`LockoutEnd`), `AuthPolicy.cs:7-10`, `AccountController.cs:37` | `AuthServiceTests`: `Login_FiveWrongAttempts_LocksAccountFor15Minutes`, `Login_DuringLockout_…`, `Login_After15Minutes_…` | **Đủ** |
| FR-00-02 Đăng ký | Tạo tài khoản "Chờ xác nhận"; trùng MSSV/Email báo lỗi | Chưa có trên `main`. `Login.cshtml:55` chỉ là `data-toast`. Phần duyệt đã có: `AccountService.ApproveAsync` (`:112`). Có nhánh `origin/feature/FR-00-02-register-hao` chưa merge | — (chỉ có test duyệt: `AccountServiceTests.ApproveLockAndUnlock_…`) | **Thiếu** (giao cho Hảo) |
| FR-00-03 Quên mật khẩu | Gửi liên kết/mã; email/MSSV không tồn tại thì không lộ thông tin | **Nhánh `feature/FR-00-03-forgot-password-phuc`** (chưa merge): `PasswordResetService`, `DataProtectionResetTokenProtector`, `PasswordResetController` (`/Account/ForgotPassword`, `/Account/ResetPassword`), API `/api/auth/forgot-password`, `/reset-password`. Token hết hạn 30 phút, dùng một lần, không đổi schema | `PasswordResetServiceTests`, `DataProtectionResetTokenProtectorTests` (13 test: token hết hạn, sai, dùng lại, token giả cùng độ dài) | **Đủ trên nhánh riêng** (demo hiện liên kết trên màn hình vì chưa có email) |
| FR-00-04 Đổi mật khẩu | Sai mật khẩu hiện tại / hai lần nhập không khớp bị từ chối; lưu dạng băm | `ProfileService.cs:96`, `ProfileApiController` | `ProfileServiceTests` (17 test) | **Đủ** |
| FR-00-05 Hồ sơ cá nhân | Không tự đổi MSSV/Vai trò | `ProfileService.cs:49` (`UpdateProfileAsync` chỉ nhận họ tên, email, SĐT) | `ProfileServiceTests` | **Đủ** |
| FR-00-06 Đăng xuất | Hủy phiên; Back không xem lại trang | `AccountController.cs:84`, `Program.cs:129-138` (`Cache-Control: no-store` cho phản hồi đã đăng nhập) | Không có test tự động | **Đủ** (chỉ kiểm tay, xem mục 3) |
| FR-00-07 RBAC | Không đủ quyền → trang 403; truy cập trái phép ghi SystemLog | `Program.cs:51,66-69,192` (`OnRedirectToAccessDenied` → `LogUnauthorizedAccessAsync`), `[Authorize(Roles=…)]` tại `AdminController.cs:12`, `StaffController.cs:12`, `ReaderController.cs:10` | `AccessLogServiceTests` (6 test) | **Đủ** (đã kiểm chạy thật, mục 3) |
| FR-01-01 Tra cứu OPAC | Không có kết quả → thông báo trống | `BookService.cs:33`, `Views/Books/Index.cshtml:48` | `BookServiceTests` (40 test) | **Đủ** |
| FR-01-02 Chi tiết sách | Sách đã bị gỡ → thông báo lỗi | `BooksController.cs:82-88` (404 kèm thông báo riêng) | `BookServiceTests` | **Đủ** |
| FR-01-03 Sách đang mượn | Có phạt tồn đọng → banner cảnh báo | `LoanService.GetActiveLoansAsync` (`:45`), `Views/Reader/MyLoans.cshtml:13` (banner); **mới:** lịch sử `LoanService.GetHistoryAsync` (`:77`), `Views/Reader/History.cshtml` | `LoanServiceTests.GetActiveLoansAsync_*`, `LoanListServiceTests` | **Đủ** |
| FR-01-04 Gia hạn | Không gia hạn khi quá hạn hoặc có người khác đặt trước; +1 lần; hạn mới theo cấu hình | `Loan.cs:28-47` (`GetRenewBlockedReason`, `Renew`), `LoanService.RenewAsync` (`:131-145`) | `LoanServiceTests.RenewAsync_*` (9 test, gồm `WhenOverdue_Throws`, `WhenAnotherReaderReserved_…`, `UsesUpdatedPolicyImmediately`), `LoanTests` | **Đủ** |
| FR-01-05 Đặt trước | Chỉ khi không còn bản sao sẵn sàng; giới hạn `MaxReservations`; thông báo người đứng đầu | `ReservationService.EvaluateAsync` (`:151-195`; giới hạn tại `:180`), `ReservationQueue.cs:38-51` (đưa người đầu hàng sang "Sẵn sàng nhận sách"); **mới:** `ExpireOverdueHoldsAsync` (`:119`) + `ReservationHoldExpiryWorker` | `ReservationServiceTests` (`ReserveAsync_AtMaxReservations_…`, `ReserveAsync_AllCopiesBorrowed_…`), `ReservationHoldExpiryTests` (4 test) | **Đủ**, kèm **Lệch có chủ đích**: "thông báo" chỉ là đổi trạng thái hiển thị trên trang Đặt trước, không có email/push (NFR-05 để dành cho tương lai) |
| FR-02-01 Mượn sách | Từ chối khi đạt số sách tối đa hoặc còn phạt chưa thanh toán | `LoanService.cs:415-432` (khóa/chờ xác nhận, `MaxBooksPerReader`, phạt cũ, phạt trễ trong cùng giao dịch), `:583-592` | `CheckOutAsync_WhenReaderReachedMaxBooks_…`, `…HasUnpaidFine_…`, `…KeepsOverdueBook_…` | **Đủ** (bug phạt quá hạn đã có test) |
| FR-02-02 Trả sách | Có người đặt trước → "Đang giữ chỗ" | `LoanService.cs:256-290` (`DangGiuCho`), `:537` | `CheckInAsync_WhenReservationPending_HoldsCopyForFirstReader`, `ProcessCirculationAsync_ReturningTwoCopies…` | **Đủ** |
| FR-02-03 Đầu sách & bản sao | ISBN đã tồn tại → gợi ý gộp | `BookService.cs:78,161-198` (ném lỗi kèm id đầu sách đã có) | `CreateBook_DuplicateIsbn_ThrowsWithExistingIdAndDoesNotSave`, `CreateBook_InvalidIsbn_…` | **Đủ** |
| FR-02-04 Phạt & mất/hỏng | Chưa có mức mặc định → Thủ thư nhập tay **và cần Admin xác nhận** | `FineService.RecordIncidentAsync` (`:52-100`), `ToPreview` (`:208-222`); `PolicyConfiguration.cs:13-29` luôn có mức mặc định (Hỏng/Mất) | `FineServiceTests` (16 test), `GetIncidentPreviewAsync_NoPolicy_UsesDefaultFees` | **Lệch SRS**: luôn có mức mặc định, Thủ thư chỉnh được số tiền (giới hạn `0 < tiền ≤ 10.000.000`), **không có bước Admin xác nhận**. Cần Phúc quyết định (xem mục 4) |
| FR-02-05 Xuất dữ liệu | Excel kiểm kê + PDF biên lai; không có dữ liệu → "không có gì để xuất" | PDF: `FineService.GetPaidFineAsync` (`:144-150`) + PR #31. **Excel (nhánh `feature/FR-02-05-excel-phuc`, chưa merge):** `InventoryExportService`, `BookInventoryExcelExporter` (ClosedXML, đúng Chuyên đề 5), `SpreadsheetText.Neutralize`, `StaffController.ExportBooks`, API `GET /api/staff/books/export` | Test PDF; `InventoryExportServiceTests`, `BookInventoryExcelExporterTests` (14 test, gồm 4 payload formula injection) | **Đủ** (PDF đã merge; Excel trên nhánh riêng) |
| FR-03-01 Quản lý tài khoản | Không tự khóa Admin đang đăng nhập; ghi SystemLog mọi thay đổi | `AccountService.cs:31-150` (`EnsureSelfAccess`, `LogAndSaveAsync`); **mới:** `AdminController` + `Views/Admin/Accounts.cshtml`, `_AccountDialog.cshtml`; API: `AdminAccountsApiController` | `AccountServiceTests` (9 test: `AccountManagement_BlocksSelfLockAndOwnAdminDemotionOnAllPaths`, `…LogsActualChanges`) | **Đủ** (trang MVC mới của phiên này; xem mục 4 về trùng lặp với Hảo) |
| FR-03-02 Cấu hình quy định | Giá trị âm/rỗng bị từ chối; áp dụng ngay | `PolicyService.cs:32-86` (kiểm từng trường, ≤0 bị từ chối) | `PolicyServiceTests` (8 test), `RenewAsync_UsesUpdatedPolicyImmediately` | **Đủ** |
| FR-03-03 Dashboard | Không có dữ liệu → biểu đồ trống **có ghi chú** | `DashboardService.cs:36-70` (luôn trả 8 tháng, tháng không có dữ liệu = 0); `Views/Admin/_MonthlyChart.cshtml` (ghi chú "Chưa có lượt mượn nào trong N tháng gần nhất" khi mọi cột = 0); thẻ/cột/hàng đều là liên kết | Chưa có test cho `DashboardService`; ghi chú chưa thử với DB rỗng (DB demo có dữ liệu) | **Đủ** (nhánh ghi chú chưa kiểm với dữ liệu rỗng) |
| FR-03-04 Nhật ký hệ thống | Lọc theo thời gian **và tài khoản thực hiện** | **Mới:** `SystemLogService`, `SystemLogRepository.SearchAsync`, `Views/Admin/SystemLog.cshtml` (lọc từ ngày/đến ngày + từ khóa khớp hành động **hoặc tên tài khoản**) | `SystemLogServiceTests` (5 test); chạy thật: lọc "Nguyễn Văn A" trả đúng dòng của tài khoản đó | **Đủ** (lọc tài khoản qua ô từ khóa, chưa có ô chọn tài khoản riêng) |

## 2. Yêu cầu phi chức năng

| NFR | Yêu cầu | Hiện trạng | Kết luận |
|---|---|---|---|
| NFR-01 | OPAC ≤ 2 giây với ≥ 500 đầu sách | DB demo có 512 đầu sách. Có chỉ mục `Title`, `Isbn` (`BookTitleConfiguration.cs:23-24`), nhưng tìm bằng `Contains` (LIKE `%…%`) không dùng được chỉ mục. Trello ghi Hảo đã đo ≤ 2 giây (thẻ FR-01-01); **chưa đo lại trong lần này** | **Chưa kiểm chứng lại** |
| NFR-02 | Băm mật khẩu, RBAC, chống SQLi/XSS | Mật khẩu băm (`AuthService.cs:46`, `ProfileService`), RBAC bằng `[Authorize]`, EF Core tham số hóa, Razor mã hóa HTML, CSRF bật toàn cục (đã kiểm: POST thiếu token trả 400) | **Đủ** |
| NFR-03 | Responsive 375–1440 px | Đã đo ở 375 px bằng Chrome (mobile emulation). Phát hiện và sửa 2 lỗi **có sẵn** làm trang tràn ngang: (1) thanh phân trang `nowrap` ở `/Staff/Books` (52 trang → 1211 px) → `flex-wrap: wrap`; (2) lưới layout Độc giả dùng `1fr` nên thanh điều hướng 535 px kéo cả trang rộng ra (ảnh hưởng mọi trang Độc giả, kể cả History) → `minmax(0, 1fr)`. Sau sửa: Dashboard, Accounts (+ dialog tạo/sửa), SystemLog, Staff/Loans, Staff/Books, Reader/History, MyLoans, Reservations, ForgotPassword đều `scrollWidth = 375` | **Đạt** ở 375 px (chưa kiểm Safari/Edge) |
| NFR-04 | Giao dịch mượn/trả không mất dữ liệu khi lỗi tạm thời | `LoanService.cs:471-515`: một lần `SaveChangesAsync` cho cả giao dịch (nguyên tử, kèm SystemLog); `AccountService` dùng `ExecuteSerializableAsync`. **Không có** retry khi lỗi tạm thời (`EnableRetryOnFailure` chưa bật) | **Một phần**: không mất/ghi dở dữ liệu nhờ nguyên tử, chưa tự thử lại |
| NFR-05 | Kiến trúc module hóa | Web → Core ← Infrastructure; `DependencyInjection.cs` mỗi lớp | **Đủ** |
| NFR-06 | Convention, tách MVC / OPAC–Quản trị | Theo `CLAUDE.md`: một type một file, interface tách riêng | **Đủ** |

## 3. Kiểm tay đã thực hiện (Bước A, chạy thật với SQL Server Docker, curl)

| Mục | Kết quả |
|---|---|
| Đăng nhập Admin / Thủ thư / Độc giả | Đạt (chuyển hướng đúng vai trò) |
| Dashboard: liên kết thẻ "đang mượn", "quá hạn", "tiền phạt", "tài khoản" | Đạt (có `href`, số trang đích khớp: 7 / 7; 114 = 7 + 107) |
| Dashboard: từng cột biểu đồ | Đạt (tháng 5→12: 9, 12, 16, 20, 11, 15, 25, 0 khớp trang đích; tháng 0 hiện "Không có khoản mượn phù hợp") |
| Dashboard: dòng tài khoản, "+ Tạo mới", ba dòng RBAC, "Xem toàn bộ nhật ký" | Đạt về liên kết (`?edit=`, `?create=true`, `?role=`, `/Admin/SystemLog`); chưa bấm chuột thật |
| `/Staff/Loans`: lọc trạng thái, từ khóa, tháng | Đạt (200, số liệu khớp). Chưa kiểm phân trang giữ bộ lọc trên giao diện |
| `ExpireHolds`: Thủ thư POST có token | Đạt (302); thiếu token → 400; Độc giả → bị chặn |
| `/Reader/History` | Đạt (200, lấy theo `User.GetAccountId()`); Thủ thư/Admin vào bị chuyển hướng |
| `/Admin/Accounts`: lỗi từng ô khi tạo rỗng, dialog tự mở lại | Đạt |
| Khóa / mở khóa tài khoản | Đạt (nhật ký ghi "Khóa/Mở khóa tài khoản #n"); nút khóa không xuất hiện cho chính Admin |
| Thủ thư/Độc giả vào URL Admin → 403 + SystemLog | Đạt ("Truy cập trái phép: /Admin/Accounts", … kèm tên người dùng) |
| Bước D (trình duyệt thật): bấm cột biểu đồ tháng 5 | Đạt (tới `/Staff/Loans?year=2026&month=5`, 9 khoản = số trên cột) |
| Bước D: phân trang giữ bộ lọc | Đạt (liên kết trang giữ `status`, `year`, `month`; form lọc giữ `year`/`month` ở ô ẩn) |
| Bước D: tạo tài khoản hợp lệ, sửa (đổi sang Giảng viên), khóa, mở khóa | Đạt; nhật ký ghi "Khóa/Mở khóa tài khoản #1002"; tài khoản khóa đăng nhập báo "Tài khoản đã bị khóa", mở khóa thì đăng nhập được |
| Bước D: nút "Giải phóng giữ chỗ quá hạn" | Đạt (báo "Không có lượt giữ chỗ nào quá hạn" vì worker đã xử lý dữ liệu cũ ở lần chạy đầu) |
| Bước D: `/Reader/History` với Độc giả 22300123 | Đạt (38 lượt, có cả "Đã trả" và "Quá hạn N ngày"); Độc giả mới 0 lượt hiển thị "0 lượt" |
| Bước D: 375 px | Đạt sau khi sửa 2 lỗi có sẵn (xem NFR-03) |
| **Chưa kiểm** | Luồng **Duyệt** tài khoản từ giao diện (form tạo chỉ có Hoạt động/Đã khóa; cần tài khoản "Chờ xác nhận" từ nhánh đăng ký của Hảo, chỉ có test đơn vị `ApproveLockAndUnlock_…`); ghi chú biểu đồ trống với DB rỗng; Safari/Edge; hiệu năng NFR-01 |
| Phát hiện nhỏ (chưa sửa) | Ô "Số lượt đặt trước tối đa" ở Dashboard có `max="0"` (`valuemax=0`) trong HTML, nên nhập giá trị > 0 có thể bị trình duyệt báo sai khi kiểm tra HTML5; cần xem `Views/Admin/_PolicyForm`/`Dashboard.cshtml` |

## 4. Điểm cần Phúc quyết định

1. **FR-00-02** đã có commit của Hảo (`origin/feature/FR-00-02-register-hao`, `8aa4f99`) nhưng xung đột với `main` ở `IAccountRepository.cs` và `AccountRepository.cs`; Phúc quyết định để **Hảo tự xử lý nhánh của mình**. **FR-00-03** đã được Phúc làm thay (xem bảng trên).
2. **FR-02-04**: SRS yêu cầu xác nhận của Admin khi chưa có mức phí mặc định, nhưng code luôn có mặc định. Hoặc ghi nhận "Lệch có chủ đích" (đơn giản hơn SRS), hoặc bổ sung luồng. Bổ sung luồng có thể buộc đổi schema, nên dừng lại hỏi.
3. ~~**FR-03-03** ghi chú biểu đồ trống~~ đã làm (Phúc đồng ý).
4. ~~**FR-02-05 Excel**~~ đã làm trên nhánh `feature/FR-02-05-excel-phuc`.
5. **NFR-04**: có nên bật retry lỗi tạm thời không? Việc này nằm ở cấu hình `AddInfrastructure` hoặc `Program.cs`, nên chỉ Phúc quyết định.

## 5. Lệch SRS có chủ đích (chỉ ghi nhận)

- SRS ghi giao diện React/Tailwind; nhóm chọn ASP.NET Core MVC + Razor theo Chuyên đề 3.
- FR-01-05: "thông báo" thay bằng trạng thái "Sẵn sàng nhận sách" hiển thị trên web, vì chưa có dịch vụ email (NFR-05).
