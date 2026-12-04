# Etapa 1: casas, login e API por casa

## Como uma requisição encontra a casa

1. O navegador manda o cookie `repfin.auth` (HttpOnly: o JavaScript não lê) e o cabeçalho `X-Requested-With`.
2. `UseAuthentication` lê o cookie e preenche `HttpContext.User`.
3. O `RequestContextMiddleware`:
   - lê a conta no banco (status `Active`?) e anota quem é e se é admin da plataforma;
   - se a rota é `/api/houses/{houseId}/...`, confere se a pessoa é **financeira** dessa casa ou admin, e só então define `RequestContext.HouseId`.
4. O `RepFinanceDbContext` usa esse `HouseId`:
   - **filtro global** (`HasQueryFilter`) em `Residents`, `Rooms`, `BillingPeriods`, `RecurringExpenses` e `ImportRules`: só voltam linhas da casa;
   - ao salvar, linhas novas recebem a casa (`StampHouse`); sem casa, dá erro, em vez de gravar dado "solto".

O `HouseId` é uma *shadow property*: existe na tabela, mas não nas entidades do domínio. O domínio continua sem saber que existe mais de uma casa.

## Por que cookie e não token no localStorage

- O token no localStorage pode ser lido por qualquer script injetado (XSS). O cookie HttpOnly não pode.
- O cookie vai sozinho em toda requisição; por isso existe a proteção contra CSRF: um formulário de outro site não consegue mandar o cabeçalho `X-Requested-With`, e a API recusa qualquer alteração sem ele.
- Em produção, com front e API em domínios diferentes, use `Auth:CrossSiteCookie=true` (`SameSite=None; Secure`) e coloque o domínio do front em `Cors:AllowedOrigins`.

## Primeira conta e dados antigos

- A migração `AddHousesAndAccounts` cria a casa "Minha casa" com todos os dados que já existiam, mas só se havia dados.
- A **primeira conta** criada vira admin da plataforma, já ativa, e financeira dessa casa. As próximas contas ficam **pendentes** até o admin liberar (tela da etapa 2).

## Front

- As telas continuam chamando `/api/residents`. O `http.ts` troca para `/api/houses/{casa ativa}/residents`.
- As rotas ficam em `/c/{houseId}/...`. Links por nome (`{ name: 'closing' }`) mantêm a casa sozinhos.
- O `RouterView` tem `key` = casa: trocar de casa remonta a tela, e nada da casa anterior fica nela.

## Banco local da branch `saas`

A branch `saas` usa outro container (`repfin-saas-postgres`, porta **5433**, volume `repfin-saas-data`). O `appsettings.Development.json` dela já aponta para esse banco:

```bash
docker compose up -d postgres-saas   # sobe só o banco do SaaS
dotnet run --project src/RepFinance.Api
```

Voltando para a `main`, o `appsettings` volta para a porta 5432, que é o banco da rep, intacto. Os dois containers podem ficar ligados juntos.

## Abrir pelo celular na rede de casa

O navegador só fala com o Vite, e o Vite repassa `/api` para a API na mesma máquina. Por isso, basta expor o Vite:

```bash
cd web
npm run dev:rede      # o mesmo que vite --host
```

O Vite mostra o endereço da rede (por exemplo, `http://192.168.0.15:5173`). Abra esse endereço no celular, que precisa estar no mesmo Wi-Fi. No Windows, permita o Node no firewall quando ele perguntar. A API continua em `localhost:5080` e não precisa mudar.

Os links de convite usam o endereço pelo qual você abriu o sistema. Para gerar um convite que funcione no celular de outra pessoa, abra o sistema pelo IP antes de criar o link.
