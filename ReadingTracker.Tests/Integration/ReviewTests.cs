using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Api.Infrastructure.Data;
using ReadingTracker.Tests.Infrastructure;
using Xunit;

namespace ReadingTracker.Tests.Integration;

public class ReviewTests
{
    // AVL-01 - Avaliar leitura concluída com nota 1

    [Fact]
    public async Task AVL01_CriarAvaliacaoComNotaMinima()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");

        var response = await Avaliar(
            client, leituraId, 1, "Minha avaliação");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var avaliacao = await LerJson(response);

        var id = avaliacao.GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, id);

        ValidarAvaliacao(
            avaliacao, leituraId, 1, "Minha avaliação");

        var registrada = await ConsultarAvaliacao(
            client, leituraId);

        Assert.Equal(
            id, registrada.GetProperty("id").GetGuid());

        ValidarAvaliacao(
            registrada, leituraId, 1, "Minha avaliação");

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var registro = Assert.Single(
            await db.Reviews.ToListAsync());

        Assert.Equal(id, registro.Id);
        Assert.Equal(leituraId, registro.ReadingId);
        Assert.Equal(1, registro.Rating);
        Assert.Equal("Minha avaliação", registro.Comment);
    }


    // AVL-02 - Nota máxima sem comentário

    [Fact]
    public async Task AVL02_CriarAvaliacaoSemComentario()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");

        var response = await client.PostAsJsonAsync(
            $"/api/readings/{leituraId}/review",
            new { rating = 5 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        ValidarAvaliacao(
            await LerJson(response),
            leituraId, 5, null);

        ValidarAvaliacao(
            await ConsultarAvaliacao(client, leituraId),
            leituraId, 5, null);
    }


    // AVL-03 - Impedir notas inválidas

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task AVL03_ImpedirNotasInvalidas(int nota)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");

        // Tentar criar uma avaliação inválida
        var response = await Avaliar(
            client, leituraId, nota, "Nota inválida");

        await ValidarErroCampo(
            response,
            "Rating",
            "A nota deve ser entre 1 e 5.");

        Assert.Equal(
            JsonValueKind.Null,
            (await ConsultarAvaliacao(client, leituraId))
                .ValueKind);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.Reviews.CountAsync());

        // Criar uma avaliação válida
        var criada = await Avaliar(
            client, leituraId, 3, "Avaliação original");

        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);

        // Tentar criar uma nova avaliação com nota inválida
        var segundaTentativa = await Avaliar(
            client, leituraId, nota, "Alteração inválida");

        await ValidarErroCampo(
            segundaTentativa,
            "Rating",
            "A nota deve ser entre 1 e 5.");

        var preservada = await ConsultarAvaliacao(
            client, leituraId);

        ValidarAvaliacao(
            preservada, leituraId, 3, "Avaliação original");

        Assert.Equal(1, await db.Reviews.CountAsync());
    }


    // AVL-04 - Avaliar somente leituras concluídas

    [Theory]
    [InlineData("QueroLer")]
    [InlineData("Lendo")]
    public async Task AVL04_ImpedirAvaliacaoNaoConcluida(
        string status)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, status);

        var response = await Avaliar(
            client, leituraId, 5, "Teste");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var erro = await LerJson(response);

        Assert.Equal(
            "Apenas leituras concluídas (Lido) podem receber avaliação.",
            erro.GetProperty("title").GetString());

        await ValidarErroCampo(
            response,
            "Status",
            "Apenas leituras concluídas (Lido) podem receber avaliação.");

        Assert.Equal(
            JsonValueKind.Null,
            (await ConsultarAvaliacao(client, leituraId))
                .ValueKind);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Reviews.ToListAsync());
    }


    // AVL-05 - Impedir mais de uma avaliação por leitura

    [Fact]
    public async Task AVL05_ImpedirAvaliacaoDuplicada()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");

        var primeira = await Avaliar(
            client, leituraId, 2, "Comentário original");

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);

        var original = await LerJson(primeira);

        var idOriginal = original.GetProperty("id").GetGuid();

        var response = await Avaliar(
            client, leituraId, 5, "Comentário atualizado");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var registrada = await ConsultarAvaliacao(
            client, leituraId);

        Assert.Equal(
            idOriginal,
            registrada.GetProperty("id").GetGuid());

        ValidarAvaliacao(
            registrada,
            leituraId, 2, "Comentário original");

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var registro = Assert.Single(
            await db.Reviews.ToListAsync());

        Assert.Equal(idOriginal, registro.Id);
        Assert.Equal(2, registro.Rating);
        Assert.Equal("Comentário original", registro.Comment);
    }


    // AVL-05A - Atualizar avaliação sem recriar o registro

    [Fact]
    public async Task AVL05A_AtualizarAvaliacaoExistente()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");
        var criada = await Avaliar(client, leituraId, 2, "Comentário original");
        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);
        var avaliacaoOriginal = await LerJson(criada);
        var idOriginal = avaliacaoOriginal.GetProperty("id").GetGuid();

        var atualizada = await client.PutAsJsonAsync(
            $"/api/readings/{leituraId}/review",
            new { rating = 5, comment = "Comentário atualizado" });

        Assert.Equal(HttpStatusCode.OK, atualizada.StatusCode);
        var resposta = await LerJson(atualizada);
        Assert.Equal(idOriginal, resposta.GetProperty("id").GetGuid());
        ValidarAvaliacao(resposta, leituraId, 5, "Comentário atualizado");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var registro = Assert.Single(await db.Reviews.ToListAsync());
        Assert.Equal(idOriginal, registro.Id);
        Assert.Equal(5, registro.Rating);
        Assert.Equal("Comentário atualizado", registro.Comment);
    }


    // AVL-06 - Impedir avaliação indevida

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AVL06_ImpedirAvaliacaoIndevida(
        bool leituraDeOutraUsuaria)
    {
        using var factory = new CustomWebApplicationFactory();

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        var leituraB = await CriarLeitura(clientB, "Lido");

        var criada = await Avaliar(
            clientB, leituraB, 3, "Avaliação original");

        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);

        var original = await LerJson(criada);

        var id = leituraDeOutraUsuaria
            ? leituraB
            : Guid.NewGuid();

        var response = await Avaliar(
            clientA, id, 1, "Alteração indevida");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var erro = await LerJson(response);

        Assert.Equal(
            "Leitura não encontrada na estante.",
            erro.GetProperty("title").GetString());

        Assert.False(erro.TryGetProperty("rating", out _));
        Assert.False(erro.TryGetProperty("comment", out _));

        var preservada = await ConsultarAvaliacao(
            clientB, leituraB);

        Assert.Equal(
            original.GetProperty("id").GetGuid(),
            preservada.GetProperty("id").GetGuid());

        ValidarAvaliacao(
            preservada, leituraB, 3, "Avaliação original");

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var registro = Assert.Single(
            await db.Reviews.ToListAsync());

        Assert.Equal(leituraB, registro.ReadingId);
        Assert.Equal(3, registro.Rating);
        Assert.Equal("Avaliação original", registro.Comment);
    }


    // AVL-07 - Limite de caracteres do comentário

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)]
    public async Task AVL07_ValidarLimiteComentario(
        int tamanho)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var leituraId = await CriarLeitura(client, "Lido");

        var comentario = new string('A', tamanho);

        var response = await Avaliar(
            client, leituraId, 5, comentario);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        if (tamanho == 1000)
        {
            Assert.Equal(
                HttpStatusCode.Created,
                response.StatusCode);

            ValidarAvaliacao(
                await LerJson(response),
                leituraId, 5, comentario);

            ValidarAvaliacao(
                await ConsultarAvaliacao(client, leituraId),
                leituraId, 5, comentario);

            var registro = Assert.Single(
                await db.Reviews.ToListAsync());

            Assert.Equal(comentario, registro.Comment);
        }
        else
        {
            await ValidarErroCampo(
                response,
                "Comment",
                "O comentário deve ter no máximo 1000 caracteres.");

            Assert.Equal(
                JsonValueKind.Null,
                (await ConsultarAvaliacao(client, leituraId))
                    .ValueKind);

            Assert.Empty(await db.Reviews.ToListAsync());
        }
    }


    // METODOS AUXILIARES

    private static async Task<HttpClient>
        CriarClienteAutenticado(
            CustomWebApplicationFactory factory)
    {
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Usuária Teste",
                email = $"teste-{Guid.NewGuid()}@example.com",
                password = "Teste123"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var json = await LerJson(response);

        var token = json.GetProperty("token").GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        return client;
    }


    private static async Task<Guid> CriarLeitura(
        HttpClient client, string status)
    {
        var livro = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = "Livro Teste",
                author = "Autora Teste",
                pageCount = 100
            });

        Assert.Equal(HttpStatusCode.Created, livro.StatusCode);

        var livroJson = await LerJson(livro);

        var livroId = livroJson.GetProperty("id").GetGuid();

        var leitura = await client.PostAsJsonAsync(
            "/api/readings",
            new { bookId = livroId });

        Assert.Equal(
            HttpStatusCode.Created,
            leitura.StatusCode);

        var leituraJson = await LerJson(leitura);

        var leituraId = leituraJson.GetProperty("id").GetGuid();

        if (status == "Lendo" || status == "Lido")
        {
            var iniciar = await client.PatchAsJsonAsync(
                $"/api/readings/{leituraId}/status",
                new
                {
                    status = "Lendo",
                    startedAt = "2026-03-10"
                });

            Assert.Equal(
                HttpStatusCode.OK,
                iniciar.StatusCode);
        }

        if (status == "Lido")
        {
            var concluir = await client.PatchAsJsonAsync(
                $"/api/readings/{leituraId}/status",
                new
                {
                    status = "Lido",
                    finishedAt = "2026-03-20"
                });

            Assert.Equal(
                HttpStatusCode.OK,
                concluir.StatusCode);
        }

        return leituraId;
    }


    private static Task<HttpResponseMessage> Avaliar(
        HttpClient client,
        Guid leituraId,
        int nota,
        string? comentario)
    {
        return client.PostAsJsonAsync(
            $"/api/readings/{leituraId}/review",
            new
            {
                rating = nota,
                comment = comentario
            });
    }


    private static async Task<JsonElement> ConsultarAvaliacao(
        HttpClient client, Guid leituraId)
    {
        var response = await client.GetAsync("/api/readings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await LerJson(response);

        var leitura = Assert.Single(
            json.GetProperty("items").EnumerateArray(),
            l => l.GetProperty("id").GetGuid() == leituraId);

        return leitura.GetProperty("review").Clone();
    }


    private static async Task<JsonElement> LerJson(
        HttpResponseMessage response)
    {
        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return documento.RootElement.Clone();
    }


    private static void ValidarAvaliacao(
        JsonElement avaliacao,
        Guid leituraId,
        int nota,
        string? comentario)
    {
        Assert.NotEqual(
            Guid.Empty,
            avaliacao.GetProperty("id").GetGuid());

        Assert.Equal(
            leituraId,
            avaliacao.GetProperty("readingId").GetGuid());

        Assert.Equal(
            nota,
            avaliacao.GetProperty("rating").GetInt32());

        Assert.Equal(
            comentario,
            avaliacao.GetProperty("comment").GetString());

        Assert.True(DateTimeOffset.TryParse(
            avaliacao.GetProperty("updatedAt").GetString(),
            out _));
    }


    private static async Task ValidarErroCampo(
        HttpResponseMessage response,
        string campo,
        string mensagem)
    {
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var json = await LerJson(response);

        var erro = Assert.Single(
            json.GetProperty("errors").EnumerateObject(),
            e => e.Name.Equals(
                campo,
                StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            mensagem,
            erro.Value.EnumerateArray()
                .Select(e => e.GetString()));
    }
}