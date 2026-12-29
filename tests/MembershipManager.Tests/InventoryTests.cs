using MembershipManager.Data;
using Microsoft.Data.Sqlite;

namespace MembershipManager.Tests;

public class InventoryTests
{
    [Fact]
    public void MigrateLegacyDataIfNeeded_CopiesDatabaseApplicationsAndCertificates()
    {
        var root = Path.Combine(Path.GetTempPath(), $"vfw-migrate-{Guid.NewGuid():N}");
        var legacy = Path.Combine(root, "VfwMembershipManager");
        var current = Path.Combine(root, "VfwPostManager");
        try
        {
            Directory.CreateDirectory(legacy);
            Directory.CreateDirectory(Path.Combine(legacy, "applications"));
            File.WriteAllText(Path.Combine(legacy, "membership.db"), "legacy-db");
            File.WriteAllText(Path.Combine(legacy, "web-https.pfx"), "pfx");
            File.WriteAllText(Path.Combine(legacy, "web-https.cer"), "cer");
            File.WriteAllText(Path.Combine(legacy, "applications", "scan.pdf"), "scan");

            DatabasePaths.MigrateLegacyDataIfNeeded(current, legacy);

            Assert.Equal("legacy-db", File.ReadAllText(Path.Combine(current, "membership.db")));
            Assert.Equal("pfx", File.ReadAllText(Path.Combine(current, "web-https.pfx")));
            Assert.Equal("cer", File.ReadAllText(Path.Combine(current, "web-https.cer")));
            Assert.Equal("scan", File.ReadAllText(Path.Combine(current, "applications", "scan.pdf")));
            Assert.True(File.Exists(Path.Combine(legacy, "membership.db")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Initialize_AddsInventoryTablesToExistingDatabase()
    {
        var path = TestDb.Create();
        try
        {
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    CREATE TABLE Users (
                        Id INTEGER NOT NULL CONSTRAINT PK_Users PRIMARY KEY AUTOINCREMENT,
                        Username TEXT NOT NULL,
                        PasswordHash TEXT NOT NULL,
                        DisplayName TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL
                    );
                    """;
                command.ExecuteNonQuery();
            }

            using var db = new MembershipDbContext(path);
            DatabaseInitializer.EnsureInventoryTables(db);
            db.InventoryVendors.Add(new InventoryVendor { Name = "City Beverage" });
            db.SaveChanges();
            Assert.Equal("City Beverage", db.InventoryVendors.Single().Name);
        }
        finally
        {
            TestDb.Cleanup(path);
        }
    }

    [Fact]
    public void Import_AppliesCountSaleAndReceive()
    {
        var path = NewDatabase();
        try
        {
            var inventory = new InventoryService(path);
            inventory.SaveVendor(new InventoryVendor { Name = "City Beverage" });
            inventory.SaveItem(new InventoryItem
            {
                Sku = "BEER-1",
                Name = "Lager",
                Category = InventoryCategory.Beer,
                Unit = InventoryUnit.Case,
                OnHand = 10,
                ParLevel = 12,
                ReorderPoint = 4,
                UnitCost = 18,
                VendorId = inventory.ListVendors().Single().Id
            });

            var count = inventory.ImportCsv(
                "Sku,Name,Category,Unit,Vendor,OnHand,ParLevel,ReorderPoint,UnitCost,UpdateType,UpdateQuantity,UpdateDate,Notes\n" +
                "BEER-1,Lager,Beer,Case,City Beverage,10,12,4,18,Count,8,2026-12-29,Night count\n",
                "Canteen");
            Assert.Empty(count.Errors);
            Assert.Equal(8, inventory.ListItems().Single().OnHand);

            var sale = inventory.ImportCsv(
                "Sku,Name,Category,Unit,Vendor,OnHand,ParLevel,ReorderPoint,UnitCost,UpdateType,UpdateQuantity,UpdateDate,Notes\n" +
                "BEER-1,Lager,Beer,Case,City Beverage,8,12,4,18,Sale,3,2026-12-29,Bar sales\n",
                "Canteen");
            Assert.Empty(sale.Errors);
            Assert.Equal(5, inventory.ListItems().Single().OnHand);

            var receive = inventory.ImportCsv(
                "Sku,Name,Category,Unit,Vendor,OnHand,ParLevel,ReorderPoint,UnitCost,UpdateType,UpdateQuantity,UpdateDate,Notes\n" +
                "BEER-1,Lager,Beer,Case,City Beverage,5,12,4,18,Receive,4,2026-12-29,Delivery\n",
                "Canteen");
            Assert.Empty(receive.Errors);
            Assert.Equal(9, inventory.ListItems().Single().OnHand);

            using var db = new MembershipDbContext(path);
            Assert.Equal(3, db.InventoryMovements.Count());
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void SaveItem_UpdatesOnHandForAnExistingItem()
    {
        var path = NewDatabase();
        try
        {
            var inventory = new InventoryService(path);
            var saved = inventory.SaveItem(new InventoryItem
            {
                Sku = "FOOD-1",
                Name = "Burger",
                Category = InventoryCategory.Food,
                Unit = InventoryUnit.Each,
                OnHand = 12,
                ParLevel = 20,
                ReorderPoint = 6,
                UnitCost = 4
            });

            saved.OnHand = 7;
            saved.Name = "Burger";
            inventory.SaveItem(saved, "Canteen");

            Assert.Equal(7, inventory.ListItems().Single().OnHand);
            using var db = new MembershipDbContext(path);
            Assert.Equal(1, db.InventoryMovements.Count());
            Assert.Equal(7, db.InventoryMovements.Single().OnHandAfter);
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void BuildDraftOrders_SuggestsParMinusOnHandForLowStock()
    {
        var path = NewDatabase();
        try
        {
            var inventory = new InventoryService(path);
            var vendor = inventory.SaveVendor(new InventoryVendor { Name = "City Beverage" });
            inventory.SaveItem(new InventoryItem
            {
                Sku = "SODA-1",
                Name = "Cola",
                Category = InventoryCategory.SoftDrink,
                Unit = InventoryUnit.Case,
                OnHand = 2,
                ParLevel = 10,
                ReorderPoint = 4,
                UnitCost = 9,
                VendorId = vendor.Id
            });
            inventory.SaveItem(new InventoryItem
            {
                Sku = "SODA-2",
                Name = "Lemon soda",
                Category = InventoryCategory.SoftDrink,
                Unit = InventoryUnit.Case,
                OnHand = 8,
                ParLevel = 10,
                ReorderPoint = 3,
                UnitCost = 9,
                VendorId = vendor.Id
            });

            var orders = inventory.BuildDraftOrders();
            var order = Assert.Single(orders);
            var line = Assert.Single(order.Lines);
            Assert.Equal("SODA-1", line.Item?.Sku);
            Assert.Equal(8, line.SuggestedQty);
            Assert.Equal(8, line.OrderQty);
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void InventoryLabels_ParseFoodKitchenCategoriesAndUnits()
    {
        Assert.True(MembershipLabels.TryParseCategory("Food", out var food));
        Assert.Equal(InventoryCategory.Food, food);
        Assert.True(MembershipLabels.TryParseCategory("Ingredients", out var ingredient));
        Assert.Equal(InventoryCategory.Ingredient, ingredient);
        Assert.True(MembershipLabels.TryParseCategory("Supplies", out var supply));
        Assert.Equal(InventoryCategory.Supply, supply);
        Assert.Equal("Food", MembershipLabels.CategoryName(InventoryCategory.Food));
        Assert.True(MembershipLabels.TryParseUnit("lb", out var pound));
        Assert.Equal(InventoryUnit.Pound, pound);
        Assert.Equal("Pound", MembershipLabels.UnitName(InventoryUnit.Pound));
    }

    [Fact]
    public void PluginRegistry_LeavesInventoryOffUntilEnabled()
    {
        var path = NewDatabase();
        try
        {
            var plugins = new PluginRegistry(path);
            Assert.False(plugins.IsEnabled(PluginRegistry.InventoryId));
            Assert.Empty(plugins.ListFor(new UserAccount { Role = AccountRole.Officer }));
            plugins.SetEnabled(PluginRegistry.InventoryId, true);
            Assert.True(plugins.IsEnabled(PluginRegistry.InventoryId));
            Assert.Single(plugins.ListFor(new UserAccount { Role = AccountRole.Officer }));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void ActivityVisibility_HidesApplicationLogsFromCanteenManager()
    {
        var canteen = new UserAccount { Role = AccountRole.CanteenManager };
        var officer = new UserAccount { Role = AccountRole.Officer };
        var inventory = new ActivityLog { Action = "Inventory item updated" };
        var signIn = new ActivityLog { Action = "Signed in" };

        Assert.True(ActivityVisibility.VisibleTo(canteen, inventory));
        Assert.False(ActivityVisibility.VisibleTo(canteen, signIn));
        Assert.True(ActivityVisibility.VisibleTo(officer, inventory));
        Assert.True(ActivityVisibility.VisibleTo(officer, signIn));
    }

    [Fact]
    public void CanteenManager_CanUseDesktopAndInventoryOnly()
    {
        var canteen = new UserAccount { Role = AccountRole.CanteenManager };
        var staff = new UserAccount { Role = AccountRole.Staff };
        var officer = new UserAccount { Role = AccountRole.Officer };

        Assert.True(canteen.CanUseDesktop);
        Assert.True(canteen.CanManageInventory);
        Assert.False(canteen.IsOfficer);
        Assert.False(canteen.IsStaff);
        Assert.False(staff.CanUseDesktop);
        Assert.False(staff.CanManageInventory);
        Assert.True(officer.IsOfficer);
        Assert.True(officer.CanManageInventory);
        Assert.Equal("Canteen Manager", MembershipLabels.RoleName(AccountRole.CanteenManager));
    }

    private static string NewDatabase()
    {
        var path = TestDb.Create();
        DatabaseInitializer.Initialize(path);
        return path;
    }

    private static void Cleanup(string path)
    {
        TestDb.Cleanup(path);
    }
}
