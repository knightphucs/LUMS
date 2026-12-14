# Nội dung PR (dán vào GitHub; thêm link thẻ Trello vào dòng "Trello")

## PR 1 — feature/dashboard-navigation-phuc → main
**Tiêu đề:** [FR-03-03] Dashboard điều hướng, danh sách khoản mượn, lịch sử mượn, quản lý tài khoản, nhật ký

- FR-03-03 Dashboard dẫn tới trang chi tiết; ghi chú biểu đồ trống
- FR-02-01 `/Staff/Loans`; FR-01-03 `/Reader/History`
- FR-03-01 `/Admin/Accounts`; FR-03-04 `/Admin/SystemLog`
- FR-01-05 tự giải phóng giữ chỗ quá hạn (thêm 1 dòng `AddHostedService` vào `Program.cs`)
- NFR-03 sửa tràn ngang ở 375px
- Không có migration, không đổi schema
- Test: 268 đạt / 0 lỗi; kiểm tay 3 vai trò (xem `docs/SRS-coverage.md`)
- Chưa kiểm: luồng Duyệt tài khoản trên giao diện (cần đăng ký của Hảo)
- Trello: <dán link thẻ FR-03-01 / FR-03-03 / FR-03-04>

## PR 2 — feature/FR-00-03-forgot-password-phuc → main
**Tiêu đề:** [FR-00-03] Quên mật khẩu bằng liên kết hết hạn 30 phút, dùng một lần

- Không lộ tài khoản có tồn tại hay không; token Data Protection; API `/api/auth/*`
- Không migration. Test: 277 đạt / 0 lỗi
- Phụ thuộc PR 1: không. Có thể xung đột nhỏ ở `Views/Account/Login.cshtml` (link "Quên mật khẩu?") với nhánh đăng ký FR-00-02 của Hảo (PR #27)
- Chưa có email thật: liên kết demo chỉ hiện khi `PasswordReset:ShowDemoLink = true` (Development)
- Trello: <dán link thẻ FR-00-03>

## PR 3 — feature/FR-02-05-excel-phuc → main
**Tiêu đề:** [FR-02-05] Xuất Excel kiểm kê kho sách

- ClosedXML 0.105.1, chống công thức độc; API `GET /api/staff/books/export`
- Không migration. Test: 264 đạt / 0 lỗi
- Phụ thuộc PR 1: không. Phụ thuộc PR #27: không (có thể sửa nhẹ `StaffController` và DI cùng chỗ với nhánh khác khi merge)
- Trello: <dán link thẻ FR-02-05>

Cuối mỗi PR thêm dòng: 🤖 Generated with [Claude Code](https://claude.com/claude-code)
