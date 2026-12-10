using AirportManagement.Core.Constants;

namespace AirportManagement.Tests.Unit;

/// <summary>
/// Aşama 2 doğrulama testleri: Test altyapısının ve proje referanslarının çalıştığını kanıtlar.
/// </summary>
public class RolesTests
{
    [Fact]
    public void All_ShouldContainExactlyEightRoles()
    {
        Assert.Equal(8, Roles.All.Count);
    }

    [Fact]
    public void All_ShouldNotContainDuplicates()
    {
        Assert.Equal(Roles.All.Count, Roles.All.Distinct().Count());
    }

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Passenger")]
    [InlineData("FinanceOfficer")]
    public void All_ShouldContainRequiredRole(string role)
    {
        Assert.Contains(role, Roles.All);
    }
}
