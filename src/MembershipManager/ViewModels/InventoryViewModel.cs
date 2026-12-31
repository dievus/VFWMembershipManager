using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;
using Microsoft.Win32;

namespace MembershipManager.ViewModels;

public partial class InventoryViewModel : ObservableObject
{
    private readonly AppServices _services;

    public InventoryViewModel(AppServices services)
    {
        _services = services;
        CategoryFilters = new[] { "All categories" }.Concat(Enum.GetValues<InventoryCategory>().Select(MembershipLabels.CategoryName)).ToList();
        SelectedCategory = CategoryFilters[0];
        CategoryOptions = Enum.GetValues<InventoryCategory>().Select(c => new OptionItem<InventoryCategory>(c, MembershipLabels.CategoryName(c))).ToList();
        UnitOptions = Enum.GetValues<InventoryUnit>().Select(u => new OptionItem<InventoryUnit>(u, MembershipLabels.UnitName(u))).ToList();
        SelectedItemCategory = CategoryOptions[0];
        SelectedUnit = UnitOptions[0];
        Load();
    }

    public ObservableCollection<InventoryItem> Items { get; } = new();
    public ObservableCollection<InventoryVendor> Vendors { get; } = new();
    public ObservableCollection<InventoryOrder> Orders { get; } = new();
    public ObservableCollection<InventoryOrderLine> OrderLines { get; } = new();
    public IReadOnlyList<string> CategoryFilters { get; }
    public IReadOnlyList<OptionItem<InventoryCategory>> CategoryOptions { get; }
    public IReadOnlyList<OptionItem<InventoryUnit>> UnitOptions { get; }

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedCategory = "All categories";
    [ObservableProperty] private bool lowStockOnly;
    [ObservableProperty] private InventoryItem? selectedItem;
    [ObservableProperty] private InventoryVendor? selectedVendor;
    [ObservableProperty] private InventoryOrder? selectedOrder;
    [ObservableProperty] private InventoryOrderLine? selectedOrderLine;
    [ObservableProperty] private string orderQty = "0";
    [ObservableProperty] private string sku = string.Empty;
    [ObservableProperty] private string itemName = string.Empty;
    [ObservableProperty] private OptionItem<InventoryCategory> selectedItemCategory = null!;
    [ObservableProperty] private OptionItem<InventoryUnit> selectedUnit = null!;
    [ObservableProperty] private string onHand = "0";
    [ObservableProperty] private string parLevel = "0";
    [ObservableProperty] private string reorderPoint = "0";
    [ObservableProperty] private string unitCost = "0";
    [ObservableProperty] private InventoryVendor? selectedItemVendor;
    [ObservableProperty] private string vendorName = string.Empty;
    [ObservableProperty] private string vendorContact = string.Empty;
    [ObservableProperty] private string vendorPhone = string.Empty;
    [ObservableProperty] private string vendorEmail = string.Empty;
    private bool _formattingVendorPhone;
    [ObservableProperty] private string vendorOrderDay = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;

    partial void OnSearchTextChanged(string value) => LoadItems();

    partial void OnVendorPhoneChanged(string value)
    {
        if (_formattingVendorPhone)
        {
            return;
        }

        var formatted = ContactRules.FormatPhoneInput(value);
        if (formatted == value)
        {
            return;
        }

        _formattingVendorPhone = true;
        VendorPhone = formatted;
        _formattingVendorPhone = false;
    }
    partial void OnSelectedCategoryChanged(string value) => LoadItems();
    partial void OnLowStockOnlyChanged(bool value) => LoadItems();

    partial void OnSelectedOrderChanged(InventoryOrder? value)
    {
        OrderLines.Clear();
        if (value is null)
        {
            return;
        }

        foreach (var line in value.Lines)
        {
            OrderLines.Add(line);
        }
    }

    partial void OnSelectedOrderLineChanged(InventoryOrderLine? value)
    {
        if (value is not null)
        {
            OrderQty = value.OrderQty.ToString("0.##");
        }
    }

    partial void OnSelectedVendorChanged(InventoryVendor? value)
    {
        if (value is null)
        {
            return;
        }

        VendorName = value.Name;
        VendorContact = value.ContactName ?? string.Empty;
        VendorPhone = value.Phone ?? string.Empty;
        VendorEmail = value.Email ?? string.Empty;
        VendorOrderDay = value.TypicalOrderDay ?? string.Empty;
    }

    partial void OnSelectedItemChanged(InventoryItem? value)
    {
        if (value is null)
        {
            return;
        }

        Sku = value.Sku;
        ItemName = value.Name;
        SelectedItemCategory = CategoryOptions.First(c => c.Value == value.Category);
        SelectedUnit = UnitOptions.First(u => u.Value == value.Unit);
        OnHand = value.OnHand.ToString("0.##");
        ParLevel = value.ParLevel.ToString("0.##");
        ReorderPoint = value.ReorderPoint.ToString("0.##");
        UnitCost = value.UnitCost.ToString("0.00");
        SelectedItemVendor = Vendors.FirstOrDefault(v => v.Id == value.VendorId);
    }

    [RelayCommand]
    private void Refresh() => Load();

    [RelayCommand]
    private void NewItem()
    {
        SelectedItem = null;
        Sku = string.Empty;
        ItemName = string.Empty;
        OnHand = "0";
        ParLevel = "0";
        ReorderPoint = "0";
        UnitCost = "0";
        SelectedItemVendor = null;
    }

