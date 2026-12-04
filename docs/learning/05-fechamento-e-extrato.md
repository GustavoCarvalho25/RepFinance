# Fase 5.5: Contas fixas, extrato do Itaú e dashboard (backend)

Base para o novo front: o fechamento vira uma **tabela pré-preenchida + importação do extrato**, com tudo editável.

## Novo fluxo do fechamento

```
Abrir o mês ──► contas fixas entram sozinhas (valor padrão, Source = Recurring)
     │
     ├─► editar o que mudou        PUT  /billing-periods/{mes}/expenses/{id}
     │
     ├─► subir o extrato           POST /bank-statements   (PDF do Itaú ou OFX → nada é salvo)
     │      cada linha vem com categoria sugerida pelas regras e a flag "já importada"
     │
     └─► importar as escolhidas    POST /billing-periods/{mes}/expenses/batch   (tudo ou nada)
```

## Configurações novas

| Entidade | Para quê | Endpoint |
|---|---|---|
| `RecurringExpense` | contas fixas (Fátima, Guardinha, internet, aluguel) com valor padrão | `/api/recurring-expenses` |
| `ImportRule` | "linha contém CPFL → Luz" | `/api/import-rules` |

As regras com nomes de pessoas (ex.: o PIX para a faxineira) você cadastra pela tela. Elas ficam no banco de dados,
**nunca no código**: o repositório é público.

## Contas pendentes (luz, água: valor muda todo mês)

Uma conta fixa **sem valor padrão** (campo vazio ou 0 no cadastro) não vira despesa ao abrir o mês, porque o domínio
continua recusando despesa de R$ 0. Ela vira um `ExpectedExpense`: o mês fica "esperando" aquela conta.

- **Pendente** = esperada e sem nenhuma despesa apontando para ela (`Expense.RecurringExpenseId`).
- Preencher pelo **modal**: `POST /billing-periods/{mes}/pending-expenses/{contaFixaId}` com `{ amount }`.
- Preencher pelo **extrato**: na importação em lote, mande `recurringExpenseId` na linha (ex.: a linha da CPFL preenche
  a "Luz").
- **Não veio conta este mês**: `DELETE /billing-periods/{mes}/pending-expenses/{contaFixaId}`.
- **Publicar fica bloqueado** enquanto houver pendente ("Fill in the pending bills before publishing: Luz, Água").
- No modal, `saveAsDefault: true` grava o valor também na conta fixa: nos próximos meses ela já vem preenchida
  (bom para o Game Pass; ruim para a luz, que muda todo mês). Mês e conta fixa são salvos no mesmo `SaveChanges`,
  então mudam juntos ou nenhum muda.
- Remover a despesa que preencheu a pendente faz ela **voltar a ficar pendente**: a pendência é calculada, não um estado
  guardado que poderia ficar inconsistente.

## O nome do mês e o aluguel negativo

- O mês leva o nome de **quando as despesas aconteceram**: em dezembro você fecha "Novembro" (`2026-11`), com a luz
  e as compras de novembro. Os moradores pagam em dezembro e as contas são pagas com esse dinheiro.
- O valor de alguém pode dar **negativo**: a pessoa gastou mais pela rep do que o próprio aluguel. A mensagem do
  WhatsApp mostra "recebe R$ 50,00" e a rep devolve a diferença.

## Lendo o PDF do Itaú

O PDF não tem "tabela": só palavras soltas com coordenadas. O `ItauStatementLayoutParser` reconstrói as linhas:

1. Agrupa as palavras em **linhas visuais** (mesma altura, com tolerância de 3pt, porque o valor às vezes sai 1pt acima
   da data).
2. Acha a linha de **cabeçalho** (Data / Lançamentos / Descrição / Valor / Saldo) e usa a posição de cada título como
   limite das colunas. Se o Itaú mudar um pouco o layout, os limites mudam junto.
3. Uma linha com **data na primeira coluna** começa um lançamento; as linhas seguintes sem data são continuação
   ("PAGAMENTO DE PIX QR" + "CODE").
4. Linhas só com saldo, e tudo depois de "Posição consolidada", são ignoradas.

O algoritmo foi prototipado em Python no seu extrato real (59 lançamentos, 18 débitos) e depois portado para C#. Os
testes usam um **extrato fictício** com as mesmas posições de coluna, em duas versões:
- palavras com coordenadas (testa só a lógica, sem PDF);
- um PDF de verdade gerado com o PdfPig (testa a conversão de coordenadas: no PDF o eixo Y cresce para cima).

### OFX
Se um dia você exportar pelo internet banking no computador, o OFX também funciona. Ele é mais confiável, porque cada
lançamento tem um id do banco (`FITID`).

## Não importar duas vezes
Cada linha ganha uma `Reference`:
- OFX: `ofx:{FITID}`;
- PDF: `pdf:` + hash SHA-256 de data + valor + texto. Duas linhas idênticas no mesmo dia (dois PIX de R$ 50 para a
  mesma pessoa) recebem #1 e #2 antes do hash, para as duas poderem entrar.

A referência fica em `Expense.ExternalReference`, com índice no banco. Ao subir o extrato de novo, as linhas já
importadas voltam com `alreadyImported: true`, e o domínio recusa a mesma referência duas vezes no mês (422).

## Dashboard
`GET /api/dashboard?months=12` devolve, do mês mais antigo para o mais novo:
- totais por mês (aluguel, contas, total, a receber, média por morador);
- despesas por categoria em cada mês (para as barras empilhadas);
- quanto cada morador pagou em cada mês.

São poucos dados (uma linha por mês), então o cálculo é feito em memória a partir dos agregados, sem `GROUP BY` em SQL.

## Sua parte: a migration
```bash
dotnet ef migrations add RecurringExpensesAndImport --project src/RepFinance.Infrastructure --startup-project src/RepFinance.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/RepFinance.Infrastructure --startup-project src/RepFinance.Api
```
Confira no arquivo gerado: as tabelas `RecurringExpenses` e `ImportRules`, as colunas `Source` e `ExternalReference` em
`Expenses`, e o índice único em `ImportRules.Pattern`.

**Despesas que já existem:** a coluna `Source` é obrigatória, e o mapeamento declara `HasDefaultValue(ExpenseSource.Manual)`.
Por isso a migration já sai com `defaultValue: "Manual"` e as despesas antigas ficam marcadas como digitadas à mão.
Isso é a **origem** da despesa, não um valor em dinheiro. O valor padrão das contas fixas é cadastrado em tela
(`defaultAmount`).
