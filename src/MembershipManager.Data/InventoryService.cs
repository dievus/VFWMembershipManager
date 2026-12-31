using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace MembershipManager.Data;

public sealed class InventoryImportResult
{
    public int Created { get; init; }
    public int Updated { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public string Summary =>
        $"Created {Created}, updated {Updated}." +
        (Errors.Count == 0 ? " No errors." : $" {Errors.Count} row(s) had errors.");
}

public sealed class InventoryService
{
    public static readonly string[] TemplateHeaders =
    {
        "Sku", "Name", "Category", "Unit", "Vendor", "OnHand", "ParLevel", "ReorderPoint", "UnitCost",
        "UpdateType", "UpdateQuantity", "UpdateDate", "Notes"
    };

    public static readonly string[] OrderHeaders =
    {
        "Vendor", "Sku", "Name", "Unit", "OnHand", "ParLevel", "SuggestedQty", "OrderQty"
    };

    private readonly string _databasePath;

    public InventoryService(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<InventoryVendor> ListVendors()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.InventoryVendors.AsNoTracking().OrderBy(v => v.Name).ToList();
    }

    public InventoryVendor SaveVendor(InventoryVendor input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new InvalidOperationException("Enter the vendor name.");
        }

        if (!ContactRules.TryNormalizePhone(input.Phone, out var phone, out var phoneError))
        {
            throw new InvalidOperationException(phoneError);
        }

        if (!ContactRules.TryNormalizeEmail(input.Email, out var email, out var emailError))
        {
            throw new InvalidOperationException(emailError);
        }

        using var db = new MembershipDbContext(_databasePath);
        InventoryVendor entity;
        if (input.Id == 0)
        {
            entity = new InventoryVendor();
            db.InventoryVendors.Add(entity);
        }
        else
        {
            entity = db.InventoryVendors.FirstOrDefault(v => v.Id == input.Id)
                ?? throw new InvalidOperationException("That vendor was not found.");
        }

        entity.Name = input.Name.Trim();
        entity.ContactName = NullIfBlank(input.ContactName);
        entity.Phone = phone;
        entity.Email = email;
        entity.TypicalOrderDay = NullIfBlank(input.TypicalOrderDay);
        entity.Notes = NullIfBlank(input.Notes);
        db.SaveChanges();
        return entity;
    }

