# 08 · Histórico, fluxo de caixa e importação da planilha

## Tempo de cada morador (antiga aba 4)

`GET /api/residents/history`: primeiro e último mês, quantos meses e quanto pagou. Não existe uma tabela de
"estadias": o período é **calculado** a partir dos meses em que a pessoa aparece. Assim não há o que manter em sincronia.

## Fluxo de caixa (antiga aba 1)

`GET /api/cash-flow` e `GET /api/cash-flow/{mes}`:
- **Entradas:** aluguéis pagos pelos moradores.
- **Saídas:** contas pagas pela conta da rep e reembolsos.
- **Não contam:** compras que um morador pagou do bolso (já foram descontadas do aluguel dele), contas pagas pela conta
  pessoal e contas ainda não pagas (aparecem como "a pagar").

O saldo acumulado não precisa bater com o banco, porque as transferências para a conta pessoal ficam de fora de propósito.

## Importando a planilha

1. **Prévia** (`POST /api/imports/spreadsheet/preview`): lê o .xlsx e mostra os meses, os nomes e as categorias. Nada é salvo.
2. **Importação** (`POST /api/imports/spreadsheet`): uma transação só. Meses que já existem nunca são tocados.

Como a planilha é lida:
- **Aba 4:** cada coluna é o mês em que o aluguel foi **pago**. No sistema, o mês leva o nome das despesas, então a
  coluna "Setembro/2026" vira 2026-08. O ano sai da última coluna com valor, que não pode estar no futuro.
- **Aba 1:** blocos "GASTOS <mês>". Os rótulos têm erros (dois "abril" seguidos em 2026), então cada bloco é datado
  pelos **valores de aluguel** que ele contém: eles batem com uma coluna da aba 4. Só os blocos sem pagamentos (o mais
  recente) seguem a ordem.
- Mês com valores na aba 4 entra **fechado** e quitado. Mês só com despesas entra **aberto**, para terminar no Fechamento.
- Mês importado não pode ser reaberto: os valores foram registrados na planilha, não calculados aqui.

**Nenhum nome de pessoa está no código** (o repositório é público). Os apelidos vêm do arquivo e são ligados aos
moradores na tela de prévia.

## Por que um leitor de .xlsx próprio

Um .xlsx é um zip com XML dentro. Para ler só valores bastam ~100 linhas com `ZipArchive` e `XDocument`, sem depender
de um pacote (`Infrastructure/Spreadsheets/XlsxReader.cs`).
