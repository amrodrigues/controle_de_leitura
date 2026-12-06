# Controle de Leitura API

API REST para organizar uma biblioteca pessoal, acompanhar o andamento das leituras, registrar avaliações e definir metas anuais de livros. Cada conta possui seus próprios livros, leituras, avaliações e metas.

## Índice

- [Funcionalidades](#funcionalidades)
- [Tecnologias](#tecnologias)
- [Arquitetura e organização](#arquitetura-e-organização)
- [Diagrama Entidade-Relacionamento (DER)](#diagrama-entidade-relacionamento-der)
- [Regras de negócio](#regras-de-negócio)
- [Pré-requisitos](#pré-requisitos)
- [Configuração](#configuração)
- [Como executar localmente](#como-executar-localmente)
- [Documentação da API](#documentação-da-api)
- [Endpoints](#endpoints)
- [Exemplos de requisição](#exemplos-de-requisição)
- [Banco de dados e migrations](#banco-de-dados-e-migrations)
- [Testes](#testes)
- [Docker](#docker)
- [Integração contínua](#integração-contínua)
- [Segurança](#segurança)
- [Limitações e observações](#limitações-e-observações)

## Funcionalidades

- Cadastro de conta e autenticação de usuárias.
- Emissão de token JWT para autenticação das chamadas protegidas.
- Cadastro, consulta, atualização e exclusão de livros.
- Inclusão de livros na estante pessoal.
- Acompanhamento do status da leitura: `QueroLer`, `Lendo` e `Lido`.
- Registro das datas de início e conclusão.
- Filtro da estante por status e ano de conclusão.
- Registro de releituras, mantendo cada ciclo de leitura como um registro separado.
- Cadastro e atualização de avaliação de uma leitura concluída, com nota e comentário.
- Definição e atualização de metas anuais.
- Consulta do progresso da meta, incluindo quantidade concluída, percentual, livros restantes e média mensal necessária.
- Tratamento centralizado de exceções e respostas de erro.
- Testes unitários e de integração.

> O repositório contém a API e o projeto de testes automatizados. Não há uma aplicação frontend incluída neste projeto.

## Tecnologias

| Tecnologia | Utilização |
|---|---|
| C# | Linguagem da aplicação |
| .NET 10 | Plataforma de desenvolvimento e execução |
| ASP.NET Core Web API | Criação dos endpoints HTTP |
| Entity Framework Core 10 | Mapeamento objeto-relacional e persistência |
| SQLite | Banco de dados relacional |
| Swagger / OpenAPI | Documentação e exploração dos endpoints |
| JWT Bearer | Autenticação das requisições protegidas |
| BCrypt.Net-Next | Hash de senhas |
| xUnit | Testes automatizados |
| Microsoft.AspNetCore.Mvc.Testing | Infraestrutura para testes de integração |
| Coverlet | Coleta de cobertura de testes na pipeline |
| Docker | Containerização da API |
| GitHub Actions | Integração contínua: build e testes |

## Arquitetura e organização

A solução está organizada em dois projetos principais:

```text
controle_de_leitura-main/
├── .github/
│   └── workflows/
│       └── ci.yml
├── ReadingTracker.Api/
│   ├── Controllers/
│   ├── DTOs/
│   ├── Domain/
│   │   ├── Entities/
│   │   ├── Enums/
│   │   └── Exceptions/
│   ├── Infrastructure/
│   │   ├── Data/
│   │   ├── Repositories/
│   │   └── Security/
│   ├── Middleware/
│   ├── Migrations/
│   ├── Services/
│   ├── Properties/
│   ├── Program.cs
│   ├── appsettings.json
│   └── ReadingTracker.Api.csproj
├── ReadingTracker.Tests/
│   ├── Fakes/
│   ├── Infrastructure/
│   ├── Integration/
│   ├── Services/
│   ├── Unit/
│   └── ReadingTracker.Tests.csproj
├── Dockerfile
├── LICENSE
└── README.md
```

### Responsabilidades das camadas

- **Controllers:** recebem as requisições HTTP, obtêm a identidade da usuária autenticada e delegam o processamento aos serviços.
- **DTOs:** definem os formatos de entrada e saída da API e concentram validações dos dados recebidos.
- **Domain/Entities:** contém as entidades `User`, `Book`, `Reading`, `Review` e `ReadingGoal`.
- **Domain/Enums:** contém o enum `ReadingStatus`.
- **Domain/Exceptions:** contém exceções específicas das regras e situações da aplicação.
- **Services:** implementam os casos de uso e as regras de negócio.
- **Infrastructure/Data:** contém o `AppDbContext` e o mapeamento do modelo de dados.
- **Infrastructure/Repositories:** implementa o acesso e as consultas ao banco.
- **Infrastructure/Security:** gera tokens JWT.
- **Middleware:** trata exceções de forma centralizada.
- **Migrations:** registra as alterações versionadas do esquema do banco de dados.
- **ReadingTracker.Tests:** reúne testes unitários, testes dos serviços e testes de integração HTTP.

### Diagrama Entidade-Relacionamento (DER)

O modelo de dados utiliza SQLite e Entity Framework Core. O diagrama representa as cinco entidades do domínio, seus atributos e relacionamentos.

```mermaid
erDiagram
    USER ||..o{ BOOK : cadastra
    USER ||..o{ READING : realiza
    USER ||..o{ READING_GOAL : define
    BOOK ||..o{ READING : possui
    READING ||..o| REVIEW : recebe

    USER {
        Guid Id PK
        string Name
        string Email UK
        string PasswordHash
        DateTimeOffset CreatedAt
    }

    BOOK {
        Guid Id PK
        Guid UserId FK
        string Title
        string Author
        int PageCount
    }

    READING {
        Guid Id PK
        Guid UserId FK
        Guid BookId FK
        ReadingStatus Status "Armazenado como TEXT"
        DateOnly StartedAt "Opcional"
        DateOnly FinishedAt "Opcional"
    }

    REVIEW {
        Guid Id PK
        Guid ReadingId FK, UK
        Guid UserId "Sem FK no banco"
        int Rating
        string Comment "Opcional"
        DateTimeOffset UpdatedAt
    }

    READING_GOAL {
        Guid Id PK
        Guid UserId FK
        int Year
        int TargetBooks
    }
```

**Legenda:** PK = chave primária; FK = chave estrangeira; UK = chave única. Os tipos apresentados correspondem aos tipos do domínio C#.

| Entidade | Tabela no SQLite | Finalidade |
|---|---|---|
| User | Users | Cadastro e autenticação das usuárias. |
| Book | Books | Cadastro dos livros. |
| Reading | Readings | Controle do andamento das leituras e histórico de releituras. |
| Review | Reviews | Nota e comentário de uma leitura concluída. |
| ReadingGoal | ReadingGoals | Metas anuais de leitura. |

**Restrições de integridade**

- `User.Email`: e-mail único.
- `Review.ReadingId`: no máximo uma avaliação por leitura.
- `ReadingGoal (UserId, Year)`: uma meta por usuária e ano.
- `Reading (UserId, BookId)`: índice único parcial para registros cujo `Status` é diferente de `Lido`, permitindo apenas uma leitura ativa por livro e usuária e preservando múltiplas leituras concluídas.

O campo `Review.UserId` armazena o identificador da usuária, mas não possui uma chave estrangeira própria no esquema atual. O relacionamento com a leitura é estabelecido por `ReadingId`.

A estante agrupa as leituras por livro, apresentando os demais registros no histórico (`history`). O histórico não constitui uma tabela adicional; ele é obtido a partir dos registros existentes de `Reading`.

## Regras de negócio

### Usuárias e dados pessoais

- O e-mail é normalizado (remoção de espaços nas extremidades e conversão para minúsculas) antes do cadastro e do login.
- Não é permitido cadastrar mais de uma conta com o mesmo e-mail.
- A senha é armazenada como hash BCrypt, não em texto puro.
- Os livros, leituras e metas são associados à usuária autenticada. As consultas e operações verificam essa associação.

### Livros

- Título e autora devem ter entre 2 e 120 caracteres após a remoção de espaços nas extremidades.
- A quantidade de páginas deve ser maior que zero.
- Um livro não pode ser excluído enquanto estiver na estante. Primeiro é necessário remover seus registros de leitura da estante.

### Leituras e estante

Os status possíveis são:

| Status | Significado |
|---|---|
| `QueroLer` | Livro adicionado à estante, ainda não iniciado |
| `Lendo` | Leitura em andamento |
| `Lido` | Leitura concluída |

O fluxo de status é sequencial: `QueroLer` → `Lendo` → `Lido`. Não é permitido pular etapas nem retornar de `Lido` para um status anterior.

- Ao adicionar um livro à estante, o status inicial é `QueroLer`.
- Não é permitido adicionar novamente à estante um livro que já possua registro nela.
- Ao passar para `Lendo`, a data de início informada é utilizada; se não for informada, a API utiliza a data atual em UTC.
- Para passar para `Lido`, a data de conclusão é obrigatória.
- A data de conclusão não pode ser anterior à data de início efetiva.
- Para registrar uma releitura, o livro precisa estar na estante e todos os registros anteriores desse livro precisam estar com status `Lido`. A releitura cria um novo registro com status inicial `QueroLer`.
- A estante pode ser filtrada por status e por ano de conclusão. O filtro de ano considera apenas leituras concluídas naquele ano.

### Avaliações

- Só é possível avaliar uma leitura com status `Lido`.
- A nota deve estar entre 1 e 5.
- O comentário é opcional e pode ter até 1.000 caracteres.
- Cada registro de leitura possui uma avaliação; uma nova chamada ao endpoint atualiza a avaliação existente.

### Metas anuais

- O ano deve estar entre 2000 e 2100.
- A meta deve ser maior que zero e não pode ultrapassar 10.000 livros.
- Cada usuária pode ter uma meta por ano. Para alterar uma meta existente, deve ser utilizado o endpoint de atualização.
- A quantidade concluída considera registros com status `Lido` e data de conclusão no ano da meta.
- O percentual é calculado com base na meta e na quantidade concluída.
- A quantidade restante nunca é apresentada como valor negativo.
- Para o ano corrente, a média mensal considera também o mês atual. Para anos futuros, são considerados 12 meses; para anos anteriores, não há meses restantes.

## Pré-requisitos

Para executar o projeto localmente, instale:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Git (opcional, para clonar o repositório)

Para executar em container, instale também o Docker.

## Configuração

A aplicação exige duas configurações que não estão definidas no `appsettings.json` versionado:

- `Jwt:SecretKey`: chave usada para assinar e validar os tokens JWT. Utilize uma chave forte, privada e com pelo menos 32 caracteres.
- `ConnectionStrings:DefaultConnection`: caminho/conexão do banco SQLite.

O emissor, o público e o tempo de expiração possuem valores no código de configuração do projeto:

| Configuração | Valor utilizado no projeto |
|---|---|
| `Jwt:Issuer` | `ReadingTracker.Api` |
| `Jwt:Audience` | `ReadingTracker.Client` |
| `Jwt:ExpirationHours` | `8` |

Não coloque chaves reais, senhas ou outros segredos no Git. Para desenvolvimento local, é possível utilizar User Secrets:

```bash
cd ReadingTracker.Api

dotnet user-secrets set "Jwt:SecretKey" "SUBSTITUA_POR_UMA_CHAVE_FORTE_COM_PELO_MENOS_32_CARACTERES"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Data Source=readingtracker.db"
```

Também é possível fornecer as configurações por variáveis de ambiente. No ASP.NET Core, `:` é representado por `__`:

```text
Jwt__SecretKey
Jwt__Issuer
Jwt__Audience
Jwt__ExpirationHours
ConnectionStrings__DefaultConnection
```

## Como executar localmente

1. Clone o repositório:

   ```bash
   git clone <URL_DO_REPOSITORIO>
   cd controle_de_leitura-main
   ```

2. Configure os User Secrets conforme a seção [Configuração](#configuração), utilizando uma chave JWT própria.

3. Restaure as dependências e compile a API:

   ```bash
   dotnet restore ReadingTracker.Api/ReadingTracker.Api.csproj
   dotnet build ReadingTracker.Api/ReadingTracker.Api.csproj
   ```

4. Execute a aplicação:

   ```bash
   dotnet run --project ReadingTracker.Api/ReadingTracker.Api.csproj
   ```

5. Abra o Swagger no endereço correspondente ao perfil de execução:

   - Perfil `http`: `http://localhost:5000/swagger`
   - Perfil `https`: `https://localhost:7297/swagger` (ou `http://localhost:5037/swagger`)

O projeto aplica as migrations pendentes automaticamente durante a inicialização da API. Certifique-se de que a conexão com o banco esteja configurada antes de iniciar.

## Documentação da API

A documentação interativa é disponibilizada pelo Swagger em `/swagger` enquanto a aplicação está em execução.

Os endpoints protegidos exigem um token JWT. No Swagger, clique em **Authorize** e informe o token recebido no cadastro ou login, conforme a instrução apresentada na própria interface.

### Padrão de autenticação

1. Cadastre uma conta em `POST /api/auth/register` ou autentique-se em `POST /api/auth/login`.
2. Copie o campo `token` da resposta.
3. Envie o token nas chamadas protegidas usando o cabeçalho:

   ```http
   Authorization: Bearer SEU_TOKEN_JWT
   ```

## Endpoints

### Autenticação — `/api/auth`

| Método | Rota | Descrição | Acesso |
|---|---|---|---|
| `POST` | `/api/auth/register` | Cria uma conta e retorna usuário e token JWT | Público |
| `POST` | `/api/auth/login` | Autentica e retorna usuário e token JWT | Público |

### Livros — `/api/books`

Todos os endpoints exigem autenticação.

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/books` | Cadastra um livro |
| `GET` | `/api/books` | Lista os livros da usuária autenticada |
| `PUT` | `/api/books/{id}` | Atualiza um livro |
| `DELETE` | `/api/books/{id}` | Exclui um livro que não esteja na estante |

### Leituras — `/api/readings`

Todos os endpoints exigem autenticação.

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/readings` | Adiciona um livro à estante com status `QueroLer` |
| `GET` | `/api/readings` | Lista a estante; aceita filtros opcionais `status` e `year` |
| `PATCH` | `/api/readings/{id}/status` | Avança o status da leitura |
| `POST` | `/api/readings/reread/{bookId}` | Cria uma nova leitura para um livro já concluído |
| `DELETE` | `/api/readings/{id}` | Remove um registro de leitura da estante |
| `PUT` | `/api/readings/{id}/review` | Cria ou atualiza a avaliação de uma leitura concluída |

Exemplos de filtros:

```http
GET /api/readings?status=Lendo
GET /api/readings?status=Lido&year=2026
GET /api/readings?year=2026
```

### Metas — `/api/goals`

Todos os endpoints exigem autenticação.

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/goals` | Cria uma meta anual |
| `PUT` | `/api/goals/{year}` | Atualiza a quantidade de livros da meta do ano |
| `GET` | `/api/goals/{year}/progress` | Consulta o progresso da meta anual |

## Exemplos de requisição

Os exemplos abaixo mostram os principais formatos JSON esperados pela API. Os identificadores `{bookId}` e `{readingId}` devem ser substituídos pelos valores retornados nas respostas anteriores.

### 1. Cadastro de conta

`POST /api/auth/register`

```json
{
  "name": "Maria",
  "email": "maria@example.com",
  "password": "SenhaForte123"
}
```

A resposta contém os dados da usuária, o token JWT e a data/hora de expiração (`expiresAt`). O cadastro retorna HTTP `201`.

### 2. Login

`POST /api/auth/login`

```json
{
  "email": "maria@example.com",
  "password": "SenhaForte123"
}
```

O login retorna HTTP `200` com os dados da usuária e o token JWT.

### 3. Cadastro de livro

`POST /api/books`

```json
{
  "title": "O Pequeno Príncipe",
  "author": "Antoine de Saint-Exupéry",
  "pageCount": 96
}
```

Guarde o `id` retornado para utilizar nas operações seguintes.

### 4. Adicionar livro à estante

`POST /api/readings`

```json
{
  "bookId": "00000000-0000-0000-0000-000000000000"
}
```

O registro é criado com status `QueroLer`. A resposta contém o identificador da leitura (`id`), diferente do identificador do livro (`bookId`).

### 5. Consultar a estante

`GET /api/readings`

Para filtrar, utilize os parâmetros de consulta:

```http
GET /api/readings?status=QueroLer
GET /api/readings?status=Lido&year=2026
```

### 6. Iniciar uma leitura

`PATCH /api/readings/{readingId}/status`

```json
{
  "status": "Lendo",
  "startedAt": "2026-01-10",
  "finishedAt": null
}
```

Se `startedAt` não for informado, a API utiliza a data atual em UTC.

### 7. Concluir uma leitura

`PATCH /api/readings/{readingId}/status`

```json
{
  "status": "Lido",
  "startedAt": null,
  "finishedAt": "2026-02-05"
}
```

A data de início já registrada é mantida quando `startedAt` não é enviado. A data de conclusão é obrigatória.

### 8. Avaliar uma leitura concluída

`PUT /api/readings/{readingId}/review`

```json
{
  "rating": 5,
  "comment": "Uma leitura marcante."
}
```

A nota deve ser um número inteiro de 1 a 5. O comentário pode ser `null` ou omitido.

### 9. Criar uma meta anual

`POST /api/goals`

```json
{
  "year": 2026,
  "targetBooks": 24
}
```

### 10. Atualizar uma meta

`PUT /api/goals/2026`

```json
{
  "targetBooks": 30
}
```

### 11. Consultar o progresso da meta

`GET /api/goals/2026/progress`

A resposta inclui `year`, `targetBooks`, `completedBooks`, `completionPercentage`, `remainingBooks`, `remainingMonths` e `requiredMonthlyAverage`.

### 12. Registrar uma releitura

`POST /api/readings/reread/{bookId}`

O `bookId` é o identificador do livro cadastrado. A releitura cria outro registro de leitura com status `QueroLer`, desde que todos os registros anteriores daquele livro estejam concluídos.

## Banco de dados e migrations

O projeto utiliza SQLite com Entity Framework Core. O contexto `AppDbContext` mapeia as entidades:

- `User`
- `Book`
- `Reading`
- `Review`
- `ReadingGoal`

As migrations ficam em `ReadingTracker.Api/Migrations`. A migration inicial está versionada no repositório e a aplicação executa `Database.Migrate()` durante a inicialização.

Para criar uma nova migration, com a ferramenta `dotnet-ef` disponível, execute a partir da pasta do projeto da API:

```bash
cd ReadingTracker.Api
dotnet ef migrations add NomeDaMigration
dotnet ef database update
```

Se a ferramenta ainda não estiver instalada, consulte a documentação oficial do EF Core para instalar o `dotnet-ef` compatível com a versão do projeto.

## Testes

O projeto de testes utiliza xUnit e contém:

- **Testes unitários:** verificam regras dos serviços, especialmente leituras e metas.
- **Testes de integração:** exercitam os endpoints HTTP, autenticação, validações e persistência usando a infraestrutura de testes do ASP.NET Core.
- **Fakes e infraestrutura de teste:** fornecem implementações auxiliares e uma fábrica customizada da aplicação para os cenários de integração.

Para restaurar, compilar e executar os testes a partir da raiz do repositório:

```bash
dotnet restore ReadingTracker.Tests/ReadingTracker.Tests.csproj
dotnet build ReadingTracker.Tests/ReadingTracker.Tests.csproj --no-restore
dotnet test ReadingTracker.Tests/ReadingTracker.Tests.csproj
```

Para coletar cobertura localmente, o projeto inclui o pacote Coverlet Collector. A pipeline do GitHub Actions executa os testes com coleta de cobertura e publica os resultados como artefato.

# Deploy no Back4app — ReadingTracker API (.NET 10 + SQLite)

Documentação do processo de deploy da aplicação **ReadingTracker.Api** em **.NET 10** utilizando **Docker** e **SQLite** no **Back4app Containers**, sem necessidade de cartão de crédito.

---

## Visão Geral da Arquitetura e Ambiente

* **Aplicação:** API em **.NET 10** (`ReadingTracker.Api`) com autenticação **JWT** e documentação **Swagger** (`Swashbuckle`)
* **Banco de dados:** **SQLite** (`readingtracker.db`, gravado em `/tmp/readingtracker.db` no contêiner)
* **Contêiner:** `Dockerfile` na raiz do repositório expondo a porta **8080**
* **Hospedagem:** **Back4app Containers** (plano gratuito, sem exigência de cartão de crédito)[cite: 2, 5]

---

## Passo a Passo do Deploy

### 1. Acesso ao Repositório (Fork para Conta Pessoal)
Como o repositório colaborativo não pertencia a uma organização gerenciada diretamente no GitHub, foi criado um **Fork** para a conta pessoal (`amrodrigues/controle_de_leitura`), onde o aplicativo **Back4App Containers** já estava instalado e autorizado[cite: 4, 5].

1. Criar o fork do repositório para a conta do GitHub.
2. Garantir que o `Dockerfile` (na raiz do repositório) e as alterações de código estejam na branch principal (`principal`).
3. No Back4app, escolher a opção de deploy de código existente (**Eu já tenho o código para colocar online.**) e conectar ao repositório do GitHub[cite: 2, 5].

### 2. Configuração de Variáveis de Ambiente (`__`)
O ASP.NET Core mapeia chaves aninhadas do `appsettings.json` para variáveis de ambiente usando **duplo sublinhado (`__`)**. No `appsettings.json` do projeto:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=readingtracker.db"
  },
  "Jwt": {
    "Issuer": "ReadingTracker.Api",
    "Audience": "ReadingTracker.Client",
    "SecretKey": "ChaveSecretaSuperSeguraComMaisDe32Caracteres_2026!",
    "ExpirationHours": 8
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

Variáveis correspondentes configuradas para o ambiente de produção:

| Variável de Ambiente | Valor de Exemplo / Produção | Observação |
| :--- | :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Define o ambiente de execução do .NET |
| `ConnectionStrings__DefaultConnection` | `Data Source=/tmp/readingtracker.db` | Caminho gravável dentro do contêiner |
| `Jwt__Issuer` | `ReadingTracker.Api` | Emissor do token JWT |
| `Jwt__Audience` | `ReadingTracker.Client` | Público/audiência do token JWT |
| `Jwt__SecretKey` | `<chave_com_pelo_menos_32_caracteres>` | Chave secreta usada para assinar o JWT |
| `Jwt__ExpirationHours` | `8` | Tempo de expiração do token em horas |

### 3. Tratamento de Inicialização no `Program.cs`
Durante os testes de subida, o contêiner chegou a encerrar na inicialização por conta de `System.InvalidOperationException: Jwt:SecretKey não configurado.` no `Program.cs`[cite: 5]. Para evitar que o processo encerre caso a variável não esteja presente no ambiente:

```csharp
var secretKey = builder.Configuration["Jwt:SecretKey"]
    ?? builder.Configuration["Jwt__SecretKey"]
    ?? "ChaveSecretaSuperSeguraComMaisDe32Caracteres_2026!";
```

### 4. Acesso ao Swagger e Rota Inicial
* Acessar a URL gerada pelo Back4app (ex.: `https://controledeleitura-xcjtq9yw.back4.app/swagger`)[cite: 5, 6].
* Caso a raiz (`/`) retorne `404` por não haver rota na raiz, ou caso o Swagger esteja restrito a `Development`, configurar no `Program.cs`:

```csharp
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "ReadingTracker API v1");
    // Use "" (string vazia) se quiser abrir o Swagger direto na raiz "/"
    options.RoutePrefix = "swagger";
});
```

---

## Troubleshooting Rápido

* **Erro `Jwt:SecretKey não configurado` nos logs:** conferir se `Jwt__SecretKey` está definida com duplo sublinhado (`__`) e tem tamanho compatível com o algoritmo HMAC configurado, ou garantir fallback no `Program.cs`[cite: 5].
* **HTTP 404 na raiz (`/`):** acessar `/swagger` diretamente ou configurar `RoutePrefix = string.Empty` / redirecionamento de `/` para `/swagger` no `Program.cs`[cite: 6].
* **Persistência em SQLite (`/tmp/readingtracker.db`):** o diretório `/tmp` permite escrita no contêiner, mas em ambientes efêmeros de contêiner os dados locais podem ser resetados a cada novo deploy ou reinício do serviço.

Com o container em execução, a API estará disponível em `http://localhost:8080`. O Swagger pode ser acessado em `http://localhost:8080/swagger`.

## Integração contínua

O workflow `.github/workflows/ci.yml` define a pipeline **CI - Controle de Leitura**, executada em:

- Push para a branch `main`;
- Pull request direcionado à branch `main`;
- Execução manual (`workflow_dispatch`).

As etapas configuradas são:

1. Checkout do repositório.
2. Configuração do .NET 10.
3. Restauração das dependências do projeto de testes.
4. Build do projeto de testes e suas referências.
5. Execução dos testes automatizados com coleta de cobertura.
6. Publicação dos resultados dos testes como artefato, inclusive quando uma etapa anterior falhar (`if: always()`).

## Segurança

- Os endpoints de livros, leituras e metas exigem autenticação (`[Authorize]`).
- Cadastro e login são públicos (`[AllowAnonymous]`).
- A identidade da usuária é obtida a partir das claims do token JWT.
- As operações de dados são filtradas pelo identificador da usuária autenticada.
- As senhas são protegidas com BCrypt.
- A chave JWT deve ser mantida fora do controle de versão e fornecida por configuração segura.

## Limitações e observações

- O projeto disponibilizado contém a API backend e os testes; não inclui interface web ou mobile.
- O banco configurado é SQLite. O arquivo do banco precisa estar em um caminho gravável e persistente no ambiente de execução.
- O Swagger é disponibilizado pela configuração atual da aplicação durante a execução.
- O repositório compactado não permite comprovar o uso de Issues, GitHub Projects, branches ou Pull Requests; esses itens dependem do histórico e das configurações do repositório remoto.
- A existência dos testes no código não substitui sua execução. Execute os comandos da seção [Testes](#testes) para confirmar o resultado no seu ambiente.

## Licença

Consulte o arquivo [LICENSE](LICENSE) para os termos de uso e distribuição do projeto.
