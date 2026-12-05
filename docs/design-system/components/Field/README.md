Rótulo em cima, campo, e embaixo uma dica ou o erro. O Field liga o rótulo ao campo e marca `aria-invalid` quando há erro.

## Regras

- O rótulo diz o que é o campo, sem dois-pontos.
- A dica explica o efeito ("O mesmo que você usa para entrar."), não repete o rótulo.
- O erro diz o que fazer: "Informe um valor de R$ 0,00 para cima.", nunca "Valor inválido".
- O consumidor passa um único campo como filho.

## Propriedades

`label: string; hint?: string; error?: string; id?: string; children: React.ReactElement`
