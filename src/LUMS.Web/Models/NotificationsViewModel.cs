using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

public class NotificationsViewModel
{
    public required PagedResult<NotificationDto> Result { get; init; }
    public int Unread { get; init; }
    public required PagerViewModel Pager { get; init; }
}
