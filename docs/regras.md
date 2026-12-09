# Regras do negócio

Este documento registra o comportamento esperado do produto. Mudanças de regra devem atualizar este arquivo no mesmo PR da implementação.

## Agendamentos

- Um agendamento pertence a um cliente, a um profissional e a um serviço.
- O cliente pode agendar sem criar conta, informando nome e WhatsApp.
- Haverá mais de um barbeiro, e o cliente poderá escolher com qual deseja agendar.
- Os serviços e durações iniciais são: corte (30 minutos), barba (30 minutos) e corte + barba (60 minutos).
- Serviços novos ou alterados devem durar de 30 a 300 minutos, em múltiplos de 30. O máximo corresponde ao período contínuo das 13h às 18h.
- O preço é armazenado em centavos; `null` significa preço ainda não definido. Um preço zero só é usado quando for explicitamente gratuito.
- Serviços não são removidos fisicamente: a administração pode desativá-los, preservando seus dados para reservas existentes.
- Os horários de início são oferecidos em intervalos de 30 minutos.
- O expediente é de terça-feira a sábado, das 9h às 18h, com pausa para almoço das 12h às 13h.
- A duração do serviço determina o intervalo ocupado; o agendamento deve caber integralmente no expediente e não pode atravessar o almoço.
- Só é possível agendar para um horário futuro até o limite inclusivo de 30 dias a partir do momento atual no fuso do negócio.
- O fuso horário do negócio é `America/Maceio`; datas e horários são gravados no banco em UTC.
- Não pode haver dois agendamentos ativos sobrepostos para o mesmo profissional.
- Reservas e bloqueios de agenda compartilham a mesma tabela de ocupações e a mesma proteção contra sobreposição.
- Não é possível criar um bloqueio em um período que já contém uma reserva; a reserva precisa ser cancelada antes.
- Cada barbeiro pode ver e alterar somente a própria agenda.
- Horários oferecidos precisam respeitar o expediente, as folgas e os bloqueios cadastrados.
- Um agendamento só é confirmado depois que o sistema valida e grava a reserva com sucesso.
- Nesta versão, o barbeiro pode cancelar somente os agendamentos da própria agenda que ainda não terminaram. O cancelamento libera o intervalo para novos agendamentos.
- O limite é de até três reservas futuras ativas por WhatsApp. São permitidas até cinco tentativas por WhatsApp em dez minutos e dez tentativas por endereço IP em cinco minutos.
- Reservas novas exigem um WhatsApp brasileiro com DDD. A cota conta o mesmo número com ou sem o código de país 55 ou o prefixo 0. Contatos legados reconhecíveis são convertidos para o formato com código de país, e números antigos não reconhecidos são preservados até o fim do prazo de retenção.
- O nome e o WhatsApp são usados para administrar a reserva e ficam acessíveis somente ao barbeiro daquela agenda. Não podem ser incluídos em logs ou respostas públicas.
- Nome e WhatsApp são apagados 90 dias após o término da reserva ou, se cancelada, 90 dias após o cancelamento. O registro operacional e o snapshot do serviço permanecem sem esses dados pessoais.

## Acesso do barbeiro

- Não há cadastro público de barbeiros.
- A conta do barbeiro é criada por comando administrativo ou por carga inicial de dados.
- A role `Barber` permite operações da própria agenda; ela não concede acesso de administração do catálogo.
- Somente uma conta provisionada na role `ShopAdmin` pode criar, editar, ativar e desativar serviços.
- O catálogo público mostra apenas serviços ativos e barbeiros bookable. Dados de login de barbeiros não são expostos por endpoints públicos.
- O barbeiro cancela agendamentos pelo painel.

## Pontos a definir

- Política de atraso, tolerância e duração de intervalos entre serviços.
- Regras de preço, sinal, pagamento e falta.

