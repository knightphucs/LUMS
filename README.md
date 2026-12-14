# LUMS Demo — Hệ thống Quản lý Thư viện Đại học (ULMS)

Dự án mẫu để **demo mã nguồn** cho môn *Phát triển dự án phần mềm* — Nhóm 14.
Công nghệ đã chốt: **ASP.NET Core MVC · SQL Server · kiến trúc MVC · 4 pattern: MVC, Repository, Dependency Injection, Dependency Inversion**.

> **Trạng thái:** đã build và chạy thử trên .NET 8 + SQL Server 2022 (Docker): `dotnet build` không lỗi/không cảnh báo, `dotnet test` đạt 179/179 (sau khi thêm tải ảnh). Vẫn nên chạy lại `dotnet build` và `dotnet test` (mục 2) trên máy demo trước buổi trình bày.

---

## 1. Dự án có gì

| Hạng mục (yêu cầu của cô) | Nằm ở đâu |
|---|---|
| **Layout** theo wireframe Figma | `src/LUMS.Web/Views/Shared/` — 4 layout: `_PublicLayout`, `_ReaderLayout` (lồng trong Public), `_StaffLayout`, `_AuthLayout`; CSS tại `wwwroot/css/site.css` (token màu/Inter/lưới 8pt lấy từ Figma và chuyên đề UI/UX) |
| **Màn hình** | Landing `/` · OPAC `/Books` · Chi tiết sách `/Books/Details/{id}` · Đăng nhập `/Account/Login` · 403 · Sách đang mượn `/Reader/MyLoans` · Lịch sử mượn `/Reader/History` · Đặt trước `/Reader/Reservations` · Dashboard Admin `/Admin/Dashboard` · Quản lý tài khoản `/Admin/Accounts` · Nhật ký hệ thống `/Admin/SystemLog` · Quản lý kho sách `/Staff/Books` · Mượn/Trả tại quầy `/Staff/Circulation` · Danh sách khoản mượn `/Staff/Loans` · Phiếu phạt `/Staff/Fines` · thanh tab di động (≤ 768px) |
| **Controller trang web** | `src/LUMS.Web/Controllers/` — `Home`, `Books`, `Account`, `Reader`, `Staff`, `Admin`; ViewModel ở `Models/`, View ở `Views/<Controller>/<Action>.cshtml` |
| **API (REST)** | `src/LUMS.Web/Controllers/Api/` — tài liệu Swagger tại `/swagger` (chỉ bật ở môi trường Development, không có link trên giao diện) |
| **CSDL SQL Server** | `src/LUMS.Infrastructure/Data/` — ánh xạ đúng tên bảng/cột trong ERD (Chuyên đề 2), dữ liệu mẫu ở `DbSeeder.cs` |
| **Nghiệp vụ** | `src/LUMS.Core/` — Entity, Service, interface Repository (không phụ thuộc EF Core/ASP.NET) |
| **Kiểm thử đơn vị** | `tests/LUMS.Tests/` — chạy bằng Repository giả, không cần SQL Server |

### API hiện có

| Phương thức | Đường dẫn | Quyền | Use case |
|---|---|---|---|
| GET | `/api/books?keyword=&category=&author=&inStock=&page=&pageSize=` | Công khai | UC-01-01 |
| GET | `/api/books/{id}` | Công khai | UC-01-02 |
| GET | `/api/books/filters` | Công khai | UC-01-01 |
| GET | `/api/loans/mine` | Độc giả | UC-01-03 |
| POST | `/api/loans/{id}/renew` | Độc giả (cần header `X-CSRF-TOKEN`) | UC-01-04 |

Mã lỗi: `409` vi phạm quy tắc nghiệp vụ (quá hạn / có người đặt trước), `404` không tìm thấy, `403` sai chủ sở hữu hoặc sai vai trò, `401` chưa đăng nhập. Nội dung lỗi theo chuẩn ProblemDetails (RFC 7807).

### Đã có sau Sprint 2

