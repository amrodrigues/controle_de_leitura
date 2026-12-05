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

public class BookTests
{
    // LIV-01 - Cadastro de livro válido

    [Fact]
    public async Task LIV01_CadastrarLivroValido()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var response = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = "Livro Teste",
                author = "Autora Teste",
                pageCount = 1
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var livro = await LerJson(response);

        var id = livro.GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, id);

        ValidarLivro(
            livro, "Livro Teste", "Autora Teste", 1);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var registro = Assert.Single(
            await db.Books.ToListAsync());

        Assert.Equal(id, registro.Id);
        Assert.Equal("Livro Teste", registro.Title);
        Assert.Equal("Autora Teste", registro.Author);
        Assert.Equal(1, registro.PageCount);
    }


    // LIV-02 - Limites de caracteres

    [Theory]
    [InlineData(2)]
    [InlineData(120)]
    public async Task LIV02_ValidarLimitesDeCaracteres(
        int tamanho)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var titulo = new string('T', tamanho);
        var autora = new string('A', tamanho);

        var response = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = titulo,
                author = autora,
                pageCount = 100
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var livro = await LerJson(response);

        ValidarLivro(livro, titulo, autora, 100);

        var livros = await ListarLivros(client);

        var registrado = Assert.Single(livros);

        Assert.Equal(
            livro.GetProperty("id").GetGuid(),
            registrado.GetProperty("id").GetGuid());

        ValidarLivro(registrado, titulo, autora, 100);
    }


    // LIV-03 - Título ou autora inválidos

    [Theory]
    [InlineData("Title", 0)]
    [InlineData("Title", 1)]
    [InlineData("Title", 121)]
    [InlineData("Author", 0)]
    [InlineData("Author", 1)]
    [InlineData("Author", 121)]
    public async Task LIV03_RecusarCamposInvalidos(
        string campo, int tamanho)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var dados = new Dictionary<string, object>
        {
            ["title"] = "Livro Teste",
            ["author"] = "Autora Teste",
            ["pageCount"] = 100
        };

        var chave = campo.ToLowerInvariant();

        if (tamanho == 0)
            dados.Remove(chave);
        else
            dados[chave] = new string('A', tamanho);

        var response = await client.PostAsJsonAsync(
            "/api/books", dados);

        string mensagem;

        if (campo == "Title")
        {
            mensagem = tamanho == 0
                ? "O título é obrigatório."
                : "O título deve ter entre 2 e 120 caracteres.";
        }
        else
        {
            mensagem = tamanho == 0
                ? "A autora é obrigatória."
                : "A autora deve ter entre 2 e 120 caracteres.";
        }

        await ValidarErro(response, campo, mensagem);

        Assert.Empty(await ListarLivros(client));
    }


    // LIV-04 - Número de páginas inválido

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task LIV04_RecusarQuantidadeInvalidaDePaginas(
        int paginas)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var response = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = "Livro Teste",
                author = "Autora Teste",
                pageCount = paginas
            });

        await ValidarErro(
            response,
            "PageCount",
            "O número de páginas deve ser maior que zero.");

        Assert.Empty(await ListarLivros(client));
    }


    // LIV-05 - Validar caracteres após remover espaços
    // Hipótese de validação a confirmar com a equipe.

    [Theory]
    [InlineData("Title")]
    [InlineData("Author")]
    public async Task LIV05_ValidarCamposComEspacos(
        string campo)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var response = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = campo == "Title"
                    ? " A "
                    : "Livro Teste",

                author = campo == "Author"
                    ? " A "
                    : "Autora Teste",

                pageCount = 100
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Empty(await ListarLivros(client));
    }


    // LIV-06 - Listagem de livros

    [Fact]
    public async Task LIV06_ListarLivrosDaUsuaria()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        Assert.Empty(await ListarLivros(client));

        var id1 = await CriarLivro(
            client, "Primeiro Livro", "Autora A", 100);

        var id2 = await CriarLivro(
            client, "Segundo Livro", "Autora B", 200);

        var livros = await ListarLivros(client);

        Assert.Equal(2, livros.Length);

        var primeiro = Assert.Single(
            livros,
            l => l.GetProperty("id").GetGuid() == id1);

        var segundo = Assert.Single(
            livros,
            l => l.GetProperty("id").GetGuid() == id2);

        ValidarLivro(
            primeiro, "Primeiro Livro", "Autora A", 100);

        ValidarLivro(
            segundo, "Segundo Livro", "Autora B", 200);
    }


    // LIV-07 - Isolamento dos livros por usuária

    [Fact]
    public async Task LIV07_ValidarIsolamentoDeLivros()
    {
        using var factory = new CustomWebApplicationFactory();

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        var idA = await CriarLivro(
            clientA, "Mesmo Livro", "Mesma Autora", 100);

        var idB = await CriarLivro(
            clientB, "Mesmo Livro", "Mesma Autora", 100);

        Assert.NotEqual(idA, idB);

        var livroA = Assert.Single(
            await ListarLivros(clientA));

        var livroB = Assert.Single(
            await ListarLivros(clientB));

        Assert.Equal(
            idA, livroA.GetProperty("id").GetGuid());

        Assert.Equal(
            idB, livroB.GetProperty("id").GetGuid());
    }


    // LIV-08 - Atualização de livro válido

    [Fact]
    public async Task LIV08_AtualizarLivro()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var id = await CriarLivro(client);

        var response = await client.PutAsJsonAsync(
            $"/api/books/{id}",
            new
            {
                title = "Livro Atualizado",
                author = "Autora Atualizada",
                pageCount = 250
            });

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var livro = await LerJson(response);

        Assert.Equal(id, livro.GetProperty("id").GetGuid());

        ValidarLivro(
            livro,
            "Livro Atualizado",
            "Autora Atualizada",
            250);

        var registrado = Assert.Single(
            await ListarLivros(client));

        ValidarLivro(
            registrado,
            "Livro Atualizado",
            "Autora Atualizada",
            250);
    }


    // LIV-09 - Atualização com dados inválidos

    [Fact]
    public async Task LIV09_RecusarAtualizacaoInvalida()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var id = await CriarLivro(client);

        var response = await client.PutAsJsonAsync(
            $"/api/books/{id}",
            new
            {
                title = "Livro Alterado",
                author = "Autora Alterada",
                pageCount = 0
            });

        await ValidarErro(
            response,
            "PageCount",
            "O número de páginas deve ser maior que zero.");

        var livro = Assert.Single(
            await ListarLivros(client));

        Assert.Equal(id, livro.GetProperty("id").GetGuid());

        ValidarLivro(
            livro, "Livro Teste", "Autora Teste", 100);
    }


    // LIV-10 - Livro inexistente ou de outra usuária

    [Theory]
    [InlineData("PUT", false)]
    [InlineData("DELETE", false)]
    [InlineData("PUT", true)]
    [InlineData("DELETE", true)]
    public async Task LIV10_ImpedirAcessoIndevido(
        string metodo, bool livroDeOutraUsuaria)
    {
        using var factory = new CustomWebApplicationFactory();

        using var clientA =
            await CriarClienteAutenticado(factory);

        using var clientB =
            await CriarClienteAutenticado(factory);

        var idB = await CriarLivro(clientB);

        var id = livroDeOutraUsuaria
            ? idB
            : Guid.NewGuid();

        HttpResponseMessage response;

        if (metodo == "PUT")
        {
            response = await clientA.PutAsJsonAsync(
                $"/api/books/{id}",
                new
                {
                    title = "Alteração Indevida",
                    author = "Autora Alterada",
                    pageCount = 200
                });
        }
        else
        {
            response = await clientA.DeleteAsync(
                $"/api/books/{id}");
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var erro = await LerJson(response);

        Assert.Equal(
            "Livro não encontrado.",
            erro.GetProperty("title").GetString());

        var livroB = Assert.Single(
            await ListarLivros(clientB));

        Assert.Equal(idB, livroB.GetProperty("id").GetGuid());

        ValidarLivro(
            livroB, "Livro Teste", "Autora Teste", 100);

        Assert.Empty(await ListarLivros(clientA));
    }


    // LIV-11 - Exclusão de livro fora da estante

    [Fact]
    public async Task LIV11_ExcluirLivro()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var id = await CriarLivro(client);

        var response = await client.DeleteAsync(
            $"/api/books/{id}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.Empty(await ListarLivros(client));

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Books.ToListAsync());
    }


    // LIV-12 - Livro presente na estante

    [Fact]
    public async Task LIV12_ImpedirExclusaoDeLivroNaEstante()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CriarClienteAutenticado(factory);

        var idLivro = await CriarLivro(client);

        var adicionar = await client.PostAsJsonAsync(
            "/api/readings",
            new { bookId = idLivro });

        Assert.Equal(
            HttpStatusCode.Created,
            adicionar.StatusCode);

        var leitura = await LerJson(adicionar);

        var idLeitura = leitura.GetProperty("id").GetGuid();

        var excluir = await client.DeleteAsync(
            $"/api/books/{idLivro}");

        Assert.Equal(
            HttpStatusCode.Conflict,
            excluir.StatusCode);

        var erro = await LerJson(excluir);

        Assert.Equal(
            "Não é possível excluir um livro que está na estante. Retire-o da estante antes.",
            erro.GetProperty("title").GetString());

        var livro = Assert.Single(
            await ListarLivros(client));

        Assert.Equal(
            idLivro, livro.GetProperty("id").GetGuid());

        var retirar = await client.DeleteAsync(
            $"/api/readings/{idLeitura}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            retirar.StatusCode);

        var excluirNovamente = await client.DeleteAsync(
            $"/api/books/{idLivro}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            excluirNovamente.StatusCode);

        Assert.Empty(await ListarLivros(client));
    }


    // MÉTODOS AUXILIARES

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


    private static async Task<Guid> CriarLivro(
        HttpClient client,
        string titulo = "Livro Teste",
        string autora = "Autora Teste",
        int paginas = 100)
    {
        var response = await client.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = titulo,
                author = autora,
                pageCount = paginas
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var livro = await LerJson(response);

        var id = livro.GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, id);

        return id;
    }


    private static async Task<JsonElement[]> ListarLivros(
        HttpClient client)
    {
        var response = await client.GetAsync("/api/books");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var json = await LerJson(response);

        return json.EnumerateArray().ToArray();
    }


    private static async Task<JsonElement> LerJson(
        HttpResponseMessage response)
    {
        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return documento.RootElement.Clone();
    }


    private static void ValidarLivro(
        JsonElement livro,
        string titulo,
        string autora,
        int paginas)
    {
        Assert.Equal(
            titulo,
            livro.GetProperty("title").GetString());

        Assert.Equal(
            autora,
            livro.GetProperty("author").GetString());

        Assert.Equal(
            paginas,
            livro.GetProperty("pageCount").GetInt32());
    }


    private static async Task ValidarErro(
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