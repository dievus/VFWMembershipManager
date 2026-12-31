using MembershipManager.Data;

namespace MembershipManager.Tests;

public class SingleInstanceTests
{
    [Fact]
    public void TryAcquire_AllowsOnlyOneOwner()
    {
        var name = @"Local\VfwPostManager.SingleInstance.Test." + Guid.NewGuid().ToString("N");
        SingleInstance.Release();
        Assert.True(SingleInstance.TryAcquire(name));
        try
        {
            using var second = new Mutex(initiallyOwned: true, name, out var createdNew);
            Assert.False(createdNew);
        }
        finally
        {
            SingleInstance.Release();
        }
    }
}
