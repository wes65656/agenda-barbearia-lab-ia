# Arquitetura

## Stack definida

- Aplicação web responsiva em ASP.NET Core Razor Pages, usando .NET 10.
- Bootstrap para os componentes e estilos visuais.
- PostgreSQL executado em Docker durante o desenvolvimento e os testes de integração.
- Entity Framework Core como camada de acesso a dados.
- ASP.NET Core Identity com autenticação por cookie para o barbeiro.
- xUnit para testes automatizados; GitHub Actions para CI.
- Monólito modular, organizado nos módulos Catálogo, Agenda e Acesso.
- Execução somente local nesta fase. Hospedagem e preparação de deploy estão fora do escopo atual.
- Codex, rodando na máquina local, é a ferramenta de desenvolvimento; suas instruções ficam em `AGENTS.md`.
- A primeira versão do site não inclui funcionalidades de IA para clientes.

## Banco e migrações

- PostgreSQL é executado em Docker no desenvolvimento e nos testes de integração.
- EF Core Migrations são versionadas no repositório.
- Para atualizar o banco local, usar `dotnet ef database update`.
- Testes de integração aplicam as mesmas migrações por `Database.Migrate()`; `EnsureCreated()` não deve ser usado.
- A restrição que impede sobreposição de agendamentos é criada por SQL na migração, via `migrationBuilder.Sql`.
- Migrações que já entraram na `main` são imutáveis; mudanças posteriores devem ser feitas em uma nova migração.

## Módulos

- **Catálogo:** serviços, preços e duração.
- **Agenda:** expediente, disponibilidade, bloqueios e agendamentos.
- **Acesso:** autenticação do barbeiro e permissões administrativas com ASP.NET Core Identity.

## Limites importantes

- Regras de disponibilidade, conflitos e autorização devem ser validadas no servidor e, quando aplicável, reforçadas no banco de dados.
- Integrações externas, como mensagens e pagamentos, devem ficar atrás de interfaces próprias e ser adicionadas quando o fluxo principal estiver estável.
- RAG não faz parte do primeiro corte; pode ser avaliado para políticas, catálogo ou perguntas frequentes quando houver conteúdo suficiente para pesquisar.

## Decisões pendentes

As decisões adotadas devem ser registradas individualmente em `docs/decisoes/`.


## Persistência e identidade

- `AgendaBarbearia.Infrastructure` contém o `ApplicationDbContext`, registra PostgreSQL/Npgsql e mantém as migrations.
- O contexto é compartilhado pelos módulos para que a proteção contra sobreposição de reservas e bloqueios seja garantida no mesmo banco.
- Cada módulo mantém suas entidades e configurações EF; o contexto as reúne na aplicação.
- O módulo Acesso contém a conta `BarberAccount`, baseada em ASP.NET Core Identity com chave `Guid`.
- Não existe cadastro público de barbeiros. A conta é criada pelo comando local documentado no README.
- A string `Default` em `appsettings.Development.json` é somente para o Compose local. Não há configuração de hospedagem ou deploy.
