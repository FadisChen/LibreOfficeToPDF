using System.ComponentModel.DataAnnotations;

namespace LibreOfficeToPdf.Models;

public sealed class ApplicationFormInputModel
{
    [Required(ErrorMessage = "請輸入姓名")]
    [StringLength(50)]
    [Display(Name = "姓名")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入身分證字號")]
    [RegularExpression(@"^[A-Za-z][0-9]{9}$", ErrorMessage = "身分證字號格式錯誤，應為 1 個英文字母加 9 位數字")]
    [Display(Name = "身分證字號")]
    public string IDNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "請選擇申請日期")]
    [DataType(DataType.Date)]
    [Display(Name = "申請日期")]
    public DateTime ApplyDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "請輸入事由")]
    [StringLength(500)]
    [Display(Name = "事由")]
    public string Reason { get; set; } = string.Empty;
}
