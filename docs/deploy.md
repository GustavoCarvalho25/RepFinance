# Colocar o Divo no ar

Custo: zero. Três serviços gratuitos:

| Peça | Onde | Plano | O que saber |
| --- | --- | --- | --- |
| App (API e telas) | Render | Free | Dorme depois de 15 minutos sem acesso. O primeiro acesso depois disso demora de 30 a 50 segundos (o app mostra que está acordando). 750 horas por mês, o suficiente para um serviço ligado o mês todo. |
| Banco | Neon | Free | 100 horas de computação por mês e 1 GB de armazenamento por projeto. Dorme depois de 5 minutos sem uso e acorda sozinho. |
| E-mail | Brevo | Free | 300 e-mails por dia (convites e "esqueci a senha"). |

Tudo roda num endereço só: a API entrega as telas do Vue. Por isso não precisa configurar CORS nem cookie entre domínios.

## 1. Banco no Neon

1. Crie uma conta em neon.com e um projeto chamado `divo`, na região **AWS US East (N. Virginia)**. É a mesma região do Render, para as consultas serem rápidas.
2. Em **Connect**, escolha a conexão com **pooling** e copie a string no formato .NET (chave=valor), parecida com:

   ```
   Host=ep-xxxx-pooler.us-east-1.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=...;SSL Mode=Require
   ```

   O formato `postgresql://...` não funciona com o Npgsql. Se o Neon só mostrar esse formato, monte a string acima com os mesmos dados.
3. Guarde essa string: ela vai no Render como `ConnectionStrings__RepFinance`.

As tabelas são criadas pelo próprio app no primeiro start (`Database__MigrateOnStartup=true`).

### Trazer os dados da VaiDaNada

Do banco local do SaaS (porta 5433) para o Neon:

```
pg_dump "postgresql://repfin:repfin@localhost:5433/repfin" --no-owner --no-privileges -Fc -f divo.dump
pg_restore --no-owner --no-privileges -d "<a string postgresql:// do Neon>" divo.dump
```

Faça isso **antes** do primeiro deploy (com o banco do Neon vazio). Assim o app encontra as migrações já aplicadas e só aplica as que faltarem.

## 2. E-mail na Brevo

1. Crie uma conta em brevo.com.
2. Em **Senders, domains**, cadastre e confirme o remetente (por exemplo, o seu e-mail ou `nao-responda@` do domínio do Divo, quando houver).
3. Em **SMTP & API → SMTP**, gere uma chave SMTP. Anote o **login** e a **chave**.

## 3. App no Render

1. Crie uma conta em render.com e conecte o GitHub.
2. **New → Blueprint** e escolha o repositório `RepFinance`. O Render lê o `render.yaml` da raiz.
3. Preencha os valores pedidos:

   | Variável | Valor |
   | --- | --- |
   | `ConnectionStrings__RepFinance` | a string do Neon (passo 1) |
   | `App__PublicUrl` | o endereço do app, por exemplo `https://divo.onrender.com` (ou o seu domínio) |
   | `Email__User` | o login SMTP da Brevo |
   | `Email__Password` | a chave SMTP da Brevo |
   | `Email__From` | `Divo <o-remetente-confirmado@...>` |

4. Crie o serviço. O primeiro build leva alguns minutos (Docker com .NET e Vue).
5. Abra o endereço, entre com a sua conta e confira.

Cada merge na `main` faz um deploy novo sozinho. Para desligar, mude **Auto-Deploy** para **Off** no serviço.

## 4. Domínio próprio (opcional)

1. Registre o domínio (por exemplo, no registro.br).
2. No Render: serviço → **Settings → Custom Domains → Add**. Ele mostra o registro DNS a criar.
3. Crie o registro no painel do domínio. O HTTPS é emitido sozinho.
4. Troque `App__PublicUrl` para o domínio novo.

## Depois do ar

- **Backup:** o Neon guarda o histórico do banco por um período curto no plano gratuito. Faça um `pg_dump` de vez em quando, principalmente antes de mudanças grandes.
- **Logs:** no Render, aba **Logs** do serviço.
- **Se o app não subir:** confira os logs. Na maior parte das vezes é a string do banco, em formato errado ou sem `SSL Mode=Require`.
