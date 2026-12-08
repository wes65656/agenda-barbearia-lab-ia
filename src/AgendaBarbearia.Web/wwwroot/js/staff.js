import { request, businessDate, formatMoney, showMessage, makeElement } from "./api.js";

const get = id => document.getElementById(id);
const loginPanel = get("login-panel");
const loginForm = get("staff-login");
const sessionStatus = get("session-status");
const dashboard = get("staff-dashboard");
const logoutButton = get("staff-logout");
const barberPanel = get("barber-panel");
const agendaDate = get("agenda-date");
const agendaList = get("agenda-items");
const agendaStatus = get("agenda-status");
const agendaActionStatus = get("agenda-action-status");
const blockForm = get("block-form");
const blockStatus = get("block-status");
const confirmation = get("agenda-confirm");
const catalogPanel = get("catalog-panel");
const catalogList = get("staff-catalog-items");
const catalogStatus = get("catalog-status");
const serviceForm = get("service-form");
const serviceStatus = get("service-status");
const serviceSave = get("service-save");
const serviceClear = get("service-clear");
const appointmentTime = new Intl.DateTimeFormat("pt-BR", {
    timeZone: "America/Maceio", day: "2-digit", month: "2-digit",
    hour: "2-digit", minute: "2-digit", hourCycle: "h23"
});

let session = null;
let agendaController;
let pendingAgendaAction;
let agendaSaving = false;
let catalogRequest = 0;
let editingId = null;
let catalogSaving = false;

function actionButton(label, onClick) {
    const button = makeElement("button", label, "button button-outline");
    button.type = "button";
    button.addEventListener("click", onClick);
    return button;
}

function errorMessage(error, fallback) {
    if (error.status === 401) return "Sua sessão terminou. Entre novamente.";
    if (error.status === 403) return "Seu perfil não tem permissão para essa operação.";
    return error.details?.[0] ?? error.message ?? fallback;
}

function showSession(current) {
    session = current;
    loginPanel.hidden = Boolean(current);
    dashboard.hidden = !current;
    get("staff-intro").hidden = Boolean(current);
    barberPanel.hidden = !current?.roles.includes("Barber");
    catalogPanel.hidden = !current?.roles.includes("ShopAdmin");

    agendaController?.abort();
    agendaList.replaceChildren();
    catalogList.replaceChildren();
    catalogRequest++;
    if (confirmation.open) confirmation.close();
    pendingAgendaAction = null;
    blockForm.reset();
    resetServiceForm();
    for (const target of [sessionStatus, agendaStatus, agendaActionStatus, blockStatus, catalogStatus, serviceStatus]) {
        showMessage(target, "");
    }

    get("staff-name").textContent = current?.displayName ?? "";
    const roles = [];
    if (!barberPanel.hidden) roles.push("Barbeiro");
    if (!catalogPanel.hidden) roles.push("Administração do catálogo");
    get("staff-roles").textContent = roles.join(" · ") || "Nenhum perfil de equipe foi atribuído a esta conta.";

    if (!barberPanel.hidden) {
        agendaDate.value = businessDate();
        void loadAgenda();
    }
    if (!catalogPanel.hidden) void loadCatalog();
}

async function restoreSession() {
    try {
        showSession(await request("/api/auth/me"));
    } catch (error) {
        showSession(null);
        if (error.status !== 401) {
            showMessage(sessionStatus, "Não foi possível consultar a sessão. Você pode tentar entrar novamente.");
        }
    }
}

loginForm.addEventListener("submit", async event => {
    event.preventDefault();
    const loginButton = loginForm.querySelector("button");
    const password = get("staff-password");
    loginButton.disabled = true;
    showMessage(sessionStatus, "");
    try {
        const current = await request("/api/auth/login", {
            method: "POST",
            body: { email: get("staff-email").value.trim(), password: password.value }
        });
        loginForm.reset();
        showSession(current);
        get("staff-name").setAttribute("tabindex", "-1");
        get("staff-name").focus();
    } catch (error) {
        showMessage(sessionStatus, error.status === 401
            ? "E-mail ou senha inválidos."
            : errorMessage(error, "Não foi possível entrar. Tente novamente."));
        password.focus();
    } finally {
        password.value = "";
        loginButton.disabled = false;
    }
});

