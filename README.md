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

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) e Docker.

```bash
dotnet test                      # roda todos os testes
dotnet run --project src/RepFinance.Api
# http://localhost:5080/health

docker compose up -d             # Postgres local (usado a partir da fase 3)
```

## Estrutura

```
src/
  RepFinance.Domain/      Regras de negócio. Sem dependências de infraestrutura.
  RepFinance.Api/         Host HTTP.
tests/
  RepFinance.Domain.Tests/
docs/learning/            Notas de cada fase: o que foi feito e por quê.
```

## Roteiro

- [x] Fase 1: Fundação (solution, CI, Docker)
- [x] Fase 2: Domínio + calculadora validada contra a planilha (set/2026)
- [ ] Fase 3: Persistência (EF Core + Postgres + Testcontainers)
- [ ] Fase 4: API (casos de uso, validação, ProblemDetails, OpenAPI)
- [ ] Fase 5: Front em Vue
- [ ] Fase 6: Deploy (Render + Neon) e login
- [ ] Fase 7: Importar histórico da planilha e extrato do Itaú
