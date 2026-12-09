import { businessDate, makeElement, request, showMessage } from "./api.js";
import { getCurrentSession } from "./staff-session.js";
import { actionButton, errorMessage, get } from "./staff-ui.js";

const barberPanel = get("barber-panel");
const agendaDate = get("agenda-date");
const agendaList = get("agenda-items");
const agendaStatus = get("agenda-status");
const agendaActionStatus = get("agenda-action-status");
const blockForm = get("block-form");
const blockStatus = get("block-status");
const confirmation = get("agenda-confirm");
const appointmentTime = new Intl.DateTimeFormat("pt-BR", {
    timeZone: "America/Maceio", day: "2-digit", month: "2-digit",
    hour: "2-digit", minute: "2-digit", hourCycle: "h23"
});

let agendaController;
let pendingAgendaAction;
let agendaSaving = false;

export function resetAgenda(visible) {
    barberPanel.hidden = !visible;
    agendaController?.abort();
    agendaList.replaceChildren();
    if (confirmation.open) confirmation.close();
    pendingAgendaAction = null;
    blockForm.reset();
    showMessage(agendaStatus, "");
    showMessage(agendaActionStatus, "");
    showMessage(blockStatus, "");
}

export function startAgenda() {
    agendaDate.value = businessDate();
    void loadAgenda();
}

function showAgendaItem(item) {
    const isBlock = item.kind === "Block";
    const row = makeElement("li", "", "team-record d-flex flex-wrap align-items-center justify-content-between gap-3 border rounded-3 p-3");
    const copy = makeElement("div");
    const hasEnded = !isBlock && Date.parse(item.endUtc) <= Date.now();
    let state = isBlock ? "Bloqueado" : "Reservado";
    if (item.releasedAtUtc) {
        state = isBlock ? "Bloqueio removido" : "Reserva cancelada";
    } else if (hasEnded) {
        state = "Reserva encerrada";
    }
    copy.append(
        makeElement("p", `${appointmentTime.format(new Date(item.startUtc))} – ${appointmentTime.format(new Date(item.endUtc))}`, "small mb-1"),
        makeElement("h3", isBlock ? "Bloqueio de horário" : item.serviceName ?? "Reserva", "h6 mb-1"),
        makeElement("p", state, "small mb-0")
    );
    if (!isBlock && item.customerName) {
        copy.append(makeElement("p", [item.customerName, item.whatsApp].filter(Boolean).join(" · "), "mb-0"));
    }
    row.append(copy);
    if (!item.releasedAtUtc && !hasEnded) {
        row.append(actionButton(isBlock ? "Remover bloqueio" : "Cancelar reserva", () => confirmAgendaAction(item, isBlock)));
    }
    return row;
}

async function loadAgenda() {
    agendaController?.abort();
    const controller = new AbortController();
    agendaController = controller;
    agendaList.replaceChildren();
    if (!agendaDate.value) {
        showMessage(agendaStatus, "Escolha uma data para consultar a agenda.", "info");
        return;
    }

    showMessage(agendaStatus, "Carregando agenda…", "info");
    try {
        const query = new URLSearchParams({ date: agendaDate.value });
        const items = await request(`/api/agenda/me?${query}`, { signal: controller.signal });
        if (controller.signal.aborted) return;
        agendaList.replaceChildren(...items.map(showAgendaItem));
        showMessage(agendaStatus, items.length ? "" : "Nenhum compromisso nesta data.", "info");
    } catch (error) {
        if (!controller.signal.aborted) {
            showMessage(agendaStatus, errorMessage(error, "Não foi possível carregar a agenda."));
        }
    }
}

agendaDate.addEventListener("change", () => {
    showMessage(agendaActionStatus, "");
    showMessage(blockStatus, "");
    void loadAgenda();
});

blockForm.addEventListener("submit", async event => {
    event.preventDefault();
    const current = getCurrentSession();
    const { startLocal, endLocal } = Object.fromEntries(new FormData(blockForm));
    if (startLocal >= endLocal) {
        showMessage(blockStatus, "O fim do bloqueio deve ser depois do início.");
        get("block-end").focus();
        return;
    }

    const submit = blockForm.querySelector("button");
    submit.disabled = true;
    try {
        await request("/api/agenda/me/blocks", { method: "POST", body: { startLocal, endLocal } });
        if (getCurrentSession() !== current) return;
        agendaDate.value = startLocal.slice(0, 10);
        blockForm.reset();
        showMessage(blockStatus, "Horário bloqueado.", "success");
        await loadAgenda();
    } catch (error) {
        if (getCurrentSession() === current) {
            showMessage(blockStatus, error.status === 409
                ? "Este período já tem uma reserva ou outro bloqueio."
                : errorMessage(error, "Não foi possível bloquear o horário."));
        }
    } finally {
        submit.disabled = false;
    }
});

function confirmAgendaAction(item, isBlock) {
    if (agendaSaving) return;
    pendingAgendaAction = { item, isBlock };
    get("agenda-confirm-title").textContent = isBlock ? "Remover bloqueio?" : "Cancelar reserva?";
    get("agenda-confirm-description").textContent = isBlock
        ? "O período voltará a aparecer entre os horários livres."
        : "A reserva será cancelada e o horário será liberado para outro cliente.";
    get("agenda-confirm-action").textContent = isBlock ? "Remover bloqueio" : "Cancelar reserva";
    confirmation.returnValue = "";
    confirmation.showModal();
}

confirmation.addEventListener("close", async () => {
    const action = pendingAgendaAction;
    pendingAgendaAction = null;
    if (confirmation.returnValue !== "confirm" || !action) return;

    const current = getCurrentSession();
    const { item, isBlock } = action;
    const id = encodeURIComponent(item.id);
    agendaSaving = true;
    showMessage(agendaActionStatus, "");
    try {
        await request(isBlock ? `/api/agenda/me/blocks/${id}` : `/api/agenda/me/bookings/${id}/cancel`, {
            method: isBlock ? "DELETE" : "POST"
        });
        if (getCurrentSession() !== current) return;
        await loadAgenda();
        if (getCurrentSession() === current) {
            showMessage(agendaActionStatus, isBlock ? "Bloqueio removido." : "Reserva cancelada.", "success");
            agendaList.focus();
        }
    } catch (error) {
        if (getCurrentSession() === current) {
            showMessage(agendaActionStatus, errorMessage(error, "Não foi possível concluir a operação."));
        }
    } finally {
        agendaSaving = false;
    }
});
