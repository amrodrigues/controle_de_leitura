# Controle de Leitura API

API REST para organizar uma biblioteca pessoal, acompanhar o andamento das leituras, registrar avaliações e definir metas anuais de livros. Cada conta possui seus próprios livros, leituras, avaliações e metas.

## Índice

- [Funcionalidades](#funcionalidades)
- [Tecnologias](#tecnologias)
- [Arquitetura e organização](#arquitetura-e-organização)
- [Regras de negócio](#regras-de-negócio)
- [Pré-requisitos](#pré-requisitos)
- [Configuração](#configuração)
- [Como executar localmente](#como-executar-localmente)
- [Documentação da API](#documentação-da-api)
- [Endpoints](#endpoints)
- [Exemplos de requisição](#exemplos-de-requisição)
- [Banco de dados e migrations](#banco-de-dados-e-migrations)
- [Diagrama Entidade-Relacionamento (DER)](#diagrama-entidade-relacionamento-der)
- [Testes](#testes)
- [Docker](#docker)
- [Deploy no Back4app](#deploy-no-back4app)
- [Integração contínua](#integração-contínua)
- [Segurança](#segurança)
- [Limitações e observações](#limitações-e-observações)
- [Licença](#licença)

## Funcionalidades

- Cadastro de conta e autenticação de usuárias.
- Emissão de token JWT para autenticação das chamadas protegidas.
- Cadastro, consulta, atualização e exclusão de livros.
- Inclusão de livros na estante pessoal.
- Acompanhamento do status da leitura: `QueroLer`, `Lendo` e `Lido`.
- Registro das datas de início e conclusão.
- Filtro da estante por status e ano de conclusão.
- Registro de releituras, mantendo cada ciclo de leitura como um registro separado e apresentando o histórico agrupado por livro na estante.
- Cadastro e atualização de avaliação de uma leitura concluída, com nota e comentário.
- Definição e atualização de metas anuais.
- Consulta do progresso da meta, incluindo quantidade concluída, percentual, livros restantes e média mensal necessária.
- Aplicação web responsiva para gerenciar livros, leituras, avaliações e metas.
- Tratamento centralizado de exceções e respostas de erro.
- Testes unitários e de integração.

## Tecnologias

| Tecnologia | Utilização |
|---|---|
| C# | Linguagem da aplicação |
| .NET 10 | Plataforma de desenvolvimento e execução |
| ASP.NET Core Web API | Criação dos endpoints HTTP |
| Angular | Aplicação web do controle de leitura |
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

A solução está organizada em três projetos principais:

```text
controle-de-leitura/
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
│   ├── ReadingTracker.Api.http
│   ├── ReadingTracker.Api.slnx
│   └── ReadingTracker.Api.csproj
├── ReadingTracker.Tests/
│   ├── Fakes/
│   ├── Infrastructure/
│   ├── Integration/
│   ├── Services/
│   ├── Unit/
│   └── ReadingTracker.Tests.csproj
├── frontend/
│   ├── src/
│   ├── angular.json
│   ├── package.json
│   └── proxy.conf.json
├── .gitignore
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
- **frontend:** aplicação Angular responsável pela experiência web e pelo consumo da API.

## Regras de negócio

### Usuárias e dados pessoais

- O e-mail é normalizado (remoção de espaços nas extremidades e conversão para minúsculas) antes do cadastro e do login.
- Não é permitido cadastrar mais de uma conta com o mesmo e-mail.
- A senha é armazenada como hash BCrypt, não em texto puro.
- Os livros, leituras e metas são associados à usuária autenticada. As consultas e operações verificam essa associação.

### Livros

- Título e autora devem ter entre 2 e 120 caracteres tanto no valor recebido quanto após a remoção de espaços nas extremidades.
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
- Não é permitido adicionar novamente à estante um livro que já possua registro nela pela rota de inclusão. Para uma nova leitura de um livro concluído, utilize a rota de releitura.
- Apenas uma leitura ativa (`QueroLer` ou `Lendo`) é permitida por livro e usuária, inclusive em solicitações simultâneas, por meio de índice único parcial no banco.
- Ao passar para `Lendo`, a data de início informada é utilizada; se não for informada, a API utiliza a data atual em UTC.
- Para passar para `Lido`, a data de conclusão é obrigatória.
- Ao concluir, é possível informar uma nova data de início; se ela não for informada, a data de início registrada é mantida.
- A data de conclusão não pode ser anterior à data de início efetiva.
- Para registrar uma releitura, o livro precisa estar na estante e todos os registros anteriores desse livro precisam estar com status `Lido`. A releitura cria um novo registro com status inicial `QueroLer`.
- A estante retorna uma entrada por livro, priorizando a leitura ativa ou, na sua ausência, a leitura concluída mais recente. Os demais registros aparecem em `history`, com seus identificadores, status, datas e avaliações.
- A estante pode ser filtrada por status e por ano de conclusão. O filtro de ano considera apenas leituras concluídas naquele ano. Os filtros são aplicados antes do agrupamento, portanto o histórico contém somente os registros que correspondem aos filtros.
- A exclusão de uma leitura utiliza o identificador da leitura, não o do livro. Sua avaliação, se existente, é excluída em cascata.

### Avaliações

- Só é possível avaliar uma leitura com status `Lido`.
- A nota deve estar entre 1 e 5.
- O comentário é opcional e pode ter até 1.000 caracteres.
- Cada registro de leitura pode possuir no máximo uma avaliação; uma nova chamada ao endpoint atualiza a avaliação existente.

### Metas anuais

- O ano deve estar entre 2000 e 2100.
- A meta deve ser maior que zero e não pode ultrapassar 10.000 livros.
- Cada usuária pode ter uma meta por ano. Para alterar uma meta existente, deve ser utilizado o endpoint de atualização.
- A quantidade concluída considera registros com status `Lido` e data de conclusão no ano da meta. Cada releitura concluída conta separadamente, ainda que seja do mesmo livro.
- O percentual é calculado com base na meta e na quantidade concluída, arredondado a uma casa decimal; pode ultrapassar 100%.
- A quantidade restante nunca é apresentada como valor negativo.
- Para o ano corrente, a média mensal considera também o mês atual. Para anos futuros, são considerados 12 meses; para anos anteriores, não há meses restantes.

## Pré-requisitos

Para executar o projeto localmente, instale:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js e npm](https://nodejs.org/) para executar o frontend Angular
- Git (opcional, para clonar o repositório)

Para executar em container, instale também o Docker.

## Configuração

A aplicação exige duas configurações que não estão definidas no `appsettings.json` versionado:

- `Jwt:SecretKey`: chave usada para assinar e validar os tokens JWT. Utilize uma chave forte, privada e com pelo menos 32 caracteres.
- `ConnectionStrings:DefaultConnection`: caminho/conexão do banco SQLite.

O emissor, o público e o tempo de expiração possuem valores no `appsettings.json` do projeto:

| Configuração | Valor utilizado no projeto |
|---|---|
| `Jwt:Issuer` | `ReadingTracker.Api` |
| `Jwt:Audience` | `ReadingTracker.Client` |
| `Jwt:ExpirationHours` | `8` |

Não coloque chaves reais, senhas ou outros segredos no Git. Para desenvolvimento local, utilize User Secrets (o projeto já possui `UserSecretsId`). Cada integrante configura esses valores uma vez por computador; User Secrets é local à conta do sistema operacional e não é compartilhado pelo Git.

O comando a seguir gera uma chave aleatória usando Node.js. Copie o valor impresso e use-o no comando `dotnet user-secrets set`. Os comandos `node` e `dotnet user-secrets` funcionam em PowerShell, Prompt de Comando, bash e outros terminais:

```text
node -p "require('node:crypto').randomBytes(32).toString('base64')"
dotnet user-secrets set "Jwt:SecretKey" "<cole aqui a chave gerada>" --project ReadingTracker.Api/ReadingTracker.Api.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Data Source=readingtracker.db" --project ReadingTracker.Api/ReadingTracker.Api.csproj
```

Use uma chave aleatória própria e mantenha-a privada. Não compartilhe nem versione a chave gerada. User Secrets é destinado ao desenvolvimento local e não é um cofre criptografado. Se os valores já estiverem configurados no computador, não é necessário gerá-los novamente a cada execução.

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
   git clone https://github.com/mariaritacasagrande/controle-de-leitura.git
   cd controle-de-leitura
   ```

2. Configure os User Secrets conforme a seção [Configuração](#configuração), utilizando uma chave JWT própria.

3. Restaure as dependências e compile a API:

   ```bash
   dotnet restore ReadingTracker.Api/ReadingTracker.Api.csproj
   dotnet build ReadingTracker.Api/ReadingTracker.Api.csproj
   ```

4. Execute a aplicação:

   ```bash
   dotnet run --project ReadingTracker.Api/ReadingTracker.Api.csproj --launch-profile http
   ```

5. Abra o Swagger no endereço correspondente ao perfil de execução:

   - Perfil `http`: `http://localhost:5000/swagger`
   - Para utilizar o perfil `https`, execute com `--launch-profile https` e acesse `https://localhost:7297/swagger` (também há o endereço `http://localhost:5037`). Se necessário, configure o certificado local com `dotnet dev-certs https --trust`.

O projeto aplica as migrations pendentes automaticamente durante a inicialização da API. Certifique-se de que a conexão com o banco esteja configurada antes de iniciar.

### Executar o frontend Angular

Com a API em execução no perfil `http` em `http://localhost:5000`, abra outro terminal na raiz do repositório e execute:

```powershell
npm --prefix frontend install
npm --prefix frontend start
```

Abra `http://localhost:4200`. O servidor Angular encaminha as chamadas `/api` para `http://localhost:5000` usando `frontend/proxy.conf.json`; mantenha a API em execução enquanto utiliza o frontend. O token de autenticação fica na sessão atual do navegador e é removido ao sair.

## Documentação da API

A documentação interativa é disponibilizada pelo Swagger em `/swagger` enquanto a aplicação está em execução.

Os endpoints protegidos exigem um token JWT. No Swagger, clique em **Authorize** e informe o token recebido no cadastro ou login, sem acrescentar o prefixo `Bearer` no campo do Swagger, conforme a instrução apresentada na própria interface.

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
| `GET` | `/api/readings` | Lista a estante agrupada por livro com histórico; aceita filtros `status` e `year`, e paginação `page`/`pageSize` |
| `PATCH` | `/api/readings/{id}/status` | Avança o status da leitura |
| `POST` | `/api/readings/reread/{bookId}` | Cria uma nova leitura para um livro já concluído |
| `DELETE` | `/api/readings/{id}` | Remove um registro de leitura da estante |
| `POST` | `/api/readings/{id}/review` | Cria uma avaliação única para uma leitura concluída (nota de 1 a 5) |
| `PUT` | `/api/readings/{id}/review` | Atualiza a avaliação existente de uma leitura concluída |

Exemplos de filtros:

```http
GET /api/readings?status=Lendo
GET /api/readings?status=Lido&year=2026
GET /api/readings?year=2026
GET /api/readings?status=Lido&year=2026&page=1&pageSize=10
```

A paginação começa na página 1, usa `pageSize=10` por padrão e aceita até 100 livros por página. A resposta inclui `items`, `page`, `pageSize`, `totalCount` e `totalPages`. Os filtros são aplicados aos registros do usuário autenticado antes da paginação.

### Metas — `/api/goals`

Todos os endpoints exigem autenticação.

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/goals` | Cria uma meta anual |
| `PUT` | `/api/goals/{year}` | Atualiza a quantidade de livros da meta do ano |
| `GET` | `/api/goals/{year}/progress` | Consulta o progresso da meta anual |

## Exemplos de requisição

Os exemplos abaixo mostram os principais formatos JSON esperados pela API. Os identificadores `{bookId}` e `{readingId}` devem ser substituídos pelos valores retornados nas respostas anteriores. As datas e os dados pessoais são fictícios; utilize dados válidos no seu teste.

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
  "bookId": "11111111-1111-4111-8111-111111111111"
}
```

Substitua o UUID de exemplo pelo `id` do livro cadastrado. O registro é criado com status `QueroLer`. A resposta contém o identificador da leitura (`id`), diferente do identificador do livro (`bookId`).

### 5. Consultar a estante

`GET /api/readings`

Para filtrar, utilize os parâmetros de consulta:

```http
GET /api/readings?status=QueroLer
GET /api/readings?status=Lido&year=2026
```

A resposta contém uma entrada por livro, com os dados da leitura selecionada e o campo `history` (lista dos demais registros correspondentes aos filtros). Quando não houver histórico, a lista é vazia.
Os resultados são paginados e agrupados por livro; o total considera os livros correspondentes aos filtros.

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

A data de início já registrada é mantida quando `startedAt` não é enviado ou é `null`. Se uma nova data for enviada, ela substitui a anterior e é utilizada na validação. A data de conclusão é obrigatória e não pode ser anterior à data de início efetiva.

### 8. Avaliar uma leitura concluída

`POST /api/readings/{readingId}/review`

```json
{
  "rating": 5,
  "comment": "Uma leitura marcante."
}
```

A nota deve ser um número inteiro de 1 a 5. O comentário pode ser `null` ou omitido.
Cada leitura concluída pode receber somente uma avaliação.

### 9. Atualizar uma avaliação

`PUT /api/readings/{readingId}/review`

```json
{
  "rating": 4,
  "comment": "Uma avaliação atualizada."
}
```

A avaliação deve existir. A atualização altera a nota e o comentário sem criar outro registro.

### 10. Criar uma meta anual

`POST /api/goals`

```json
{
  "year": 2026,
  "targetBooks": 24
}
```

### 11. Atualizar uma meta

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

A estante agrupa as leituras por livro, apresentando os demais registros no histórico (`history`). Quando há filtros, apenas os registros correspondentes são considerados no agrupamento e no histórico. O histórico não constitui uma tabela adicional; ele é obtido a partir dos registros existentes de `Reading`.

### Migrations

As migrations ficam em `ReadingTracker.Api/Migrations`:

| Migration | Finalidade |
|---|---|
| `20261122220449_InitialCreate` | Criação inicial das tabelas, relacionamentos e índices. |
| `20261206164905_AddUniqueActiveReadingIndex` | Índice único parcial para impedir leituras ativas duplicadas. |

A aplicação executa `Database.Migrate()` durante a inicialização. Antes de aplicar migrations em um banco existente, faça backup e verifique se há registros ativos duplicados para a mesma combinação de usuária e livro. A nova restrição não remove duplicidades automaticamente.

Para criar ou aplicar migrations manualmente, utilize a ferramenta `dotnet-ef` compatível com o EF Core 10. Se ainda não estiver instalada, execute uma vez:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.11
```

Com os User Secrets configurados, execute a partir da raiz do repositório:

```powershell
cd ReadingTracker.Api
dotnet ef migrations add NomeDaMigration -- --environment Development
dotnet ef database update -- --environment Development
cd ..
```

Crie uma nova migration apenas quando houver alteração no modelo. Para aplicar as migrations existentes, basta o comando `database update` ou a inicialização da API.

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

Os testes de integração utilizam o ambiente `Testing`, banco SQLite temporário e chave JWT aleatória em memória, sem depender do banco ou dos segredos locais da API.

Para coletar cobertura localmente com Coverlet Collector, utilizando a mesma exclusão de código gerado pela pipeline:

```powershell
dotnet test ReadingTracker.Tests/ReadingTracker.Tests.csproj --collect:"XPlat Code Coverage" -- "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Exclude=[ReadingTracker.Api]*OpenApiXmlCommentSupport_generated*"
```

A pipeline do GitHub Actions publica os resultados como artefato. Na regressão local do PR de revisão de código de 06/12/2026, foram registrados 188 testes aprovados, sem falhas, cobertura de linhas de 97,44% e de ramificações de 89,62% (percentuais informados pelo relatório Cobertura). Esses resultados correspondem à execução registrada, não a uma garantia para versões futuras.

## Docker

O `Dockerfile` na raiz utiliza imagens .NET 10 SDK e ASP.NET Core, com build em múltiplos estágios. A aplicação escuta na porta HTTP 8080 dentro do contêiner, em ambiente `Production`.

**Segurança:** a chave JWT é obrigatória em tempo de execução e não deve ser definida no Dockerfile nem incluída na imagem. O Dockerfile não contém uma chave padrão; sem `Jwt__SecretKey`, a API falha na inicialização. Versões anteriores deste repositório continham uma chave fixa: gere uma chave nova e substitua a antiga em todos os ambientes em que ela tenha sido usada. Reconstrua e publique a imagem após essa rotação; tokens assinados com a chave anterior deixarão de ser válidos.

O Docker Compose inicia a API e a interface web. Para executar, instale o Docker Desktop e, a partir da raiz do repositório, no PowerShell:

```powershell
Copy-Item .env.example .env
$secret = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
Set-Content -Path .env -Value "JWT_SECRET=$secret"
docker compose up --build -d
```

Depois, abra `http://localhost:8080` para usar o sistema ou `http://localhost:8080/swagger` para acessar a API. O arquivo `.env` é local e ignorado pelo Git; não o compartilhe nem o versione. O Compose passa a chave à API somente em tempo de execução e mantém o banco no volume `readingtracker-data`. Preserve o mesmo `.env` ao recriar os contêineres para não invalidar tokens. Para parar os serviços sem apagar o banco, execute `docker compose down` (não use `-v` se quiser manter os dados).

Se a chave não estiver definida no `.env`, o Compose informa o que está faltando e não inicia os serviços. No Back4app, essa configuração local não altera o serviço publicado. É necessário cadastrar uma nova variável privada `Jwt__SecretKey` nas configurações de ambiente do serviço e então fazer um novo deploy da versão deste repositório. Isso substitui a chave antiga e invalida os tokens JWT emitidos anteriormente.

## Deploy no Back4app

Documentação do processo de deploy da aplicação **ReadingTracker.Api** em **.NET 10**, utilizando **Docker** e **SQLite** no Back4app Containers.

### Visão geral da arquitetura e ambiente

- **Aplicação:** API .NET 10 com autenticação JWT e documentação Swagger (Swashbuckle).
- **Banco de dados:** SQLite, configurado no Dockerfile com `Data Source=/tmp/readingtracker.db`.
- **Contêiner:** Dockerfile na raiz do repositório, porta 8080.
- **Hospedagem:** Back4app Containers, conforme ambiente de deploy descrito pela equipe.

### Passo a passo do deploy

#### 1. Acesso ao repositório (fork para conta pessoal)

Conforme o relato de deploy da equipe, foi criado um fork para a conta pessoal (`amrodrigues/controle_de_leitura`), na qual o aplicativo Back4app Containers estava autorizado.

1. Garantir que o fork esteja sincronizado com a branch `main` do repositório original, incluindo o Dockerfile e as migrations atualizadas.
2. No Back4app, escolher a opção de deploy de código existente e conectar o repositório e a branch que contêm a versão a publicar.
3. Nas variáveis de ambiente do serviço, substituir `Jwt__SecretKey` por uma chave aleatória nova, privada e com pelo menos 32 caracteres. Não usar a chave antiga do Dockerfile.
4. Salvar a configuração e iniciar um novo deploy para reconstruir a imagem sem a chave fixa e iniciar a API com a nova chave.

#### 2. Configuração de variáveis de ambiente (`__`)

O ASP.NET Core mapeia chaves aninhadas para variáveis de ambiente usando duplo sublinhado (`__`). O `appsettings.json` versionado contém emissor, público, expiração e configurações de logging, mas não contém chave JWT nem conexão com o banco.

| Variável de ambiente | Valor / orientação | Observação |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Ambiente de execução |
| `ConnectionStrings__DefaultConnection` | `Data Source=/tmp/readingtracker.db` | Caminho configurado no Dockerfile; utilizar armazenamento persistente e gravável quando disponível |
| `Jwt__Issuer` | `ReadingTracker.Api` | Emissor do token |
| `Jwt__Audience` | `ReadingTracker.Client` | Público do token |
| `Jwt__SecretKey` | Chave aleatória privada, configurada no serviço | Obrigatória; não versionar |
| `Jwt__ExpirationHours` | `8` | Expiração do token em horas |

#### 3. Inicialização da aplicação

O `Program.cs` exige `Jwt:SecretKey` e lança uma exceção quando ela não está configurada. Não existe fallback para uma chave fixa no código atual. A conexão SQLite também precisa ser fornecida. A aplicação executa as migrations durante a inicialização.

Antes de atualizar um ambiente com dados existentes, faça backup e verifique possíveis leituras ativas duplicadas para o mesmo livro e usuária.

#### 4. Acesso ao Swagger e rota inicial

O endereço informado pela equipe no README original é [Swagger no Back4app](https://controledeleitura-xcjtq9yw.back4.app/swagger). A disponibilidade do serviço e a versão publicada devem ser confirmadas na homologação.

O código atual disponibiliza o Swagger em `/swagger`, inclusive em `Production`. A raiz `/` não possui endpoint próprio e pode retornar HTTP 404.

### Troubleshooting rápido

| Situação | Verificação |
|---|---|
| Falha na inicialização relacionada ao JWT | Conferir a configuração privada `Jwt__SecretKey`. Não criar fallback fixo no código. |
| Falha na inicialização do SQLite | Conferir a conexão, permissões de escrita e compatibilidade das migrations com os dados existentes. |
| HTTP 404 na raiz | Acessar `/swagger`. |
| Perda de dados após reinício ou novo deploy | O caminho `/tmp/readingtracker.db` pode ser efêmero. Confirmar suporte a armazenamento persistente na hospedagem; não considerar a persistência garantida sem validação. |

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
- A chave JWT deve ser mantida fora do controle de versão e fornecida por configuração segura. Se uma chave tiver sido exposta, ela deve ser substituída em todos os ambientes afetados; remover apenas o texto do arquivo não elimina a exposição no histórico Git.

## Limitações e observações

- O projeto disponibilizado contém a API backend e os testes; não inclui interface web ou mobile.
- O banco configurado é SQLite. O arquivo do banco precisa estar em um caminho gravável e persistente no ambiente de execução.
- O Swagger é disponibilizado pela configuração atual da aplicação durante a execução.
- A persistência do banco no Back4app e a homologação da versão publicada precisam ser confirmadas no ambiente de deploy. O diretório `/tmp` não oferece, por si só, garantia de persistência.
- A existência dos testes no código não substitui sua execução. Execute os comandos da seção [Testes](#testes) para confirmar o resultado no seu ambiente.

## Licença

Consulte o arquivo [LICENSE](LICENSE) para os termos de uso e distribuição do projeto.
