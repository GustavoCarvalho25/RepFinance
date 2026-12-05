# Divo

> Este é o design system do Divo. A cópia daqui, no repositório, é a fonte de verdade; a página "Divo — identidade visual" no Claude é a vitrine navegável e é atualizada a partir desta pasta.
>
> - `tokens.json` e `tokens.css`: cores, tipografia, espaçamentos e cantos.
> - `logos/`: os SVGs da marca.
> - `components/`: `bundle.css` (classes `dv-*`), `bundle.js` (os mesmos componentes em React, opcional), e uma pasta por componente com regras (`README.md`) e exemplo (`preview.html`).
> - `vitrine.html`: abra no navegador para ver todos os componentes de uma vez.
>
> O app (`web/`) usa os mesmos valores em `web/src/theme.ts`, `web/src/utils/branding.ts` e `web/src/assets/main.css`. Mudou uma cor aqui? Mude lá também, no mesmo PR.

**Dividido e Organizado.** As contas da sua casa, fechadas com praticidade e zelo.

O Divo fecha o mês de casas compartilhadas: aluguel por quarto, contas, compras dos moradores e Pix. Cada morador vê a própria conta e de onde ela vem. O nome vem de "divo", o masculino de diva: alguém querido, educado e caprichado. A marca é calorosa e cuidadosa, sem pender para nenhum público.

## Duas camadas: a marca Divo e a marca da casa

O Divo é white-label. A identidade abaixo vale onde a pessoa ainda não está dentro de uma casa. Dentro de uma casa, valem as cores que o financeiro escolheu.

| Onde | Marca que aparece |
| --- | --- |
| Entrar, criar conta, esqueci a senha, lista de casas, admin, e-mails, site | **Divo**: logo, `ameixa`, `tinta`, `ambar` |
| Convite de uma casa | **A casa**: nome e cores da casa, com "feito com Divo" pequeno |
| Telas dentro de uma casa (painel, fechamento, minha conta, configurações) | **A casa**: a cor principal da casa substitui `ameixa` e a cor do menu substitui `tinta`. O Divo aparece só como "feito com Divo" no rodapé do menu |
| Casa sem cores escolhidas | O tema Ameixa, que é o do Divo |
| Situação de pagamento (`pago`, `devendo`, `recebe`) | Sempre as mesmas, em qualquer casa: são significado, não marca |

## Temas para as casas

O financeiro escolhe um tema em Configurações → Casa, ou define cores próprias. Todos têm texto branco legível sobre a cor principal.

| Tema | Principal | Menu | Acento |
| --- | --- | --- | --- |
| Ameixa (padrão do Divo) | `#5B2E91` | `#241634` | `#FFB547` |
| Royal | `#2340B8` | `#121B45` | `#8DB6FF` |
| Bebê | `#233A8F` (botões) | `#2F4F86` | `#B7A3F3` |
| Terracota | `#B4462B` | `#2A1712` | `#F2B48A` |
| Vinho | `#8C1D40` | `#240C15` | `#E8A0B4` |
| Grafite | `#3F4A5A` | `#161A20` | `#A9B4C4` |

A Bebê usa azul bebê (`#A9CFFF`) nas superfícies e marinho nos botões, porque texto branco sobre azul bebê não é legível.

## Claro e escuro

Cada pessoa escolhe a aparência: Sistema (o padrão, segue o celular ou o computador), Claro ou Escuro. Fica salvo no navegador, não na casa. O tema da casa vale nos dois modos, sem configuração.

No escuro:

- Fundos, superfícies e bordas são tons quase pretos da própria cor da casa, não cinza (`papel`, `superficie`, `linha`, `menu` no tema Escuro).
- Botões usam um tom claro da cor da casa (no Ameixa, `#B897E2`), com texto escuro (`sobre-ameixa`).
- Fundos sólidos com texto branco (o card do ciclo, a marca da casa) continuam na cor forte da casa.
- `pago`, `devendo` e `recebe` ficam mais claros e mantêm o significado.
- O logo usa a versão escura: letras claras, anel da frente em `lilas`.


Dois anéis sobrepostos formam o "o" de divo: o da frente em `ameixa`, o de trás em `ambar`. São duas pessoas dividindo algo em comum, a casa. O anel da frente fica por cima e os dois ficam próximos, para o logotipo ser lido como "divo" e não "divoo".

- `divo-wordmark.svg`: uso principal, sobre `papel` ou `superficie`.
- `divo-wordmark-dark.svg`: sobre `tinta`; o anel da frente vira `lilas`.
- `divo-mark.svg`: os dois anéis sozinhos, quando o nome já aparece por perto.
- `divo-app-icon.svg`: favicon, ícone de app, avatar em redes.
- `divo-mark-mono.svg`: uma cor só (`currentColor`), para "feito com Divo" dentro da casa.

Regras: área livre ao redor igual à altura de um anel. Não separar os anéis, não trocar a ordem (ameixa na frente), não girar, não contornar. Abaixo de 20 px, usar só o símbolo.

## Elemento de apoio: o check

O check é o sinal de "fechado, tudo certo". Ele não entra no logo: aparece no produto, em `ambar` ou `pago`, quando o mês é fechado, quando um pagamento é conferido e na tela de sucesso do Pix.

## Cores

`ameixa` é a cor da ação. `tinta` é a do texto e do menu. `ambar` é tempero: o segundo anel, o item ativo do menu, um destaque num gráfico. Nunca é botão nem texto sobre fundo claro. As cores de situação não mudam com a casa e não se usam como enfeite.

Proporção numa tela do Divo: muito `papel` e `superficie`, `tinta` no texto e no menu, `ameixa` só onde dá para clicar, `ambar` uma vez por tela no máximo.

## Tipografia

- **Bricolage Grotesque** (`display`) nos títulos e nos números grandes do painel.
- **Figtree** (`sans`) em todo o resto. Valores em dinheiro sempre com algarismos tabulares, alinhados à direita nas tabelas.
- Títulos em frase normal ("Fechamento de setembro"), nunca tudo em maiúsculas.

## Forma

Cantos de 8 px em controles e 14 px em painéis. Bordas finas em `linha` no lugar de sombras. Painéis brancos sobre `papel`. Nada de gradiente.

## Voz

Sério nos números, caloroso no resto. Onde há valor, data ou cobrança, o texto é direto e exato. Onde não há dinheiro em jogo, cabe gentileza.

| Faça | Não faça |
| --- | --- |
| "Sua parte em dezembro: R$ 812,40. Vence dia 10." | "Valor devido: R$ 812,40" |
| "Mês publicado. Cada morador já vê a própria conta." | "Operação realizada com sucesso." |
| "Não reconhecemos esse extrato. Use o .xls do Itaú ou o modelo." | "Erro ao processar arquivo." |
| Botões com o verbo: "Publicar mês", "Pagar com Pix" | "Enviar", "OK" |
| Morador, quarto, conta, aluguel | Rateio proporcional, lançamento, inadimplência |

## Base técnica

O app usa PrimeVue 4 com o tema Aura. Os tokens daqui viram o preset do Aura (`primary` gerado a partir de `ameixa`) e as variáveis de `main.css`. A cor de uma casa gera a paleta inteira do PrimeVue em tempo de execução (`updatePrimaryPalette`), do mesmo jeito.
