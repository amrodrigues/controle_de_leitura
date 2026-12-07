using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Tests.Infrastructure;
using Xunit;

namespace ReadingTracker.Tests.Integration;

public class GoalTests
{
    // META-01 - Criar meta anual válida

    [Fact]
    public async Task META01_CriarMetaAnual()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        var response = await client.PostAsJsonAsync(
            "/api/goals",
            new { year = 2026, targetBooks = 12 });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        ValidarProgresso(
            await LerJson(response),
            2026, 12, 0, 0m, 12, 3, 4m);

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 0, 0m, 12, 3, 4m);
    }


    // META-02 - Impedir meta duplicada

    [Fact]
    public async Task META02_ImpedirMetaDuplicada()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        var response = await client.PostAsJsonAsync(
            "/api/goals",
            new { year = 2026, targetBooks = 20 });

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);

        var erro = await LerJson(response);

        Assert.Equal(
            "Já existe uma meta cadastrada para o ano 2026. Utilize a rota de atualização.",
            erro.GetProperty("title").GetString());

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 0, 0m, 12, 3, 4m);
    }


    // META-03 - Metas em anos e contas diferentes

    [Fact]
    public async Task META03_CriarMetasIndependentes()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        await CriarMeta(clientA, 2026, 12);
        await CriarMeta(clientA, 2027, 24);
        await CriarMeta(clientB, 2026, 30);

        ValidarProgresso(
            await ConsultarMeta(clientA, 2026),
            2026, 12, 0, 0m, 12, 3, 4m);

        ValidarProgresso(
            await ConsultarMeta(clientA, 2027),
            2027, 24, 0, 0m, 24, 12, 2m);

        ValidarProgresso(
            await ConsultarMeta(clientB, 2026),
            2026, 30, 0, 0m, 30, 3, 10m);
    }


    // META-04 - Impedir metas e anos inválidos

    [Theory]
    [InlineData("POST", 2026, 0, "TargetBooks")]
    [InlineData("POST", 2026, -1, "TargetBooks")]
    [InlineData("POST", 2026, 10001, "TargetBooks")]
    [InlineData("PUT", 2026, 0, "TargetBooks")]
    [InlineData("PUT", 2026, -1, "TargetBooks")]
    [InlineData("PUT", 2026, 10001, "TargetBooks")]
    [InlineData("POST", 1999, 12, "Year")]
    [InlineData("POST", 2101, 12, "Year")]
    public async Task META04_ImpedirDadosInvalidos(
        string metodo,
        int ano,
        int quantidade,
        string campo)
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        HttpResponseMessage response;

        if (metodo == "PUT")
        {
            await CriarMeta(client, ano, 12);

            response = await client.PutAsJsonAsync(
                $"/api/goals/{ano}",
                new { targetBooks = quantidade });
        }
        else
        {
            response = await client.PostAsJsonAsync(
                "/api/goals",
                new
                {
                    year = ano,
                    targetBooks = quantidade
                });
        }

        var mensagem = campo == "Year"
            ? "Informe um ano válido."
            : "A meta deve ser maior que zero.";

        await ValidarErroCampo(
            response, campo, mensagem);

        if (metodo == "PUT")
        {
            ValidarProgresso(
                await ConsultarMeta(client, ano),
                ano, 12, 0, 0m, 12, 3, 4m);
        }
        else
        {
            var consulta = await client.GetAsync(
                $"/api/goals/{ano}/progress");

            Assert.Equal(
                HttpStatusCode.NotFound,
                consulta.StatusCode);
        }
    }


    // META-05 - Atualizar meta anual

    [Fact]
    public async Task META05_AtualizarMetaAnual()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        await CriarLeitura(
            client, "Lido",
            "2026-03-10", "2026-03-20");

        var response = await client.PutAsJsonAsync(
            "/api/goals/2026",
            new { targetBooks = 15 });

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        ValidarProgresso(
            await LerJson(response),
            2026, 15, 1, 6.7m, 14, 3, 4.7m);

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 15, 1, 6.7m, 14, 3, 4.7m);
    }


    // META-06 - Impedir consulta ou alteração indevida

    [Theory]
    [InlineData("GET", false)]
    [InlineData("PUT", false)]
    [InlineData("GET", true)]
    [InlineData("PUT", true)]
    public async Task META06_ImpedirAcessoIndevido(
        string metodo, bool metaDeOutraUsuaria)
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        await CriarMeta(clientB, 2026, 12);

        var ano = metaDeOutraUsuaria ? 2026 : 2025;

        HttpResponseMessage response;

        if (metodo == "GET")
        {
            response = await clientA.GetAsync(
                $"/api/goals/{ano}/progress");
        }
        else
        {
            response = await clientA.PutAsJsonAsync(
                $"/api/goals/{ano}",
                new { targetBooks = 99 });
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var erro = await LerJson(response);

        Assert.Equal(
            $"Meta para o ano {ano} não encontrada.",
            erro.GetProperty("title").GetString());

        Assert.False(
            erro.TryGetProperty("targetBooks", out _));

        ValidarProgresso(
            await ConsultarMeta(clientB, 2026),
            2026, 12, 0, 0m, 12, 3, 4m);

        var consultaA = await clientA.GetAsync(
            $"/api/goals/{ano}/progress");

        Assert.Equal(
            HttpStatusCode.NotFound,
            consultaA.StatusCode);
    }


    // META-07 - Calcular progresso parcial

    [Fact]
    public async Task META07_CalcularProgressoParcial()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        await CriarLeiturasConcluidas(client, 5);

        // Leituras que não devem entrar na contagem
        await CriarLeitura(client, "QueroLer");

        await CriarLeitura(client, "Lendo");

        await CriarLeitura(
            client, "Lido",
            "2025-03-10", "2025-03-20");

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 5, 41.7m, 7, 3, 2.3m);
    }


    // META-08 - Considerar o ano da conclusão

    [Fact]
    public async Task META08_ConsiderarAnoDaConclusao()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2025, 12);
        await CriarMeta(client, 2026, 12);

        await CriarLeitura(
            client, "Lido",
            "2025-12-20", "2026-01-10");

        ValidarProgresso(
            await ConsultarMeta(client, 2025),
            2025, 12, 0, 0m, 12, 0, 0m);

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 1, 8.3m, 11, 3, 3.7m);
    }


    // META-09 - Meta atingida e ultrapassada

    [Fact]
    public async Task META09_CalcularMetaAtingidaEUltrapassada()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        await CriarLeiturasConcluidas(client, 12);

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 12, 100m, 0, 3, 0m);

        await CriarLeitura(client, "Lido");

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 13, 108.3m, 0, 3, 0m);
    }


    // META-10 - Metas futuras e passadas
    // Política identificada no código; confirmar com o time.

    [Theory]
    [InlineData(2025, 0)]
    [InlineData(2027, 12)]
    public async Task META10_CalcularMetasDeOutrosAnos(
        int ano, int mesesEsperados)
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, ano, 24);

        var mediaEsperada =
            mesesEsperados == 0 ? 0m : 2m;

        ValidarProgresso(
            await ConsultarMeta(client, ano),
            ano, 24, 0, 0m, 24,
            mesesEsperados, mediaEsperada);
    }


    // META-11 - Calcular média em dezembro

    [Fact]
    public async Task META11_CalcularMediaEmDezembro()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz, 12);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        await CriarLeiturasConcluidas(client, 10);

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 10, 83.3m, 2, 1, 2m);
    }


    // META-12 - Isolamento entre usuárias

    [Fact]
    public async Task META12_ValidarIsolamentoDoProgresso()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        await CriarMeta(clientA, 2026, 12);
        await CriarMeta(clientB, 2026, 12);

        await CriarLeiturasConcluidas(clientA, 2);
        await CriarLeiturasConcluidas(clientB, 5);

        ValidarProgresso(
            await ConsultarMeta(clientA, 2026),
            2026, 12, 2, 16.7m, 10, 3, 3.3m);

        ValidarProgresso(
            await ConsultarMeta(clientB, 2026),
            2026, 12, 5, 41.7m, 7, 3, 2.3m);
    }
    // META-13 - Contabilizar releituras na meta anual

    [Fact]
    public async Task META13_ContabilizarReleiturasNaMeta()
    {
        using var raiz = new CustomWebApplicationFactory();
        using var factory = ConfigurarRelogio(raiz);
        using var client = await CriarClienteAutenticado(factory);

        await CriarMeta(client, 2026, 12);

        // Primeira leitura concluída
        var primeiraLeitura = await CriarLeitura(
            client, "Lido",
            "2026-03-10", "2026-03-20");

        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 1, 8.3m, 11, 3, 3.7m);

        // Consultar o identificador do livro
        var consulta = await client.GetAsync(
            "/api/readings");

        Assert.Equal(
            HttpStatusCode.OK, consulta.StatusCode);

        var estante = await LerJson(consulta);

        var livro = Assert.Single(
            estante.GetProperty("items").EnumerateArray().ToArray());

        Assert.Equal(
            primeiraLeitura,
            livro.GetProperty("id").GetGuid());

        var livroId = livro.GetProperty("bookId").GetGuid();

        // Registrar releitura
        var response = await client.PostAsync(
            $"/api/readings/reread/{livroId}", null);

        Assert.Equal(
            HttpStatusCode.Created, response.StatusCode);

        var releitura = await LerJson(response);

        var releituraId = releitura.GetProperty("id").GetGuid();

        Assert.NotEqual(primeiraLeitura, releituraId);

        // Releitura planejada não conta na meta
        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 1, 8.3m, 11, 3, 3.7m);

        // Iniciar releitura
        var iniciar = await client.PatchAsJsonAsync(
            $"/api/readings/{releituraId}/status",
            new
            {
                status = "Lendo",
                startedAt = "2026-04-10"
            });

        Assert.Equal(
            HttpStatusCode.OK, iniciar.StatusCode);

        // Releitura em andamento não conta na meta
        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 1, 8.3m, 11, 3, 3.7m);

        // Concluir releitura
        var concluir = await client.PatchAsJsonAsync(
            $"/api/readings/{releituraId}/status",
            new
            {
                status = "Lido",
                finishedAt = "2026-04-20"
            });

        Assert.Equal(
            HttpStatusCode.OK, concluir.StatusCode);

        // Duas leituras concluídas do mesmo livro
        ValidarProgresso(
            await ConsultarMeta(client, 2026),
            2026, 12, 2, 16.7m, 10, 3, 3.3m);
    }

    // METODOS AUXILIARES

    private static WebApplicationFactory<Program>
        ConfigurarRelogio(
            CustomWebApplicationFactory factory,
            int mes = 10)
    {
        return factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(
                    new RelogioFixo(mes));
            });
        });
    }


    private static async Task<HttpClient>
        CriarClienteAutenticado(
            WebApplicationFactory<Program> factory)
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

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var json = await LerJson(response);

        var token = json.GetProperty("token").GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        return client;
    }


    private static async Task<JsonElement> CriarMeta(
        HttpClient client, int ano, int quantidade)
    {
        var response = await client.PostAsJsonAsync(
            "/api/goals",
            new
            {
                year = ano,
                targetBooks = quantidade
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var meta = await LerJson(response);

        Assert.Equal(
            ano,
            meta.GetProperty("year").GetInt32());

        Assert.Equal(
            quantidade,
            meta.GetProperty("targetBooks").GetInt32());

        return meta;
    }


    private static async Task<JsonElement> ConsultarMeta(
        HttpClient client, int ano)
    {
        var response = await client.GetAsync(
            $"/api/goals/{ano}/progress");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        return await LerJson(response);
    }


    private static async Task CriarLeiturasConcluidas(
        HttpClient client, int quantidade)
    {
        for (int i = 0; i < quantidade; i++)
        {
            await CriarLeitura(client, "Lido");
        }
    }


    private static async Task<Guid> CriarLeitura(
        HttpClient client,
        string status,
        string inicio = "2026-03-10",
        string termino = "2026-03-20")
    {
        var livro = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = $"Livro Teste {Guid.NewGuid()}",
                author = "Autora Teste",
                pageCount = 100
            });

        Assert.Equal(
            HttpStatusCode.Created,
            livro.StatusCode);

        var livroJson = await LerJson(livro);

        var livroId = livroJson.GetProperty("id").GetGuid();

        var leitura = await client.PostAsJsonAsync(
            "/api/readings",
            new { bookId = livroId });

        Assert.Equal(
            HttpStatusCode.Created,
            leitura.StatusCode);

        var leituraJson = await LerJson(leitura);

        var leituraId =
            leituraJson.GetProperty("id").GetGuid();

        if (status == "Lendo" || status == "Lido")
        {
            var iniciar = await client.PatchAsJsonAsync(
                $"/api/readings/{leituraId}/status",
                new
                {
                    status = "Lendo",
                    startedAt = inicio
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
                    finishedAt = termino
                });

            Assert.Equal(
                HttpStatusCode.OK,
                concluir.StatusCode);
        }

        return leituraId;
    }


    private static async Task<JsonElement> LerJson(
        HttpResponseMessage response)
    {
        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return documento.RootElement.Clone();
    }


    private static void ValidarProgresso(
        JsonElement meta,
        int ano,
        int quantidade,
        int concluidos,
        decimal percentual,
        int restantes,
        int meses,
        decimal media)
    {
        Assert.Equal(
            ano,
            meta.GetProperty("year").GetInt32());

        Assert.Equal(
            quantidade,
            meta.GetProperty("targetBooks").GetInt32());

        Assert.Equal(
            concluidos,
            meta.GetProperty("completedBooks").GetInt32());

        Assert.Equal(
            percentual,
            meta.GetProperty("completionPercentage")
                .GetDecimal());

        Assert.Equal(
            restantes,
            meta.GetProperty("remainingBooks").GetInt32());

        Assert.Equal(
            meses,
            meta.GetProperty("remainingMonths").GetInt32());

        Assert.Equal(
            media,
            meta.GetProperty("requiredMonthlyAverage")
                .GetDecimal());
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


    // Relógio controlado para testar os cálculos

    private sealed class RelogioFixo(int mes)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(
                2026, mes, 1,
                12, 0, 0, TimeSpan.Zero);
        }
    }
}