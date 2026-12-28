using System.Diagnostics;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MembershipManager.Services;

public static class ReportPrintService
{
    static ReportPrintService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void Print(ReportTable table)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Sanitize(table.Title)}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        WritePdf(path, table);
        try
        {
            SendToPrinter(path);
        }
        catch
        {
            ApplicationDocumentService.Open(path);
        }
    }

    private static void WritePdf(string path, ReportTable table)
    {
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Size(PageSizes.Letter.Landscape());
                page.DefaultTextStyle(text => text.FontSize(9));
                page.Header().Column(column =>
                {
                    column.Item().Text(table.Title).FontSize(16).SemiBold();
                    column.Item().Text($"Printed {DateTime.Now:MMM d, yyyy h:mm tt}").FontSize(9).FontColor(Colors.Grey.Darken1);
                    column.Item().PaddingBottom(8);
                });
                page.Content().Table(grid =>
                {
                    grid.ColumnsDefinition(columns =>
                    {
                        foreach (var _ in table.Columns)
                        {
                            columns.RelativeColumn();
                        }
                    });
                    grid.Header(header =>
                    {
                        foreach (var column in table.Columns)
                        {
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(column).SemiBold();
                        }
                    });
                    foreach (var row in table.Rows)
                    {
                        foreach (var cell in row)
                        {
                            grid.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(cell);
                        }
                    }
                });
            });
        }).GeneratePdf(path);
    }

    private static void SendToPrinter(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "print"
            });
            return;
        }

        var printer = new ProcessStartInfo("lp")
        {
            UseShellExecute = false
        };
        printer.ArgumentList.Add(path);
        using var process = Process.Start(printer)
            ?? throw new InvalidOperationException("The print command is not available on this computer.");
        process.WaitForExit(8000);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("The report could not be sent to the printer.");
        }
    }

    private static string Sanitize(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(title.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
    }
}
