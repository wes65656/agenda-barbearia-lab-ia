# Agenda Barbearia

Sistema de agendamento para uma barbearia, desenvolvido com apoio de IA.

## Objetivo inicial

Permitir consultar disponibilidade e marcar serviços com profissionais da barbearia, sem reservas conflitantes. Nesta versão, cancelamentos são feitos pelo barbeiro no painel.

## Estado do projeto

O repositório contém o esqueleto da aplicação. As funcionalidades de negócio ainda não foram implementadas.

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

Em outro terminal, execute os testes com `dotnet test AgendaBarbearia.sln`. A atualização do banco com `dotnet ef database update` fica disponível depois que o modelo e a primeira migração forem criados.

Para parar o PostgreSQL local: `docker compose down`.


## Preparar o banco e criar uma conta de barbeiro

Depois de subir o PostgreSQL e restaurar as ferramentas locais, aplique as migrations:

```powershell
dotnet ef database update --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj
dotnet run --project src/AgendaBarbearia.Web -- provision-barber
```

O comando solicita nome e e-mail e lê a senha sem exibi-la na tela. Não há cadastro público de barbeiros.
