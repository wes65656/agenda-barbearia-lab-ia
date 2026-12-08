# 001 — Impedir reservas sobrepostas

- **Status:** adotada.
- **Data:** 2026-12-08.

## Contexto

Duas solicitações simultâneas não podem ocupar o mesmo período de um profissional. Uma verificação feita apenas na interface ou antes de gravar pode falhar quando pedidos concorrentes chegam quase ao mesmo tempo.

## Decisão

O servidor valida disponibilidade, e o PostgreSQL deve impor a regra de que agendamentos ativos do mesmo profissional não se sobreponham. A gravação é a confirmação da reserva; uma resposta da interface, sozinha, não confirma o horário.

Reservas canceladas não ocupam mais o intervalo. A definição exata dos estados considerados ativos será mantida junto ao modelo de agendamento.

## Consequências

- A aplicação precisa tratar conflito de gravação e oferecer outros horários ao cliente.
- A constraint de exclusão sobre profissional e intervalo é criada em EF Core Migration usando `migrationBuilder.Sql`.
- Reservas e bloqueios ficam na mesma tabela de ocupações e são cobertos pela mesma constraint.
- Testes de integração em PostgreSQL aplicam a migração com `Database.Migrate()` e verificam também tentativas concorrentes.
- Migrações aplicadas na `main` não são editadas; ajustes futuros entram em novas migrações.

