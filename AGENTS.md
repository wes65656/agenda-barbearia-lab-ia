# AGENTS.md

## Leia antes de codar
- `docs/regras.md` (regras do negócio)
- `docs/arquitetura.md` (organização do código)
- `docs/decisoes/` (decisões já tomadas)
- O Codex roda localmente como ferramenta de desenvolvimento. Não implemente IA dentro do site na primeira versão.

## Como trabalhar
- Uma tarefa = uma branch = um PR pequeno.
- Regra nova ou bug: primeiro um teste que falha.
- Antes do PR: `docker compose up -d --wait`, `dotnet build`, `dotnet test` e `dotnet format --verify-no-changes`.
- Use EF Core Migrations versionadas. Para atualizar o banco local, rode `dotnet ef database update`.
- Testes de integração PostgreSQL devem aplicar as migrações com `Database.Migrate()`; não use `EnsureCreated()`.
- Implemente a restrição de horários sobrepostos em migração usando `migrationBuilder.Sql`.
- Não altere migrações que já entraram na `main`; crie uma nova migração.
- Se não conseguir rodar os testes, diga isso no PR.
- Não apague testes nem mude o CI para passar.
- Dúvida sobre regra: pergunte.
- Antes de concluir um PR com mudanças de código, delegue a revisão do diff ao `barbearia-reviewer`. Use o `barbearia-qa` para mudanças que afetem comportamento, dados ou integração entre tela e API. O agente principal acompanha os achados e decide o merge conforme os checks do PR.
- Revise cada PR e, se os checks obrigatórios passarem e não houver problemas pendentes, aprove e faça o merge na `main`.
- Se encontrar falha ou risco material, não faça merge; explique o bloqueio ao usuário.

