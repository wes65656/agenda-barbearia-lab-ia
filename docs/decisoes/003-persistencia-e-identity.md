# 003 — Contexto EF Core compartilhado e Identity

- **Status:** adotada.
- **Data:** 2026-12-08.

## Contexto

O sistema tem módulos Catálogo, Agenda e Acesso, mas reservas e bloqueios precisam compartilhar uma ocupação e uma constraint no PostgreSQL. As contas do barbeiro também precisam usar Identity sem cadastro público.

## Decisão

Manter um `ApplicationDbContext` compartilhado em `AgendaBarbearia.Infrastructure`, com as migrations na mesma assembly. Cada módulo é dono das suas entidades e configurações EF. Acesso define `BarberAccount` usando ASP.NET Core Identity com chave `Guid`; o host Web compõe Npgsql, stores do Identity e autenticação por cookie.

O acesso de barbeiros é provisionado somente pelo comando local `provision-barber`. Senhas são solicitadas de forma interativa e nunca recebidas como argumento de linha de comando. A política inicial exige 12 caracteres, maiúscula, minúscula, número e símbolo.

## Consequências

- A constraint que protege a tabela comum de ocupações pode ser criada em uma migration e testada em PostgreSQL real.
- Infrastructure fornece uma fábrica de design time para o `dotnet ef`, usando `ConnectionStrings__Default` ou apenas a conexão local do Compose. Infrastructure é o projeto de migrações.
- Testes de integração criam um schema temporário, aplicam as mesmas migrations com `Database.Migrate()` e removem somente esse schema ao final.
- O DbContext compartilhado reduz isolamento entre módulos; configurações e entidades continuam pertencendo aos módulos para manter limites claros.
- A connection string do ambiente Development usa apenas o PostgreSQL local do Compose. Hospedagem e segredos de produção continuam fora do escopo.

