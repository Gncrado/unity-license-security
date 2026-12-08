
using LicenseServer.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LicenseServer.Api.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        IConfiguration configuration,
        IPasswordHasher<User> passwordHasher)
    {
        int existingUsers = await db.Users.CountAsync(
            u => u.Username == "player1" ||
                 u.Username == "player2");

        if (existingUsers == 2)
        {
            Console.WriteLine("Demo users already exist.");
            return;
        }

        if (existingUsers != 0)
        {
            throw new InvalidOperationException(
                "Incomplete demo data.");
        }

        string password1 =
            configuration["Seed:Player1Password"]
            ?? throw new InvalidOperationException(
                "Player1 password is missing.");

        string password2 =
            configuration["Seed:Player2Password"]
            ?? throw new InvalidOperationException(
                "Player2 password is missing.");

        var player1 = new User
        {
            Username = "player1"
        };

        var player2 = new User
        {
            Username = "player2"
        };

        player1.PasswordHash =
            passwordHasher.HashPassword(player1, password1);

        player2.PasswordHash =
            passwordHasher.HashPassword(player2, password2);

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        db.Users.AddRange(player1, player2);

        await db.SaveChangesAsync();

        var license = new License
        {
            UserId = player1.Id,
            IsActive = true,
            ExpiresAt = null
        };

        db.Licenses.Add(license);

        await db.SaveChangesAsync();

        await transaction.CommitAsync();

        Console.WriteLine("Demo users created successfully.");
        Console.WriteLine("player1: Active license");
        Console.WriteLine("player2: No license");
    }
}
