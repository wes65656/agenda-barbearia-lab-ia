import { businessDate, formatMoney, makeElement, request, showMessage } from "./api.js";

const get = id => document.getElementById(id);
const form = get("booking-form");
const controls = get("booking-controls");
const serviceInput = get("booking-service");
const barberInput = get("booking-barber");
const dateInput = get("booking-date");
const nameInput = get("booking-name");
const phoneInput = get("booking-phone");
const slotList = get("booking-slots");
const submit = get("booking-submit");
const retryCatalog = get("retry-catalog");
const retryAvailability = get("retry-availability");
const availabilityState = get("availability-state");
const confirmation = get("booking-confirmation");
const message = get("booking-message");

let services = [];
let barbers = [];
let chosenSlot = "";
let availabilityRequest;
let sending = false;

function resetDate() {
    dateInput.min = businessDate();
    dateInput.max = businessDate(30);
    dateInput.value = dateInput.min;
}

function dateLabel(date) {
    const [year, month, day] = date.split("-");
    return day + "/" + month + "/" + year;
}

function timeLabel(localDateTime) {
    return localDateTime.slice(11, 16);
}

function updateSummary() {
    const service = services.find(item => item.id === serviceInput.value);
    const barber = barbers.find(item => item.id === barberInput.value);
    get("summary-service").textContent = service ? service.name + " · " + service.durationMinutes + " min" : "A escolher";
    get("summary-barber").textContent = barber?.displayName ?? "A escolher";
    get("summary-slot").textContent = dateInput.value
        ? dateLabel(dateInput.value) + (chosenSlot ? " às " + timeLabel(chosenSlot) : "")
        : "A escolher";
    get("summary-price").textContent = service ? formatMoney(service.priceInCents) : "—";
    submit.disabled = sending || !chosenSlot;
}

function fillOptions(select, placeholder, entries, label) {
    const options = [new Option(placeholder, ""), ...entries.map(item => new Option(label(item), item.id))];
    select.replaceChildren(...options);
}

async function loadCatalog() {
    const status = get("catalog-state");
    retryCatalog.hidden = true;
    controls.disabled = true;
    showMessage(status, "Carregando serviços e barbeiros…", "info");
    try {
        [services, barbers] = await Promise.all([request("/api/catalog/services"), request("/api/catalog/barbers")]);
        fillOptions(serviceInput, "Selecione o serviço", services, item => item.name + " · " + item.durationMinutes + " min");
        fillOptions(barberInput, "Selecione o barbeiro", barbers, item => item.displayName);
        if (!services.length || !barbers.length) {
            showMessage(status, "Ainda não há serviços e barbeiros disponíveis para agendamento.", "info");
            retryCatalog.hidden = false;
            return;
        }

        controls.disabled = false;
        showMessage(status, null);
        updateSummary();
    } catch (error) {
        showMessage(status, error.message);
        retryCatalog.hidden = false;
    }
}

function renderSlots(starts) {
    for (const start of starts) {
        const label = makeElement("label", null, "slot");
        const input = makeElement("input");
        input.type = "radio";
        input.name = "startLocal";
        input.value = start;
        input.addEventListener("change", () => {
            chosenSlot = start;
            showMessage(message, null);
            updateSummary();
        });
        label.append(input, makeElement("span", timeLabel(start)));
        slotList.append(label);
    }
}

async function loadAvailability() {
    availabilityRequest?.abort();
    chosenSlot = "";
    slotList.replaceChildren();
    retryAvailability.hidden = true;
    updateSummary();

    if (!serviceInput.value || !barberInput.value || !dateInput.value || !dateInput.validity.valid) {
        availabilityState.textContent = "Escolha o serviço, o barbeiro e uma data válida para ver os horários.";
        return;
    }

    const current = new AbortController();
    availabilityRequest = current;
    availabilityState.textContent = "Buscando horários…";
    const query = new URLSearchParams({ serviceId: serviceInput.value, barberId: barberInput.value, date: dateInput.value });
    try {
        const { startsLocal } = await request("/api/agenda/availability?" + query, { signal: current.signal });
        if (current.signal.aborted) return;
        availabilityState.textContent = startsLocal.length ? "Selecione um dos horários abaixo." : "Sem horários disponíveis nessa data. Escolha outro dia.";
        renderSlots(startsLocal);
    } catch (error) {
        if (current.signal.aborted) return;
        availabilityState.textContent = error.message;
        retryAvailability.hidden = false;
    }
}

for (const input of [serviceInput, barberInput, dateInput]) {
    input.addEventListener("change", () => {
        showMessage(message, null);
        loadAvailability();
    });
}

retryCatalog.addEventListener("click", loadCatalog);
retryAvailability.addEventListener("click", loadAvailability);

form.addEventListener("submit", async event => {
    event.preventDefault();
    if (sending || !chosenSlot) return;
    const body = {
        serviceId: serviceInput.value,
        barberId: barberInput.value,
        startLocal: chosenSlot,
        customerName: nameInput.value.trim(),
        whatsApp: phoneInput.value.trim()
    };
    if (!body.customerName || !/^[0-9]{10,13}$/.test(body.whatsApp.replace(/[^0-9]/g, ""))) {
        showMessage(message, "Informe seu nome e um WhatsApp com 10 a 13 dígitos.");
        (body.customerName ? phoneInput : nameInput).focus();
        return;
    }

    sending = true;
    controls.disabled = true;
    updateSummary();
    showMessage(message, "Confirmando seu horário…", "info");
    try {
        const booking = await request("/api/agenda/bookings", { method: "POST", body });
        get("confirmation-details").textContent = booking.serviceName + " com " + booking.barberName +
            " em " + dateLabel(booking.startLocal.slice(0, 10)) + ", das " + timeLabel(booking.startLocal) + " às " + timeLabel(booking.endLocal) + ".";
        get("confirmation-reference").textContent = booking.id;
        form.hidden = true;
        confirmation.hidden = false;
        confirmation.focus();
    } catch (error) {
        showMessage(message, error.message);
        if (error.status === 409) await loadAvailability();
    } finally {
        sending = false;
        controls.disabled = false;
        if (form.hidden) {
            nameInput.value = "";
            phoneInput.value = "";
        }
        updateSummary();
    }
});

get("book-again").addEventListener("click", () => {
    form.reset();
    resetDate();
    confirmation.hidden = true;
    form.hidden = false;
    showMessage(message, null);
    loadAvailability();
    serviceInput.focus();
});

resetDate();
loadCatalog();
