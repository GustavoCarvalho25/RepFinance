# 06 · Conferência: quem pagou, quais contas foram pagas, fechar o mês

## O ciclo real da rep

O mês leva o nome de **quando as despesas aconteceram**. Exemplo com novembro:

| Quando | O quê | Status no sistema |
|---|---|---|
| Novembro | Compras no grupo, luz/água/NET de novembro | — |
| Início de dezembro | Levanto os valores, calculo e mando a mensagem de **Novembro** | `Open` → `Published` |
| Dezembro | Moradores pagam; com esse dinheiro pago as contas | `Published` |
| Início de janeiro | Abro o extrato e confiro novembro; abro dezembro | `Published` → `Closed` |

Por isso o extrato **não é a fonte das despesas**: quando eu calculo novembro, a luz de novembro ainda nem foi paga.
O extrato serve para **conferir o mês publicado**.

## O que a conferência faz (`POST /billing-periods/{mes}/settlement` com o arquivo)

Nada é salvo nesse passo: ele só sugere.

1. **Moradores**: para cada um com saldo em aberto, procura uma linha com o **mesmo valor**:
   - saldo positivo → uma **entrada** (o Pix dele);
   - saldo negativo (gastou mais pela rep do que o próprio aluguel) → uma **saída** (o reembolso da rep para ele).

   Se a linha também tiver o nome dele, a sugestão é `MatchedBy: "Name"`. O nome usado é o
   `StatementName` do morador (como o banco escreve, ex.: "MARIA S OLIVEIRA") ou, sem ele, o nome cadastrado.
   Só pelo valor (`"Amount"`), sugere apenas se houver **uma única** linha com aquele valor: com duas, não chuta.
2. **Contas do mês** (as pagas pela conta da rep): uma **saída** com o mesmo valor, preferindo a que bate com a
   regra de importação da mesma categoria (CPFL → Luz).
3. **Linhas ignoradas**: regras com `ignore: true` (ex.: "TRANSF CONTA PESSOAL"). Não viram nada, só são contadas.
   É assim que as transferências entre a conta da rep e a sua conta pessoal **não interferem**.
4. **Linhas que sobram** (`unmatchedLines`): algo que você pagou e esqueceu de lançar no grupo → dá para lançar no
   mês aberto.

Cada linha do extrato prova **uma coisa só**: um Pix não pode ser pagamento de duas pessoas, nem pagamento e conta ao
mesmo tempo. Linhas já usadas em qualquer mês não são sugeridas de novo.

## Confirmando

- `POST .../settlement/apply`: confirma as sugestões aceitas de uma vez. É **tudo ou nada**: se um item for inválido,
  nada é salvo (uma só transação, o mesmo `SaveChanges`).
- `POST .../payments`: pagamento à mão (pagou em dinheiro, por outra conta). Valor negativo = reembolso.
- `POST .../expenses/{id}/paid` com `paidFromPersonalAccount: true`: o aluguel que você pagou pela conta pessoal
  para não atrasar. Ele não aparece no extrato da rep, então a baixa é manual.
- `POST .../close`: só fecha se **todo mundo** estiver com saldo zero e **todas** as contas pagas. Se não, a mensagem
  diz quem e o quê falta.

## Desfazendo

`reopen` volta **um passo**:
- `Closed → Published`: os pagamentos continuam lá.
- `Published → Open`: só se não houver pagamentos. Ao reabrir, os valores podem mudar, e um pagamento registrado contra
  o valor antigo não bateria mais.

## Conceitos de DDD que apareceram

- **Saldo calculado, não guardado**: `BalanceOf` = valor devido − pagamentos. Não existe um campo "pago: sim/não" que
  poderia ficar inconsistente com os pagamentos.
- **Invariante no agregado**: "uma linha do extrato prova uma coisa só" é verificado dentro do `BillingPeriod`
  (`EnsureReferenceIsNew`). Nenhum serviço consegue pular essa regra.
- **Sugestão ≠ decisão**: o serviço de aplicação sugere (lógica de casamento, que pode errar), o domínio decide
  (regras que nunca podem ser quebradas).
