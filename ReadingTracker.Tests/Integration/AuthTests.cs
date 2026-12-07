using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Api.Infrastructure.Data;
using ReadingTracker.Tests.Infrastructure;
using Xunit;

namespace ReadingTracker.Tests.Integration;

public class AuthTests
{
    [Fact]
    public async Task AUTH01_CadastrarUsuarioComDadosValidos()
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        // Verificar se o banco de testes está isolado
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var databasePath = db.Database
            .GetDbConnection().DataSource;

        Assert.StartsWith(
            "reading-tests-",
            Path.GetFileName(databasePath));

        Assert.Equal(
            Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(Path.GetTempPath())),
            Path.GetDirectoryName(
                Path.GetFullPath(databasePath)));

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste123"
        };

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var documento = JsonDocument.Parse(json);

        var resultado = documento.RootElement;

        Assert.False(string.IsNullOrWhiteSpace(
            resultado.GetProperty("token").GetString()));

        Assert.True(DateTimeOffset.TryParse(
            resultado.GetProperty("expiresAt").GetString(),
            out _));

        var user = resultado.GetProperty("user");

        Assert.NotEqual(Guid.Empty,
            user.GetProperty("id").GetGuid());

        Assert.Equal(usuario.name,
            user.GetProperty("name").GetString());

        Assert.Equal(usuario.email,
            user.GetProperty("email").GetString());

        Assert.False(user.TryGetProperty("password", out _));

        Assert.False(user.TryGetProperty("passwordHash", out _));

        Assert.False(resultado.TryGetProperty("password", out _));

        Assert.False(resultado.TryGetProperty("passwordHash", out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AUTH02_ImpedirCadastroComEmailDuplicado(
        bool usarMaiusculas)
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste123"
        };

        var primeiroCadastro = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        Assert.Equal(
            HttpStatusCode.Created,
            primeiroCadastro.StatusCode);

        var usuarioDuplicado = new
        {
            name = "Outra Usuária",
            email = usarMaiusculas
                ? usuario.email.ToUpperInvariant()
                : usuario.email,
            password = "Teste123"
        };

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuarioDuplicado);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var documento = JsonDocument.Parse(json);

        Assert.Equal(409,
            documento.RootElement.GetProperty("status").GetInt32());

        Assert.Equal(
            "Já existe uma conta cadastrada com este e-mail.",
            documento.RootElement.GetProperty("title").GetString());

        Assert.False(
            documento.RootElement.TryGetProperty("token", out _));

        // Confirmar que somente a conta original existe
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var conta = Assert.Single(await db.Users.ToListAsync());

        Assert.Equal(usuario.email, conta.Email);
        Assert.Equal(usuario.name, conta.Name);
    }

    [Fact]
    public async Task AUTH03_ImpedirCadastroComSenhaInvalida()
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste12"
        };

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var documento = JsonDocument.Parse(json);

        var erros = documento.RootElement
            .GetProperty("errors");

        var erroSenha = Assert.Single(
            erros.EnumerateObject(),
            e => e.Name.Equals("Password",
                StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            "A senha deve ter pelo menos 8 caracteres.",
            erroSenha.Value.EnumerateArray()
                .Select(e => e.GetString()));

        Assert.False(documento.RootElement
            .TryGetProperty("token", out _));

        // Confirmar que nenhuma conta foi criada
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Users.ToListAsync());
    }

    [Theory]
    [InlineData("email-invalido", "Informe um e-mail válido.")]
    [InlineData(null, "O e-mail é obrigatório.")]
    public async Task AUTH04_ImpedirCadastroComEmailInvalidoOuAusente(
        string? email, string mensagemEsperada)
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new Dictionary<string, string>
        {
            ["name"] = "Usuária Teste",
            ["password"] = "Teste123"
        };

        if (email != null)
        {
            usuario["email"] = email;
        }

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        using var documento = JsonDocument.Parse(json);

        var erros = documento.RootElement.GetProperty("errors");

        var erroEmail = Assert.Single(
            erros.EnumerateObject(),
            e => e.Name.Equals("Email",
                StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            mensagemEsperada,
            erroEmail.Value.EnumerateArray()
                .Select(e => e.GetString()));

        Assert.False(documento.RootElement
            .TryGetProperty("token", out _));

        // Confirmar que nenhuma conta foi criada
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Users.ToListAsync());
    }
    // AUTH-05 - Cadastro com nome ausente ou tamanho inválido

    [Theory]
    [InlineData(0, "O nome é obrigatório.")]
    [InlineData(1, "O nome deve ter entre 2 e 120 caracteres.")]
    [InlineData(121, "O nome deve ter entre 2 e 120 caracteres.")]
    public async Task AUTH05_ImpedirCadastroComNomeInvalido(
        int tamanhoNome, string mensagemEsperada)
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new Dictionary<string, string>
        {
            ["email"] = $"teste-{Guid.NewGuid()}@example.com",
            ["password"] = "Teste123"
        };

        if (tamanhoNome > 0)
        {
            usuario["name"] = new string('A', tamanhoNome);
        }

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var resultado = documento.RootElement;

        var erroNome = Assert.Single(
            resultado.GetProperty("errors").EnumerateObject(),
            e => e.Name.Equals("Name",
                StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            mensagemEsperada,
            erroNome.Value.EnumerateArray()
                .Select(e => e.GetString()));

        Assert.False(
            resultado.TryGetProperty("token", out _));

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Users.ToListAsync());
    }


    // AUTH-06 - Login com credenciais válidas

    [Fact]
    public async Task AUTH06_RealizarLoginComCredenciaisValidas()
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste123"
        };

        var cadastro = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        Assert.Equal(
            HttpStatusCode.Created,
            cadastro.StatusCode);

        using var documentoCadastro = JsonDocument.Parse(
            await cadastro.Content.ReadAsStringAsync());

        var idCadastrado = documentoCadastro.RootElement
            .GetProperty("user").GetProperty("id").GetGuid();

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { usuario.email, usuario.password });

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var resultado = documento.RootElement;

        var token = resultado.GetProperty("token").GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));

        Assert.True(DateTimeOffset.TryParse(
            resultado.GetProperty("expiresAt").GetString(),
            out var expiracao));

        Assert.True(expiracao > DateTimeOffset.UtcNow);

        var user = resultado.GetProperty("user");

        Assert.NotEqual(Guid.Empty, idCadastrado);

        Assert.Equal(idCadastrado,
            user.GetProperty("id").GetGuid());

        Assert.Equal(usuario.name,
            user.GetProperty("name").GetString());

        Assert.Equal(usuario.email,
            user.GetProperty("email").GetString());

        Assert.False(user.TryGetProperty("password", out _));

        Assert.False(user.TryGetProperty("passwordHash", out _));

        Assert.False(resultado.TryGetProperty("password", out _));

        Assert.False(resultado.TryGetProperty("passwordHash", out _));

        // Validar acesso a uma rota protegida
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer", token);

        var livros = await client.GetAsync("/api/books");

        Assert.Equal(HttpStatusCode.OK, livros.StatusCode);
    }


    // AUTH-07 - Login com senha incorreta ou e-mail inexistente

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AUTH07_RecusarLoginComCredenciaisInvalidas(
        bool emailInexistente)
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste123"
        };

        var cadastro = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        Assert.Equal(
            HttpStatusCode.Created,
            cadastro.StatusCode);

        var credenciais = new
        {
            email = emailInexistente
                ? $"inexistente-{Guid.NewGuid()}@example.com"
                : usuario.email,

            password = emailInexistente
                ? usuario.password
                : "Errada123"
        };

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/login", credenciais);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var resultado = documento.RootElement;

        Assert.Equal(401,
            resultado.GetProperty("status").GetInt32());

        Assert.Equal(
            "E-mail ou senha inválidos.",
            resultado.GetProperty("title").GetString());

        Assert.False(
            resultado.TryGetProperty("token", out _));
    }


    // AUTH-08 - Login com e-mail inválido ou senha ausente

    [Theory]
    [InlineData("email-invalido", "Teste123",
        "Email", "Informe um e-mail válido.")]
    [InlineData("teste@example.com", null,
        "Password", "A senha é obrigatória.")]
    public async Task AUTH08_RecusarLoginComCamposInvalidos(
        string email,
        string? password,
        string campo,
        string mensagemEsperada)
    {
        // Arrange - Preparação
        using var factory = new CustomWebApplicationFactory();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var credenciais = new Dictionary<string, string>
        {
            ["email"] = email
        };

        if (password != null)
        {
            credenciais["password"] = password;
        }

        // Act - Execução
        var response = await client.PostAsJsonAsync(
            "/api/auth/login", credenciais);

        // Assert - Validação
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var resultado = documento.RootElement;

        var erro = Assert.Single(
            resultado.GetProperty("errors").EnumerateObject(),
            e => e.Name.Equals(campo,
                StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            mensagemEsperada,
            erro.Value.EnumerateArray()
                .Select(e => e.GetString()));

        Assert.False(
            resultado.TryGetProperty("token", out _));
    }
    // AUTH-09 - Armazenamento seguro da senha

    [Fact]
    public async Task AUTH09_ValidarArmazenamentoSeguroDaSenha()
    {
        // Arrange
        using var factory = new CustomWebApplicationFactory();

        using var client = CriarClienteAuth(factory);

        var usuario = new
        {
            name = "Usuária Teste",
            email = $"teste-{Guid.NewGuid()}@example.com",
            password = "Teste123"
        };

        // Act
        var response = await client.PostAsJsonAsync(
            "/api/auth/register", usuario);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var conta = Assert.Single(await db.Users.ToListAsync());

        Assert.Equal(usuario.email, conta.Email);

        Assert.False(string.IsNullOrWhiteSpace(conta.PasswordHash));

        Assert.NotEqual(usuario.password, conta.PasswordHash);

        Assert.True(BCrypt.Net.BCrypt.Verify(
            usuario.password, conta.PasswordHash));

        Assert.False(BCrypt.Net.BCrypt.Verify(
            "SenhaErrada123", conta.PasswordHash));
    }


    // AUTH-10 - Acesso sem token

    [Theory]
    [MemberData(nameof(RotasProtegidasAuth))]
    public async Task AUTH10_RecusarAcessoSemToken(
        string metodo, string rota)
    {
        // Arrange
        using var factory = new CustomWebApplicationFactory();

        using var client = CriarClienteAuth(factory);

        using var requisicao = CriarRequisicaoAuth(metodo, rota);

        // Act
        var response = await client.SendAsync(requisicao);

        // Assert
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Empty(await response.Content.ReadAsStringAsync());

        await VerificarBancoAuth(factory, 0);
    }


    // AUTH-11 - Token adulterado ou expirado

    [Theory]
    [MemberData(nameof(TokensInvalidosAuth))]
    public async Task AUTH11_RecusarTokenInvalidoOuExpirado(
        string metodo, string rota, bool expirado)
    {
        // Arrange
        using var factory = new CustomWebApplicationFactory();

        using var client = CriarClienteAuth(factory);

        var conta = await RegistrarContaAuth(client);

        string token;

        if (expirado)
        {
            var config = factory.Services.GetRequiredService<
                Microsoft.Extensions.Configuration.IConfiguration>();

            var chave = new Microsoft.IdentityModel.Tokens
                .SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes(
                        config["Jwt:SecretKey"]!));

            var assinatura = new Microsoft.IdentityModel.Tokens
                .SigningCredentials(
                    chave,
                    Microsoft.IdentityModel.Tokens
                        .SecurityAlgorithms.HmacSha256);

            var jwt = new System.IdentityModel.Tokens.Jwt
                .JwtSecurityToken(
                    issuer: config["Jwt:Issuer"],
                    audience: config["Jwt:Audience"],
                    claims: new[]
                    {
                        new System.Security.Claims.Claim(
                            "sub", conta.id.ToString())
                    },
                    notBefore: DateTime.UtcNow.AddHours(-2),
                    expires: DateTime.UtcNow.AddHours(-1),
                    signingCredentials: assinatura);

            token = new System.IdentityModel.Tokens.Jwt
                .JwtSecurityTokenHandler().WriteToken(jwt);
        }
        else
        {
            var partes = conta.token.Split('.');

            Assert.Equal(3, partes.Length);

            // Adulterar a assinatura do token
            partes[2] =
                (partes[2][0] == 'A' ? "B" : "A")
                + partes[2].Substring(1);

            token = string.Join(".", partes);
        }

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers
                .AuthenticationHeaderValue("Bearer", token);

        using var requisicao = CriarRequisicaoAuth(metodo, rota);

        // Act
        var response = await client.SendAsync(requisicao);

        // Assert
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Empty(await response.Content.ReadAsStringAsync());

        await VerificarBancoAuth(factory, 1);
    }


    // AUTH-12 - Token válido e isolamento dos dados

    [Fact]
    public async Task AUTH12_ValidarTokenEIsolamentoDeDados()
    {
        // Arrange
        using var factory = new CustomWebApplicationFactory();

        using var clientA = CriarClienteAuth(factory);
        using var clientB = CriarClienteAuth(factory);

        var contaA = await RegistrarContaAuth(clientA);
        var contaB = await RegistrarContaAuth(clientB);

        Assert.NotEqual(contaA.id, contaB.id);

        clientA.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers
                .AuthenticationHeaderValue("Bearer", contaA.token);

        clientB.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers
                .AuthenticationHeaderValue("Bearer", contaB.token);

        var livroA = await clientA.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = "Livro da Usuária A",
                author = "Autora A",
                pageCount = 100
            });

        var livroB = await clientB.PostAsJsonAsync(
            "/api/books",
            new
            {
                title = "Livro da Usuária B",
                author = "Autora B",
                pageCount = 200
            });

        Assert.Equal(HttpStatusCode.Created, livroA.StatusCode);
        Assert.Equal(HttpStatusCode.Created, livroB.StatusCode);

        using var criadoA = JsonDocument.Parse(
            await livroA.Content.ReadAsStringAsync());

        using var criadoB = JsonDocument.Parse(
            await livroB.Content.ReadAsStringAsync());

        var idLivroA = criadoA.RootElement
            .GetProperty("id").GetGuid();

        var idLivroB = criadoB.RootElement
            .GetProperty("id").GetGuid();

        // Act
        var responseA = await clientA.GetAsync("/api/books");
        var responseB = await clientB.GetAsync("/api/books");

        // Assert
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);

        using var jsonA = JsonDocument.Parse(
            await responseA.Content.ReadAsStringAsync());

        using var jsonB = JsonDocument.Parse(
            await responseB.Content.ReadAsStringAsync());

        var resultadoA = Assert.Single(
            jsonA.RootElement.EnumerateArray());

        var resultadoB = Assert.Single(
            jsonB.RootElement.EnumerateArray());

        Assert.Equal(
            idLivroA, resultadoA.GetProperty("id").GetGuid());

        Assert.Equal(
            idLivroB, resultadoB.GetProperty("id").GetGuid());

        Assert.NotEqual(
            idLivroB, resultadoA.GetProperty("id").GetGuid());

        Assert.NotEqual(
            idLivroA, resultadoB.GetProperty("id").GetGuid());
    }


    // MÉTODOS AUXILIARES DE AUTENTICAÇÃO

    private static HttpClient CriarClienteAuth(
        CustomWebApplicationFactory factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
    }


    private static async Task<(string token, Guid id)>
        RegistrarContaAuth(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Usuária Teste",
                email = $"teste-{Guid.NewGuid()}@example.com",
                password = "Teste123"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var documento = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var token = documento.RootElement
            .GetProperty("token").GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));

        var id = documento.RootElement
            .GetProperty("user").GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, id);

        return (token!, id);
    }


    // Relação das 13 rotas protegidas

    public static IEnumerable<object[]> RotasProtegidasAuth()
    {
        const string id =
            "00000000-0000-0000-0000-000000000001";

        yield return new object[] { "POST", "/api/books" };
        yield return new object[] { "GET", "/api/books" };
        yield return new object[] { "PUT", $"/api/books/{id}" };
        yield return new object[] { "DELETE", $"/api/books/{id}" };

        yield return new object[] { "POST", "/api/readings" };
        yield return new object[] { "GET", "/api/readings" };
        yield return new object[]
            { "PATCH", $"/api/readings/{id}/status" };
        yield return new object[]
            { "POST", $"/api/readings/reread/{id}" };
        yield return new object[]
            { "DELETE", $"/api/readings/{id}" };
        yield return new object[]
            { "POST", $"/api/readings/{id}/review" };
        yield return new object[]
            { "PUT", $"/api/readings/{id}/review" };

        yield return new object[] { "POST", "/api/goals" };
        yield return new object[] { "PUT", "/api/goals/2026" };
        yield return new object[]
            { "GET", "/api/goals/2026/progress" };
    }


    // Duas variações de token para cada rota

    public static IEnumerable<object[]> TokensInvalidosAuth()
    {
        foreach (var rota in RotasProtegidasAuth())
        {
            yield return new object[]
                { rota[0], rota[1], false };

            yield return new object[]
                { rota[0], rota[1], true };
        }
    }


    private static HttpRequestMessage CriarRequisicaoAuth(
        string metodo, string rota)
    {
        var requisicao = new HttpRequestMessage(
            new HttpMethod(metodo), rota);

        if (metodo == "POST" || metodo == "PUT"
            || metodo == "PATCH")
        {
            object? corpo = null;

            if (rota.StartsWith("/api/books"))
            {
                corpo = new
                {
                    title = "Livro Teste",
                    author = "Autora Teste",
                    pageCount = 100
                };
            }
            else if (rota.EndsWith("/status"))
            {
                corpo = new { status = "Lendo" };
            }
            else if (rota.EndsWith("/review"))
            {
                corpo = new { rating = 5, comment = "Teste" };
            }
            else if (rota == "/api/readings")
            {
                corpo = new
                {
                    bookId = Guid.Parse(
                        "00000000-0000-0000-0000-000000000001")
                };
            }
            else if (rota.StartsWith("/api/goals"))
            {
                corpo = new { year = 2026, targetBooks = 12 };
            }

            if (corpo != null)
            {
                requisicao.Content = JsonContent.Create(corpo);
            }
        }

        return requisicao;
    }


    private static async Task VerificarBancoAuth(
        CustomWebApplicationFactory factory,
        int quantidadeUsuarios)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Equal(
            quantidadeUsuarios,
            await db.Users.CountAsync());

        Assert.Empty(await db.Books.ToListAsync());
        Assert.Empty(await db.Readings.ToListAsync());
        Assert.Empty(await db.Reviews.ToListAsync());
        Assert.Empty(await db.ReadingGoals.ToListAsync());
    }
}