- **Khóa đăng nhập:** nhập sai mật khẩu 5 lần thì tài khoản bị tạm khóa 15 phút (kể cả khi sau đó nhập đúng); trang đăng nhập báo số phút còn lại. Đăng nhập đúng hoặc hết hạn khóa thì bộ đếm được xóa.
- **Nhật ký truy cập trái phép:** vào trang/API không đủ quyền thì ghi một dòng "Truy cập trái phép: <đường dẫn>" vào *Nhật ký hệ thống* (hiện ở Dashboard Admin).
- **Trang 403 theo vai trò:** có nút điều hướng về đúng trang chính của vai trò đang đăng nhập (Độc giả → OPAC, Thủ thư → Quản lý kho sách, Admin → Dashboard).
- **Đăng xuất an toàn:** đăng xuất chỉ nhận POST kèm token CSRF; các trang cần đăng nhập trả `Cache-Control: no-store` nên bấm Back sau khi đăng xuất không còn thấy dữ liệu cũ.
- **Cấu hình quy định:** thêm *Số lượt đặt trước tối đa*; ô để trống hoặc giá trị ngoài khoảng cho phép đều bị từ chối và báo lỗi tiếng Việt dưới đúng ô; mỗi lần lưu thêm một dòng cấu hình mới và một dòng nhật ký.
- **Quản lý kho sách** (`/Staff/Books`): thêm đầu sách mới (kèm số bản sao), sửa thông tin sách, thêm bản sao; nếu ISBN đã có thì hiện hộp gộp để thêm bản sao vào đầu sách cũ thay vì tạo trùng.

---

### Ảnh bìa sách và ảnh đại diện

- **Ảnh bìa:** hộp thoại Thêm/Sửa sách (`/Staff/Books`) có ô chọn ảnh, xem trước và tùy chọn *Gỡ ảnh bìa*. Bìa hiện ở thẻ sách, trang chi tiết và trang *Sách đang mượn*.
- **Hồ sơ của tôi** (`/Profile`, mọi vai trò, mở từ menu tài khoản): xem thông tin tài khoản, tự đổi/gỡ ảnh đại diện. Avatar hiện ở menu tài khoản, sidebar Độc giả và màn hình quầy Mượn/Trả.
- Chỉ nhận JPG, PNG, WebP, tối đa 2 MB; định dạng được kiểm tra bằng nội dung file (không tin đuôi file). File lưu ở `src/LUMS.Web/wwwroot/uploads/` với tên ngẫu nhiên; thay/gỡ ảnh thì file cũ bị xóa.
- Thư mục `uploads/` **không** nằm trong git: khi chuyển máy demo, chép kèm thư mục này cùng bản sao CSDL. Cột mới `TAI_KHOAN.AnhDaiDien` được thêm bằng migration `AddAccountAvatar` (tự áp khi chạy ở Development, hoặc `dotnet ef database update -p src/LUMS.Infrastructure -s src/LUMS.Web`).

## 2. Chạy dự án

**Yêu cầu:** .NET SDK 8.0 trở lên, và một SQL Server (Docker là nhanh nhất).

```bash
# 1) SQL Server bằng Docker
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Lums_Demo_2026!" \
  -p 1433:1433 --name lums-sql -d mcr.microsoft.com/mssql/server:2022-latest
#   Mac chip Apple Silicon: thêm --platform linux/amd64 và bật Rosetta trong Docker Desktop.

# 2) Build + test + chạy
dotnet build
dotnet test
dotnet run --project src/LUMS.Web --launch-profile http
```

Mở <http://localhost:5080>. Lần chạy đầu ở môi trường Development, ứng dụng **tự tạo CSDL `LUMS_Demo` và nạp dữ liệu mẫu** (`Database:AutoCreateAndSeed = true` trong `appsettings.Development.json`).
Dùng SQL Server khác? Sửa `ConnectionStrings:LumsDb` trong `src/LUMS.Web/appsettings.Development.json`.

Nếu dùng .NET SDK khác 8.0 (9, 10…): đổi `TargetFramework` trong `Directory.Build.props`.

### Tài khoản demo (mật khẩu chung `Lums@12345`)

| Vai trò | Đăng nhập bằng | Sau đăng nhập |
|---|---|---|
| Độc giả (Nguyễn Văn A) | `22300123` | Tra cứu; vào *Sách đang mượn* để thử gia hạn |
| Thủ thư (Trần Thị B) | `NV001` | Quản lý kho sách |
| Admin | `admin@lums.edu.vn` | Dashboard + cấu hình quy định |

### Kịch bản demo gợi ý (5 phút)

1. `/` → gõ từ khóa ở ô tìm nhanh → OPAC có lọc theo thể loại/tác giả/tình trạng, phân trang, huy hiệu Còn sách / Sắp hết / Hết sách.
2. Mở một sách → tab *Bản sao có sẵn*.
3. Đăng nhập Độc giả → *Sách đang mượn* có 3 trạng thái: **gia hạn được**, **bị chặn vì có người đặt trước**, **quá hạn (có tiền phạt)**. Bấm *Gia hạn* → gọi `POST /api/loans/{id}/renew`.
4. Gõ thẳng `/swagger` trên thanh địa chỉ (chỉ có ở Development) → thử `GET /api/books` và `POST /api/loans/{id}/renew` (Swagger tự gắn token CSRF).
5. Đăng nhập Admin → Dashboard; đổi *Số ngày mượn tối đa* → *Lưu cấu hình* → dòng mới xuất hiện ở *Nhật ký hệ thống*.
6. Vào `/Admin/Dashboard` bằng tài khoản Độc giả hoặc Thủ thư → trang **403**.

