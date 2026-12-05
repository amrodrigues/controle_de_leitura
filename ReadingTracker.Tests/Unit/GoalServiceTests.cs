using ReadingTracker.Api.Domain.Entities;
using ReadingTracker.Api.Infrastructure.Repositories;
using ReadingTracker.Api.Services;
using Xunit;

namespace ReadingTracker.Tests.Unit;

public class GoalServiceTests
{
    // UT-03 - Cálculo do progresso da meta

    [Theory]
    [InlineData(5, 10, 41.7, 7, 3, 2.3)]
    [InlineData(12, 10, 100.0, 0, 3, 0.0)]
    [InlineData(13, 10, 108.3, 0, 3, 0.0)]
    [InlineData(10, 12, 83.3, 2, 1, 2.0)]
    public async Task UT03_CalcularProgressoDaMeta(
        int concluidos,
        int mes,
        double percentual,
        int restantes,
        int mesesRestantes,
        double media)
    {
        // Arrange
        var usuarioId = Guid.NewGuid();

        var meta = new ReadingGoal
        {
            UserId = usuarioId,
            Year = 2026,
            TargetBooks = 12
        };

        var repositorioMetas =
            new GoalRepositoryFake(meta);

        var repositorioLeituras =
            new ReadingRepositoryFake
            {
                QuantidadeConcluida = concluidos
            };

        var service = new GoalService(
            repositorioMetas,
            repositorioLeituras,
            new RelogioUnitario(mes));

        // Act
        var resultado = await service.GetProgressAsync(
            usuarioId, 2026);

        // Assert
        Assert.Equal(2026, resultado.Year);

        Assert.Equal(12, resultado.TargetBooks);

        Assert.Equal(
            concluidos,
            resultado.CompletedBooks);

        Assert.Equal(
            (decimal)percentual,
            resultado.CompletionPercentage);

        Assert.Equal(
            restantes,
            resultado.RemainingBooks);

        Assert.Equal(
            mesesRestantes,
            resultado.RemainingMonths);

        Assert.Equal(
            (decimal)media,
            resultado.RequiredMonthlyAverage);

        var consulta = Assert.Single(
            repositorioLeituras.Consultas);

        Assert.Equal(usuarioId, consulta.UsuarioId);

        Assert.Equal(2026, consulta.Ano);
    }


    // UT-04 - Contagem por usuária e ano da meta

    [Fact]
    public async Task UT04_ConsultarContagemPorUsuarioEAno()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();

        var meta = new ReadingGoal
        {
            UserId = usuarioId,
            Year = 2025,
            TargetBooks = 10
        };

        var repositorioMetas =
            new GoalRepositoryFake(meta);

        var repositorioLeituras =
            new ReadingRepositoryFake
            {
                QuantidadeConcluida = 2
            };

        var service = new GoalService(
            repositorioMetas,
            repositorioLeituras,
            new RelogioUnitario(10));

        // Act
        var resultado = await service.GetProgressAsync(
            usuarioId, 2025);

        // Assert
        var consulta = Assert.Single(
            repositorioLeituras.Consultas);

        Assert.Equal(
            usuarioId, consulta.UsuarioId);

        Assert.Equal(2025, consulta.Ano);

        Assert.Equal(2025, resultado.Year);

        Assert.Equal(10, resultado.TargetBooks);

        Assert.Equal(2, resultado.CompletedBooks);

        Assert.Equal(
            20m, resultado.CompletionPercentage);

        Assert.Equal(8, resultado.RemainingBooks);

        Assert.Equal(0, resultado.RemainingMonths);

        Assert.Equal(
            0m, resultado.RequiredMonthlyAverage);
    }
}


// Repositório simulado de metas

internal sealed class GoalRepositoryFake
    : IGoalRepository
{
    private readonly ReadingGoal _meta;

    public GoalRepositoryFake(ReadingGoal meta)
    {
        _meta = meta;
    }

    public Task<ReadingGoal?> GetByUserAndYearAsync(
        Guid userId,
        int year,
        CancellationToken ct = default)
    {
        ReadingGoal? resultado =
            _meta.UserId == userId && _meta.Year == year
                ? _meta
                : null;

        return Task.FromResult(resultado);
    }

    public Task AddAsync(
        ReadingGoal goal,
        CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task SaveChangesAsync(
        CancellationToken ct = default)
        => throw new NotImplementedException();
}