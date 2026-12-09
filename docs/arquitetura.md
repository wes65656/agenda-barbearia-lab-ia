# Arquitetura

## Stack definida

- Aplicação web responsiva em ASP.NET Core Razor Pages, usando .NET 10.
- Bootstrap para os componentes e estilos visuais.
- PostgreSQL executado em Docker durante o desenvolvimento e os testes de integração.
- Entity Framework Core como camada de acesso a dados.
- ASP.NET Core Identity com autenticação por cookie para o barbeiro.
- xUnit para testes automatizados; GitHub Actions para CI.
- Monólito modular, organizado nos módulos Catálogo, Agenda e Acesso.
- Desenvolvimento local. A demonstração pública usa um serviço Docker dedicado e um PostgreSQL separado, conforme o README.
- Codex, rodando na máquina local, é a ferramenta de desenvolvimento; suas instruções ficam em `AGENTS.md`.
- A primeira versão do site não inclui funcionalidades de IA para clientes.

## Inicialização do host Web

- Comece por `src/AgendaBarbearia.Web/Program.cs` para ver o registro de serviços e a ordem dos middlewares. Routing, rate limiting, autenticação, autorização e antiforgery aparecem na ordem em que são instalados.
- `OpenApi/SwaggerConfiguration.cs` define o documento e a interface Swagger, habilitados no ambiente Development.
- `Endpoints/ApiEndpoints.cs` reúne as rotas em `/api` e aplica o filtro antiforgery comum. Cada funcionalidade define as suas próprias rotas em `Features/`.

## Interface da equipe

- Em `src/AgendaBarbearia.Web/wwwroot/js`, `staff.js` coordena a página `Equipe.cshtml`. `staff-session.js` cuida da sessão, `staff-agenda.js` da agenda do barbeiro e `staff-catalog.js` da administração dos serviços.

## Banco e migrações

- PostgreSQL é executado em Docker no desenvolvimento e nos testes de integração.
- EF Core Migrations são versionadas no repositório.
- Para atualizar o banco local, usar `dotnet ef database update`.
- Testes de integração aplicam as mesmas migrações por `Database.Migrate()`; `EnsureCreated()` não deve ser usado.
- A restrição que impede sobreposição de agendamentos é criada por SQL na migração, via `migrationBuilder.Sql`.
- Migrações que já entraram na `main` são imutáveis; mudanças posteriores devem ser feitas em uma nova migração.

## Módulos

- **Catálogo:** serviços, preços e duração; leitura pública e manutenção protegida pela role `ShopAdmin`.
- **Agenda:** expediente, disponibilidade, bloqueios e agendamentos.
- **Acesso:** autenticação por cookie com ASP.NET Core Identity, role `Barber` para profissionais e role separada `ShopAdmin` para catálogo.

## API de catálogo

- Em `src/AgendaBarbearia.Web/Features/Catalogo`, procure as rotas públicas e administrativas em `Endpoints/` e os dados que entram e saem da API em `Contracts/`. Os testes ficam em `tests/AgendaBarbearia.Tests/Catalogo`.
- O host Web publica `GET /api/catalog/services` e `GET /api/catalog/barbers` sem autenticação. DTOs públicos são explícitos e não incluem e-mail ou nome de usuário.
- A gestão administrativa do catálogo usa JSON e cookies Identity. A role `ShopAdmin` controla a gestão de serviços.

## API de acesso

- Em `src/AgendaBarbearia.Web/Features/Acesso`, procure login e sessão em `Endpoints/`, os contratos JSON em `Contracts/`, o provisionamento em `Commands/` e o registro do Identity, cookies e antiforgery em `Configuration/`. Os testes ficam em `tests/AgendaBarbearia.Tests/Acesso`.
- As operações de sessão usam JSON e cookies Identity.
- Todos os métodos HTTP de mutação sob `/api` passam por validação antiforgery com o cabeçalho `X-CSRF-TOKEN`; o token é obtido por `GET /api/auth/antiforgery`.
- Login usa resposta genérica para credenciais inválidas e lockout de 5 tentativas por 15 minutos. Os cookies de autenticação são HttpOnly, Secure e SameSite Lax.
- As rotas disponíveis e o fluxo local de provisionamento estão documentados no README.

## API da agenda

- Em `src/AgendaBarbearia.Web/Features/Agenda`, procure as rotas em `Endpoints/` e as entradas e respostas HTTP em `Contracts/`. `AgendaRegistration.cs` registra a funcionalidade, o limite por IP e a retenção de contatos.
- Em `src/Modules/AgendaBarbearia.Agenda`, `Domain/` contém as entidades e regras de expediente. Em `Application/` ficam as consultas de disponibilidade e agenda, a reserva, o bloqueio e a liberação de horários. O projeto de aplicação usa o contexto EF compartilhado e expõe resultados para as rotas. Os testes ficam em `tests/AgendaBarbearia.Tests/Agenda`.
- `GET /api/agenda/availability` recebe barbeiro, serviço e data local; devolve somente inícios livres no fuso `America/Maceio`.
- `POST /api/agenda/bookings` cria uma reserva anônima com nome e WhatsApp. O contato fica em `BookingContacts`; a resposta pública contém apenas a referência, barbeiro, serviço e horário.
- `GET /api/agenda/me` lista as ocupações da data para o barbeiro autenticado. `POST /api/agenda/me/blocks`, `DELETE /api/agenda/me/blocks/{id}` e `POST /api/agenda/me/bookings/{id}/cancel` operam somente na agenda do ID autenticado. Cancelamento de reserva encerrada e nova tentativa de liberar uma ocupação já liberada retornam 404. A atualização no banco condiciona a liberação ao estado da ocupação.
- Reservas e bloqueios usam `AgendaOccupancies`. A migration instala `btree_gist` e uma exclusion constraint com intervalos semiabertos `[início, fim)`, por barbeiro, para permitir horários adjacentes e recusar conflito mesmo em requisições simultâneas.
- O caso de uso `CreateBooking` valida a reserva e coordena a transação. O endpoint converte o resultado em uma resposta HTTP.
- O PostgreSQL calcula uma chave de trava por número normalizado, compartilhada por todas as instâncias conectadas ao mesmo banco. A transação conta as reservas ativas depois de adquirir a trava e antes de inserir uma nova.
- Os limites de tentativas por IP e WhatsApp são por processo e reiniciam com ele. A chave HMAC efêmera serve apenas ao contador em memória por WhatsApp.
- Em execução local, o limite por IP usa o endereço da conexão direta. O Blueprint público Free do Render habilita o uso de um único endereço válido do cabeçalho `CF-Connecting-IP`, definido pelo Cloudflare na entrada pública. Essa configuração depende de o serviço receber tráfego apenas por essa entrada. Para rodar atrás de um proxy reverso, configure cabeçalhos encaminhados com a lista explícita de proxies confiáveis antes do limitador. Distribuir os limites de tentativas exige armazenamento compartilhado.
- O serviço `BookingContactRetentionService` apaga contato pessoal vencido na inicialização e a cada 24 horas. O período é contado desde o fim da reserva ou desde o cancelamento.
- Não há consulta por ID para cliente, cancelamento de cliente nem remarcação nesta versão.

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
- A string `Default` em `appsettings.Development.json` é somente para o Compose local. A demonstração configura a própria conexão no ambiente de hospedagem.
