# Fase 3: Persistência (EF Core + PostgreSQL)

## O que foi feito

- Projeto **`RepFinance.Infrastructure`** com EF Core 10 + Npgsql.
- Interfaces de repositório e `IUnitOfWork` no **Domínio**; implementações na **Infraestrutura**. O domínio continua
  sem saber que existe um banco.
- **Testes de integração** com Testcontainers: um Postgres de verdade sobe em Docker durante o `dotnet test`.

## Como cada parte do domínio virou tabela

| Domínio | Banco | Por quê |
|---|---|---|
| `Resident`, `Room`, `BillingPeriod` | tabelas próprias | São *aggregate roots* |
| `Expense`, `Adjustment` | tabelas com FK `BillingPeriodId` | Têm identidade (são removidos pelo `Id`) |
| `Occupancy`, `ResidentStatement` | **owned collections** (`OwnsMany`) | Snapshots sem identidade, só existem dentro da competência |
| `BillingSettings` | **complex type**, colunas `Settings_*` em `BillingPeriods` | Valor sem identidade e sem tabela própria |
| `Money`, `RoomScore`, `Percentage`, `ReferenceMonth` | **value converters** para `numeric`/`int` | O domínio usa tipos ricos; o banco só vê números |

### Pre-convention configuration
Em vez de configurar `Money` em cada propriedade (são 9 no `ResidentStatement`), o `ConfigureConventions` registra
uma vez só: *todo `Money` vira `numeric(12,2)`*. Vale para entidades, owned types e complex types.

### `ReferenceMonth` como `int` (202609)
Uma coluna só, ordenável e com **índice único**: o banco também impede duas competências no mesmo mês.
O domínio já impede isso no fluxo normal, e o índice é a última linha de defesa (há um teste para isso).

## Armadilhas que apareceram (e já estão tratadas)

1. **Ids gerados no domínio + EF = UPDATE em vez de INSERT.** Ao adicionar uma `Expense` (que já nasce com Guid) a uma
   competência carregada, o EF assume que "tem Id, então já existe" e tenta um UPDATE, que afeta 0 linhas e lança
   `DbUpdateConcurrencyException`. A correção é `Property(e => e.Id).ValueGeneratedNever()`. O teste
   `ChangesAfterLoading_ShouldInsertAndDeleteChildRows` cobre esse caso.

2. **Npgsql só grava `DateTimeOffset` em UTC** numa coluna `timestamptz`. `Publish` agora faz `ToUniversalTime()`.
   Quem converte para o horário de Brasília é quem exibe (front/API), nunca quem armazena.

3. **O banco não garante ordem.** O `CentAllocator` desempata pela posição. Se as ocupações voltassem do banco em outra
   ordem, um centavo poderia trocar de morador entre o preview e a versão salva. A `RentCalculator` agora ordena
   (nome, depois Id) antes de calcular.

4. **`DbContext` é Scoped**, não Singleton (`AddDbContext` já registra assim). Ele não é thread-safe e guarda em memória
   tudo o que carregou.

5. **Score sem truncar.** `59/6 = 9,8333…` fica em `numeric` sem escala fixa. Com `numeric(4,2)` viraria 9,83 e o
   rateio mudaria alguns centavos.

6. **FK sombra é opcional por padrão** (achado na revisão da primeira migration). `HasForeignKey("BillingPeriodId")`
   criou uma coluna `uuid NULL` em `Expenses` e `Adjustments`. Numa relação opcional, remover um filho da coleção só
   faz `BillingPeriodId = NULL`: a linha fica órfã no banco. A correção é `.IsRequired()` na relação. O teste agora
   conta as linhas da tabela, porque recarregar a competência não enxergava as órfãs.
   **Lição:** sempre leia a migration gerada antes de commitar. Ela mostra o que o EF entendeu do seu mapeamento.

## Repositórios finos
Sem `try/catch` com log e `throw` (como no RefactorScore): isso só duplica o log. Exceções sobem até um handler único
na API (fase 4). `AsSplitQuery()` carrega despesas e ajustes em queries separadas, em vez de um JOIN que multiplica
as linhas (18 despesas × 3 ajustes = 54 linhas para montar 1 competência).

## Testcontainers: um container por coleção
`PostgresFixture` + `ICollectionFixture` sobem **um** Postgres para todos os testes, e cada teste limpa as tabelas com
`TRUNCATE ... CASCADE`. No RefactorScore, cada classe de teste subia o próprio Mongo.

## Próximo passo seu: a primeira migration

Migrations são geradas pela ferramenta do EF, a partir do modelo:

```bash
dotnet tool install --global dotnet-ef        # uma vez só
dotnet ef migrations add InitialCreate \
  --project src/RepFinance.Infrastructure \
  --startup-project src/RepFinance.Api \
  --output-dir Persistence/Migrations
dotnet ef database update \
  --project src/RepFinance.Infrastructure \
  --startup-project src/RepFinance.Api
```

Abra o arquivo gerado em `Persistence/Migrations/..._InitialCreate.cs` e compare com a tabela acima: cada decisão de
mapeamento aparece como uma coluna ou um índice. Depois disso, o `PostgresFixture` passa a usar `MigrateAsync()` em vez
de `EnsureCreatedAsync()`, e os testes passam a validar as migrations também.
