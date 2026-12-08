# Plano: Catálogo e acesso de barbeiros

**Objetivo:** acrescentar consulta e manutenção protegida do catálogo, além de autenticação de barbeiros por cookie. Sem interface visual e sem funcionalidades de agenda.

**Arquitetura existente:** `ApplicationDbContext` compartilhado em Infrastructure, Identity no módulo Acesso e endpoints no host Web. Todas as novas tabelas/configurações pertencem a módulos; migrations ficam na Infrastructure. A especificação vinculante é `docs/superpowers/specs/2026-12-08-catalog-access-design.md`; regras gerais em `docs/regras.md`.

## Task 1 — Serviço e migration de catálogo [x]

- Criar teste unitário para validar: nome obrigatório e limitado, duração positiva divisível por 30, preço nulo ou não negativo e remoção lógica.
- Executar os testes e observar falha antes de implementar.
- Criar entidade `CatalogService`, regras de validação e configuração EF no módulo Catálogo.
- Aplicar configuração do assembly Catálogo ao `ApplicationDbContext`.
- Registrar os três serviços iniciais via `HasData` com GUIDs estáveis e preço nulo.
- Gerar migration nova `AddCatalogServices`; conferir insertions, índices e snapshot, sem editar migration Identity já integrada.
- Testar migration e dados iniciais em schema PostgreSQL isolado, sempre via `Database.Migrate()`.

## Task 2 — Leituras públicas [x]

- Escrever testes de integração para serviços ativos ordenados e barbeiros bookable que pertencem ao papel `Barber`; confirmar que serviço inativo e e-mail do barbeiro não vazam.
- Mapear `GET /api/catalog/services` e `GET /api/catalog/barbers` como Minimal APIs com DTOs públicos explícitos.
- Rodar primeiro os testes novos, observar falha; implementar apenas o necessário para passarem.

## Task 3 — Provisionamento administrativo e gestão do catálogo [x]

- Escrever teste que confirma que a role `ShopAdmin` é distinta de `Barber` e que operação não autenticada/barbeiro comum é negada.
- Estender provisionamento local com comando `provision-shop-admin`, mantendo o comando de barbeiro; senha continua oculta e a criação role/conta fica transacional.
- Escrever testes HTTP para listar serviços (incluindo inativos), criar, editar e desativar usando conta ShopAdmin e token antiforgery.
- Implementar os endpoints `/api/admin/catalog/services` com autorização por role, validações uniformes e soft-disable.

## Task 4 — Sessão do barbeiro [x]

- Escrever testes HTTP antes da implementação: login correto emite cookie; senha errada retorna resposta genérica; `me` exige login e não retorna e-mail; logout encerra cookie; login/logout/mutações rejeitam token CSRF ausente com 400 e aceitam `X-CSRF-TOKEN`; falha de autenticação aciona lockout.
- Implementar `GET /api/auth/antiforgery`, que grava o cookie antiforgery e retorna `requestToken`; clientes enviam o valor em `X-CSRF-TOKEN`. Implementar login, logout e perfil mínimo da sessão.
- Configurar lockout para 5 falhas em 15 minutos, usando `lockoutOnFailure: true`, e cookie SameSite Lax/HttpOnly. Chamar `UseAntiforgery()` depois de autenticação/autorização; aplicar `.RequireAntiforgery()` nos endpoints de mutação. Não retornar senha, e-mail ou telefone em DTO público.
- Confirmar respostas 401/403 de API em vez de redirects HTML.

## Task 5 — Contrato, revisão e verificação [ ]

- Documentar rotas, modelos de request/response e comandos de provisionamento no README/arquitetura/ADR.
- Revisar todo o diff contra a especificação e regras; corrigir problemas críticos/importantes com teste primeiro.
- Rodar `docker compose up -d --wait`, `dotnet build AgendaBarbearia.sln`, `dotnet test AgendaBarbearia.sln`, `dotnet format AgendaBarbearia.sln --verify-no-changes` e `git diff --check`.
- Commit por entrega coesa, abrir PR draft para `main`, esperar CI, revisão interna independente, marcar pronto e mergear quando verde.

## Interfaces compartilhadas

- Task 1 produz `CatalogService`, configuração EF e migration; Tasks 2/3 consomem a projeção pública e CRUD.
- Task 3 produz a role `ShopAdmin` e provisionamento; endpoints de CRUD e o teste de autorização consomem esse nome.
- Task 4 consome Identity já registrado pelo PR anterior e adiciona sessão; Task 3 usa o mesmo cookie e antiforgery.
- Todas as tarefas usam `ApplicationDbContext` compartilhado e o schema isolado nos testes.

## Registro de execução

- Ruling: usar role `ShopAdmin` separada de `Barber` — protege o catálogo compartilhado e respeita o provisionamento privado de contas — custo: uma etapa local a mais para preparar o administrador.
- Ruling: serviço inicial terá preço nulo até decisão comercial — evita exibir serviço gratuito por engano — custo: a tela futura precisa tratar preço indisponível.
- Ruling: lockout após 5 senhas incorretas por 15 minutos — protege login sem provedor de MFA — custo: administrador pode precisar esperar após erro repetido.
- Ruling: o host HTTP de teste substitui diretamente os `DbContextOptions` com schema único — variável de ambiente pode prevalecer sobre configuração em memória e direcionar o teste ao banco local compartilhado — custo: o teste fica acoplado ao registration type `ApplicationDbContext`.
- Ruling: um filtro endpoint valida antiforgery para todo método de mutação em `/api` — os endpoints JSON com cookie precisam validação explícita e a cobertura central evita esquecer rotas futuras — custo: webhooks ou clientes não-browser terão de optar por uma autenticação sem cookie/isolamento explícito.
- Review note (minor): o perfil da sessão inclui roles para a interface futura conseguir decidir quais ações mostrar; isso não concede acesso, pois as rotas verificam a role novamente no servidor.
