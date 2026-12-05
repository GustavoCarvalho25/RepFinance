Etiqueta de situação de um pagamento ou de um mês. `paid`, `owing` e `refund` usam as cores de situação, que são iguais em toda casa; `open` e `published` seguem a cor da casa; `closed` usa `pago`.

## Regras

- Situação é significado, não enfeite: não use as cores de situação para outra coisa.
- O texto padrão é o do produto ("Pago", "Em aberto", "Recebe"); troque só se a situação tiver outro nome.

## Propriedades

`status: 'paid' | 'owing' | 'refund' | 'open' | 'published' | 'closed'; children?: React.ReactNode`
