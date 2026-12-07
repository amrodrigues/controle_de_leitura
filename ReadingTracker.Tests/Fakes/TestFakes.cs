using ReadingTracker.Api.Domain.Entities;
using ReadingTracker.Api.Domain.Enums;
using ReadingTracker.Api.Infrastructure.Repositories;

namespace ReadingTracker.Tests.Fakes;

public class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

public class FakeBookRepository : IBookRepository
{
    public List<Book> Items { get; } = [];

    public Task<List<Book>> GetAllByUserAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(b => b.UserId == userId).ToList());

    public Task<Book?> GetByIdAndUserAsync(Guid bookId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(b => b.Id == bookId && b.UserId == userId));

    public Task<bool> IsInShelfAsync(Guid bookId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(false);

    public Task AddAsync(Book book, CancellationToken ct = default)
    {
        Items.Add(book);
        return Task.CompletedTask;
    }

    public void Delete(Book book) => Items.Remove(book);

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

public class FakeReadingRepository : IReadingRepository
{
    public List<Reading> Items { get; } = [];
    public List<Review> Reviews { get; } = [];

    public Task<List<Reading>> GetByUserAsync(
        Guid userId,
        ReadingStatus? status,
        int? year,
        CancellationToken ct = default)
    {
        var query = FilterItems(userId, status, year);
        return Task.FromResult(query.ToList());
    }

    public Task<(List<Reading> Readings, int TotalCount)> GetPageByUserAsync(
        Guid userId,
        ReadingStatus? status,
        int? year,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = FilterItems(userId, status, year);

        var groups = query
            .GroupBy(r => r.BookId)
            .OrderByDescending(group => group.Any(r => r.Status != ReadingStatus.Lido))
            .ThenByDescending(group => group.Max(r => r.FinishedAt))
            .ThenBy(group => group.First().Book.Title)
            .ToList();

        var totalCount = groups.Count;
        var readings = groups
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .SelectMany(group => group)
            .ToList();

        return Task.FromResult((readings, totalCount));
    }

    private IEnumerable<Reading> FilterItems(Guid userId, ReadingStatus? status, int? year)
    {
        var query = Items.Where(r => r.UserId == userId);

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        if (year.HasValue)
            query = query.Where(r => r.Status == ReadingStatus.Lido && r.FinishedAt?.Year == year.Value);

        return query;
    }

    public Task<Reading?> GetByIdAndUserAsync(Guid readingId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id == readingId && r.UserId == userId));

    public Task<bool> ExistsBookInShelfAsync(Guid bookId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(r => r.BookId == bookId && r.UserId == userId));

    public Task<int> CountCompletedByUserAndYearAsync(Guid userId, int year, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(r =>
            r.UserId == userId &&
            r.Status == ReadingStatus.Lido &&
            r.FinishedAt.HasValue &&
            r.FinishedAt.Value.Year == year));

    public Task AddAsync(Reading reading, CancellationToken ct = default)
    {
        Items.Add(reading);
        return Task.CompletedTask;
    }

    public Task AddReviewAsync(Review review, CancellationToken ct = default)
    {
        Reviews.Add(review);
        var reading = Items.FirstOrDefault(r => r.Id == review.ReadingId);
        if (reading is not null)
            reading.Review = review;
        return Task.CompletedTask;
    }

    public void Delete(Reading reading) => Items.Remove(reading);

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

public class FakeGoalRepository : IGoalRepository
{
    public List<ReadingGoal> Items { get; } = [];

    public Task<ReadingGoal?> GetByUserAndYearAsync(Guid userId, int year, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(g => g.UserId == userId && g.Year == year));

    public Task AddAsync(ReadingGoal goal, CancellationToken ct = default)
    {
        Items.Add(goal);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}