    public IReadOnlyList<InventoryItem> ListItems(string? query = null, InventoryCategory? category = null, bool lowStockOnly = false)
    {
        using var db = new MembershipDbContext(_databasePath);
        var items = db.InventoryItems.AsNoTracking().Include(i => i.Vendor).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var text = query.Trim();
            items = items.Where(i =>
                i.Sku.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                i.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                (i.Vendor?.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (category is not null)
        {
            items = items.Where(i => i.Category == category);
        }

        if (lowStockOnly)
        {
            items = items.Where(InventoryRules.IsLowStock);
        }

        return items.OrderBy(i => i.Name).ToList();
    }

    public InventoryItem? GetItem(int id)
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.InventoryItems.AsNoTracking().Include(i => i.Vendor).FirstOrDefault(i => i.Id == id);
    }

    public InventoryItem SaveItem(InventoryItem input, string? recordedBy = null)
    {
        if (string.IsNullOrWhiteSpace(input.Sku) || string.IsNullOrWhiteSpace(input.Name))
        {
            throw new InvalidOperationException("Enter the item SKU and name.");
        }

        if (input.ParLevel < 0 || input.ReorderPoint < 0 || input.UnitCost < 0 || input.OnHand < 0)
        {
            throw new InvalidOperationException("Quantities and cost cannot be negative.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var sku = input.Sku.Trim();
        if (db.InventoryItems.Any(i => i.Sku == sku && i.Id != input.Id))
        {
            throw new InvalidOperationException("That SKU is already in use.");
        }

        InventoryItem entity;
        var created = input.Id == 0;
        if (created)
        {
            entity = new InventoryItem { Sku = sku };
            db.InventoryItems.Add(entity);
        }
        else
        {
            entity = db.InventoryItems.FirstOrDefault(i => i.Id == input.Id)
                ?? throw new InvalidOperationException("That item was not found.");
        }

        var previousOnHand = created ? (decimal?)null : entity.OnHand;
        entity.Sku = sku;
        entity.Name = input.Name.Trim();
        entity.Category = input.Category;
        entity.Unit = input.Unit;
        entity.OnHand = input.OnHand;
        entity.ParLevel = input.ParLevel;
        entity.ReorderPoint = input.ReorderPoint;
        entity.UnitCost = input.UnitCost;
        entity.VendorId = input.VendorId;
        entity.Active = input.Active;
        entity.UpdatedAt = DateTime.Now;
        db.SaveChanges();

        if (!created && previousOnHand != input.OnHand)
        {
            db.InventoryMovements.Add(new InventoryMovement
            {
                ItemId = entity.Id,
                OccurredAt = DateTime.Now,
                Kind = InventoryMovementKind.Adjust,
                Quantity = input.OnHand,
                OnHandAfter = input.OnHand,
                Notes = "On-hand quantity updated from the item form.",
                RecordedBy = string.IsNullOrWhiteSpace(recordedBy) ? null : recordedBy.Trim()
            });
            db.SaveChanges();
        }

        return entity;
    }

    public void ApplyMovement(int itemId, InventoryMovementKind kind, decimal quantity, DateTime? occurredAt, string? notes, string? recordedBy)
    {
        if (quantity < 0)
        {
            throw new InvalidOperationException("Quantity cannot be negative.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var item = db.InventoryItems.FirstOrDefault(i => i.Id == itemId)
            ?? throw new InvalidOperationException("That item was not found.");
        ApplyMovement(db, item, kind, quantity, occurredAt ?? DateTime.Now, notes, recordedBy);
        db.SaveChanges();
    }

    public IReadOnlyList<InventoryOrder> ListOrders()
    {
        using var db = new MembershipDbContext(_databasePath);
        return db.InventoryOrders.AsNoTracking()
            .Include(o => o.Vendor)
            .Include(o => o.Lines)
            .ThenInclude(l => l.Item)
            .OrderByDescending(o => o.CreatedAt)
            .ToList();
    }

    public IReadOnlyList<InventoryOrder> BuildDraftOrders()
    {
        using var db = new MembershipDbContext(_databasePath);
        var lowStock = db.InventoryItems.Include(i => i.Vendor)
            .Where(i => i.Active)
            .AsEnumerable()
            .Where(InventoryRules.IsLowStock)
            .ToList();
        if (lowStock.Count == 0)
        {
            throw new InvalidOperationException("No items are at or below the reorder point.");
        }

        var missingVendor = lowStock.Where(i => i.VendorId is null).Select(i => i.Sku).ToList();
        if (missingVendor.Count > 0)
        {
            throw new InvalidOperationException("Set a vendor for: " + string.Join(", ", missingVendor));
        }

        var created = new List<InventoryOrder>();
        foreach (var group in lowStock.GroupBy(i => i.VendorId!.Value))
        {
            var order = new InventoryOrder
            {
                VendorId = group.Key,
                CreatedAt = DateTime.Now,
                Status = InventoryOrderStatus.Draft
            };
            foreach (var item in group.OrderBy(i => i.Name))
            {
                var suggested = InventoryRules.SuggestedOrderQty(item);
                order.Lines.Add(new InventoryOrderLine
                {
                    ItemId = item.Id,
                    SuggestedQty = suggested,
                    OrderQty = suggested
                });
            }

            db.InventoryOrders.Add(order);
            created.Add(order);
        }

        db.SaveChanges();
        return ListOrders().Where(o => created.Any(c => c.Id == o.Id)).ToList();
    }

    public void UpdateOrderLine(int lineId, decimal orderQty)
    {
        if (orderQty < 0)
        {
            throw new InvalidOperationException("Order quantity cannot be negative.");
        }

        using var db = new MembershipDbContext(_databasePath);
        var line = db.InventoryOrderLines.Include(l => l.Order).FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException("That order line was not found.");
        if (line.Order?.Status != InventoryOrderStatus.Draft)
        {
            throw new InvalidOperationException("Only a draft order can be edited.");
        }

        line.OrderQty = orderQty;
        db.SaveChanges();
    }

    public void MarkOrdered(int orderId)
    {
        using var db = new MembershipDbContext(_databasePath);
        var order = db.InventoryOrders.FirstOrDefault(o => o.Id == orderId)
            ?? throw new InvalidOperationException("That order was not found.");
        if (order.Status != InventoryOrderStatus.Draft)
        {
            throw new InvalidOperationException("Only a draft order can be marked ordered.");
        }

        order.Status = InventoryOrderStatus.Ordered;
        db.SaveChanges();
    }

    public void MarkReceived(int orderId, string? recordedBy)
    {
        using var db = new MembershipDbContext(_databasePath);
        var order = db.InventoryOrders.Include(o => o.Lines).ThenInclude(l => l.Item)
            .FirstOrDefault(o => o.Id == orderId)
            ?? throw new InvalidOperationException("That order was not found.");
        if (order.Status != InventoryOrderStatus.Ordered)
        {
            throw new InvalidOperationException("Only an ordered list can be marked received.");
        }

        foreach (var line in order.Lines)
        {
            if (line.Item is null || line.OrderQty <= 0)
            {
                continue;
            }

            ApplyMovement(db, line.Item, InventoryMovementKind.Receive, line.OrderQty, DateTime.Now, $"Order {order.Id}", recordedBy);
        }

        order.Status = InventoryOrderStatus.Received;
        db.SaveChanges();
    }

    public string ExportStockCsv()
    {
        var rows = ListItems().Select(ItemRow);
        return WriteCsv(TemplateHeaders, rows);
    }

    public string ExportTemplateCsv() => WriteCsv(TemplateHeaders, Array.Empty<IReadOnlyList<string>>());

    public string ExportOrdersCsv()
    {
        var rows = new List<IReadOnlyList<string>>();
        foreach (var order in ListOrders().Where(o => o.Status != InventoryOrderStatus.Received))
        {
            foreach (var line in order.Lines)
            {
                rows.Add(new[]
                {
                    order.Vendor?.Name ?? "",
                    line.Item?.Sku ?? "",
                    line.Item?.Name ?? "",
                    line.Item is null ? "" : MembershipLabels.UnitName(line.Item.Unit),
                    line.Item?.OnHand.ToString("0.##", CultureInfo.InvariantCulture) ?? "",
                    line.Item?.ParLevel.ToString("0.##", CultureInfo.InvariantCulture) ?? "",
                    line.SuggestedQty.ToString("0.##", CultureInfo.InvariantCulture),
                    line.OrderQty.ToString("0.##", CultureInfo.InvariantCulture)
                });
            }
        }

        return WriteCsv(OrderHeaders, rows);
    }

    public InventoryImportResult ImportCsv(string csv, string? recordedBy)
    {
        var rows = ReadCsv(csv);
        return ImportRows(rows, recordedBy);
    }

    public InventoryImportResult ImportRows(IReadOnlyList<Dictionary<string, string>> rows, string? recordedBy)
    {
        var created = 0;
        var updated = 0;
        var errors = new List<string>();
        using var db = new MembershipDbContext(_databasePath);

        for (var i = 0; i < rows.Count; i++)
        {
            var rowNumber = i + 2;
            var row = rows[i];
            try
            {
                var sku = Get(row, "Sku");
                if (string.IsNullOrWhiteSpace(sku))
                {
                    throw new InvalidOperationException("SKU is required.");
                }

                var item = db.InventoryItems.FirstOrDefault(x => x.Sku == sku.Trim());
                var updateType = Get(row, "UpdateType");
                if (item is null && !string.IsNullOrWhiteSpace(updateType))
                {
                    throw new InvalidOperationException("Unknown SKU.");
                }

                if (item is null)
                {
                    item = new InventoryItem { Sku = sku.Trim(), Active = true };
                    db.InventoryItems.Add(item);
                    created++;
                }
                else
                {
                    updated++;
                }

                ApplyCatalog(db, item, row);
                db.SaveChanges();

                if (!string.IsNullOrWhiteSpace(updateType))
                {
                    if (!MembershipLabels.TryParseMovementKind(updateType, out var kind) ||
                        kind is InventoryMovementKind.Adjust)
                    {
                        throw new InvalidOperationException("UpdateType must be Count, Sale, or Receive.");
                    }

                    if (!decimal.TryParse(Get(row, "UpdateQuantity"), NumberStyles.Number, CultureInfo.InvariantCulture, out var quantity) &&
                        !decimal.TryParse(Get(row, "UpdateQuantity"), NumberStyles.Number, CultureInfo.CurrentCulture, out quantity))
                    {
                        throw new InvalidOperationException("UpdateQuantity is required for a daily update.");
                    }

                    DateTime? updateDate = null;
                    var dateText = Get(row, "UpdateDate");
                    if (!string.IsNullOrWhiteSpace(dateText) && DateTime.TryParse(dateText, out var parsedDate))
                    {
                        updateDate = parsedDate;
                    }

                    ApplyMovement(db, item, kind, quantity, updateDate ?? DateTime.Now, Get(row, "Notes"), recordedBy);
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Row {rowNumber}: {ex.Message}");
            }
        }

        return new InventoryImportResult { Created = created, Updated = updated, Errors = errors };
    }

    public static List<Dictionary<string, string>> ReadCsv(string csv)
    {
        var lines = csv.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
        {
            return new List<Dictionary<string, string>>();
        }

        var headers = SplitCsvLine(lines[0]).Select(NormalizeHeader).ToList();
        var rows = new List<Dictionary<string, string>>();
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var values = SplitCsvLine(lines[i]);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var h = 0; h < headers.Count; h++)
            {
                row[headers[h]] = h < values.Count ? values[h] : string.Empty;
            }

            rows.Add(row);
        }

        return rows;
    }

    private static void ApplyCatalog(MembershipDbContext db, InventoryItem item, Dictionary<string, string> row)
    {
        var name = Get(row, "Name");
        if (!string.IsNullOrWhiteSpace(name))
        {
            item.Name = name.Trim();
        }

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            throw new InvalidOperationException("Name is required for a new item.");
        }

        if (MembershipLabels.TryParseCategory(Get(row, "Category"), out var category))
        {
            item.Category = category;
        }

        if (MembershipLabels.TryParseUnit(Get(row, "Unit"), out var unit))
        {
            item.Unit = unit;
        }

        if (TryDecimal(Get(row, "ParLevel"), out var par))
        {
            item.ParLevel = par;
        }

        if (TryDecimal(Get(row, "ReorderPoint"), out var reorder))
        {
            item.ReorderPoint = reorder;
        }

        if (TryDecimal(Get(row, "UnitCost"), out var cost))
        {
            item.UnitCost = cost;
        }

        if (TryDecimal(Get(row, "OnHand"), out var onHand) && string.IsNullOrWhiteSpace(Get(row, "UpdateType")))
        {
            item.OnHand = onHand;
        }

        var vendorName = Get(row, "Vendor");
        if (!string.IsNullOrWhiteSpace(vendorName))
        {
            var vendor = db.InventoryVendors.FirstOrDefault(v => v.Name == vendorName.Trim());
            if (vendor is null)
            {
                vendor = new InventoryVendor { Name = vendorName.Trim() };
                db.InventoryVendors.Add(vendor);
                db.SaveChanges();
            }

            item.VendorId = vendor.Id;
        }

        item.UpdatedAt = DateTime.Now;
    }

    private static void ApplyMovement(
        MembershipDbContext db,
        InventoryItem item,
        InventoryMovementKind kind,
        decimal quantity,
        DateTime occurredAt,
        string? notes,
        string? recordedBy)
    {
        item.OnHand = kind switch
        {
            InventoryMovementKind.Count => quantity,
            InventoryMovementKind.Sale => item.OnHand - quantity,
            InventoryMovementKind.Receive => item.OnHand + quantity,
            _ => quantity
        };
        if (item.OnHand < 0)
        {
            throw new InvalidOperationException("On-hand quantity cannot go below zero.");
        }

        item.UpdatedAt = DateTime.Now;
        db.InventoryMovements.Add(new InventoryMovement
        {
            ItemId = item.Id,
            OccurredAt = occurredAt,
            Kind = kind,
            Quantity = quantity,
            OnHandAfter = item.OnHand,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            RecordedBy = string.IsNullOrWhiteSpace(recordedBy) ? null : recordedBy.Trim()
        });
    }

    private IReadOnlyList<string> ItemRow(InventoryItem item) =>
    [
        item.Sku,
        item.Name,
        MembershipLabels.CategoryName(item.Category),
        MembershipLabels.UnitName(item.Unit),
        item.Vendor?.Name ?? "",
        item.OnHand.ToString("0.##", CultureInfo.InvariantCulture),
        item.ParLevel.ToString("0.##", CultureInfo.InvariantCulture),
        item.ReorderPoint.ToString("0.##", CultureInfo.InvariantCulture),
        item.UnitCost.ToString("0.00", CultureInfo.InvariantCulture),
        "",
        "",
        "",
        ""
    ];

    private static string WriteCsv(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", headers.Select(Escape)));
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", row.Select(Escape)));
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var values = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    quoted = false;
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                quoted = true;
            }
            else if (ch == ',')
            {
                values.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        values.Add(current.ToString().Trim());
        return values;
    }

    private static string NormalizeHeader(string header) =>
        header.Trim().Replace(" ", "").Replace("_", "");

    private static string Get(Dictionary<string, string> row, string key) =>
        row.TryGetValue(key, out var value) ? value : string.Empty;

    private static bool TryDecimal(string value, out decimal number) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out number) ||
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out number);

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
