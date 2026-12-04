# Fase 4: API

## O fluxo do mês, em endpoints

| Passo da planilha | Endpoint |
|---|---|
| Cadastrar moradores e quartos | `POST /api/residents`, `POST /api/rooms` |
| **Abrir o novo aluguel** | `POST /api/billing-periods` `{ "referenceMonth": "2026-10" }`: copia moradores/quartos e regras do mês anterior |
| Quem mora onde | `POST /api/billing-periods/2026-10/occupancies` |
| Preencher gastos | `POST /api/billing-periods/2026-10/expenses` (com `paidByResidentId` quando alguém pagou do bolso) |
| Multas e descontos | `POST /api/billing-periods/2026-10/adjustments` |
| Calcular o aluguel | `GET /api/billing-periods/2026-10/preview` |
| Fechar o mês | `POST /api/billing-periods/2026-10/publish` (e `/reopen` para corrigir) |
| **Lançar no grupo** | `GET /api/billing-periods/2026-10/whatsapp-message` |

O mês vai na URL como `2026-10`, não como Guid: é legível e só existe uma competência por mês.

## Camadas

```
Api            → HTTP: rotas, JSON, códigos de status (não conhece regra de negócio)
Application    → casos de uso: carrega o agregado, chama UM método do domínio, salva, devolve DTO
Domain         → as regras (o que pode e o que não pode)
Infrastructure → EF Core / Postgres
```

Todo caso de uso no `BillingPeriodService` tem o mesmo formato:

```csharp
var period = await FindAsync(month);   // carrega
period.AddExpense(...);                // o domínio decide se pode
await unitOfWork.SaveChangesAsync();   // salva
return BillingPeriodMapper.ToDto(period);
```

### Por que não MediatR?
No DevFreela você deve ter visto CQRS com MediatR (`IRequest`/`IRequestHandler`). Aqui não usamos por dois motivos:
1. **Tamanho**: são ~15 casos de uso de um único agregado. Classes de serviço comuns resolvem com menos cerimônia, e
   o "pular para a definição" do Rider leva direto ao código, sem passar por um mediator.
2. **Licença**: a partir da versão 13 (2025), o MediatR passou a ser distribuído com licença comercial (há uma edição
   gratuita para alguns casos, mas vale ler os termos antes de adotar).

Se o projeto crescer, a troca é mecânica: cada método do serviço vira um handler.

## Erros: um lugar só (`ApiExceptionHandler`)

| Exceção | HTTP | Exemplo |
|---|---|---|
| `NotFoundException` | **404** | competência ou morador que não existe |
| `DomainException` | **422** Unprocessable Entity | lançar despesa num mês publicado; abrir o mesmo mês duas vezes |
| `ArgumentException` (guard clauses) | **400** | nome vazio, nota 11, mês "setembro" |
| `BadHttpRequestException` | **400** | JSON inválido, categoria inexistente |
| qualquer outra | **500** | logada; o cliente não recebe detalhes internos |

A resposta segue o padrão **Problem Details (RFC 9457)**:
```json
{ "status": 422, "title": "Business rule violated", "detail": "Billing period 2026-09 is Published and can no longer be changed." }
```
O front em Vue vai mostrar o `detail` direto para o usuário.

**400 vs 422**: 400 = "não entendi o pedido" (formato errado); 422 = "entendi, mas a regra não permite".

## DTOs com tipos simples
A API devolve `decimal` e `string`, não `Money` nem enums. O JSON fica natural para o TypeScript
(`amount: number`, `status: string`), e o domínio pode mudar internamente sem quebrar o contrato.

## Testes de API: a pilha inteira
`WebApplicationFactory<Program>` sobe a API **em memória**, e o Testcontainers sobe um Postgres real. O teste
`ClosingSeptember_ShouldMatchTheSpreadsheetAndProduceTheWhatsAppMessage` faz o mês inteiro via HTTP (7 quartos,
14 moradores, 18 despesas, 3 multas) e confere os valores e a mensagem final.

## `TimeProvider`
`Publish` usa `timeProvider.GetUtcNow()` em vez de `DateTimeOffset.UtcNow`. O relógio vira uma dependência, e um
teste pode fixar a data (pacote `Microsoft.Extensions.TimeProvider.Testing`).

## Ainda falta (próximas fases)
- **Pagamentos**: registrar quem pagou quanto (a aba "Controle de Pagamentos") e conciliar com o extrato.
- **Despesas recorrentes**: Fátima, Guardinha, Gamepass entrarem sozinhas ao abrir o mês.
- **Login**: hoje a API está aberta. Precisa estar protegida antes do deploy (fase 6).
