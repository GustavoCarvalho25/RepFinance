using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;
using RepFinance.Infrastructure.Persistence.Repositories;
using RepFinance.Integration.Tests.Infrastructure;

namespace RepFinance.Integration.Tests.Persistence;

public class ResidentAndRoomPersistenceTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task ListResidents_OnlyActive_ShouldSkipFormerResidents()
    {
        // Arrange
        var oscar = new Resident("Oscar");
        var cadu = new Resident("Cadu");
        cadu.Deactivate();

        await using (var context = CreateContext())
        {
            var repository = new ResidentRepository(context);
            repository.Add(oscar);
            repository.Add(cadu);
            await context.SaveChangesAsync();
        }

        // Act
        await using var verification = CreateContext();
        var active = await new ResidentRepository(verification).ListAsync(onlyActive: true);

        // Assert
        active.Select(r => r.Name).Should().Equal("Oscar");
    }

    [Fact]
    public async Task SaveAndReloadRoom_ShouldKeepScoreAndCapacity()
    {
        // Arrange
        var room = new Room("Quarto Fundo Maior", new RoomScore(8.95m), capacity: 3);

        await using (var context = CreateContext())
        {
            new RoomRepository(context).Add(room);
            await context.SaveChangesAsync();
        }

        // Act
        await using var verification = CreateContext();
        var loaded = await new RoomRepository(verification).GetByIdAsync(room.Id);

        // Assert
        loaded!.Name.Should().Be("Quarto Fundo Maior");
        loaded.Score.Should().Be(new RoomScore(8.95m));
        loaded.Capacity.Should().Be(3);
    }
}