---

## 3. Áp dụng các chuyên đề

### 3.1 Kiến trúc (Chuyên đề 3) — ASP.NET Core MVC

```
LUMS.sln
├─ src/LUMS.Core            ← MODEL: Entities + quy tắc nghiệp vụ + Services + interface Repository
├─ src/LUMS.Infrastructure  ← cài đặt Repository bằng EF Core / SQL Server
├─ src/LUMS.Web             ← CONTROLLER (Controllers/) + VIEW (Views/) + ViewModel (Models/) + composition root
└─ tests/LUMS.Tests
```

Phụ thuộc chỉ đi một chiều: **Web → Core ← Infrastructure** (Core không biết ai).

Quy ước đặt file: **mỗi lớp/interface một file, tên file = tên lớp** (VD `BookService.cs`). Mọi interface của Core gom vào `Interfaces/` (`Common/`, `Repositories/`, `Services/`), lớp cài đặt nằm riêng. Ngoại lệ có chủ đích: các enum gom trong `Enums/Enums.cs`, exception trong `Exceptions/Exceptions.cs`, DTO gom theo nghiệp vụ trong `Dtos/*Dtos.cs`.

#### Cấu trúc thư mục chi tiết

```
LUMS-Demo/
├─ LUMS.sln
├─ Directory.Build.props                 ← cấu hình chung: net8.0, nullable, implicit usings
│
├─ src/LUMS.Core/                        ← MODEL (nghiệp vụ) — không phụ thuộc EF Core / ASP.NET
│  ├─ DependencyInjection.cs                AddCore(): đăng ký các Service
│  ├─ Entities/                          ← thực thể = bảng trong ERD, có quy tắc nghiệp vụ
│  │  ├─ Account.cs                         TAI_KHOAN
│  │  ├─ BookTitle.cs                       DAU_SACH
│  │  ├─ Copy.cs                            BAN_SAO
│  │  ├─ Loan.cs                            GIAO_DICH_MUON_TRA — Renew(), GetOverdueDays()…
│  │  ├─ Reservation.cs                     DAT_TRUOC
│  │  ├─ Fine.cs                            PHIEU_PHAT
│  │  ├─ PolicyConfiguration.cs             CAU_HINH_QUY_DINH
│  │  └─ SystemLog.cs                       NHAT_KY_HE_THONG
│  ├─ Enums/Enums.cs                     ← Role, CopyStatus, LoanStatus, ReservationStatus…
│  ├─ Exceptions/Exceptions.cs           ← DomainException (409), NotFoundException (404), ForbiddenException (403)
│  ├─ Dtos/                              ← dữ liệu trả ra cho tầng Web (gom theo nghiệp vụ)
│  │  ├─ BookDtos.cs                        BookSearchCriteria, PagedResult, BookSummaryDto, BookDetailDto…
│  │  ├─ LoanDtos.cs                        LoanDto, RenewLoanResult, ReservationDto
│  │  ├─ AdminDtos.cs                       AdminDashboardDto, PolicyDto, UpdatePolicyRequest…
│  │  ├─ AuthDtos.cs                        LoginResult, AuthenticatedUser
│  │  ├─ ProfileDtos.cs                     ProfileDto (trang Hồ sơ của tôi)
│  │  └─ ImageUpload.cs                     ảnh tải lên (Stream + kích thước), không phụ thuộc ASP.NET
│  ├─ Interfaces/                        ← TẤT CẢ interface của Core (Dependency Inversion) — cài đặt nằm ở Infrastructure / Services
│  │  ├─ Common/                         ← interface hạ tầng mà Core cần
│  │  │  ├─ IClock.cs
│  │  │  ├─ IFileStorage.cs                lưu/xóa file tải lên (ảnh bìa, ảnh đại diện)
│  │  │  ├─ IPasswordHasher.cs
│  │  │  └─ IUnitOfWork.cs
│  │  ├─ Repositories/                   ← interface Repository (cài đặt: Infrastructure/Repositories)
│  │  │  ├─ IRepository.cs                  interface chung: GetById / Add / Update / Remove
│  │  │  ├─ IBookRepository.cs
│  │  │  ├─ ILoanRepository.cs
│  │  │  ├─ IReservationRepository.cs
│  │  │  ├─ IAccountRepository.cs
│  │  │  ├─ IFineRepository.cs
│  │  │  ├─ IPolicyRepository.cs
│  │  │  └─ ISystemLogRepository.cs
│  │  └─ Services/                       ← interface Service — Controller chỉ biết tới các interface này
│  │     ├─ IAuthService.cs
│  │     ├─ IBookService.cs
│  │     ├─ ILoanService.cs
│  │     ├─ IReservationService.cs
│  │     ├─ IPolicyService.cs
│  │     ├─ IDashboardService.cs
│  │     └─ IProfileService.cs
│  └─ Services/                          ← nghiệp vụ theo use case (lớp cài đặt)
│     ├─ AuthService.cs                     UC-00-01 Đăng nhập
│     ├─ BookService.cs                     UC-01-01/02 Tra cứu, chi tiết sách
│     ├─ LoanService.cs                     UC-01-03/04 Sách đang mượn, gia hạn
│     ├─ ReservationService.cs              UC-01-05 Danh sách đặt trước
│     ├─ PolicyService.cs                   UC-03-02 Cấu hình quy định
│     ├─ DashboardService.cs                UC-03-03/04 Thống kê, nhật ký
│     ├─ ProfileService.cs                  Hồ sơ của tôi: xem thông tin, đổi/gỡ ảnh đại diện
│     ├─ ImageValidator.cs                  kiểm tra ảnh: JPG/PNG/WebP theo chữ ký file, tối đa 2 MB
│     └─ ImageReplacer.cs                   đổi/gỡ ảnh theo thứ tự an toàn (lưu file → DB → xóa file cũ)
│
├─ src/LUMS.Infrastructure/              ← cài đặt các interface của Core bằng EF Core + SQL Server
│  ├─ DependencyInjection.cs                AddInfrastructure(): đăng ký DbContext, Repository, UnitOfWork, IClock, IPasswordHasher
│  ├─ Data/
│  │  ├─ LumsDbContext.cs                   DbContext, 8 DbSet
│  │  ├─ DbSeeder.cs                        dữ liệu mẫu cho demo
│  │  └─ Configurations/                    ánh xạ bảng/cột theo ERD, mỗi bảng một file
│  │     ├─ AccountConfiguration.cs
│  │     ├─ BookTitleConfiguration.cs
│  │     ├─ CopyConfiguration.cs
│  │     ├─ LoanConfiguration.cs
│  │     ├─ ReservationConfiguration.cs
│  │     ├─ FineConfiguration.cs
│  │     ├─ PolicyConfigurationConfiguration.cs
│  │     └─ SystemLogConfiguration.cs
│  ├─ Repositories/
│  │  ├─ EfRepository.cs                    lớp cha chung, cài đặt IRepository<T>
│  │  ├─ BookRepository.cs
│  │  ├─ LoanRepository.cs
│  │  ├─ ReservationRepository.cs
│  │  ├─ AccountRepository.cs
│  │  ├─ FineRepository.cs
│  │  ├─ PolicyRepository.cs
│  │  └─ SystemLogRepository.cs
│  └─ Services/
│     ├─ UnitOfWork.cs                      IUnitOfWork → DbContext.SaveChangesAsync (một giao dịch)
│     ├─ SystemClock.cs                     IClock → giờ hệ thống
│     ├─ IdentityPasswordHasher.cs          IPasswordHasher → băm mật khẩu của ASP.NET Identity
│     └─ LocalFileStorage.cs                IFileStorage → lưu file vào wwwroot/uploads (tên ngẫu nhiên)
│
├─ src/LUMS.Web/                         ← CONTROLLER + VIEW + ViewModel + composition root
│  ├─ Program.cs                            cấu hình MVC, cookie auth, CSRF, Swagger (chỉ Development), seed CSDL
│  ├─ appsettings.json / appsettings.Development.json   chuỗi kết nối, bật tự tạo CSDL khi Development
│  ├─ Properties/launchSettings.json        profile chạy (http://localhost:5080)
│  ├─ Controllers/                       ← CONTROLLER trang web (trả về HTML)
│  │  ├─ HomeController.cs                  /, /Error
│  │  ├─ BooksController.cs                 /Books, /Books/Details/{id}
│  │  ├─ AccountController.cs               /Account/Login, /Account/Logout, /Account/Forbidden
│  │  ├─ ReaderController.cs                /Reader/MyLoans                              [Độc giả]
│  │  ├─ ProfileController.cs               /Profile, POST /Profile/Avatar, /Profile/RemoveAvatar [mọi vai trò]
│  │  ├─ StaffController.cs                 /Staff/Books                                 [Thủ thư, Admin]
│  │  ├─ AdminController.cs                 /Admin/Dashboard, POST /Admin/SavePolicy     [Admin]
│  │  └─ Api/                            ← REST API (trả về JSON)
│  │     ├─ ApiExceptionFilterAttribute.cs  exception nghiệp vụ → ProblemDetails 409/404/403
│  │     ├─ BooksApiController.cs           /api/books…
│  │     └─ LoansApiController.cs           /api/loans/mine, /api/loans/{id}/renew   [Độc giả]
│  ├─ Models/                            ← ViewModel: dữ liệu đã gom sẵn cho từng View
│  │  ├─ ErrorViewModel.cs                  Home/Error
│  │  ├─ BookSearchViewModel.cs             Books/Index và Staff/Books
│  │  ├─ BookFiltersViewModel.cs            View Component BookFilters
│  │  ├─ PagerViewModel.cs                  partial _Pager
│  │  ├─ LoginViewModel.cs                  Account/Login (có kiểm tra dữ liệu nhập)
│  │  ├─ MyLoansViewModel.cs                Reader/MyLoans
│  │  ├─ DashboardViewModel.cs              Admin/Dashboard
│  │  └─ PolicyForm.cs                      form cấu hình quy định trên Dashboard
│  ├─ ViewComponents/                    ← khối giao diện TỰ lấy dữ liệu từ Service (Controller không cần nạp sẵn)
│  │  ├─ BookFiltersViewComponent.cs        <vc:book-filters /> ô lọc Thể loại/Tác giả/Tình trạng (Books/Index, Staff/Books)
│  │  └─ LatestBooksViewComponent.cs        <vc:latest-books take="4" /> lưới "Sách mới cập nhật" (Home/Index)
│  ├─ Views/                             ← VIEW: Views/<Controller>/<Action>.cshtml
│  │  ├─ _ViewImports.cshtml                using + tag helper dùng chung
│  │  ├─ _ViewStart.cshtml                  layout mặc định: _PublicLayout
│  │  ├─ Home/        Index.cshtml, Error.cshtml
│  │  ├─ Books/       Index.cshtml, Details.cshtml
│  │  ├─ Account/     Login.cshtml, Forbidden.cshtml, _ViewStart.cshtml (→ _AuthLayout)
│  │  ├─ Reader/      MyLoans.cshtml, _ViewStart.cshtml (→ _ReaderLayout)
│  │  ├─ Staff/       Books.cshtml, _BookDialog.cshtml (partial riêng của trang), _ViewStart.cshtml (→ _StaffLayout)
│  │  ├─ Admin/       Dashboard.cshtml, _ViewStart.cshtml (→ _StaffLayout)
│  │  │               + partial riêng của Dashboard: _StatRow, _MonthlyChart, _RecentAccounts, _PolicyForm, _SystemLog
│  │  └─ Shared/                         ← dùng chung cho nhiều trang
│  │     ├─ _Head.cshtml                    phần <head> dùng chung cho cả 3 layout (title, font, CSS)
│  │     ├─ _PublicLayout.cshtml            khung trang công khai: thanh trên, footer, tab di động
│  │     ├─ _ReaderLayout.cshtml            lồng trong Public, thêm menu bên của Độc giả
│  │     ├─ _StaffLayout.cshtml             khung trang nhân viên (dùng chung cho Staff và Admin)
│  │     ├─ _AuthLayout.cshtml              khung trang đăng nhập
│  │     ├─ _UserMenu.cshtml                menu tài khoản (partial)
│  │     ├─ _BookCard.cshtml                thẻ sách (partial)
│  │     ├─ _Pager.cshtml                   phân trang (partial)
│  │     ├─ _FormErrors.cshtml              lỗi chung của form (Login, cấu hình quy định)
│  │     ├─ _StatusPage.cshtml              trang 403/404/500 (Account/Forbidden, Home/Error)
│  │     ├─ _Scripts.cshtml                 vùng toast + site.js, đặt cuối <body> của cả 3 layout
│  │     └─ Components/                  ← View của View Component: Components/<Tên>/Default.cshtml
│  │        ├─ BookFilters/Default.cshtml
│  │        └─ LatestBooks/Default.cshtml
│  ├─ Security/                          ← phân quyền và thông tin người đăng nhập
│  │  ├─ AppRoles.cs                        hằng số vai trò: Reader, Librarian, Admin, Staff
│  │  ├─ LumsClaimTypes.cs                  claim riêng (mã SV/NV)
│  │  ├─ LumsClaimsExtensions.cs            User.GetAccountId(), GetFullName(), IsStaff()…
│  │  └─ RoleHome.cs                        trang chuyển tới sau đăng nhập theo vai trò
│  ├─ Presentation/
│  │  ├─ DisplayText.cs                     đổi enum → chữ tiếng Việt + màu huy hiệu, định dạng tiền/ngày
│  │  └─ NavExtensions.cs                   ViewContext.ActiveClass("Books") → "is-active" cho menu trong layout
│  └─ wwwroot/
│     ├─ css/site.css                       giao diện theo Figma
│     └─ js/site.js                         toast, tab, hộp thoại, nút Gia hạn (gọi API)
│
└─ tests/LUMS.Tests/                     ← kiểm thử đơn vị, không cần SQL Server
   ├─ LoanTests.cs                          quy tắc trong Entity Loan
   ├─ LoanServiceTests.cs                   LoanService chạy với Repository giả
   └─ Fakes/                                cài đặt giả của các interface trong Core
      ├─ FakeClock.cs
      ├─ FakeUnitOfWork.cs
      ├─ FakeLoanRepository.cs
      ├─ FakeReservationRepository.cs
      ├─ FakePolicyRepository.cs
      └─ FakeSystemLogRepository.cs
```

