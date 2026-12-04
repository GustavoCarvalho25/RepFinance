# Fase 5: Front em Vue

## Telas

| Tela | O que faz | Substitui na planilha |
|---|---|---|
| **Competências** | lista os meses e abre o próximo (sugere o mês seguinte ao último) | "Abrir o novo aluguel" |
| **Detalhe do mês** | quem mora onde, despesas, multas/descontos, cobranças ao vivo, publicar, mensagem do WhatsApp | abas 2 e 3 + o texto do grupo |
| **Moradores** | cadastro, renomear, "saiu da casa" | lista de nomes espalhada nas abas |
| **Quartos** | nome, nota e vagas | "Notas dos Quartos" |

O detalhe do mês é o centro: a tabela "Quanto cada um paga" é recalculada pela API a cada despesa lançada
(`statementsArePreview: true`) e congela ao publicar.

## Decisões

### A API devolve a competência inteira a cada alteração
`POST .../expenses` responde com o `BillingPeriod` completo, e o componente só faz `emit('updated', period)`.
O front nunca recalcula nada: **a regra de rateio existe em um lugar só (o domínio C#)**. Se o front somasse
valores por conta própria, cedo ou tarde as duas versões iam divergir.

### Chamadas tipadas + `useAction`
No RefactorScore, o `useFetch` fazia o request *e* guardava o estado (`result`, `error`), e tratava casos especiais de
formato de resposta (`'success' in response.data`). Aqui separamos:
- `api/*.ts`: uma função tipada por endpoint (`billingPeriodsApi.addExpense(month, expense): Promise<BillingPeriod>`);
- `useAction().run(...)`: liga o `busy` (para desabilitar botões), mostra o toast de sucesso ou de erro e devolve
  `undefined` se falhou.

O erro mostrado é o `detail` do Problem Details da API, por exemplo
*"Billing period 2026-09 is Published and can no longer be changed."*

### Proxy do Vite = sem CORS em desenvolvimento
O navegador só fala com `localhost:5173`, e o Vite repassa `/api/*` para `localhost:5080`. Em produção, front e API
ficam em domínios diferentes no Render, então a API libera o domínio do front via `Cors:AllowedOrigins`.

### Valores digitados como texto
Os campos de valor aceitam `35,10` (teclado brasileiro) e `35.10`. O `parseAmount` normaliza antes de enviar.
`<input type="number">` não aceita vírgula em alguns navegadores.

### Sem biblioteca de componentes
Um CSS pequeno com variáveis (`assets/main.css`) basta para 4 telas e não adiciona dependências. Se o projeto crescer,
dá para trocar por PrimeVue ou Vuetify sem mexer nas chamadas à API.

### `<input type="month">`
O formato nativo dele é exatamente `2026-09`, o mesmo da URL da API.

## Testes
`utils/format.spec.ts` (Vitest) cobre a formatação de moeda e mês e o `parseAmount`. Componentes e telas ficam para uma
próxima etapa (Vue Test Utils), quando o visual estabilizar.
