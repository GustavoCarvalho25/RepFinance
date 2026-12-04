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

Cada aba tem um papel, e o histórico vem da que o tem completo:

| Aba | Papel | O que a importação usa |
|---|---|---|
| 2 · Contas do Mês | **O histórico**: um mês por linha desde 2021, total de cada conta, Gasto Total, Arrecadado, Lucro | Os meses e as despesas. Linha sem Arrecadado = mês que está fechando |
| 4 · Controle de Pagamentos | Quem morou, quanto tempo e a parte de cada um | Os moradores de cada mês e a parte de cada um |
| 3 · Cálculo do Aluguel | O cálculo do mês que está fechando | Quartos, notas, vagas, quem mora onde, % da área comum, caixinha |
| 1 · Fluxo de Caixa | Área de trabalho do fechamento | Só o último bloco: as compras do mês aberto e quem pagou cada uma |

- Cada mês passado entra **fechado** e soma igual à aba 2: as contas somam o Gasto Total, o que os moradores
  pagaram soma o Arrecadado. A diferença entre o Arrecadado e as partes da aba 4 (quase sempre a caixinha) é dividida
  igualmente entre os moradores do mês.
- Mês da aba 2 sem coluna na aba 4: mesmos moradores do mês anterior, nas mesmas proporções (aparece um aviso).
- O mês que está fechando entra **aberto**, com as compras do último bloco da aba 1 (se somarem o gasto da aba 2) e
  os moradores nos quartos da aba 3. É só conferir e publicar.
- Mês importado não pode ser reaberto: os valores foram registrados na planilha, não calculados aqui.

### O que deu errado nas primeiras versões (e por quê)

A primeira versão tirava as despesas dos blocos da aba 1. Mas a aba 1 é uma área de trabalho: os rótulos nem sempre
batem com o mês (em 2026, "ABRIL" e "Maio" eram fevereiro e março) e há blocos extras. Tentar adivinhar o mês de cada
bloco gerou meses abertos que não existiam. A aba 2 já tem tudo consolidado, mês a mês, então ela virou a base.

**Nenhum nome de pessoa está no código** (o repositório é público). Os apelidos vêm do arquivo e são ligados aos
moradores na tela de prévia.

## Por que um leitor de .xlsx próprio

Um .xlsx é um zip com XML dentro. Para ler só valores bastam ~100 linhas com `ZipArchive` e `XDocument`, sem depender
de um pacote (`Infrastructure/Spreadsheets/XlsxReader.cs`).
