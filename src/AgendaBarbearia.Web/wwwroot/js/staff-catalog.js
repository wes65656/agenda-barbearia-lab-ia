import { formatMoney, makeElement, request, showMessage } from "./api.js";
import { getCurrentSession } from "./staff-session.js";
import { actionButton, errorMessage, get } from "./staff-ui.js";

const catalogPanel = get("catalog-panel");
const catalogList = get("staff-catalog-items");
const catalogStatus = get("catalog-status");
const serviceForm = get("service-form");
const serviceStatus = get("service-status");
const serviceSave = get("service-save");
const serviceClear = get("service-clear");

let catalogRequest = 0;
let editingId = null;
let catalogSaving = false;

export function resetCatalog(visible) {
    catalogPanel.hidden = !visible;
    catalogList.replaceChildren();
    catalogRequest++;
    resetServiceForm();
    showMessage(catalogStatus, "");
    showMessage(serviceStatus, "");
}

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

export async function loadCatalog() {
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
    const current = getCurrentSession();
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
        if (getCurrentSession() !== current) return;
        resetServiceForm();
        showMessage(serviceStatus, id ? "Serviço atualizado." : "Serviço cadastrado.", "success");
        await loadCatalog();
    } catch (error) {
        if (getCurrentSession() === current) {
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
    const current = getCurrentSession();
    catalogSaving = true;
    button.disabled = true;
    serviceSave.disabled = true;
    try {
        const { name, description, durationMinutes, priceInCents, displayOrder } = item;
        await saveCatalogItem(item.id, { name, description, durationMinutes, priceInCents, displayOrder, isActive: !item.isActive });
        if (getCurrentSession() !== current) return;
        if (editingId === item.id) get("service-active").checked = !item.isActive;
        await loadCatalog();
        if (getCurrentSession() === current) showMessage(serviceStatus, item.isActive ? "Serviço desativado." : "Serviço ativado.", "success");
    } catch (error) {
        if (getCurrentSession() === current) showMessage(catalogStatus, errorMessage(error, "Não foi possível alterar o serviço."));
    } finally {
        catalogSaving = false;
        button.disabled = false;
        serviceSave.disabled = false;
    }
}
