# Catálogo e acesso de barbeiros

## Intenção

Entregar os contratos HTTP do catálogo e da autenticação do barbeiro para que o front-end possa ser feito depois. A etapa mantém o produto local, sem páginas de gestão, cadastro público ou funcionalidades de agenda.

## Objetivos

- Expor serviços ativos e barbeiros disponíveis sem autenticação, sem retornar e-mail ou outros dados de conta.
- Permitir que a administração mantenha serviços por endpoints protegidos, preservando histórico com desativação lógica.
- Permitir login, logout e consulta da sessão do barbeiro usando ASP.NET Core Identity e cookie.
- Separar administração do catálogo do papel de barbeiro.
- Proteger operações que usam cookie contra CSRF e testar o fluxo HTTP real com PostgreSQL.

## Fora de escopo

- Qualquer página, formulário ou componente visual.
- Cadastro público de barbeiro, recuperação de senha por e-mail ou MFA.
- Gestão de barbeiros pelo site; contas continuam provisionadas por comando local.
- Reservas, bloqueios, disponibilidade e cancelamento, que ficam na próxima etapa.

## Abordagens consideradas

1. **Qualquer barbeiro altera o catálogo:** menos configuração, mas permite que cada profissional mude dados compartilhados sem uma fronteira clara de administração.
2. **Papel separado `ShopAdmin`:** exige provisionamento explícito, porém limita alterações de catálogo a uma conta administrativa. Esta é a escolha de implementação.
3. **Catálogo imutável vindo de configuração:** simples para o primeiro dia, mas exige editar e publicar código para mudar preço, nome ou disponibilidade. Não atende à manutenção protegida prevista no projeto.

## Contratos

- `GET /api/catalog/services` lista serviços ativos ordenados por posição e nome. Preço não configurado permanece `null`.
- `GET /api/catalog/barbers` lista somente contas no papel `Barber` com `IsBookable=true`; resposta expõe somente identificador e nome de exibição.
- `/api/admin/catalog/services` exige o papel `ShopAdmin`: lista ativos e inativos, cria serviços, atualiza dados e desativa logicamente.
- `GET /api/auth/antiforgery` emite o cookie antiforgery e retorna `requestToken`; o cliente envia esse valor no cabeçalho `X-CSRF-TOKEN`.
- `POST /api/auth/login`, `POST /api/auth/logout` e `GET /api/auth/me` compõem sessão por cookie. Login e logout exigem antiforgery. Credenciais inválidas têm resposta genérica; falhas incrementam lockout. `me` retorna apenas `id`, `displayName` e roles, sem e-mail.
- Mutação por cookie exige antiforgery. Endpoints de API respondem com status HTTP (401/403), sem redirecionamento HTML.

## Modelo e regras escolhidos

- Serviço tem GUID, nome, descrição opcional, duração em múltiplos positivos de 30 minutos, `priceInCents` opcional, estado ativo e posição de exibição.
- A migration adiciona os três serviços iniciais definidos em `docs/regras.md`, com preços nulos. Os dados são registrados na migration; migrations já integradas à `main` não serão editadas.
- Exclusão é lógica. Nome e duração válidos são normalizados e validados no servidor. Preço não pode ser negativo.
- Papel administrativo é `ShopAdmin`, separado de `Barber`. O comando local permite provisionar um de cada papel.
- Login usa o e-mail e a senha gerida pelo Identity; a resposta não inclui dados além do necessário à sessão. Cookie é HttpOnly e SameSite Lax.
- Os endpoints usam Minimal APIs no host existente; o projeto permanece ASP.NET Core Razor Pages e não recebe telas nesta etapa.

## Critérios de aceite

- Testes de integração contra PostgreSQL 17 cobrem migration, catálogo público, filtros de privacidade, CRUD de administrador, login/logout, antiforgery e autorização por papel.
- Serviços iniciais aparecem após `Database.Migrate()` sem `EnsureCreated()`.
- `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` e CI passam.
- Nenhuma tela de front-end é criada.

## Decisões de implementação

A separação entre `ShopAdmin` e `Barber` e o provisionamento local do administrador são decisões desta implementação, coerentes com contas sem cadastro público e com catálogo compartilhado. Lockout será 5 falhas por 15 minutos. Os dados de serviço são soft-disabled e não removidos fisicamente para não invalidar reservas futuras.
