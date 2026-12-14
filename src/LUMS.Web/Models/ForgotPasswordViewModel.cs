using System.ComponentModel.DataAnnotations;

namespace LUMS.Web.Models;

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập Email hoặc MSSV / Mã nhân viên.")]
    [StringLength(100, ErrorMessage = "Tối đa 100 ký tự.")]
    [Display(Name = "Email hoặc MSSV / Mã nhân viên")]
    public string Identifier { get; set; } = string.Empty;
}