**Muốn tìm gì thì mở đâu:**
- Thêm/sửa một **màn hình**: Controller trong `Web/Controllers/` → ViewModel trong `Web/Models/` → View trong `Web/Views/<Controller>/`.
- Khối giao diện **dùng lại**: chỉ hiển thị dữ liệu được truyền vào → partial `_Xxx.cshtml` (trong `Views/Shared/` nếu nhiều trang dùng, cạnh View nếu chỉ một trang dùng); cần **tự lấy dữ liệu** từ Service → View Component trong `Web/ViewComponents/`.
- Thêm/sửa **quy tắc nghiệp vụ**: `Core/Services/` (khai báo hàm mới ở `Core/Interfaces/Services/`) hoặc trong Entity (`Core/Entities/`).
- Thêm/sửa **câu truy vấn CSDL**: interface ở `Core/Interfaces/Repositories/`, cài đặt ở `Infrastructure/Repositories/`.
- Đăng ký lớp mới vào DI: Service → `Core/DependencyInjection.cs` (`AddCore`); Repository/hạ tầng → `Infrastructure/DependencyInjection.cs` (`AddInfrastructure`).

| Thành phần MVC | Trong dự án |
|---|---|
| **Model** | `LUMS.Core` (Entity, DTO, Service) + `LUMS.Web/Models/` (ViewModel: dữ liệu đã gom sẵn cho từng màn hình) |
| **View** | `Views/<Controller>/<Action>.cshtml`, layout và partial ở `Views/Shared/` |
| **Controller** | `Controllers/*.cs` cho trang web (`HomeController`, `BooksController`, `AccountController`, `ReaderController`, `StaffController`, `AdminController`) — mỗi controller ứng với một nhóm người dùng; `Controllers/Api/*.cs` cho REST API |

