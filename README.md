# Agenda Barbearia

Sistema de agendamento para uma barbearia, desenvolvido com SDD
## Objetivo inicial

Permitir consultar disponibilidade e marcar serviços com profissionais da barbearia, sem reservas conflitantes. Nesta versão, cancelamentos são feitos pelo barbeiro no painel.

## Estado do projeto

O site permite consultar horários e reservar sem conta. A área da equipe tem login, agenda do barbeiro e gestão do catálogo para administradores. As telas usam as APIs do próprio projeto.

## Stack definida

- ASP.NET Core Razor Pages em .NET 10, com interface responsiva.
- Bootstrap para o visual.
- PostgreSQL em Docker no desenvolvimento e nos testes de integração.
- Entity Framework Core para acesso a dados.
- ASP.NET Core Identity com autenticação por cookie para o barbeiro.
- xUnit para testes e GitHub Actions para CI.
- Monólito modular com os módulos Catálogo, Agenda e Acesso.
- Execução local para desenvolvimento e opção de demonstração pública em ambiente separado.
- Codex, executado na máquina local, como ferramenta de desenvolvimento; as instruções do agente ficam em `AGENTS.md`.
- Sem recursos de IA para clientes na primeira versão.

## Banco e migrações

- Use EF Core Migrations versionadas no repositório.
- No desenvolvimento, aplique as migrações com `dotnet ef database update`.
- Os testes de integração aplicam as mesmas migrações com `Database.Migrate()`; não use `EnsureCreated()`.
- A regra contra horários sobrepostos é criada na migração com `migrationBuilder.Sql`.
- Não edite migrações que já entraram na `main`; crie uma nova migração corretiva.

## Documentação

- [Regras do negócio](docs/regras.md)
- [Arquitetura](docs/arquitetura.md)
- [Decisões técnicas](docs/decisoes/)

## Executar localmente

Requisitos: .NET SDK 10.0.404 ou patch posterior da faixa 10.0.4xx, Docker Desktop e Docker Compose.

```powershell
dotnet tool restore
docker compose up -d --wait
dotnet restore AgendaBarbearia.sln
dotnet build AgendaBarbearia.sln
dotnet ef database update --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj
dotnet run --project src/AgendaBarbearia.Web --launch-profile https
```

Abra [Agendamento](https://localhost:7182/) ou [Área da equipe](https://localhost:7182/Equipe). O agendamento precisa de pelo menos uma conta de barbeiro, criada com o comando abaixo. Em outro terminal, execute os testes com `dotnet test AgendaBarbearia.sln`.

Para parar o PostgreSQL local: `docker compose down`.

Foto da página inicial por [Mostafa Meraji, no Unsplash](https://unsplash.com/photos/man-in-red-and-white-striped-shirt-v7DgWdQL_eE).

## Preparar o banco e provisionar contas

Depois de subir o PostgreSQL e restaurar as ferramentas locais, aplique as migrations:

```powershell
dotnet ef database update --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj
dotnet run --project src/AgendaBarbearia.Web -- provision-barber
dotnet run --project src/AgendaBarbearia.Web -- provision-shop-admin
```

Os comandos solicitam nome e e-mail e leem a senha sem exibi-la na tela. Não há cadastro público de barbeiros nem de administradores.

## Demonstração pública

O Blueprint em `render.yaml` cria somente um serviço Web Docker no plano **Free** do Render. O PostgreSQL 17 fica num projeto Free separado no Neon. Use o endereço HTTPS `onrender.com` e apenas dados fictícios.

1. Crie um projeto Neon exclusivo para a demonstração. Use a conexão direta do projeto com TLS para as migrações.
2. Forneça a conexão Npgsql a `ConnectionStrings__Default` numa sessão local e rode os comandos de migração e provisionamento da seção anterior. Crie pelo menos um barbeiro fictício. Use `SSL Mode=VerifyFull` com o hostname do Neon e mantenha a senha fora do repositório.
3. No Render, crie um Blueprint a partir deste repositório e informe a conexão Npgsql do banco da demo no campo secreto `ConnectionStrings__Default`. Confirme que a prévia inclui apenas o serviço Free. Aplique o Blueprint e abra o endereço HTTPS gerado.

O container inicia em Production. O Render termina TLS e o ASP.NET escuta na porta interna 10000. O Render Free pode pausar o site quando ocioso. Se o processo reiniciar, a sessão pode precisar de novo login. Deposite dados de teste somente no banco da demo.

## Contratos HTTP disponíveis

No Rider, rode o perfil `https` do projeto `AgendaBarbearia.Web`. Pelo terminal, use `dotnet run --project src/AgendaBarbearia.Web --launch-profile https`. Em desenvolvimento, as APIs ficam disponíveis para teste no [Swagger UI](https://localhost:7182/swagger).

- `GET /api/catalog/services`: serviços ativos, com duração em minutos e `priceInCents` (nulo enquanto o preço não foi definido).
- `GET /api/catalog/barbers`: barbeiros bookable, retornando apenas `id` e `displayName`.
- `GET /api/auth/antiforgery`: prepara o cookie antiforgery e retorna `requestToken`.
- `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/logout`: sessão por cookie Identity.
- `GET|POST /api/admin/catalog/services` e `PUT /api/admin/catalog/services/{id}`: gestão do catálogo, exclusiva da role `ShopAdmin`.
- `GET /api/agenda/availability?barberId={id}&serviceId={id}&date=AAAA-MM-DD`: horários livres locais.
- `POST /api/agenda/bookings`: cria reserva sem conta com `barberId`, `serviceId`, `startLocal`, `customerName` e `whatsApp`.
- `GET /api/agenda/me?date=AAAA-MM-DD`: ocupações da própria agenda, exclusivo para a role `Barber`.
- `POST /api/agenda/me/blocks`, `DELETE /api/agenda/me/blocks/{id}` e `POST /api/agenda/me/bookings/{id}/cancel`: gerencia bloqueios e cancela reservas da própria agenda.

Conflitos de horário retornam `409`; limites de tentativa e cota de reservas retornam `429`. A resposta pública de reserva não inclui nome nem WhatsApp. O contato é acessível apenas ao barbeiro responsável e apagado após 90 dias do fim/cancelamento; as regras estão detalhadas em [docs/regras.md](docs/regras.md).

No Swagger, use **Try it out** para executar as operações. Para alterar dados ou fazer login, execute primeiro `GET /api/auth/antiforgery` e copie o `requestToken` para o campo `X-CSRF-TOKEN` da operação. Depois do login, gere um novo token na mesma aba. O navegador mantém o cookie da sessão para as rotas que exigem login.
