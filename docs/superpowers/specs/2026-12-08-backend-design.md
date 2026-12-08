# Design do backend da Agenda Barbearia

## Intenção

Entregar primeiro o backend da barbearia para que uma interface possa ser feita depois. O backend expõe contratos HTTP, aplica as regras no servidor e grava dados no PostgreSQL. A hospedagem continua fora do escopo; não haverá IA dentro do produto.

## Objetivos

- Disponibilizar catálogo e barbeiros para consulta pública.
- Permitir criar agendamentos sem conta, com nome e WhatsApp.
- Oferecer disponibilidade coerente com expediente, almoço, horizonte de 30 dias e ocupações existentes.
- Permitir que cada barbeiro consulte sua própria agenda, crie bloqueios e cancele agendamentos.
- Persistir horários em UTC e impedir conflitos também no PostgreSQL.
- Prover contas de barbeiro por comando administrativo, sem cadastro público.
- Testar regras e migrações contra PostgreSQL real.

## Fora de escopo

- Interface visual e páginas de operação da barbearia.
- Remarcação e cancelamento pelo cliente.
- Hospedagem, deploy, notificações externas, pagamentos e IA no site.

## Abordagens consideradas

1. **Um DbContext por módulo:** aumenta o isolamento, mas torna mais difícil aplicar uma única constraint de banco à ocupação compartilhada por reservas e bloqueios.
2. **Um DbContext compartilhado, com entidades e configurações pertencendo aos módulos:** mantém a regra de concorrência no PostgreSQL e uma trilha de migrações central. É a opção escolhida para este monólito modular.

## Arquitetura escolhida

- `AgendaBarbearia.Web` hospeda endpoints HTTP, autenticação e composição da aplicação.
- Um projeto `AgendaBarbearia.Infrastructure` concentra `ApplicationDbContext`, configuração do Npgsql e a assembly de migrações.
- Os módulos Catálogo, Agenda e Acesso são donos de suas entidades, regras e configurações EF; a infraestrutura as aplica ao contexto compartilhado.
- O módulo Agenda persiste reservas e bloqueios como ocupações da mesma tabela. A migração instala `btree_gist` e cria uma exclusion constraint GiST com intervalo semiaberto `[início, fim)` por barbeiro. Isso permite horários contíguos e rejeita sobreposições simultâneas.
- Identity usa `Guid` como chave. Barbeiros não possuem cadastro público; contas são provisionadas por comando local.
- O cliente usa endpoints públicos sem autenticação. Endpoints de gestão da agenda exigem cookie e limitam o barbeiro autenticado à própria agenda.
- O contrato público recebe data e hora local do negócio; a aplicação converte usando `America/Maceio` e armazena `DateTimeOffset` UTC.
- Preço ainda não definido é representado como não configurado, nunca como zero ou como serviço gratuito.
- Dados de contato são limitados ao necessário para administrar a reserva e não devem ser escritos em logs. O cliente não recebe endpoint de cancelamento.
- O código permanece local. O PostgreSQL 17 do Docker Compose e o serviço PostgreSQL 17 do GitHub Actions são os ambientes de desenvolvimento e integração.

## Etapas de entrega

1. Fundação de persistência e Identity: contexto, configuração local, migrações, provisionamento local de conta e teste PostgreSQL com `Database.Migrate()`.
2. Catálogo e acesso: consulta pública de serviços e barbeiros, gestão protegida do catálogo e login/logout de barbeiro por cookie.
3. Agenda: consulta de disponibilidade, reservas anônimas, agenda privada do barbeiro, bloqueios e cancelamento pelo barbeiro.
4. Proteção e acabamento do backend: limites contra abuso, proteção de dados de contato, validações de entrada, documentação dos contratos e verificação CI completa.

## Critérios para considerar o backend pronto

- Endpoints de catálogo, disponibilidade, reserva, agenda, bloqueio e cancelamento atendem às regras documentadas.
- O PostgreSQL rejeita sobreposições de reserva e bloqueio sob concorrência; intervalos adjacentes são aceitos.
- Todas as migrações são versionadas e testes as aplicam com `Database.Migrate()`.
- Testes unitários e de integração passam no PostgreSQL 17 local e no CI.
- Os endpoints protegidos isolam a agenda por identidade; cadastro público de barbeiro e operações de cliente fora do escopo não existem.
- `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` e `docker compose up -d --wait` passam.

## Decisões delegadas à implementação

- Usar identificadores GUID para entidades e papéis.
- Usar soft-disable no catálogo para preservar referências históricas.
- Armazenar uma fotografia de nome, duração e preço do serviço no momento de cada reserva; preço pode permanecer nulo até ser configurado.
- Adotar proteção local por IP e por WhatsApp para tentativas de reserva e um limite de reservas futuras ativas por WhatsApp; documentar limites numéricos e permitir ajuste por configuração.
- Manter a escolha técnica e os limites de retenção de dados pessoais explícitos na documentação antes de a integração visual ser iniciada.
