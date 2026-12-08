# Thiết kế: Tải lên ảnh bìa sách và ảnh đại diện tài khoản

Ngày: 2026-12-08 · Nhánh: `feature/image-upload-phuc`

## 1. Mục đích

Hiện LUMS có cột `AnhBia` và view đã biết hiển thị ảnh bìa, nhưng không có cách nào đưa ảnh vào; tài khoản
không có ảnh, avatar chỉ là chữ viết tắt. Tính năng này cho phép:

- **Thủ thư/Admin** chọn ảnh bìa khi Thêm/Sửa đầu sách (hộp thoại ở `/Staff/Books`).
- **Mọi người dùng đã đăng nhập** (Độc giả, Thủ thư, Admin) tự đổi/gỡ ảnh đại diện ở trang mới **"Hồ sơ của tôi"**.

## 2. Mục tiêu / Ngoài phạm vi / Điều cấm

**Mục tiêu**
- Ảnh được lưu thật trên server, hiển thị ở mọi chỗ đang có bìa/avatar.
- Giữ đúng kiến trúc phân lớp: Core không phụ thuộc ASP.NET; logic có unit test bằng fake.

**Ngoài phạm vi**
- Sửa họ tên / email / SĐT / mật khẩu trên trang Hồ sơ (trang chỉ hiển thị các thông tin này).
- Admin/Thủ thư đổi ảnh hộ người khác; trang quản lý tài khoản.
- Cắt, resize, nén ảnh; ảnh mẫu trong `DbSeeder`.
- Lưu ảnh lên cloud hoặc trong DB.

**Điều cấm (dù chạy được vẫn coi là hỏng)**
- Tin tên file / đuôi file / Content-Type do người dùng gửi để quyết định định dạng hoặc đường dẫn lưu.
- Nhận SVG/HTML (nguy cơ XSS khi phục vụ dưới cùng origin).
- Để lại file mồ côi khi thay ảnh, hoặc DB trỏ tới file không tồn tại khi lưu DB lỗi.
- Đưa ảnh người dùng tải lên vào git.

## 3. Ràng buộc

- .NET 8, ASP.NET Core MVC, EF Core + SQL Server; cột DB đặt tên tiếng Việt (`AnhBia`, `AnhDaiDien`).
- Mọi POST có antiforgery (filter toàn cục đã bật).
- Chỉ nhận **JPG, PNG, WebP**, tối đa **2 MB**.

## 4. Các hướng đã cân nhắc

| Hướng | Đánh đổi | Kết quả |
|---|---|---|
| **A. File trên ổ đĩa (`wwwroot/uploads`), DB lưu đường dẫn** | Đơn giản, hợp với cột `AnhBia varchar(255)` sẵn có, static files phục vụ nhanh. Ảnh không nằm trong backup DB — chuyển máy demo phải chép thư mục `uploads`. | **Được chọn** |
| B. Lưu `varbinary` trong DB + endpoint trả ảnh | Một nguồn dữ liệu duy nhất, nhưng DB phình, phải đổi kiểu cột, thêm controller + cache. | Loại |
| C. Cloud (Azure Blob, Cloudinary) | Cần tài khoản, khóa bí mật; quá tầm đồ án. | Loại |

## 5. Thiết kế

### 5.1 Core (`LUMS.Core`)

- `Dtos/ImageUpload.cs` — `record ImageUpload(Stream Content, long Length)`. Controller tạo từ `IFormFile`;
  Core không biết `IFormFile`. Tên file gốc **không** được truyền vào.
- `Services/ImageValidator.cs` (static) — kiểm tra `Length` (0 < len ≤ 2 MB) và **chữ ký đầu file**:
  JPG `FF D8 FF`, PNG `89 50 4E 47 0D 0A 1A 0A`, WebP `RIFF????WEBP`. Trả về đuôi chuẩn (`.jpg`/`.png`/`.webp`);
  sai thì ném `DomainException` với thông báo tiếng Việt ("Ảnh phải là JPG, PNG hoặc WebP.", "Ảnh tối đa 2 MB.").
  Sau khi đọc chữ ký phải đưa stream về đầu (hoặc đọc header vào buffer rồi ghép lại).
- `Interfaces/Common/IFileStorage.cs`:
  ```csharp
  Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct); // trả URL tương đối "/uploads/{folder}/{guid}{ext}"
  Task DeleteAsync(string? url, CancellationToken ct); // bỏ qua null, URL ngoài /uploads, hoặc file không tồn tại
  ```
- `Account.AvatarImage` (`string?`) — cột mới `AnhDaiDien varchar(255)`.
- `IProfileService` / `ProfileService`:
  - `GetAsync(accountId)` → `ProfileDto(FullName, Email, Code, PhoneNumber, Role, ReaderType, AvatarImage, CreatedAt)`.
  - `UpdateAvatarAsync(accountId, ImageUpload)` → trả URL mới.
  - `RemoveAvatarAsync(accountId)`.
- `BookService`: `CreateBookAsync(request, ImageUpload? cover, ct)` và `UpdateBookAsync(id, request, ImageUpload? cover, ct)`;
  `UpdateBookRequest` thêm `bool RemoveCover`. Có ảnh mới thì thay; `RemoveCover` (không kèm ảnh mới) thì gỡ.
- **Thứ tự an toàn khi đổi ảnh** (dùng chung cho sách và avatar):
  1. validate → 2. `SaveAsync` file mới → 3. gán URL vào entity → 4. `SaveChangesAsync`;
     nếu bước 4 ném lỗi thì `DeleteAsync(file mới)` rồi ném tiếp → 5. thành công thì `DeleteAsync(file cũ)`.
  Validate toàn bộ dữ liệu form (tên sách, ISBN trùng…) **trước** khi lưu file để form lỗi không sinh file rác.
