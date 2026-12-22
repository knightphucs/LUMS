using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class ReservationRepository : EfRepository<Reservation>, IReservationRepository
{
    public ReservationRepository(LumsDbContext db) : base(db)
    {
    }

    // Lấy danh sách BookTitleId có người khác đang đặt trước
    public async Task<IReadOnlyList<int>> GetBookIdsWithPendingReservationsAsync(
        IReadOnlyCollection<int> bookTitleIds,
        int excludeReaderId,
        CancellationToken ct = default)
    {
        var ids = bookTitleIds.ToList();

        if (ids.Count == 0)
        {
            return Array.Empty<int>();
        }

        return await Db.Reservations
            .AsNoTracking()
            .Where(r => ids.Contains(r.BookTitleId)
                        && r.ReaderId != excludeReaderId
                        && (r.Status == ReservationStatus.DangCho
                            || r.Status == ReservationStatus.SanSangNhanSach))
            .Select(r => r.BookTitleId)
            .Distinct()
            .ToListAsync(ct);
    }

    // Lấy danh sách đặt trước đang hoạt động của độc giả
    public async Task<IReadOnlyList<Reservation>> GetActiveByReaderAsync(
        int readerId,
        CancellationToken ct = default)
    {
        return await Db.Reservations
            .AsNoTracking()
            .Include(r => r.BookTitle)
            .Where(r => r.ReaderId == readerId
                        && (r.Status == ReservationStatus.DangCho
                            || r.Status == ReservationStatus.SanSangNhanSach))
            .OrderBy(r => r.ReservedAt)
            .ToListAsync(ct);
    }

    // Lấy yêu cầu đặt trước đã sẵn sàng nhận sách
    public Task<Reservation?> GetReadyForPickupAsync(
        int readerId,
        int bookTitleId,
        CancellationToken ct = default)
    {
        return Db.Reservations
            .Where(r => r.ReaderId == readerId
                        && r.BookTitleId == bookTitleId
                        && r.Status == ReservationStatus.SanSangNhanSach)
            .OrderBy(r => r.ReservedAt)
            .FirstOrDefaultAsync(ct);
    }

    // Lấy yêu cầu đặt trước tiếp theo trong hàng đợi.
    // Lọc trạng thái lại trong bộ nhớ: khi trả nhiều bản sao cùng đầu sách trong MỘT giao dịch (chưa SaveChanges),
    // DB vẫn thấy lượt đầu là DangCho nhưng entity đang track đã chuyển SanSangNhanSach — nếu chỉ lọc ở DB thì
    // bản sao thứ hai sẽ bị giữ chỗ cho cùng một lượt và kẹt ở DangGiuCho.
    public async Task<Reservation?> GetNextPendingAsync(
        int bookTitleId,
        CancellationToken ct = default)
    {
        var queue = await Db.Reservations
            .Where(r => r.BookTitleId == bookTitleId
                        && r.Status == ReservationStatus.DangCho)
            .OrderBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservedAt)
            .ToListAsync(ct);

        return queue.FirstOrDefault(r => r.Status == ReservationStatus.DangCho);
    }

    // Hàng chờ "Đang chờ" của đầu sách (có tracking) để đánh lại hạng khi đặt trước / hủy.
    public async Task<IReadOnlyList<Reservation>> GetPendingQueueAsync(
        int bookTitleId,
        CancellationToken ct = default)
    {
        return await Db.Reservations
            .Include(r => r.Reader)
            .Include(r => r.BookTitle)
            .Where(r => r.BookTitleId == bookTitleId
                        && r.Status == ReservationStatus.DangCho)
            .OrderBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservedAt)
            .ToListAsync(ct);
    }

    // Lượt đặt trước còn hiệu lực của độc giả cho một đầu sách (có tracking) để hoàn tất khi mượn.
    public Task<Reservation?> GetActiveForReaderAsync(
        int readerId,
        int bookTitleId,
        CancellationToken ct = default)
    {
        return Db.Reservations
            .Where(r => r.ReaderId == readerId
                        && r.BookTitleId == bookTitleId
                        && (r.Status == ReservationStatus.DangCho
                            || r.Status == ReservationStatus.SanSangNhanSach))
            .OrderBy(r => r.ReservedAt)
            .FirstOrDefaultAsync(ct);
    }

    // Lượt đặt trước kèm đầu sách (có tracking) để hủy.
    public Task<Reservation?> GetForUpdateAsync(int id, CancellationToken ct = default)
    {
        return Db.Reservations
            .Include(r => r.BookTitle)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    // Danh sách cho Thủ thư: kèm Độc giả + đầu sách, không tracking, mới nhất trước (FR-01-05).
    public async Task<IReadOnlyList<Reservation>> SearchAsync(
        string? readerCode, bool activeOnly, int take, CancellationToken ct = default)
    {
        var query = Db.Reservations.AsNoTracking()
            .Include(r => r.Reader)
            .Include(r => r.BookTitle)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(readerCode))
        {
            var code = readerCode.Trim();
            query = query.Where(r => r.Reader.Code == code || r.Reader.Email == code);
        }

        if (activeOnly)
        {
            query = query.Where(r => r.Status == ReservationStatus.DangCho
                                     || r.Status == ReservationStatus.SanSangNhanSach);
        }

        return await query
            .OrderByDescending(r => r.ReservedAt)
            .ThenByDescending(r => r.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    // Hàng chờ còn hiệu lực theo đầu sách cho Thủ thư (FR-01-05), không tracking.
    public async Task<IReadOnlyList<Reservation>> GetActiveQueuesAsync(
        string? titleKeyword, string? readerCode, int take, CancellationToken ct = default)
    {
        var query = Db.Reservations.AsNoTracking()
            .Include(r => r.Reader)
            .Include(r => r.BookTitle)
            .Where(r => r.Status == ReservationStatus.DangCho
                        || r.Status == ReservationStatus.SanSangNhanSach);

        if (!string.IsNullOrWhiteSpace(titleKeyword))
        {
            var keyword = titleKeyword.Trim();
            query = query.Where(r => r.BookTitle.Title.Contains(keyword));
        }

        if (!string.IsNullOrWhiteSpace(readerCode))
        {
            var code = readerCode.Trim();
            query = query.Where(r => r.Reader.Code == code || r.Reader.Email == code);
        }

        return await query
            .OrderBy(r => r.BookTitle.Title)
            .ThenBy(r => r.BookTitleId)
            .ThenByDescending(r => r.Status == ReservationStatus.SanSangNhanSach)
            .ThenBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservedAt)
            .Take(take)
            .ToListAsync(ct);
    }

    // Lượt "Sẵn sàng nhận sách" đã quá hạn giữ chỗ, kèm đầu sách (có tracking) để hết hạn.
    public async Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateOnly today, CancellationToken ct = default)
    {
        return await Db.Reservations
            .Include(r => r.BookTitle)
            .Where(r => r.Status == ReservationStatus.SanSangNhanSach
                        && r.HoldUntil != null
                        && r.HoldUntil < today)
            .OrderBy(r => r.HoldUntil).ThenBy(r => r.Id)
            .ToListAsync(ct);
    }
}
