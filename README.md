# Agenda Barbearia

Sistema de agendamento para uma barbearia, desenvolvido com apoio de IA.

## Objetivo inicial

Permitir consultar disponibilidade e marcar serviços com profissionais da barbearia, sem reservas conflitantes. Nesta versão, cancelamentos são feitos pelo barbeiro no painel.

## Estado do projeto

O backend oferece APIs de catálogo, acesso e agenda: disponibilidade, reserva anônima, consulta da agenda própria, bloqueios e cancelamento pelo barbeiro. A interface visual permanece fora desta etapa.

## Stack definida

- ASP.NET Core Razor Pages em .NET 10, com interface responsiva.
- Bootstrap para o visual.
- PostgreSQL em Docker no desenvolvimento e nos testes de integração.
- Entity Framework Core para acesso a dados.
- ASP.NET Core Identity com autenticação por cookie para o barbeiro.
- xUnit para testes e GitHub Actions para CI.
- Monólito modular com os módulos Catálogo, Agenda e Acesso.
- Execução local por enquanto; sem hospedagem ou preparação de deploy.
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
dotnet run --project src/AgendaBarbearia.Web
```

Em outro terminal, execute os testes com `dotnet test AgendaBarbearia.sln`. Para atualizar o banco local, use:

```powershell
dotnet ef database update --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj
```

Para parar o PostgreSQL local: `docker compose down`.


## Preparar o banco e provisionar contas

Depois de subir o PostgreSQL e restaurar as ferramentas locais, aplique as migrations:

```powershell
dotnet ef database update --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj
dotnet run --project src/AgendaBarbearia.Web -- provision-barber
dotnet run --project src/AgendaBarbearia.Web -- provision-shop-admin
```

Os comandos solicitam nome e e-mail e leem a senha sem exibi-la na tela. Não há cadastro público de barbeiros nem de administradores.

## Contratos HTTP disponíveis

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

Operações `POST` e `PUT` em `/api` usam o cookie Identity e requerem o valor `requestToken` no cabeçalho `X-CSRF-TOKEN`. Gere um token novo depois do login antes de enviar mutações. A conta ShopAdmin é provisionada pelo comando local acima; barbeiros comuns não podem alterar o catálogo.
