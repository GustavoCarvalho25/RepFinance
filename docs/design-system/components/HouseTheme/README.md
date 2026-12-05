Aplica o tema de uma casa aos componentes de dentro: define `--dv-brand`, `--dv-brand-hover`, `--dv-brand-soft`, `--dv-menu` e `--dv-accent`. Temas: `ameixa` (padrão do Divo), `royal`, `bebe`, `terracota`, `vinho`, `grafite`.

## Regras

- Fora de uma casa, não use HouseTheme: vale o Ameixa do Divo.
- Cores próprias de uma casa entram pelas mesmas cinco variáveis.
- As cores de situação nunca mudam com o tema.

## Propriedades

`theme?: 'ameixa' | 'royal' | 'bebe' | 'terracota' | 'vinho' | 'grafite'; children: React.ReactNode`

## Usar em código

Os previews usam só `bundle.css`: qualquer HTML com as classes `dv-*` fica igual. `bundle.js` oferece os mesmos componentes em React (`window.Divo`) para quem carregar React 18 antes dele; sem React, ele não faz nada.
