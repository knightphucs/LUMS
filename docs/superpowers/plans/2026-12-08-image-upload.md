# Tải lên ảnh bìa sách và ảnh đại diện — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Thủ thư gắn ảnh bìa khi Thêm/Sửa sách; mọi người dùng tự đổi/gỡ ảnh đại diện ở trang "Hồ sơ của tôi".

**Architecture:** File lưu ở `wwwroot/uploads/{books|avatars}` qua `IFileStorage` (Core) / `LocalFileStorage` (Infrastructure); DB chỉ lưu URL tương đối. Kiểm tra định dạng bằng chữ ký file trong Core (`ImageValidator`). Web chuyển `IFormFile` → `ImageUpload`.

**Tech Stack:** .NET 8, ASP.NET Core MVC, EF Core 8 + SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-08-image-upload-design.md`

## Global Constraints

- Chỉ JPG (`FF D8 FF`), PNG (`89 50 4E 47 0D 0A 1A 0A`), WebP (`RIFF....WEBP`); tối đa 2 MB (`2 * 1024 * 1024` byte).
- Thông báo lỗi: "Vui lòng chọn một tệp ảnh.", "Ảnh tối đa 2 MB.", "Ảnh phải là JPG, PNG hoặc WebP."
- Tên file `{Guid:N}{ext}`, đuôi lấy từ chữ ký file, không từ tên file người dùng.
- URL lưu DB dạng `/uploads/books/…` và `/uploads/avatars/…`; cột `AnhBia`, `AnhDaiDien` `varchar(255)` null.
- Thứ tự đổi ảnh: validate → Save file mới → gán → SaveChanges (lỗi ⇒ Delete file mới, ném tiếp) → Delete file cũ.
- `wwwroot/uploads/` không vào git.

## Review Focus

- Form sách không hợp lệ (thiếu tên, ISBN trùng) kèm ảnh ⇒ không được tạo file rác (test trong Task 3).
- `SaveChanges` lỗi khi đổi avatar ⇒ file mới bị xóa, URL cũ giữ nguyên (Task 4).
- URL độc hại như `/uploads/../appsettings.json` hoặc URL ngoài `/uploads` truyền vào `DeleteAsync` ⇒ không xóa gì (Task 2).
- File PNG đổi tên `.jpg`, hoặc file text đổi tên `.png` ⇒ lưu đúng `.png` / bị từ chối (Task 1).
- Sau khi đổi avatar, header hiện ảnh mới ngay mà không phải đăng nhập lại, và "Ghi nhớ đăng nhập" không bị mất (Task 5, kiểm tra tay).

---

### Task 1: ImageUpload, ImageValidator, IFileStorage

**Files:**
- Create: `src/LUMS.Core/Dtos/ImageUpload.cs`, `src/LUMS.Core/Services/ImageValidator.cs`, `src/LUMS.Core/Interfaces/Common/IFileStorage.cs`
- Create: `tests/LUMS.Tests/Fakes/FakeFileStorage.cs`, `tests/LUMS.Tests/ImageValidatorTests.cs`

**Interfaces — Produces:**
- `record ImageUpload(Stream Content, long Length)`
- `static class ImageValidator { const long MaxBytes = 2*1024*1024; static string Validate(ImageUpload? image) }` → trả `".jpg" | ".png" | ".webp"`, ném `DomainException`; đưa `Content.Position` về 0 nếu stream seekable.
- `interface IFileStorage { Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default); Task DeleteAsync(string? url, CancellationToken ct = default); }`
- `static class ImageFolders { const string Books = "books"; const string Avatars = "avatars"; }` (cùng file `IFileStorage.cs`)
- `FakeFileStorage`: `List<string> Saved`, `List<string> Deleted`, `Files` (URL đang tồn tại); `SaveAsync` trả `/uploads/{folder}/fake{n}{ext}`.

- [ ] Test: `Validate_Jpeg/Png/Webp_ReturnsExtension`, `Validate_PngNamedJpg_ReturnsPng` (chỉ bytes quyết định), `Validate_Gif/Svg/Text_Throws("Ảnh phải là JPG, PNG hoặc WebP.")`, `Validate_Null_or_Empty_Throws("Vui lòng chọn một tệp ảnh.")`, `Validate_TooLarge_Throws("Ảnh tối đa 2 MB.")` (Length = MaxBytes+1), `Validate_RewindsStream` (Position == 0 sau validate).
- [ ] Chạy `dotnet test --filter ImageValidatorTests` → FAIL (chưa có lớp).
- [ ] Cài đặt. Đọc tối đa 12 byte đầu.
- [ ] Chạy lại → PASS. Commit `[IMG] Core: ImageValidator + IFileStorage`.

### Task 2: LocalFileStorage + đăng ký DI

**Files:**
- Create: `src/LUMS.Infrastructure/Services/LocalFileStorage.cs` (kèm `FileStorageOptions { string RootPath; string RequestPath = "/uploads"; }`)
- Modify: `src/LUMS.Infrastructure/DependencyInjection.cs` (đăng ký singleton `IFileStorage`), `src/LUMS.Web/Program.cs` (`services.Configure<FileStorageOptions>` với `RootPath = Path.Combine(env.WebRootPath, "uploads")`), `.gitignore` (+`src/LUMS.Web/wwwroot/uploads/`)
- Modify: `tests/LUMS.Tests/LUMS.Tests.csproj` (+ProjectReference Infrastructure); Create `tests/LUMS.Tests/LocalFileStorageTests.cs`

**Interfaces — Consumes:** `IFileStorage` (Task 1). Ctor `LocalFileStorage(IOptions<FileStorageOptions> options)`.

- [ ] Test (thư mục tạm): `Save_WritesFileAndReturnsUrl` (URL bắt đầu `/uploads/books/`, đuôi `.png`, file tồn tại, nội dung đúng); `Delete_RemovesFile`; `Delete_NullOrMissing_NoThrow`; `Delete_OutsideUploads_DoesNothing` (`/css/site.css`), `Delete_PathTraversal_DoesNothing` (`/uploads/../secret.txt` với file `secret.txt` cạnh RootPath vẫn còn).
- [ ] FAIL → cài đặt (chuẩn hóa bằng `Path.GetFullPath`, chỉ xóa khi nằm trong RootPath) → PASS. Commit `[IMG] Infrastructure: LocalFileStorage`.

### Task 3: Ảnh bìa trong BookService

**Files:** Modify `src/LUMS.Core/Services/BookService.cs`, `src/LUMS.Core/Interfaces/Services/IBookService.cs`, `src/LUMS.Core/Dtos/BookDtos.cs`, `tests/LUMS.Tests/BookServiceTests.cs`

**Interfaces — Produces:**
- Ctor `BookService(IBookRepository, IUnitOfWork, IClock, IFileStorage)`
- `Task<int> CreateBookAsync(CreateBookRequest request, ImageUpload? cover = null, CancellationToken ct = default)`
- `Task UpdateBookAsync(int id, UpdateBookRequest request, ImageUpload? cover = null, CancellationToken ct = default)`
- `UpdateBookRequest.RemoveCover` (`bool`); `BookSummaryDto` đã có `CoverImage` — giữ nguyên.

Đặt helper đổi ảnh dùng chung (Task 4 dùng lại): `static class ImageReplacer { static Task<string?> ReplaceAsync(IFileStorage, IUnitOfWork, string folder, string? oldUrl, ImageUpload? newImage, bool remove, Action<string?> assign, CancellationToken) }` trong `src/LUMS.Core/Services/ImageReplacer.cs` — thực hiện đúng thứ tự trong Global Constraints, gọi `SaveChangesAsync` bên trong. Validate ảnh bằng `ImageValidator` **trước** mọi thay đổi entity.

- [ ] Test: `CreateBook_WithCover_SavesFileAndSetsCoverImage`; `CreateBook_InvalidForm_WithCover_DoesNotSaveFile` (Title rỗng); `CreateBook_DuplicateIsbn_WithCover_DoesNotSaveFile`; `CreateBook_InvalidImage_Throws_AndNothingSaved` (`_uow.SaveCount == 0`); `UpdateBook_NewCover_ReplacesAndDeletesOld`; `UpdateBook_RemoveCover_ClearsAndDeletesOld`; `UpdateBook_NoCoverNoRemove_KeepsCover`.
- [ ] FAIL → cài đặt; cập nhật `CreateSut()` truyền `FakeFileStorage` → toàn bộ `BookServiceTests` PASS. Commit `[IMG] Ảnh bìa trong BookService`.

### Task 4: Account.AvatarImage, migration, ProfileService

**Files:**
- Modify: `src/LUMS.Core/Entities/Account.cs` (+`string? AvatarImage`), `src/LUMS.Infrastructure/Data/Configurations/AccountConfiguration.cs` (`AnhDaiDien`, 255, non-unicode)
- Create: migration `AddAccountAvatar` (`dotnet ef migrations add AddAccountAvatar -p src/LUMS.Infrastructure -s src/LUMS.Web -o Data/Migrations`)
- Create: `src/LUMS.Core/Dtos/ProfileDtos.cs`, `src/LUMS.Core/Interfaces/Services/IProfileService.cs`, `src/LUMS.Core/Services/ProfileService.cs`; register in `src/LUMS.Core/DependencyInjection.cs`
- Create: `tests/LUMS.Tests/ProfileServiceTests.cs`; Modify `tests/LUMS.Tests/Fakes/FakeUnitOfWork.cs` (+`Exception? ThrowOnSave`)

**Interfaces — Produces:**
- `record ProfileDto(int Id, string FullName, string Email, string Code, string? PhoneNumber, Role Role, ReaderType? ReaderType, string? AvatarImage, DateTime CreatedAt)`
- `IProfileService { Task<ProfileDto> GetAsync(int accountId, CancellationToken ct = default); Task<string> UpdateAvatarAsync(int accountId, ImageUpload image, CancellationToken ct = default); Task RemoveAvatarAsync(int accountId, CancellationToken ct = default); }` — không tìm thấy ⇒ `NotFoundException("Không tìm thấy tài khoản.")`.

- [ ] Test: `Get_ReturnsProfile`; `Get_Unknown_ThrowsNotFound`; `UpdateAvatar_SetsUrl_DeletesOld`; `UpdateAvatar_InvalidImage_Throws_NoSave`; `UpdateAvatar_SaveChangesFails_DeletesNewFile_KeepsOldUrl`; `RemoveAvatar_ClearsAndDeletesFile`; `RemoveAvatar_NoAvatar_NoDelete`.
- [ ] FAIL → cài đặt (dùng `ImageReplacer`) → PASS. Thêm migration, `dotnet build` sạch. Commit `[IMG] Ảnh đại diện: entity, migration, ProfileService`.

### Task 5: Trang "Hồ sơ của tôi" + avatar ở mọi nơi

**Files:**
- Create: `src/LUMS.Web/Controllers/ProfileController.cs`, `src/LUMS.Web/Views/Profile/Index.cshtml`, `src/LUMS.Web/Views/Shared/_Avatar.cshtml`, `src/LUMS.Web/Models/AvatarViewModel.cs`, `src/LUMS.Web/Security/AuthCookie.cs`
- Modify: `LumsClaimTypes.cs` (+`Avatar = "lums:avatar"`), `LumsClaimsExtensions.cs` (+`GetAvatarUrl()`), `AccountController.Login` (dựng principal qua `AuthCookie`), `Core/Dtos/AuthDtos.cs` nếu user DTO cần `AvatarImage`, `_UserMenu.cshtml` (avatar + link "Hồ sơ của tôi"), `_ReaderLayout.cshtml` (avatar + link "Thông tin cá nhân"), `Staff/Circulation.cshtml` (avatar Độc giả), `Core/Dtos/LoanDtos.cs` (`CirculationReaderDto` thêm `string? AvatarImage = null` cuối; `LoanDto` thêm `string? CoverImage = null` cuối), `LoanService` (điền 2 field), `Reader/MyLoans.cshtml` (ô `.thumb` hiện bìa), `wwwroot/css/site.css` (`img.avatar`, `.thumb img`, trang hồ sơ).

**Interfaces:**
- `AuthCookie.BuildPrincipal(int id, string fullName, string role, string code, string? avatarUrl) : ClaimsPrincipal`
- `AvatarViewModel(string? Url, string FullName, string? CssClass)`; partial render `<img class="avatar …" src alt="">` hoặc chữ viết tắt (`DisplayText.Initials`).
- `ProfileController` `[Authorize]`: `GET /Profile` (Index), `POST /Profile/Avatar(IFormFile? avatar)` `[RequestSizeLimit(3_000_000)]`, `POST /Profile/RemoveAvatar`. Sau đổi/gỡ: `AuthenticateAsync()` lấy `Properties`, `SignInAsync` principal mới với cùng `Properties`. PRG, `TempData["Flash"]` "Đã cập nhật ảnh đại diện." / "Đã gỡ ảnh đại diện.", lỗi `TempData["Error"]`.
- View chọn layout: Độc giả `_ReaderLayout`, khác dùng layout staff (theo cách `_ViewStart` của Staff).

- [ ] `dotnet build` sạch, `dotnet test` PASS.
- [ ] Chạy app, đăng nhập Độc giả: tải ảnh PNG → header/sidebar đổi ngay; tải file .txt → báo lỗi; gỡ ảnh → về chữ viết tắt; file tương ứng xuất hiện/biến mất trong `wwwroot/uploads/avatars`. Lặp với tài khoản Thủ thư; kiểm tra màn hình quầy hiện avatar Độc giả.
- [ ] Commit `[IMG] Trang Hồ sơ của tôi + hiển thị avatar`.

### Task 6: Ảnh bìa trong hộp thoại Thêm/Sửa sách

**Files:** Modify `src/LUMS.Web/Views/Staff/_BookDialog.cshtml` (multipart, `<input type="file" name="coverFile" accept="image/jpeg,image/png,image/webp">`, `<img data-cover-preview>`, checkbox `RemoveCover` chỉ hiện khi sửa sách có bìa), `src/LUMS.Web/Views/Staff/Books.cshtml` (+`data-cover="@b.CoverImage"` ở nút sửa), `src/LUMS.Web/wwwroot/js/site.js` (điền preview khi mở sửa; xem trước file mới chọn bằng `URL.createObjectURL`; reset khi Thêm mới), `src/LUMS.Web/Controllers/StaffController.cs` (`CreateBook(CreateBookRequest, IFormFile? coverFile, ct)`, `UpdateBook(int, UpdateBookRequest, IFormFile? coverFile, ct)`, `[RequestSizeLimit(3_000_000)]`; helper `ToUpload(IFormFile?) → ImageUpload?` đặt ở `src/LUMS.Web/Presentation/FormFileExtensions.cs`, dùng chung với Task 5).

- [ ] `dotnet build` + `dotnet test` PASS.
- [ ] Chạy app bằng Thủ thư: thêm sách kèm bìa → thẻ sách/chi tiết hiện ảnh; sửa đổi bìa → file cũ bị xóa; tích "Gỡ ảnh bìa" → về ảnh thay thế; thêm sách trùng ISBN kèm ảnh → không có file mới trong `uploads/books`.
- [ ] Commit `[IMG] Ảnh bìa trong hộp thoại sách`.

### Task 7: Hoàn tất

- [ ] Cập nhật README (mục tính năng + ghi chú chép thư mục `wwwroot/uploads` khi đổi máy demo, lệnh `dotnet ef database update`).
- [ ] `dotnet build` không cảnh báo mới, `dotnet test` PASS; review toàn nhánh; commit.