Luồng một request: URL `/{controller}/{action}/{id?}` (VD `/Books/Details/3` → `BooksController.Details(3)`) → Controller gọi Service trong Core → đóng gói kết quả vào ViewModel → `return View(model)` → Razor render `Views/Books/Details.cshtml`.

| URL | Controller.Action | Quyền |
|---|---|---|
| `/` | `Home.Index` | Công khai |
| `/Books`, `/Books/Details/{id}` | `Books.Index`, `Books.Details` | Công khai |
| `/Account/Login`, `/Account/Logout`, `/Account/Forbidden` | `Account.*` | Công khai |
| `/Reader/MyLoans`, `/Reader/History`, `/Reader/Reservations` | `Reader.MyLoans`, `Reader.History`, `Reader.Reservations` | Độc giả |
| `/Staff/Books` | `Staff.Books` | Thủ thư, Admin |
| `/Staff/Circulation`, `POST /Staff/Circulation/CheckIn` | `Staff.Circulation`, `Staff.CheckIn` | Thủ thư, Admin |
| `/Staff/Loans`, `POST /Staff/ExpireHolds` | `Staff.Loans`, `Staff.ExpireHolds` | Thủ thư, Admin |
| `/Staff/Fines` | `Staff.Fines` | Thủ thư, Admin |
| `/Reader/Favorites`, `POST /Reader/AddFavorite`, `POST /Reader/RemoveFavorite` | `Reader.Favorites`, `AddFavorite`, `RemoveFavorite` | Độc giả |
| `/Profile` | `Profile.Index` | Mọi vai trò đã đăng nhập |
| `/Admin/Dashboard`, `POST /Admin/SavePolicy` | `Admin.Dashboard`, `Admin.SavePolicy` | Admin |
| `/Admin/Accounts` (tạo, sửa, khóa, mở khóa, duyệt) | `Admin.Accounts`, `CreateAccount`, `UpdateAccount`, `LockAccount`, `UnlockAccount`, `ApproveAccount` | Admin |
| `/Admin/SystemLog` | `Admin.SystemLog` | Admin |
| `/Staff/ExportBooks` *(nhánh `feature/FR-02-05-excel-phuc`, chờ merge)* | `Staff.ExportBooks` | Thủ thư, Admin |
| `/Account/ForgotPassword`, `/Account/ResetPassword` *(nhánh `feature/FR-00-03-forgot-password-phuc`, chờ merge)* | `PasswordReset.*` | Công khai |

