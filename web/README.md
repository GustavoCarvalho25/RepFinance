# RepFinance Web

Vue 3 + TypeScript + Vite + Pinia + Vue Router + Axios.

```bash
npm install
npm run dev     # http://localhost:5173  (a API precisa estar rodando em http://localhost:5080)
npm test        # testes (Vitest)
npm run build   # checagem de tipos (vue-tsc) + build de produção em dist/
```

Em desenvolvimento, o Vite encaminha `/api` para a API .NET (veja `vite.config.ts`), então não há CORS local.
Em produção, defina `VITE_API_URL` (veja `.env.example`).

## Estrutura

```
src/
  api/           chamadas HTTP tipadas (uma função por endpoint) + errorMessage (Problem Details)
  types/api.ts   espelho dos DTOs da API
  composables/   useAction: loading + toast de erro em volta de uma chamada
  stores/        Pinia: notificações (toasts)
  utils/         formatação (R$, "Setembro/2026", rótulos em português) + testes
  components/    painéis da competência (moradores, despesas, ajustes, cobranças, WhatsApp)
  views/         Competências, Detalhe da competência, Moradores, Quartos
```
