# Báo cáo Sprint 4 — Hoàng Gia Phúc (Nhóm 14, LUMS)

Mỗi mục dưới đây dùng để dán vào một báo cáo Word 1–2 trang. Ảnh chụp màn hình cần chèn tay (ghi rõ trang nào).

---

## Task 1 — Dashboard điều hướng, danh sách khoản mượn, lịch sử mượn, quản lý tài khoản, nhật ký

**Nhánh:** `feature/dashboard-navigation-phuc` · **Yêu cầu:** FR-01-03, FR-01-05, FR-02-01, FR-03-01 (giao diện), FR-03-03, FR-03-04, NFR-03

### Đã làm
- **FR-03-03 Dashboard:** thẻ thống kê, cột biểu đồ 8 tháng, hàng tài khoản mới và nhật ký đều là liên kết tới trang chi tiết. Biểu đồ trống có ghi chú "Chưa có lượt mượn nào…".
- **FR-02-01** `/Staff/Loans`: lọc theo trạng thái, năm, tháng; phân trang giữ bộ lọc.
- **FR-01-03** `/Reader/History`: lịch sử mượn của Độc giả (10 dòng/trang, trạng thái Đã trả, Quá hạn N ngày).
- **FR-03-01** `/Admin/Accounts`: tạo, sửa, khóa, mở khóa, duyệt tài khoản; không cho Admin tự khóa mình.
- **FR-03-04** `/Admin/SystemLog`: lọc nhật ký theo từ khóa, loại, ngày.
- **FR-01-05:** tự giải phóng lượt giữ chỗ quá hạn (`ReservationHoldExpiryWorker`) và nút "Giải phóng" cho Thủ thư.
- **NFR-03:** sửa 2 lỗi tràn ngang ở 375px có sẵn (phân trang `/Staff/Books`, lưới layout Độc giả).

### File chính
`LUMS.Core/Services/{LoanService,ReservationService,SystemLogService}.cs`, `LUMS.Core/Dtos/LoanListDtos.cs`, `LUMS.Infrastructure/Repositories/{LoanRepository,SystemLogRepository}.cs`, `LUMS.Web/Controllers/{AdminController,StaffController,ReaderController}.cs`, `LUMS.Web/Background/ReservationHoldExpiryWorker.cs`, `Views/Admin/*`, `Views/Staff/Loans.cshtml`, `Views/Reader/History.cshtml`, `wwwroot/css/site.css`. `Program.cs` chỉ thêm một dòng `AddHostedService`. Không có migration.

### Cách chạy
`dotnet run --project src/LUMS.Web --launch-profile http`, đăng nhập `admin@lums.edu.vn` / `Lums@12345`, mở `/Admin/Dashboard` rồi bấm từng thẻ và cột biểu đồ.

### Ảnh cần chèn
Dashboard 1440px; `/Staff/Loans?year=2026&month=5` (9 khoản); `/Admin/Accounts` với hộp thoại tạo; `/Reader/History`; `/Admin/Accounts` ở 375px.

### Kết quả kiểm thử
- `dotnet test`: **268 đạt / 0 lỗi**.
- Thủ công trên trình duyệt (3 vai trò): bấm cột tháng 5 ra đúng 9 khoản; tạo → sửa → khóa → mở khóa tài khoản và đăng nhập kiểm tra đúng; RBAC chặn đúng (302 sang Forbidden, có ghi nhật ký); 375px không tràn ngang trên các trang đã đo.
- **Chưa kiểm:** luồng Duyệt trên giao diện (cần đăng ký của Hảo), ghi chú biểu đồ khi DB rỗng, Safari/Edge, NFR-01.

---

## Task 2 — Quên mật khẩu (FR-00-03)

**Nhánh:** `feature/FR-00-03-forgot-password-phuc` · **Phụ thuộc:** độc lập với Task 1; sửa nhẹ `Login.cshtml` nên có thể xung đột nhỏ với nhánh đăng ký của Hảo.

