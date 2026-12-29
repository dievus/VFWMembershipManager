using ClosedXML.Excel;
using MembershipManager.Data;

namespace MembershipManager.Services;

public sealed class InventoryFileService
{
    private readonly InventoryService _inventory;

    public InventoryFileService(InventoryService inventory)
    {
        _inventory = inventory;
    }

    public void WriteStock(string path, bool excel)
    {
        Write(path, excel, "Inventory", InventoryService.TemplateHeaders, ParseCsv(_inventory.ExportStockCsv(), InventoryService.TemplateHeaders));
    }

    public void WriteTemplate(string path, bool excel)
    {
        Write(path, excel, "Inventory", InventoryService.TemplateHeaders, Array.Empty<IReadOnlyList<string>>());
    }

    public void WriteOrders(string path, bool excel)
    {
        Write(path, excel, "Orders", InventoryService.OrderHeaders, ParseCsv(_inventory.ExportOrdersCsv(), InventoryService.OrderHeaders));
    }

    public InventoryImportResult Import(string path, string? recordedBy)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is ".xlsx" or ".xlsm")
        {
            return _inventory.ImportRows(ReadExcel(path), recordedBy);
        }

        return _inventory.ImportCsv(File.ReadAllText(path), recordedBy);
    }

    private static void Write(string path, bool excel, string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        if (!excel)
        {
            File.WriteAllText(path, CsvHelper.Write(headers, rows), new System.Text.UTF8Encoding(true));
            return;
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        for (var i = 0; i < headers.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                sheet.Cell(rowIndex, i + 1).Value = row[i];
            }

            rowIndex++;
        }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }

    private static List<Dictionary<string, string>> ReadExcel(string path)
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();
        var range = sheet.RangeUsed();
        if (range is null)
        {
            return new List<Dictionary<string, string>>();
        }

        var headers = range.FirstRow().Cells().Select(c => c.GetString().Trim().Replace(" ", "").Replace("_", "")).ToList();
        var rows = new List<Dictionary<string, string>>();
        foreach (var excelRow in range.RowsUsed().Skip(1))
        {
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
            {
                var cell = excelRow.Cell(i + 1);
                row[headers[i]] = cell.DataType == XLDataType.DateTime
                    ? cell.GetDateTime().ToString("yyyy-MM-dd")
                    : cell.GetFormattedString().Trim();
            }

            if (row.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(row);
        }

        return rows;
    }

    private static List<IReadOnlyList<string>> ParseCsv(string csv, IReadOnlyList<string> headers)
    {
        var rows = InventoryService.ReadCsv(csv);
        return rows.Select(row => (IReadOnlyList<string>)headers.Select(header => row.GetValueOrDefault(header) ?? "").ToList()).ToList();
    }
}
