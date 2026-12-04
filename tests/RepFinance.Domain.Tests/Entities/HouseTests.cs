using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;

namespace RepFinance.Domain.Tests.Entities;

public class HouseTests
{
    private static House NewHouse() => new("Casa Azul", "casa-azul", DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData("Vai Da Nada!", "vai-da-nada")]
    [InlineData("  República Açaí  ", "republica-acai")]
    [InlineData("###", "casa")]
    public void SlugFrom_ShouldBeLowercaseWithoutAccentsOrSymbols(string name, string expected) =>
        House.SlugFrom(name).Should().Be(expected);

    [Fact]
    public void AMember_ShouldHaveOneRolePerHouse()
    {
        // Arrange
        var house = NewHouse();
        var person = Guid.NewGuid();

        // Act
        house.AddMember(person, HouseRole.Treasurer);
        var again = () => house.AddMember(person, HouseRole.Resident);

        // Assert
        house.RoleOf(person).Should().Be(HouseRole.Treasurer);
        house.RoleOf(Guid.NewGuid()).Should().BeNull();
        again.Should().Throw<DomainException>();
    }

    [Fact]
    public void TheLastTreasurer_CannotLeave()
    {
        // Arrange
        var house = NewHouse();
        var treasurer = Guid.NewGuid();
        var resident = Guid.NewGuid();
        house.AddMember(treasurer, HouseRole.Treasurer);
        house.AddMember(resident, HouseRole.Resident);

        // Act
        house.RemoveMember(resident);
        var leave = () => house.RemoveMember(treasurer);

        // Assert
        house.Members.Should().ContainSingle();
        leave.Should().Throw<DomainException>();
    }
}