### Đã làm
- Trang `/Account/ForgotPassword`: nhập MSSV/mã nhân viên/email. Luôn trả cùng một thông báo, dù tài khoản có tồn tại hay không (không lộ thông tin).
- Trang `/Account/ResetPassword?token=…`: đặt mật khẩu mới (≥ 8 ký tự, phải khớp xác nhận).
- Token: ASP.NET Core Data Protection, hết hạn sau 30 phút, **dùng một lần** (gắn với dấu vân tay mật khẩu cũ). Token giả cho tài khoản không tồn tại có cùng độ dài token thật.
- Đặt lại thành công thì xóa số lần đăng nhập sai và thời gian khóa; ghi nhật ký 2 sự kiện.
- API: `POST /api/auth/forgot-password` (202), `POST /api/auth/reset-password` (204/409), cần CSRF.
- Chưa có email thật: ở Development liên kết hiện trên màn hình (`PasswordReset:ShowDemoLink = true`).

### File chính
`Core/Services/PasswordResetService.cs`, `Core/Interfaces/{Common/IPasswordResetTokenProtector,Services/IPasswordResetService}.cs`, `Infrastructure/Services/DataProtectionResetTokenProtector.cs`, `Web/Controllers/PasswordResetController.cs`, `Controllers/Api/PasswordResetApiController.cs`, `Views/PasswordReset/*`. Không đổi schema, không migration.

### Cách chạy
Mở `/Account/Login` → "Quên mật khẩu?" → nhập `22300123` → mở liên kết demo → đặt mật khẩu mới → đăng nhập. Mở lại cùng liên kết phải báo không hợp lệ.

### Ảnh cần chèn
Trang quên mật khẩu với thông báo chung; trang đặt lại; thông báo liên kết đã dùng.

### Kết quả kiểm thử
- `dotnet test`: **277 đạt / 0 lỗi** (13 test mới: token hết hạn, sai, dùng lại, token giả cùng độ dài).
- Thủ công: luồng quên → liên kết → đặt lại → dùng lại bị từ chối → token bị sửa bị từ chối → đăng nhập được; mật khẩu ngắn/không khớp báo đúng; API không CSRF → 400. Đã trả mật khẩu độc giả demo về `Lums@12345`.
- **Chưa kiểm:** gửi email thật (chưa có dịch vụ email).

---

## Task 3 — Xuất Excel kiểm kê kho sách (FR-02-05)

**Nhánh:** `feature/FR-02-05-excel-phuc` · **Độc lập** với Task 1 và 2 (PDF biên lai đã merge ở PR #31).

### Đã làm
- Nút "Xuất Excel" ở `/Staff/Books` tải `DanhSachSach_yyyy-MM-dd.xlsx`, theo đúng bộ lọc từ khóa/thể loại/tình trạng đang chọn.
- 9 cột, tiêu đề đậm và cố định hàng đầu; tối đa 10.000 dòng.
- Không có đầu sách phù hợp thì báo "Không có đầu sách nào phù hợp bộ lọc để xuất." và quay lại trang, giữ bộ lọc (API trả 409).
- Chống công thức độc (CSV/Excel injection): ô bắt đầu bằng `=`, `+`, `-`, `@` được trung hòa; ClosedXML (MIT) theo Chuyên đề 5.
- API: `GET /api/staff/books/export`.

### File chính
`Core/Services/InventoryExportService.cs`, `Core/Dtos/ExportDtos.cs`, `Core/Interfaces/{Common/IBookInventoryExporter,Services/IInventoryExportService}.cs`, `Infrastructure/Services/{BookInventoryExcelExporter,SpreadsheetText}.cs`, `StaffController.ExportBooks`, `Controllers/Api/StaffBooksApiController.cs`, `Views/Staff/Books.cshtml`. Thêm gói ClosedXML 0.105.1. Không đổi schema.

### Cách chạy
Đăng nhập `NV001`, mở `/Staff/Books`, bấm "Xuất Excel"; thử lọc "hết sách" và một từ khóa không có kết quả.

### Ảnh cần chèn
Nút xuất ở `/Staff/Books`; file Excel mở ra (9 cột, hàng đầu cố định); thông báo khi không có dữ liệu.

### Kết quả kiểm thử
- `dotnet test`: **264 đạt / 0 lỗi** (14 test mới, gồm 4 payload công thức).
- Thủ công: 200 đúng content-type và tên file; 512 dòng + tiêu đề, 0 công thức; lọc hết sách đúng; từ khóa không khớp → quay lại Books; Độc giả bị chuyển hướng; API rỗng → 409.
- **Chưa kiểm:** mở file bằng Excel/LibreOffice thật trên máy khác.
