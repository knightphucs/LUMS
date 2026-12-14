using LUMS.Core.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LUMS.Web.Controllers.Api;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ApiExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        // Sai quy định (chính sách mượn trả...) → 400 kèm lỗi theo từng trường, giống ModelState của [ApiController].
        var (fieldErrors, validationTitle) = context.Exception switch
        {
            PolicyValidationException policy => (policy.Errors, "Cấu hình quy định không hợp lệ"),
            AccountValidationException account => (account.Errors, "Thông tin tài khoản không hợp lệ"),
            _ => (null, string.Empty)
        };
        if (fieldErrors is not null)
        {
            var errors = fieldErrors.ToDictionary(e => e.Key, e => new[] { e.Value });
            context.Result = new ObjectResult(new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = validationTitle
            })
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
            context.ExceptionHandled = true;
            return;
        }

        var (status, title) = context.Exception switch
        {
            DomainException => (StatusCodes.Status409Conflict, "Vi phạm quy tắc nghiệp vụ"),
            NotFoundException => (StatusCodes.Status404NotFound, "Không tìm thấy dữ liệu"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Không có quyền thực hiện"),
            _ => (0, string.Empty)
        };

        if (status == 0)
        {
            return;
        }

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = context.Exception.Message
        })
        {
            StatusCode = status
        };
        context.ExceptionHandled = true;
    }
}
