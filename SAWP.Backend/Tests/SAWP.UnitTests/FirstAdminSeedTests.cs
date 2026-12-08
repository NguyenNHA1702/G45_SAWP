using Core.Configuration;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace SAWP.UnitTests;

/// <summary>
/// The first Admin account created from Seed:Admin (DbInitializer.SeedFirstAdminAsync). OVR-16: its name follows the same
/// person-name rule as every other name in SAWP.
/// </summary>
public class FirstAdminSeedTests
{
    private const string ValidPassword = "Admin@12345";

    private static async Task<ApplicationDbContext> NewDatabaseWithRoles()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var context = new ApplicationDbContext(options);
        await DbInitializer.SeedRolesAsync(context);
        return context;
    }

    private static FirstAdminOptions Settings(string fullName) => new()
    {
        Email = "admin@truong.edu.vn", Password = ValidPassword, FullName = fullName
    };

    [Theory]
    [InlineData("Admin")]                    // one word
    [InlineData("Quản trị viên (Hệ thống)")] // brackets
    [InlineData("Quản trị viên 1")]          // a digit
    public async Task OVR16_NameBreaksTheRule_StopsWithAClearError_NoAccountCreated(string fullName)
    {
        await using var context = await NewDatabaseWithRoles();

        var seed = () => DbInitializer.SeedFirstAdminAsync(context, Settings(fullName));

        (await seed.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().StartWith("Seed:Admin:FullName");
        (await context.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task OVR16_NoNameSet_UsesTheDefaultName()
    {
        await using var context = await NewDatabaseWithRoles();

        await DbInitializer.SeedFirstAdminAsync(context, Settings(""));

        (await context.Users.SingleAsync()).FullName.Should().Be(FirstAdminOptions.DefaultFullName);
    }

    [Fact]
    public async Task OVR16_ValidName_IsStoredTrimmedOnly()
    {
        await using var context = await NewDatabaseWithRoles();

        await DbInitializer.SeedFirstAdminAsync(context, Settings("  Lê Văn Quản  "));

        (await context.Users.SingleAsync()).FullName.Should().Be("Lê Văn Quản");
    }
}