    [RelayCommand]
    private void SaveItem()
    {
        ErrorMessage = string.Empty;
        try
        {
            var saved = _services.Inventory.SaveItem(new InventoryItem
            {
                Id = SelectedItem?.Id ?? 0,
                Sku = Sku,
                Name = ItemName,
                Category = SelectedItemCategory.Value,
                Unit = SelectedUnit.Value,
                OnHand = ParseDecimal(OnHand, "on-hand quantity"),
                ParLevel = ParseDecimal(ParLevel, "par level"),
                ReorderPoint = ParseDecimal(ReorderPoint, "reorder point"),
                UnitCost = ParseDecimal(UnitCost, "unit cost"),
                VendorId = SelectedItemVendor?.Id,
                Active = true
            }, _services.CurrentUser?.DisplayName);
            _services.Activity.Write(SelectedItem is null ? "Inventory item added" : "Inventory item updated", $"{saved.Sku} {saved.Name}");
            Load();
            SelectedItem = Items.FirstOrDefault(item => item.Id == saved.Id);
            StatusMessage = "Item saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void SaveVendor()
    {
        ErrorMessage = string.Empty;
        try
        {
            var saved = _services.Inventory.SaveVendor(new InventoryVendor
            {
                Id = SelectedVendor?.Id ?? 0,
                Name = VendorName,
                ContactName = VendorContact,
                Phone = VendorPhone,
                Email = VendorEmail,
                TypicalOrderDay = VendorOrderDay
            });
            _services.Activity.Write("Inventory vendor saved", saved.Name);
            VendorName = string.Empty;
            VendorContact = string.Empty;
            VendorPhone = string.Empty;
            VendorEmail = string.Empty;
            VendorOrderDay = string.Empty;
            SelectedVendor = null;
            Load();
            StatusMessage = "Vendor saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void ImportDaily()
    {
        var dialog = new OpenFileDialog { Filter = "Spreadsheet files (*.csv;*.xlsx)|*.csv;*.xlsx" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var result = _services.InventoryFiles.Import(dialog.FileName, _services.CurrentUser?.DisplayName);
            _services.Activity.Write("Inventory imported", result.Summary);
            Load();
            StatusMessage = result.Summary;
            ErrorMessage = result.Errors.Count == 0 ? string.Empty : string.Join(Environment.NewLine, result.Errors);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void ExportStock() => SaveFile("inventory.csv", path => _services.InventoryFiles.WriteStock(path, path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)));

    [RelayCommand]
    private void ExportTemplate() => SaveFile("inventory_template.csv", path => _services.InventoryFiles.WriteTemplate(path, path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)));

    [RelayCommand]
    private void ExportOrders() => SaveFile("inventory_orders.csv", path => _services.InventoryFiles.WriteOrders(path, path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)));

    [RelayCommand]
    private void BuildOrders()
    {
        try
        {
            var orders = _services.Inventory.BuildDraftOrders();
            _services.Activity.Write("Inventory orders created", $"Created {orders.Count} draft order(s).");
            Load();
            StatusMessage = "Draft order list created from low-stock items, grouped by vendor.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void SaveOrderQty()
    {
        try
        {
            if (SelectedOrderLine is null)
            {
                throw new InvalidOperationException("Select an order line.");
            }

            _services.Inventory.UpdateOrderLine(SelectedOrderLine.Id, ParseDecimal(OrderQty, "order quantity"));
            _services.Activity.Write("Inventory order updated", $"Updated quantity for {SelectedOrderLine.Item?.Sku}.");
            Load();
            StatusMessage = "Order quantity saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void MarkOrdered()
    {
        try
        {
            if (SelectedOrder is null)
            {
                throw new InvalidOperationException("Select an order.");
            }

            _services.Inventory.MarkOrdered(SelectedOrder.Id);
            _services.Activity.Write("Inventory order placed", $"Order {SelectedOrder.Id} marked ordered.");
            Load();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void MarkReceived()
    {
        try
        {
            if (SelectedOrder is null)
            {
                throw new InvalidOperationException("Select an order.");
            }

            _services.Inventory.MarkReceived(SelectedOrder.Id, _services.CurrentUser?.DisplayName);
            _services.Activity.Write("Inventory order received", $"Order {SelectedOrder.Id} received into stock.");
            Load();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void Load()
    {
        Vendors.Clear();
        foreach (var vendor in _services.Inventory.ListVendors())
        {
            Vendors.Add(vendor);
        }

        LoadItems();
        Orders.Clear();
        foreach (var order in _services.Inventory.ListOrders())
        {
            Orders.Add(order);
        }
    }

    private void LoadItems()
    {
        InventoryCategory? category = null;
        if (SelectedCategory != "All categories" && MembershipLabels.TryParseCategory(SelectedCategory, out var parsed))
        {
            category = parsed;
        }

        Items.Clear();
        foreach (var item in _services.Inventory.ListItems(SearchText, category, LowStockOnly))
        {
            Items.Add(item);
        }
    }

    private void SaveFile(string fileName, Action<string> save)
    {
        var dialog = new SaveFileDialog
        {
            FileName = fileName,
            DefaultExt = ".csv",
            AddExtension = true,
            Filter = "CSV file (*.csv)|*.csv|Excel workbook (*.xlsx)|*.xlsx",
            FilterIndex = 1
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var path = dialog.FileName;
            var extension = dialog.FilterIndex == 2 ? ".xlsx" : ".csv";
            if (!path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                path = Path.ChangeExtension(path, extension);
            }

            save(path);
            StatusMessage = $"Saved {path}";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private static decimal ParseDecimal(string value, string label)
    {
        if (!decimal.TryParse(value, out var number))
        {
            throw new InvalidOperationException($"Enter a valid {label}.");
        }

        return number;
    }
}
