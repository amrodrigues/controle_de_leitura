using ReadingTracker.Api.Domain.Entities;
using ReadingTracker.Api.Domain.Enums;
using ReadingTracker.Api.Domain.Exceptions;
using ReadingTracker.Api.DTOs;
using ReadingTracker.Api.Services;
using ReadingTracker.Tests.Fakes;

namespace ReadingTracker.Tests.Services;

public class ReadingServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeBookRepository _bookRepo = new();
    private readonly FakeReadingRepository _readingRepo = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly ReadingService _sut;

    public ReadingServiceTests()
    {
        _sut = new ReadingService(_readingRepo, _bookRepo, _timeProvider);
    }

    private Book SeedBook(string title = "Clean Code")
    {
        var book = new Book
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            Title = title,
            Author = "Robert C. Martin",
            PageCount = 425
        };
        _bookRepo.Items.Add(book);
        return book;
    }

    [Fact]
    public async Task AddToShelfAsync_ValidBook_AddsWithQueroLerStatus()
    {
        var book = SeedBook();

        var result = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));

        Assert.Equal(book.Id, result.BookId);
        Assert.Equal(ReadingStatus.QueroLer, result.Status);
        Assert.Single(_readingRepo.Items);
    }

    [Fact]
    public async Task AddToShelfAsync_BookAlreadyInShelf_ThrowsConflictAppException()
    {
        var book = SeedBook();
        await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));

        await Assert.ThrowsAsync<ConflictAppException>(() =>
            _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id)));
    }

    [Fact]
    public async Task UpdateStatusAsync_QueroLerToLidoDirectly_ThrowsValidationRuleException()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));

        var request = new UpdateReadingStatusRequest(ReadingStatus.Lido, null, new DateOnly(2026, 5, 10));

        await Assert.ThrowsAsync<ValidationRuleException>(() =>
            _sut.UpdateStatusAsync(_userId, reading.Id, request));
    }

    [Fact]
    public async Task UpdateStatusAsync_QueroLerToLendo_SetsStartedAtToTodayWhenNull()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));

        var updated = await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lendo, null, null));

        Assert.Equal(ReadingStatus.Lendo, updated.Status);
        Assert.Equal(new DateOnly(2026, 5, 10), updated.StartedAt);
    }

    [Fact]
    public async Task UpdateStatusAsync_LendoToLidoWithoutFinishedAt_ThrowsValidationRuleException()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lendo, new DateOnly(2026, 5, 1), null));

        await Assert.ThrowsAsync<ValidationRuleException>(() =>
            _sut.UpdateStatusAsync(_userId, reading.Id,
                new UpdateReadingStatusRequest(ReadingStatus.Lido, null, null)));
    }

    [Fact]
    public async Task UpdateStatusAsync_FinishedAtBeforeStartedAt_ThrowsValidationRuleException()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lendo, new DateOnly(2026, 5, 10), null));

        await Assert.ThrowsAsync<ValidationRuleException>(() =>
            _sut.UpdateStatusAsync(_userId, reading.Id,
                new UpdateReadingStatusRequest(ReadingStatus.Lido, null, new DateOnly(2026, 5, 5))));
    }

    [Fact]
    public async Task UpsertReviewAsync_ReadingNotLido_ThrowsValidationRuleException()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));

        await Assert.ThrowsAsync<ValidationRuleException>(() =>
            _sut.UpsertReviewAsync(_userId, reading.Id, new UpsertReviewRequest(5, "Excelente!")));
    }

    [Fact]
    public async Task UpsertReviewAsync_ReadingLido_CreatesAndUpdatesReview()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lendo, new DateOnly(2026, 5, 1), null));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lido, null, new DateOnly(2026, 5, 10)));

        var created = await _sut.UpsertReviewAsync(_userId, reading.Id, new UpsertReviewRequest(4, "  Muito bom  "));
        Assert.Equal(4, created.Rating);
        Assert.Equal("Muito bom", created.Comment);

        var updated = await _sut.UpsertReviewAsync(_userId, reading.Id, new UpsertReviewRequest(5, "Obra-prima"));
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal(5, updated.Rating);
        Assert.Equal("Obra-prima", updated.Comment);
    }

    [Fact]
    public async Task ReReadAsync_WhenBookIsLido_CreatesNewReadingWithQueroLer()
    {
        var book = SeedBook();
        var reading = await _sut.AddToShelfAsync(_userId, new AddReadingRequest(book.Id));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lendo, new DateOnly(2026, 5, 1), null));
        await _sut.UpdateStatusAsync(_userId, reading.Id,
            new UpdateReadingStatusRequest(ReadingStatus.Lido, null, new DateOnly(2026, 5, 10)));

        var reRead = await _sut.ReReadAsync(_userId, book.Id);

        Assert.NotEqual(reading.Id, reRead.Id);
        Assert.Equal(ReadingStatus.QueroLer, reRead.Status);
        Assert.Equal(2, _readingRepo.Items.Count);
    }
}