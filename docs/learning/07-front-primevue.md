# 07 · Front novo com PrimeVue

## Telas

| Tela | Para quê |
|---|---|
| **Painel** | Em que pé está o ciclo: o mês publicado (uma bolinha por morador, preenchida quando pagou) e o mês que está juntando contas. Depois, gráficos dos meses publicados. |
| **Fechamento** | Tabela de despesas editável (clique na célula), contas pendentes com o modal, moradores do mês, multas/descontos, regras do rateio, prévia de quanto cada um paga, publicar e mensagem do grupo. |
| **Conferência** | Envia o extrato, confirma as sugestões, registra pagamentos à mão, dá baixa nas contas (inclusive "pela conta pessoal"), lança linhas esquecidas e cria regras de ignorar. Fecha o mês. |
| **Histórico** | Todos os meses e quanto cada morador pagou nos últimos meses. |
| **Configurações** | Moradores (com "nome no extrato"), quartos e notas, contas fixas, regras do extrato. |

## Decisões

- **PrimeVue (Aura) com a cor primária trocada** (`src/theme.ts`): componentes prontos e acessíveis
  (tabela com edição na célula, diálogos, seletor de mês), sem parecer o tema padrão.
- **Cores de status com significado fixo** (`main.css`): verde = pago, laranja = falta, azul = reembolso.
  A mesma cor sempre quer dizer a mesma coisa, em bolinha, etiqueta ou número.
- **Uma cor por categoria nos gráficos** (`utils/chartColors.ts`): a Luz é amarela em todo gráfico e todo mês.
- **Toda chamada passa por `useAction`**: desabilita o botão enquanto espera e transforma o erro da API
  (Problem Details) em aviso. A tela não precisa de try/catch.
- **A API devolve o mês inteiro a cada mudança**: a tela só troca o que mostra (`replace`), sem recalcular nada no front.
  Toda regra de negócio continua no backend.
- **Fontes empacotadas** (`@fontsource-variable/...`): funcionam sem depender de CDN.

## Rodando

```bash
cd web
npm install
npm run dev   # http://localhost:5173 (a API precisa estar rodando em :5080)
```
