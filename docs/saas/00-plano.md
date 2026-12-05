# Divo SaaS — plano

> Branch `saas`. A `main` continua sendo o sistema da nossa rep, em uso. Correções da `main` entram aqui com merge periódico (`main` → `saas`); nada daqui volta para a `main` até a virada.

## Para quem

- Repúblicas.
- Casas com muita gente que precisam dividir contas.
- Quem aluga uma casa e cobra um valor fixo de cada um.

Uma mesma pessoa pode cuidar de várias casas. Exemplo: o financeiro da rep que também administra uma casa alugada, com valor fixo por pessoa.

## Conceitos

| Conceito | O que é |
|---|---|
| **Usuário** | Uma pessoa com login (e-mail). Existe uma vez só na plataforma. |
| **Casa** (tenant) | Uma república ou casa. Tudo que existe hoje (meses, moradores, quartos, contas, regras) passa a pertencer a uma casa. |
| **Vínculo** | Usuário ↔ casa, com um papel. Um usuário pode ter vínculo com várias casas, com papéis diferentes em cada uma. |
| **Morador** | Quem divide as contas da casa. Pode ou não ter login: o financeiro cadastra o morador, e o morador entra depois, por convite, se quiser. |

### Papéis

- **Admin da plataforma** (nós): vê e administra todas as casas e todos os usuários. Libera cadastros, bloqueia contas e acompanha o uso. Quando entra numa casa, isso fica registrado (auditoria).
- **Financeiro** da casa: tudo dentro da casa dele (fechamento, conferência, configurações, identidade visual, convites). Uma casa pode ter mais de um.
- **Morador**: vê o próprio valor, o próprio histórico e a mensagem do mês. Mais tarde, paga por Pix.

## Rateio configurável por casa

Cada casa escolhe como dividir **o aluguel** e **as contas**, separadamente, e o mês guarda a regra que valeu nele. Hoje isso já acontece com `BillingSettings`: o histórico não muda quando a regra muda.

| Regra | Aluguel | Contas | Exemplo |
|---|---|---|---|
| Nota do quarto + área comum | ✓ | | a nossa rep hoje |
| Igual para todos | ✓ | ✓ | casa de amigos |
| Valor fixo por pessoa | ✓ | ✓ (ou "incluso") | casa alugada com valor fechado |
| Percentual/peso por pessoa | ✓ | ✓ | quarto maior paga 30% |

Além do rateio, cada casa configura: caixinha (valor por pessoa ou desligada), multas e descontos (já existem) e quem pode pagar contas do bolso, que viram adiantamento.

No código, o `RentCalculator` vira uma estratégia escolhida pela regra da casa (`ISplitStrategy`). Cada regra é uma classe com os próprios testes.

## Categorias por casa

Hoje as categorias são um `enum` fixo. Elas passam a ser uma tabela por casa, com nome, cor e ícone. Ao criar uma casa, ela recebe um conjunto padrão de categorias (Aluguel, Luz, Água, Internet, Compras…), e o financeiro edita como quiser. A categoria "aluguel" continua especial para o rateio.

## Identidade visual

- Por casa: nome de exibição, logo e cor principal. A paleta do PrimeVue é gerada a partir de uma cor.
- Ou o visual padrão do Divo.
- Depois: subdomínio (`vaidanada.repfin.app`).

## Técnica

- **Login:** ASP.NET Core Identity no nosso próprio banco (sem custo por usuário), com cookie seguro (front e API no mesmo domínio) e login com Google opcional. Cadastro novo fica **pendente até o admin liberar**.
- **Multi-tenant:** um banco só, com `HouseId` em todas as tabelas da casa e filtro global no EF Core, preenchido pela casa da requisição.
  - A API fica em `/api/houses/{houseId}/...` e confere o vínculo em todas as chamadas.
  - O admin da plataforma passa pela conferência de vínculo, mas a casa entra no log de auditoria.
  - Depois: Row Level Security no Postgres como segunda trava.
- **Front:**
  - seletor de casa no topo;
  - rotas `/c/{casa}/fechamento` etc.;
  - painel `/admin` (casas, usuários, liberações, uso);
  - tema aplicado pela casa ativa.
- **Migração dos dados atuais:** a VaiDaNada vira a primeira casa. Todos os registros recebem o `HouseId` dela, e o Gustavo vira admin da plataforma e financeiro da casa.
- **LGPD:**
  - política de privacidade;
  - exportar e excluir os dados de uma pessoa ou casa;
  - o extrato enviado é lido e descartado (já é assim).

## Etapas (cada uma em PRs para a branch `saas`)

1. ✅ **Casas e login:** usuários, casas, vínculos e papéis; `HouseId` + filtro global; migração da VaiDaNada; telas de login e cadastro, seletor de casa.
2. ✅ **Admin da plataforma:** lista de casas e usuários, liberar e bloquear cadastros, entrar em qualquer casa (com auditoria).
3. **Categorias por casa:** tabela de categorias, editor e migração do `enum`.
4. ✅ **Rateio configurável:** estratégias + tela de regras da casa + testes de cada regra. A casa de aluguel fixo é o caso de teste real.
5. **Identidade visual:** nome e cores ✅ (o financeiro escolhe em Configurações → Casa, com combinações prontas e aviso de contraste); falta logo.
6. ✅ **Convites e portal do morador:**
   - convite por link/WhatsApp;
   - o morador vê o próprio valor e o histórico;
   - **o morador lança as compras que fez para a casa** (adiantamento):
     - com um mês aberto, a compra entra nele;
     - se o último mês já foi enviado, ela espera o próximo;
     - o financeiro pode remover qualquer compra; a remoção é lógica e guarda o motivo.
7. **Depois:** Pix copia-e-cola no portal, assinatura (Asaas/Mercado Pago), página de venda, subdomínios.

## Decisões em aberto

- Nome do produto: **Divo** (antes RepFin; domínio e registro no INPI a checar).
- Planos e preço, por casa ou por número de moradores.
- Se a importação da planilha antiga e o extrato do Itaú entram para todas as casas ou ficam como "importadores" opcionais.

## Pendências para o deploy (não esquecer)

- **E-mail de verdade (esqueci a senha).** O código já envia por SMTP; falta só configurar.
  1. Criar conta num serviço de envio. Brevo (300 e-mails por dia grátis) ou Resend (3.000 por mês grátis).
  2. Verificar o domínio, colocando os registros SPF e DKIM no DNS.
  3. Preencher `Email__Host`, `Email__Port`, `Email__User`, `Email__Password` e `Email__From` no servidor.
  4. Preencher `App__PublicUrl` com o endereço do front, para os links.

  Até lá, o admin manda o link de nova senha pelo WhatsApp (Admin → Contas → Link de nova senha), e em desenvolvimento o e-mail aparece no log da API.
- **Chaves do Data Protection.** Cookies de login e links de senha dependem delas. Em produção, guardar fora do container (por exemplo, no banco); senão, cada deploy desloga todo mundo.
- **Cookie entre domínios.** Se o front e a API ficarem em domínios diferentes, usar `Auth__CrossSiteCookie=true` e `Cors__AllowedOrigins`.
