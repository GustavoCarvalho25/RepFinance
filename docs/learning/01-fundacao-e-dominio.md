# Fases 1 e 2: Fundação e Domínio

## O que foi feito

- Solution no formato **`.slnx`** (o novo formato XML do .NET, bem mais legível que o `.sln`).
- **`Directory.Build.props`**: `TargetFramework`, `Nullable` e `ImplicitUsings` definidos uma vez para todos os projetos.
- **`Directory.Packages.props`** (*Central Package Management*): as versões dos pacotes NuGet ficam num lugar só. Os `.csproj`
  só dizem *qual* pacote usam. Acaba o problema de um projeto com xUnit 2.6 e outro com 2.9.
- **CI** no GitHub Actions: restore → build → test a cada push.
- **Domínio** com a regra da aba "3. Cálculo do Aluguel" e **testes de caracterização** contra setembro/2026.

## Decisões e o porquê

### 1. O domínio não conhece infraestrutura
`RepFinance.Domain.csproj` só referencia `Ardalis.GuardClauses`. No RefactorScore, o projeto de domínio referenciava
`Testcontainers`, que é um pacote de teste vazando para o núcleo da aplicação.

### 2. Coleções privadas com visão somente leitura
```csharp
private readonly List<Expense> _expenses = [];
public IReadOnlyCollection<Expense> Expenses => _expenses.AsReadOnly();
```
No `CommitAnalysis` do TCC, `Files` era uma `List<T>` pública: qualquer código podia fazer `analysis.Files.Add(...)` e
pular a regra do `AddFile`. Aqui a única forma de lançar uma despesa é `period.AddExpense(...)`, que verifica se o mês
ainda está aberto e se quem pagou mora na casa.

### 3. `BillingPeriod` é o *aggregate root*
Despesas, ocupações e ajustes só existem dentro de uma competência e só mudam por ela. É isso que garante as regras:
nada muda depois de publicar, um morador aparece uma vez só e um quarto não passa da capacidade.

### 4. `Money` com `decimal`, e o problema dos 2 centavos
Arredondando cada morador separadamente, setembro somava **R$ 6.475,14** para **R$ 6.475,16** de despesas: a planilha
perde centavos todo mês sem ninguém ver. O `CentAllocator` usa o **método do maior resto**:
1. arredonda todo mundo para baixo;
2. distribui os centavos que faltam, um para cada, para quem "perdeu" mais no passo 1.

Resultado: a soma bate exatamente e ninguém paga mais que 1 centavo acima da sua parte exata. Em setembro foram
Tyrone e Tiriça (+R$ 0,01 cada).

### 5. A calculadora é uma função pura
`RentCalculator.Calculate(input)` não acessa banco, relógio nem nada externo. Mesma entrada, mesma saída. Por isso o teste
de setembro é só montar a entrada e comparar com a planilha.

### 6. Snapshots: o passado não muda
`Occupancy` copia o nome do morador e a **nota do quarto** no momento da atribuição, e `BillingSettings` (50% de área
comum, caixinha de R$ 10) é copiado para cada competência. Se a nota de um quarto mudar em dezembro, setembro continua
com os mesmos números. Ao publicar, as cobranças (`ResidentStatement`) ficam congeladas.

### 7. Reembolso automático
Uma despesa com `PaidByResidentId` vira reembolso daquele morador. O teste
`PreviewStatements_WithItemizedExpenses_ShouldReimburseWhoPaidAutomatically` mostra o que a planilha deixou passar em
setembro: **Tiriça** pagou R$ 18,98 + R$ 20,00 e teve só R$ 20,00 descontado; **Noiva** pagou R$ 29,84 + R$ 20,00 (Uber) e
teve só R$ 29,84 descontado.

### 8. GUID v7
`Guid.CreateVersion7()` gera IDs ordenados pelo tempo. No Postgres isso mantém o índice da chave primária compacto,
diferente do GUID v4 aleatório, que espalha as inserções pelo índice.

### 9. Erros: duas categorias
- **Entrada inválida** (nulo, negativo, fora do intervalo) → guard clauses → `ArgumentException`.
- **Regra de negócio violada** ("competência já publicada") → `DomainException`.
Na fase 4, a API traduz `DomainException` para HTTP 422 e `ArgumentException` para 400, com `ProblemDetails`.

### 10. Por que `FluentAssertions` 7 e não 8
A partir da versão 8, o FluentAssertions passou a ter licença comercial paga. A 7.x continua Apache 2.0. Alternativas
livres: Shouldly e AwesomeAssertions (fork da 7).

## Para estudar
- *Implementing Domain-Driven Design* (Vaughn Vernon), capítulo 10 (Aggregates)
- Método do maior resto (*largest remainder method*), usado também para dividir cadeiras em eleições
- Docs: Central Package Management (`learn.microsoft.com/nuget/consume-packages/central-package-management`)

## Extra: documentação da API (OpenAPI + Scalar)

A partir do .NET 9, os templates deixaram de trazer o **Swashbuckle** (Swagger). A Microsoft agora gera o documento
OpenAPI com o pacote próprio `Microsoft.AspNetCore.OpenApi` (`AddOpenApi()` + `MapOpenApi()`), e a interface visual fica
por conta de quem você escolher. Usamos o **Scalar** (`/scalar`), mas o mesmo `/openapi/v1.json` funciona com Swagger UI,
Postman, Insomnia ou geradores de cliente TypeScript (útil para o front em Vue).

Os dois só ficam ligados em `Development`. Em produção, a documentação pública da API não é necessária, e é uma
superfície a menos exposta.
