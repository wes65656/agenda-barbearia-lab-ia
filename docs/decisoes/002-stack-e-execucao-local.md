# 002 — Stack e execução local

- **Status:** adotada, com a exceção de demonstração pública.
- **Data:** 2026-12-08.

## Contexto

O projeto precisa de uma base simples para começar a implementar e testar o fluxo de agendamento, sem preparar hospedagem ou adicionar uma IA voltada aos clientes.

## Decisão

- ASP.NET Core Razor Pages em .NET 10, com interface responsiva e Bootstrap.
- Monólito modular organizado em Catálogo, Agenda e Acesso.
- PostgreSQL em Docker para desenvolvimento e testes de integração, com EF Core para acesso a dados.
- ASP.NET Core Identity com autenticação por cookie para o barbeiro.
- EF Core Migrations versionadas no repositório. O banco local é atualizado com `dotnet ef database update`; os testes usam `Database.Migrate()`, nunca `EnsureCreated()`.
- A constraint contra sobreposição de reservas é adicionada por SQL em uma migração usando `migrationBuilder.Sql`.
- xUnit para testes e GitHub Actions para CI.
- O desenvolvimento permanece local. A demonstração pública é opcional, usa banco separado e fica restrita a dados fictícios. A configuração da demo fica em `render.yaml` e no README.
- Codex local é a ferramenta de desenvolvimento, orientada pelo `AGENTS.md`. A primeira versão do site não terá funcionalidades de IA para clientes.

## Consequências

- O ambiente de desenvolvimento precisa de .NET 10 e Docker.
- Testes de integração precisam de uma instância PostgreSQL real, normalmente iniciada em Docker.
- Uma migração que já entrou na `main` não pode ser alterada; qualquer correção deve ser uma nova migração.
- Hospedagem para uso real e eventual IA dentro do produto serão avaliadas separadamente.