- DTO thêm field: `CirculationReaderDto.AvatarImage`, `LoanDto.CoverImage` (để ô `.thumb` trong "Sách đang mượn" hiện bìa).

### 5.2 Infrastructure (`LUMS.Infrastructure`)

- `Services/LocalFileStorage.cs` cài `IFileStorage`. Nhận `FileStorageOptions { string RootPath; string RequestPath = "/uploads"; }`;
  tên file `Guid.NewGuid():N + ext`; tạo thư mục nếu chưa có. `DeleteAsync` chỉ xóa khi URL bắt đầu bằng `RequestPath`
  và đường dẫn đã chuẩn hóa vẫn nằm trong `RootPath` (chặn path traversal).
- `AccountConfiguration`: `AvatarImage` → `AnhDaiDien`, `HasMaxLength(255)`, `IsUnicode(false)`.
- Migration `AddAccountAvatar`.

### 5.3 Web (`LUMS.Web`)

- `Program.cs`: cấu hình `FileStorageOptions.RootPath = Path.Combine(env.WebRootPath, "uploads")`.
- `.gitignore`: thêm `src/LUMS.Web/wwwroot/uploads/`.
- **Claim avatar**: thêm `LumsClaimTypes.Avatar = "lums:avatar"` khi đăng nhập; extension `User.GetAvatarUrl()`.
  Sau khi đổi/gỡ ảnh, đăng nhập lại cookie với claim mới, **giữ nguyên `AuthenticationProperties`** cũ
  (lấy từ `HttpContext.AuthenticateAsync()`) để không mất "Ghi nhớ đăng nhập".
- Partial `Views/Shared/_Avatar.cshtml` (model: url, tên, cỡ) — có ảnh thì `<img class="avatar …">`, không thì chữ viết tắt
  như cũ. Dùng ở `_UserMenu`, `_ReaderLayout`, `Staff/Circulation`.
- `ProfileController` (`[Authorize]`, mọi vai trò):
  - `GET /Profile` — trang "Hồ sơ của tôi": avatar lớn, thông tin chỉ đọc, form tải ảnh (`enctype="multipart/form-data"`,
    `accept="image/jpeg,image/png,image/webp"`), nút "Gỡ ảnh" khi đang có ảnh.
  - `POST /Profile/Avatar`, `POST /Profile/RemoveAvatar` — PRG, thông báo qua `TempData["Flash"]`/`["Error"]`.
  - `[RequestSizeLimit]` ~3 MB cho action upload (lớp chặn sớm; giới hạn 2 MB thật nằm ở Core).
  - Layout: Độc giả dùng `_ReaderLayout` (mục "Thông tin cá nhân (sắp có)" ở sidebar trở thành link thật);
    Thủ thư/Admin dùng layout staff hiện có.
- `_UserMenu`: thêm link "Hồ sơ của tôi" cho mọi vai trò.
- Hộp thoại sách (`_BookDialog`, `Staff/Books`, `site.js`): form đổi sang multipart; thêm ô chọn ảnh bìa,
  ảnh xem trước (bìa hiện tại khi sửa — thêm `data-cover` vào nút sửa), checkbox "Gỡ ảnh bìa" khi đang có ảnh.
  `StaffController.CreateBook/UpdateBook` nhận thêm `IFormFile? coverFile`. Khi form báo lỗi, file đã chọn
  sẽ mất (trình duyệt không cho điền lại) — chấp nhận, hiện thông báo lỗi như hiện tại.

```
Hồ sơ của tôi
┌──────────────────────────────────────────────┐
│  (ảnh 96px)   Nguyễn Văn A                    │
│               MSSV: SV001 · Độc giả            │
│  [Chọn ảnh…] [Lưu ảnh]   [Gỡ ảnh]             │
│  JPG, PNG hoặc WebP, tối đa 2 MB.             │
├──────────────────────────────────────────────┤
│  Email        a@lums.edu.vn                    │
│  Điện thoại   0901…                            │
│  Loại độc giả Sinh viên                        │
│  Ngày tạo     04/11/2026                       │
└──────────────────────────────────────────────┘
```

### 5.4 Kiểm thử

- `ImageValidatorTests`: JPG/PNG/WebP hợp lệ; GIF/SVG/text bị từ chối; file rỗng; > 2 MB; đuôi giả (PNG đổi tên .jpg vẫn ra `.png`).
- `ProfileServiceTests` (với `FakeFileStorage` ghi nhận Save/Delete): đổi ảnh xóa ảnh cũ; gỡ ảnh; tài khoản không tồn tại;
  SaveChanges lỗi → file mới bị xóa, URL cũ giữ nguyên.
- `BookServiceTests`: tạo sách kèm bìa; sửa thay bìa xóa file cũ; `RemoveCover`; lỗi validate thì **không** gọi `SaveAsync`.
- Chạy thử thủ công: upload thật ở cả hai màn hình, kiểm tra file xuất hiện/biến mất trong `wwwroot/uploads`.

## 6. Quyết định do người xây tự chọn (đã ghi lại)

- Tên route `/Profile`, tên lớp, CSS chi tiết, kích thước avatar trên trang hồ sơ.
- Không ghi `SystemLog` khi đổi avatar/bìa (các thao tác sửa sách hiện cũng không ghi log).
- Không giới hạn kích thước pixel (không thêm thư viện xử lý ảnh); CSS `object-fit: cover` lo phần hiển thị.
