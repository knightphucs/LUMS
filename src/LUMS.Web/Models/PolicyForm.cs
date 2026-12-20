using System.ComponentModel.DataAnnotations;

namespace LUMS.Web.Models;

public class PolicyForm
{
    [Required(ErrorMessage = "Nhập số ngày mượn tối đa.")]
    [Range(1, 90, ErrorMessage = "Số ngày mượn từ 1 đến 90.")]
    [Display(Name = "Số ngày mượn tối đa")]
    public int? MaxLoanDays { get; set; }

    [Required(ErrorMessage = "Nhập số sách mượn cùng lúc.")]
    [Range(1, 20, ErrorMessage = "Số sách mượn cùng lúc từ 1 đến 20.")]
    [Display(Name = "Số sách mượn cùng lúc")]
    public int? MaxBooksPerReader { get; set; }

    [Required(ErrorMessage = "Nhập số lượt đặt trước tối đa.")]
    [Range(1, LUMS.Core.Entities.PolicyConfiguration.MaxReservationsLimit, ErrorMessage = "Số lượt đặt trước phải từ 1 đến 10.")]
    [Display(Name = "Số lượt đặt trước tối đa")]
    public int? MaxReservations { get; set; }

    [Required(ErrorMessage = "Nhập mức phạt mỗi ngày.")]
    [Range(1, 1_000_000, ErrorMessage = "Mức phạt mỗi ngày phải lớn hơn 0 và không vượt quá 1.000.000 đồng.")]
    [Display(Name = "Mức phạt / ngày (VND)")]
    public decimal? FinePerDay { get; set; }

    [Required(ErrorMessage = "Nhập phí sách hỏng.")]
    [Range(1, 10_000_000, ErrorMessage = "Phí sách hỏng phải lớn hơn 0 và không vượt quá 10.000.000 đồng.")]
    [Display(Name = "Phí sách hỏng (VND)")]
    public decimal? DamageFee { get; set; }

    [Required(ErrorMessage = "Nhập phí mất sách.")]
    [Range(1, 10_000_000, ErrorMessage = "Phí mất sách phải lớn hơn 0 và không vượt quá 10.000.000 đồng.")]
    [Display(Name = "Phí mất sách (VND)")]
    public decimal? LossFee { get; set; }
}