### 3.2 Bốn pattern

| Pattern | Minh họa trong mã nguồn |
|---|---|
| **MVC** | Xem bảng trên. Controller chỉ nhận request, gọi Service, đưa ViewModel cho View — không có quy tắc nghiệp vụ. |
| **Repository** | `IRepository<T>`, `IBookRepository`, `ILoanRepository`… (Core) ↔ `EfRepository<T>`, `BookRepository`… (Infrastructure). Có thêm **Unit of Work** (`IUnitOfWork`) để mỗi lần gia hạn ghi khoản mượn + nhật ký trong **một giao dịch** (NFR-04). |
| **Dependency Injection** | Mọi lớp nhận phụ thuộc qua constructor, ví dụ `LoanService(ILoanRepository, IReservationRepository, …)`. Container DI khởi tạo — không có `new Repository()` trong mã nghiệp vụ. |
| **Dependency Inversion** | Interface do **Core** định nghĩa, **Infrastructure** cài đặt. Mỗi tầng tự đăng ký lớp của mình trong `DependencyInjection.cs` (`AddCore()`, `AddInfrastructure()`); `Program.cs` (composition root) gọi cả hai. Hệ quả có thể chứng minh bằng `dotnet test`: `LoanServiceTests` chạy `LoanService` với Repository giả, không cần CSDL. |

