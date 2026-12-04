# RepFinance

Sistema para fechar as contas da república: rateio do aluguel por nota dos quartos, despesas fixas e variáveis,
reembolsos automáticos, multas/descontos, histórico de cobranças e pagamentos.

Substitui a planilha "Tabela de Contas e Calendario".

## Stack

| Camada | Tecnologia |
|---|---|
| API | ASP.NET Core (.NET 10), Minimal APIs |
| Domínio | C# puro + Ardalis.GuardClauses |
| Banco | PostgreSQL (local: Docker · produção: Neon) |
| Front | Vue 3 + TypeScript + Vite + Pinia *(fase 5)* |
| Deploy | Render (API em Docker + site estático) · GitHub Actions |

## Rodando

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), Docker e `dotnet tool install --global dotnet-ef`.

Os testes de integração sobem um Postgres em Docker automaticamente (Testcontainers), então o Docker precisa estar rodando.

```bash
dotnet test                      # roda todos os testes
dotnet run --project src/RepFinance.Api
# http://localhost:5080/health

cd web && npm install && npm run dev   # front em http://localhost:5173

docker compose up -d             # Postgres local
dotnet ef database update --project src/RepFinance.Infrastructure --startup-project src/RepFinance.Api
```

## Estrutura

```
src/
  RepFinance.Domain/      Regras de negócio. Sem dependências de infraestrutura.
  RepFinance.Application/     Casos de uso (serviços) e DTOs.
  RepFinance.Infrastructure/  EF Core + Npgsql: DbContext, mapeamentos, repositórios.
  RepFinance.Api/         Host HTTP.
web/                      Front em Vue 3 + TypeScript (veja web/README.md).
tests/
  RepFinance.Domain.Tests/
  RepFinance.Integration.Tests/  Postgres real via Testcontainers.
  RepFinance.Api.Tests/          API em memória + Postgres real: fluxo completo via HTTP.
docs/learning/            Notas de cada fase: o que foi feito e por quê.
```

## Roteiro

- [x] Fase 1: Fundação (solution, CI, Docker)
- [x] Fase 2: Domínio + calculadora validada contra a planilha (set/2026)
- [x] Fase 3: Persistência (EF Core + Postgres + Testcontainers)
- [x] Fase 4: API (casos de uso, validação, ProblemDetails, OpenAPI)
- [x] Fase 5: Front em Vue
- [x] Fase 5.5: Contas fixas, importação do extrato (PDF Itaú / OFX), edição de despesas, dashboard (backend)
- [x] Fase 5.5b: Pendências (contas sem valor), conferência com o extrato (pagamentos, contas pagas, fechar o mês)
- [x] Fase 5.7: Importação da planilha antiga, tempo de cada morador e fluxo de caixa
- [x] Fase 5.6: Front profissional (PrimeVue): painel, fechamento em tabela, conferência, histórico, configurações
- [ ] Fase 6: Deploy (Render + Neon) e login
- [ ] Fase 7: Importar histórico da planilha e extrato do Itaú
