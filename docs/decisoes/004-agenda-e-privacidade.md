# 004 — Integridade, limites e privacidade da agenda

- **Status:** adotada.
- **Data:** 2026-12-08.

## Contexto

Clientes reservam sem criar conta e informam nome e WhatsApp. Reservas e bloqueios precisam competir pelo mesmo horário, inclusive quando duas requisições chegam ao mesmo tempo. O barbeiro deve operar somente a própria agenda.

## Decisão

- Guardar reservas e bloqueios na tabela `AgendaOccupancies` e aplicar uma exclusion constraint GiST no PostgreSQL por barbeiro e intervalo semiaberto `[início, fim)`. `btree_gist` fornece igualdade para o UUID do barbeiro. A migration usa SQL explícito e é aplicada junto das migrations EF.
- Fazer o PostgreSQL conferir que a duração do snapshot corresponde ao intervalo reservado e, com um constraint trigger diferido, exigir um contato para toda reserva nova na mesma transação.
- Guardar nome e WhatsApp em `BookingContacts`, separado do registro de ocupação e do snapshot imutável de serviço. Respostas públicas nunca devolvem os dados de contato.
- Armazenar instantes como UTC e interpretar contratos de horário local em `America/Maceio`. O expediente público e o limite inclusivo de 30 dias são validados no servidor.
- Permitir no máximo três reservas futuras ativas por WhatsApp. Uma advisory lock transacional do PostgreSQL serializa a contagem e a inserção para que solicitações concorrentes não ultrapassem a cota.
- Aplicar limite por endereço IP de dez tentativas em cinco minutos e por WhatsApp de cinco tentativas em dez minutos. A chave telefônica é HMAC com segredo aleatório em memória; não persistir telefone em tabela de tentativas.
- Remover nome e WhatsApp 90 dias após o fim ou cancelamento da reserva, mantendo a ocupação e o snapshot operacional anonimizados. A limpeza roda ao iniciar e depois a cada 24 horas.
- Operações privadas derivam `BarberId` do usuário autenticado. IDs de ocupações pertencentes a outro barbeiro retornam 404.

## Consequências

- O PostgreSQL, e não uma verificação em memória, decide os conflitos sob concorrência.
- Restrições e trigger do banco preservam o snapshot e o contato mesmo se outra rotina de persistência for adicionada no futuro.
- Horários adjacentes são permitidos pela semântica `[início, fim)`.
- A cota telefônica é consistente em uma única instância com o banco local. O limitador de tentativas e seu HMAC são voláteis; reiniciar o processo reinicia somente as janelas de tentativa.
- Depois de 90 dias, o barbeiro não consegue recuperar telefone nem nome por meio do registro da reserva.
- Bloqueios podem cobrir horários fora do expediente, incluindo um dia inteiro, para representar folgas.