Quy tắc nghiệp vụ cũng nằm trong Entity (rich domain model): `Loan.Renew()` kiểm tra quá hạn / có người đặt trước — đúng ví dụ ở Chuyên đề 3 mục 2.5.3.

### 3.3 CSDL (Chuyên đề 2)

`LumsDbContext` + `Data/Configurations/` (mỗi bảng một lớp `...Configuration`) ánh xạ 8 bảng của ERD: `TAI_KHOAN`, `DAU_SACH`, `BAN_SAO`, `GIAO_DICH_MUON_TRA`, `DAT_TRUOC`, `PHIEU_PHAT`, `CAU_HINH_QUY_DINH`, `NHAT_KY_HE_THONG`. Giá trị enum lưu dạng chuỗi trùng Từ điển dữ liệu (`DangMuon`, `SanSang`, `ThuThu`…). Mọi khóa ngoại dùng `Restrict` (không xóa dây chuyền).

### 3.4 UI/UX (Chuyên đề UI/UX + Figma)

Bố cục theo từng frame wireframe; màu `#1E40AF`, huy hiệu xanh/cam/đỏ, font Inter, thanh trên 72px. Có thêm: liên kết "Bỏ qua điều hướng", `focus-visible`, `aria-*` cho tab/phân trang, màu chữ cam đậm hơn wireframe để đạt tương phản AA, và `prefers-reduced-motion`.

### 3.5 Truy vết SRS

