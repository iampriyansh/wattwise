using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace WattWise.API;

internal static class ReportFiles
{
    public static FileContentResult Create(string name, string format, IReadOnlyList<string> columns, string[][] rows)
    {
        var data = format == "pdf" ? Pdf(name, columns, rows) : Csv(columns, rows);
        return new FileContentResult(data, format == "pdf" ? "application/pdf" : "text/csv; charset=utf-8")
        {
            FileDownloadName = $"{name}.{format}"
        };
    }

    public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static byte[] Csv(IReadOnlyList<string> columns, string[][] rows)
    {
        static string Field(string value)
        {
            var trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]) &&
                !double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return Encoding.UTF8.GetBytes(string.Join("\r\n", rows.Prepend(columns.ToArray()).Select(row => string.Join(",", row.Select(Field)))));
    }

    private static byte[] Pdf(string name, IReadOnlyList<string> columns, string[][] rows)
    {
        static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        static IEnumerable<string> Lines(string value)
        {
            var clean = string.Concat(value.Select(character => char.IsControl(character) ? ' ' : character > 255 ? '?' : character));
            return clean.Chunk(103).Select(chunk => new string(chunk));
        }
        var body = rows.SelectMany(row => Lines(string.Join(" | ", row))).DefaultIfEmpty("No records for the selected filters.");
        var pages = body.Chunk(46).ToArray();
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages.Length} /Kids [{string.Join(" ", pages.Select((_, i) => $"{4 + i * 2} 0 R"))}] >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"
        };
        for (var index = 0; index < pages.Length; index++)
        {
            var contentId = 5 + index * 2;
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>");
            var titles = Lines(string.Join(" | ", columns));
            var lines = new[] { $"WattWise / {name} / {index + 1} of {pages.Length}", "" }.Concat(titles).Append("").Concat(pages[index]);
            var content = $"BT /F1 9 Tf 42 750 Td 14 TL {string.Join(" T* ", lines.Select(line => $"({Escape(line)}) Tj"))} ET\n";
            objects.Add($"<< /Length {Encoding.Latin1.GetByteCount(content)} >>\nstream\n{content}endstream");
        }
        var pdf = new StringBuilder("%PDF-1.4\n");
        var positions = new List<int>();
        for (var index = 0; index < objects.Count; index++)
        {
            positions.Add(pdf.Length);
            pdf.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var position in positions) pdf.Append($"{position:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(pdf.ToString());
    }
}
