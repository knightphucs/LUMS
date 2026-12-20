using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

public record NotificationDto(
    int Id, NotificationType Type, string Message, string? Url, DateTime CreatedAt, bool IsRead);