| Mã | Nội dung | Hiện thực |
|---|---|---|
| UC-00-01 | Đăng nhập | `AuthService`, `Account/Login` |
| UC-00-06 | Đăng xuất | `Account/Logout` (chỉ nhận POST + token CSRF) |
| UC-00-07 | RBAC, trang 403 | `[Authorize(Roles = AppRoles.Reader / Staff / Admin)]` trên Controller (`Security/AppRoles.cs`), `Account/Forbidden` |
| UC-01-01 / 02 | Tra cứu / chi tiết sách | `BookService`, `/Books`, `/api/books` |
| UC-01-03 | Xem sách đang mượn | `LoanService.GetActiveLoansAsync`, `/Reader/MyLoans` |
| UC-01-04 | Gia hạn trực tuyến | `Loan.Renew`, `LoanService.RenewAsync`, `POST /api/loans/{id}/renew` |
| UC-01-05 | Đặt trước, giữ chỗ, hết hạn giữ chỗ | `ReservationService`, `ReservationHoldExpiryWorker` (tự giải phóng), `/Reader/Reservations` |
| FR-01-03 | Lịch sử mượn của Độc giả | `LoanService.GetHistoryAsync`, `/Reader/History` |
| UC-02-01 / 02 | Mượn/trả tại quầy | `/Staff/Circulation`, `StaffCirculationApiController` |
| FR-02-01 | Danh sách khoản mượn cho Thủ thư (lọc, phân trang) | `LoanService.SearchLoansAsync`, `/Staff/Loans` |
| UC-02-03 / 04 | Phiếu phạt, thanh toán | `FineService`, `/Staff/Fines` |
| UC-02-05 | Biên lai PDF (đã merge) / xuất Excel kiểm kê *(nhánh riêng, chờ merge)* | QuestPDF; `InventoryExportService`, `BookInventoryExcelExporter` (ClosedXML) |
| UC-00-03 | Quên mật khẩu *(nhánh riêng, chờ merge)* | `PasswordResetService`, `DataProtectionResetTokenProtector`, token 30 phút dùng một lần |
| (ngoài SRS) | Sách yêu thích: nút ở trang chi tiết sách + `/Reader/Favorites`; API `/api/favorites`; bảng `YEU_THICH` (migration `AddFavorites`) | `FavoriteService`, `FavoriteRepository` |
| UC-03-01 | Quản lý tài khoản | `AccountService`, `/Admin/Accounts` |
| UC-03-02 | Cấu hình quy định | `PolicyService`, form ở Dashboard (mỗi lần lưu thêm một dòng mới → giữ lịch sử) |
| UC-03-03 | Thống kê Dashboard (thẻ, biểu đồ, bảng đều dẫn tới trang chi tiết) | `DashboardService`, `Views/Admin/Dashboard.cshtml` |
| UC-03-04 | Nhật ký hệ thống (lọc theo từ khóa/loại/ngày) | `SystemLogService`, `/Admin/SystemLog` |
| NFR-04 | Toàn vẹn dữ liệu | `IUnitOfWork` |

---

## 4. Khác biệt và chưa làm — nên nói trước với cô

**Khác biệt so với tài liệu**
- **`NVARCHAR` thay vì `VARCHAR`:** ERD ghi `VARCHAR`, nhưng tiếng Việt có dấu cần `NVARCHAR` trong SQL Server. Nên cập nhật lại Chuyên đề 2.
- **Cookie authentication**, chưa dùng JWT: phù hợp web MVC render phía server; JWT là bước nâng cấp nếu cần cho ứng dụng di động.
- Menu nhân viên (Dashboard / Kho sách / OPAC) là phần thêm ngoài wireframe.
- **EF Migrations** (`src/LUMS.Infrastructure/Data/Migrations/`): `InitialCreate`, `AddLoginLockout`, `AddAccountAvatar`, `AddIncidentFeesAndFinePaidAt` và `AddFavorites`. Khi `Database:AutoCreateAndSeed = true` (Development), ứng dụng tự `Migrate` rồi nạp dữ liệu mẫu; môi trường khác phải tự chạy migration.

**Chưa làm hoặc chưa merge** (chi tiết và kết quả kiểm thử: `docs/SRS-coverage.md`)
- **Đăng ký (UC-00-02):** nhánh của Hảo (`feature/FR-00-02-register-hao`) đang xung đột với `main` ở `IAccountRepository` và `AccountRepository`; Hảo tự xử lý. Hệ quả: luồng *Duyệt* tài khoản chỉ có test đơn vị, chưa thử được trên giao diện.
- **Quên mật khẩu (UC-00-03)** và **xuất Excel (UC-02-05)** đã làm trên hai nhánh riêng, chờ merge. Chưa có email thật nên liên kết đặt lại mật khẩu chỉ hiện trên màn hình khi `PasswordReset:ShowDemoLink = true` (chỉ bật ở Development).
- **FR-02-04:** SRS yêu cầu Admin xác nhận khi chưa có mức phạt mặc định; code luôn có giá trị mặc định nên không hỏi.
- **NFR-01** (OPAC ≤ 2 giây với ≥ 500 đầu sách) chưa đo lại; **NFR-04** chưa bật `EnableRetryOnFailure`.
- Ảnh bìa sách thật cho dữ liệu mẫu (đang dùng ô giữ chỗ như wireframe).

**Bước tiếp theo hợp lý:** merge hai nhánh còn chờ và nhánh đăng ký của Hảo, rồi đo NFR-01 và thử luồng Duyệt tài khoản trên giao diện.
