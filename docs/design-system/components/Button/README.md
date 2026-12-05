Botão com o verbo da ação. `primary` é a ação principal da tela (uma por tela), `secondary` as demais, `text` ações discretas numa linha, `danger` o que apaga ou exclui.

## Regras

- Texto é verbo + objeto, em frase normal: "Publicar mês", "Pagar com Pix". Nunca "OK" ou "Enviar".
- Uma ação `primary` por tela.
- A cor segue o tema da casa (`--dv-brand`); `danger` usa `devendo` em qualquer tema.
- Uma ação destrutiva pede confirmação antes.

## Propriedades

`variant?: 'primary' | 'secondary' | 'text' | 'danger'; size?: 'small'; type?: 'button' | 'submit'; disabled?: boolean; onClick?: () => void; children: React.ReactNode`