logoutButton.addEventListener("click", async () => {
    logoutButton.disabled = true;
    try {
        await request("/api/auth/logout", { method: "POST" });
        showSession(null);
        showMessage(sessionStatus, "Você saiu da sua conta.", "success");
        get("staff-email").focus();
    } catch (error) {
        if (error.status === 401) showSession(null);
        showMessage(sessionStatus, errorMessage(error, "Não foi possível sair. Tente novamente."));
    } finally {
        logoutButton.disabled = false;
    }
});

function showAgendaItem(item) {
    const isBlock = item.kind === "Block";
    const row = makeElement("li", "", "team-record d-flex flex-wrap align-items-center justify-content-between gap-3 border rounded-3 p-3");
    const copy = makeElement("div");
    const state = item.releasedAtUtc ? (isBlock ? "Bloqueio removido" : "Reserva cancelada") : (isBlock ? "Bloqueado" : "Reservado");
    copy.append(
        makeElement("p", `${appointmentTime.format(new Date(item.startUtc))} – ${appointmentTime.format(new Date(item.endUtc))}`, "small mb-1"),
        makeElement("h3", isBlock ? "Bloqueio de horário" : item.serviceName ?? "Reserva", "h6 mb-1"),
        makeElement("p", state, "small mb-0")
    );
    if (!isBlock && item.customerName) {
        copy.append(makeElement("p", [item.customerName, item.whatsApp].filter(Boolean).join(" · "), "mb-0"));
    }
    row.append(copy);
    if (!item.releasedAtUtc) {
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
    const current = session;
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
        if (session !== current) return;
        agendaDate.value = startLocal.slice(0, 10);
        blockForm.reset();
        showMessage(blockStatus, "Horário bloqueado.", "success");
        await loadAgenda();
    } catch (error) {
        if (session === current) {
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

    const current = session;
    const { item, isBlock } = action;
    const id = encodeURIComponent(item.id);
    agendaSaving = true;
    showMessage(agendaActionStatus, "");
    try {
        await request(isBlock ? `/api/agenda/me/blocks/${id}` : `/api/agenda/me/bookings/${id}/cancel`, {
            method: isBlock ? "DELETE" : "POST"
        });
        if (session !== current) return;
        await loadAgenda();
        if (session === current) {
            showMessage(agendaActionStatus, isBlock ? "Bloqueio removido." : "Reserva cancelada.", "success");
            agendaList.focus();
        }
    } catch (error) {
        if (session === current) {
            showMessage(agendaActionStatus, errorMessage(error, "Não foi possível concluir a operação."));
        }
    } finally {
        agendaSaving = false;
    }
});

function showCatalogItem(item) {
    const row = makeElement("li", "", "team-record d-flex flex-wrap align-items-center justify-content-between gap-3 border rounded-3 p-3");
    const copy = makeElement("div");
    copy.append(
        makeElement("h3", item.name, "h6 mb-1"),
        makeElement("p", `${item.durationMinutes} min · ${formatMoney(item.priceInCents)} · ${item.isActive ? "Ativo" : "Inativo"}`, "small mb-0")
    );
    if (item.description) copy.append(makeElement("p", item.description, "mb-0"));

    const buttons = makeElement("div", "", "d-flex flex-wrap gap-2");
    const edit = actionButton("Editar", () => editService(item));
    edit.setAttribute("aria-label", `Editar ${item.name}`);
    buttons.append(edit);
    const maxDuration = Number(get("service-duration").max);
    if (item.durationMinutes > maxDuration) {
        copy.append(makeElement("p", `Ajuste a duração para até ${maxDuration} min antes de mudar o status.`, "small mb-0"));
    } else {
        const toggle = actionButton(item.isActive ? "Desativar" : "Ativar", () => toggleService(item, toggle));
        toggle.setAttribute("aria-label", `${item.isActive ? "Desativar" : "Ativar"} ${item.name}`);
        buttons.append(toggle);
    }
    row.append(copy, buttons);
    return row;
}

async function loadCatalog() {
    const current = ++catalogRequest;
    showMessage(catalogStatus, "Carregando catálogo…", "info");
    try {
        const items = await request("/api/admin/catalog/services");
        if (current !== catalogRequest) return;
        catalogList.replaceChildren(...items.map(showCatalogItem));
        showMessage(catalogStatus, items.length ? "" : "Nenhum serviço cadastrado.", "info");
    } catch (error) {
        if (current === catalogRequest) {
            showMessage(catalogStatus, errorMessage(error, "Não foi possível carregar o catálogo."));
        }
    }
}

function editService(item) {
    if (catalogSaving) return;
    editingId = item.id;
    get("service-editor-title").textContent = "Editar serviço";
    get("service-name").value = item.name;
    get("service-description").value = item.description ?? "";
    get("service-duration").value = item.durationMinutes;
    get("service-price").value = item.priceInCents === null ? "" : (item.priceInCents / 100).toFixed(2);
    get("service-order").value = item.displayOrder;
    get("service-active").checked = item.isActive;
    serviceSave.textContent = "Salvar alterações";
    serviceClear.hidden = false;
    showMessage(serviceStatus, "");
    get("service-name").focus();
}

function resetServiceForm() {
    editingId = null;
    serviceForm.reset();
    get("service-editor-title").textContent = "Novo serviço";
    serviceSave.textContent = "Cadastrar serviço";
    serviceClear.hidden = true;
}

serviceClear.addEventListener("click", () => {
    resetServiceForm();
    showMessage(serviceStatus, "");
    get("service-name").focus();
});

async function saveCatalogItem(id, body) {
    const path = id ? `/api/admin/catalog/services/${encodeURIComponent(id)}` : "/api/admin/catalog/services";
    return request(path, { method: id ? "PUT" : "POST", body });
}

serviceForm.addEventListener("submit", async event => {
    event.preventDefault();
    if (catalogSaving) return;
    const current = session;
    const id = editingId;
    const form = Object.fromEntries(new FormData(serviceForm));
    catalogSaving = true;
    serviceSave.disabled = true;
    serviceClear.disabled = true;
    showMessage(serviceStatus, "");
    try {
        await saveCatalogItem(id, {
            name: form.name.trim(),
            description: form.description.trim() || null,
            durationMinutes: Number(form.durationMinutes),
            displayOrder: Number(form.displayOrder),
            priceInCents: form.price === "" ? null : Math.round(Number(form.price) * 100),
            isActive: get("service-active").checked
        });
        if (session !== current) return;
        resetServiceForm();
        showMessage(serviceStatus, id ? "Serviço atualizado." : "Serviço cadastrado.", "success");
        await loadCatalog();
    } catch (error) {
        if (session === current) {
            showMessage(serviceStatus, errorMessage(error, "Não foi possível salvar o serviço."));
        }
    } finally {
        catalogSaving = false;
        serviceSave.disabled = false;
        serviceClear.disabled = false;
    }
});

async function toggleService(item, button) {
    if (catalogSaving) return;
    const current = session;
    catalogSaving = true;
    button.disabled = true;
    serviceSave.disabled = true;
    try {
        const { name, description, durationMinutes, priceInCents, displayOrder } = item;
        await saveCatalogItem(item.id, { name, description, durationMinutes, priceInCents, displayOrder, isActive: !item.isActive });
        if (session !== current) return;
        if (editingId === item.id) get("service-active").checked = !item.isActive;
        await loadCatalog();
        if (session === current) showMessage(serviceStatus, item.isActive ? "Serviço desativado." : "Serviço ativado.", "success");
    } catch (error) {
        if (session === current) showMessage(catalogStatus, errorMessage(error, "Não foi possível alterar o serviço."));
    } finally {
        catalogSaving = false;
        button.disabled = false;
        serviceSave.disabled = false;
    }
}

void restoreSession();
