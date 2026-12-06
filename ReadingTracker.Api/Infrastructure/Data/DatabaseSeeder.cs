using Microsoft.EntityFrameworkCore;
using ReadingTracker.Api.Domain.Entities;
using ReadingTracker.Api.Domain.Enums;

namespace ReadingTracker.Api.Infrastructure.Data;

/// <summary>
/// Insere dados demonstrativos somente quando a opção SeedDemoData estiver habilitada
/// e o banco ainda não possuir usuários. A execução é idempotente.
/// </summary>
public static class DatabaseSeeder
{
    public const string DemoEmail = "demo@controledeleitura.com";
    public const string DemoPassword = "Demo@123456";

    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        // Não sobrescreve nem mistura dados em um banco que já esteja em uso.
        if (await db.Users.AnyAsync(cancellationToken))
            return;

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = "Usuário Demonstração",
            Email = DemoEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(DemoPassword),
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-90)
        };

        var books = new List<Book>
        {
            NewBook(user.Id, "Dom Casmurro", "Machado de Assis", 256),
            NewBook(user.Id, "O Pequeno Príncipe", "Antoine de Saint-Exupéry", 96),
            NewBook(user.Id, "1984", "George Orwell", 328),
            NewBook(user.Id, "Orgulho e Preconceito", "Jane Austen", 424),
            NewBook(user.Id, "A Revolução dos Bichos", "George Orwell", 152),
            NewBook(user.Id, "Capitães da Areia", "Jorge Amado", 280),
            NewBook(user.Id, "O Hobbit", "J. R. R. Tolkien", 310),
            NewBook(user.Id, "Quarto de Despejo", "Carolina Maria de Jesus", 200),
            NewBook(user.Id, "A Hora da Estrela", "Clarice Lispector", 88),
            NewBook(user.Id, "Ensaio sobre a Cegueira", "José Saramago", 312),
            NewBook(user.Id, "Torto Arado", "Itamar Vieira Junior", 264),
            NewBook(user.Id, "Sapiens", "Yuval Noah Harari", 464)
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var readings = new List<Reading>
        {
            NewReading(user.Id, books[0], ReadingStatus.Lido, today.AddDays(-55), today.AddDays(-40)),
            NewReading(user.Id, books[1], ReadingStatus.Lido, today.AddDays(-35), today.AddDays(-30)),
            NewReading(user.Id, books[2], ReadingStatus.Lido, today.AddDays(-28), today.AddDays(-12)),
            NewReading(user.Id, books[3], ReadingStatus.Lido, today.AddDays(-20), today.AddDays(-5)),
            NewReading(user.Id, books[4], ReadingStatus.Lido, today.AddDays(-15), today.AddDays(-8)),
            NewReading(user.Id, books[5], ReadingStatus.Lendo, today.AddDays(-6), null),
            NewReading(user.Id, books[6], ReadingStatus.Lendo, today.AddDays(-3), null),
            NewReading(user.Id, books[7], ReadingStatus.QueroLer, null, null),
            NewReading(user.Id, books[8], ReadingStatus.QueroLer, null, null),
            NewReading(user.Id, books[9], ReadingStatus.QueroLer, null, null),
            NewReading(user.Id, books[10], ReadingStatus.QueroLer, null, null),
            NewReading(user.Id, books[11], ReadingStatus.QueroLer, null, null)
        };

        var reviews = new List<Review>
        {
            NewReview(readings[0], user.Id, 5, "Uma leitura envolvente e atemporal."),
            NewReview(readings[1], user.Id, 5, "Uma história simples e cheia de significado."),
            NewReview(readings[2], user.Id, 4, "Uma reflexão marcante sobre a sociedade."),
            NewReview(readings[3], user.Id, 4, "Personagens muito bem construídos.")
        };

        var currentYear = DateTime.UtcNow.Year;
        var goals = new List<ReadingGoal>
        {
            new() { Id = Guid.NewGuid(), UserId = user.Id, Year = currentYear, TargetBooks = 12 },
            new() { Id = Guid.NewGuid(), UserId = user.Id, Year = currentYear + 1, TargetBooks = 18 }
        };

        await db.Users.AddAsync(user, cancellationToken);
        await db.Books.AddRangeAsync(books, cancellationToken);
        await db.Readings.AddRangeAsync(readings, cancellationToken);
        await db.Reviews.AddRangeAsync(reviews, cancellationToken);
        await db.ReadingGoals.AddRangeAsync(goals, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static Book NewBook(Guid userId, string title, string author, int pages) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Title = title,
        Author = author,
        PageCount = pages
    };

    private static Reading NewReading(Guid userId, Book book, ReadingStatus status, DateOnly? startedAt, DateOnly? finishedAt) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        BookId = book.Id,
        Book = book,
        Status = status,
        StartedAt = startedAt,
        FinishedAt = finishedAt
    };

    private static Review NewReview(Reading reading, Guid userId, int rating, string comment) => new()
    {
        Id = Guid.NewGuid(),
        ReadingId = reading.Id,
        UserId = userId,
        Rating = rating,
        Comment = comment,
        UpdatedAt = DateTimeOffset.UtcNow
    };
}
