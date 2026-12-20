using System.Text;
using LUMS.Core.Dtos;

namespace LUMS.Core.Services;

/// <summary>Dựng tệp lịch iCalendar (.ics) cho hạn trả sách: mỗi khoản mượn là một sự kiện cả ngày kèm nhắc trước 1 ngày.</summary>
public static class DueCalendar
{
    public const string ContentType = "text/calendar";

    public static ExportFile Build(IReadOnlyList<LoanDto> loans, DateTime generatedAt)
    {
        var sb = new StringBuilder();
        Line(sb, "BEGIN:VCALENDAR");
        Line(sb, "VERSION:2.0");
        Line(sb, "PRODID:-//LUMS//Han tra sach//VI");
        Line(sb, "CALSCALE:GREGORIAN");
        Line(sb, "METHOD:PUBLISH");

        foreach (var loan in loans)
        {
            Line(sb, "BEGIN:VEVENT");
            Line(sb, $"UID:loan-{loan.Id}-{loan.DueDate:yyyyMMdd}@lums");
            Line(sb, $"DTSTAMP:{generatedAt:yyyyMMdd'T'HHmmss}");
            Line(sb, $"DTSTART;VALUE=DATE:{loan.DueDate:yyyyMMdd}");
            Line(sb, $"DTEND;VALUE=DATE:{loan.DueDate.AddDays(1):yyyyMMdd}");
            Line(sb, $"SUMMARY:{Escape($"Trả sách: {loan.BookTitle}")}");
            Line(sb, $"DESCRIPTION:{Escape($"Bản sao {loan.CopyId}. Hạn trả {loan.DueDate:dd/MM/yyyy}.")}");
            Line(sb, "BEGIN:VALARM");
            Line(sb, "ACTION:DISPLAY");
            Line(sb, $"DESCRIPTION:{Escape($"Ngày mai đến hạn trả: {loan.BookTitle}")}");
            Line(sb, "TRIGGER:-P1D");
            Line(sb, "END:VALARM");
            Line(sb, "END:VEVENT");
        }

        Line(sb, "END:VCALENDAR");
        var name = loans.Count == 1 ? $"HanTra_{loans[0].DueDate:yyyy-MM-dd}.ics" : "HanTra_SachDangMuon.ics";
        return new ExportFile(new UTF8Encoding(false).GetBytes(sb.ToString()), name, ContentType);
    }

    // RFC 5545: escape \ ; , và xuống dòng; ký tự điều khiển (kể cả CR/LF trong tên sách) không được lọt vào tệp.
    internal static string Escape(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case ';': sb.Append("\\;"); break;
                case ',': sb.Append("\\,"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                default:
                    if (!char.IsControl(c)) sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    private static void Line(StringBuilder sb, string line) => sb.Append(line).Append("\r\n");
}
