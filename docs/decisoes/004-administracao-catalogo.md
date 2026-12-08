# 004 — Separar administração do catálogo de acesso de barbeiro

## Status

Aceita na etapa de implementação do backend.

## Contexto

O catálogo de serviços é compartilhado por todos os barbeiros e mostrado publicamente. As contas de barbeiro são privadas e provisionadas localmente, sem cadastro aberto. Dar a cada barbeiro permissão para alterar serviços mistura operação individual da agenda com administração da loja.

## Decisão

Criar a role `ShopAdmin`, distinta de `Barber`. Somente ShopAdmin pode manter o catálogo. Barbeiros podem autenticar e, nas etapas posteriores, operar a própria agenda. O comando local `provision-shop-admin` cria a conta administrativa, sem fluxo público.

## Consequências

- Endpoints de gestão do catálogo exigem a role administrativa e cookie autenticado.
- Testes cobrem 401 para anônimo, 403 para barbeiro e sucesso para ShopAdmin.
- O proprietário deve provisionar uma conta administrativa local antes de editar serviços pelo site.
