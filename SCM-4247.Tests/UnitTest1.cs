
using ServiceB.Data;

namespace SCM_4247.Tests;

public class InventoryStoreTests
{
    [Fact]
    public void TryReserve_ValidRequest_ReturnsTrue()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R1", 10, out string error);

        Assert.True(result);
        Assert.Equal("", error);
        Assert.Equal(4257, store.GetById("4247-R1")!.AvailableCapacity);
    }

    [Fact]
    public void TryReserve_ZeroQuantity_ReturnsFalse()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R1", 0, out string error);

        Assert.False(result);
        Assert.Equal("Quantity must be greater than zero", error);
    }

    [Fact]
    public void TryReserve_NegativeQuantity_ReturnsFalse()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R1", -5, out string error);

        Assert.False(result);
        Assert.Equal("Quantity must be greater than zero", error);
    }

    [Fact]
    public void TryReserve_DuplicateTransaction_ReturnsFalse()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);

        bool result = store.TryReserve(
            "T-001", "4247-R1", 5, out string error);

        Assert.False(result);
        Assert.Equal("Transaction already exists", error);
        Assert.Equal(4257, store.GetById("4247-R1")!.AvailableCapacity);
    }

    [Fact]
    public void TryReserve_UnknownResource_ReturnsFalse()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "UNKNOWN", 10, out string error);

        Assert.False(result);
        Assert.Equal("Resource not found", error);
    }

    [Fact]
    public void TryReserve_R1RetainsTwoUnits_ReturnsTrue()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R1", 4265, out string error);

        Assert.True(result);
        Assert.Equal("", error);
        Assert.Equal(2, store.GetById("4247-R1")!.AvailableCapacity);
    }

    [Fact]
    public void TryReserve_R1BelowMinimum_ReturnsFalse()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R1", 4266, out string error);

        Assert.False(result);
        Assert.Equal("Insufficient capacity", error);
        Assert.Equal(4267, store.GetById("4247-R1")!.AvailableCapacity);
    }

    [Fact]
    public void TryReserve_InsufficientCapacity_ReturnsFalse()
    {
        var store = new InventoryStore();

        bool result = store.TryReserve(
            "T-001", "4247-R2", 5000, out string error);

        Assert.False(result);
        Assert.Equal("Insufficient capacity", error);
        Assert.Equal(4272, store.GetById("4247-R2")!.AvailableCapacity);
    }

    [Fact]
    public void TryAdjust_ValidRequest_UpdatesQuantity()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);

        bool result = store.TryAdjust(
            "T-001", "4247-R1", 15,
            out string error, out int remaining);

        Assert.True(result);
        Assert.Equal("", error);
        Assert.Equal(4252, remaining);
    }

    [Fact]
    public void TryAdjust_InsufficientCapacity_DoesNotChangeInventory()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);

        bool result = store.TryAdjust(
            "T-001", "4247-R1", 4266,
            out string error, out int remaining);

        Assert.False(result);
        Assert.Equal("Insufficient capacity", error);
        Assert.Equal(4257, remaining);

        store.TryRelease("T-001", out _, out int afterRelease);

        Assert.Equal(4267, afterRelease);
    }

    [Fact]
    public void TryRelease_ValidReservation_RestoresCapacity()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);

        bool result = store.TryRelease(
            "T-001", out string error, out int remaining);

        Assert.True(result);
        Assert.Equal("", error);
        Assert.Equal(4267, remaining);
    }

    [Fact]
    public void TryRelease_Twice_ReturnsFalseOnSecondAttempt()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);
        store.TryRelease("T-001", out _, out int firstRemaining);

        bool result = store.TryRelease(
            "T-001", out string error, out int remaining);

        Assert.Equal(4267, firstRemaining);
        Assert.False(result);
        Assert.Equal("Reservation already released or not found", error);
        Assert.Equal(0, remaining);
    }

    [Fact]
    public void Reset_RestoresCapacityAndDeactivatesReservations()
    {
        var store = new InventoryStore();

        store.TryReserve("T-001", "4247-R1", 10, out _);
        store.Reset();

        Assert.Equal(4267, store.GetById("4247-R1")!.AvailableCapacity);

        bool result = store.TryRelease(
            "T-001", out _, out _);

        Assert.False(result);
    }
}
