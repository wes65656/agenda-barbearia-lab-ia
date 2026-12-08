const businessZone = "America/Maceio";
const dateParts = new Intl.DateTimeFormat("en", {
    timeZone: businessZone, year: "numeric", month: "2-digit", day: "2-digit"
});
const money = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

const errors = {
    invalid_credentials: "E-mail ou senha inválidos.",
    antiforgery_token_invalid: "Sua sessão mudou. Tente novamente.",
    slot_unavailable: "Esse horário ficou indisponível. Escolha outro.",
    booking_unavailable: "O serviço ou o barbeiro não está disponível para reservas.",
    booking_quota_exceeded: "Esse WhatsApp já tem três reservas ativas.",
    booking_rate_limited: "Muitas tentativas. Aguarde alguns minutos e tente novamente.",
    invalid_date: "Escolha uma data válida."
};

export class ApiError extends Error {
    constructor(status, payload) {
        const details = Object.values(payload?.errors ?? {}).flat().filter(value => typeof value === "string");
        const code = payload?.error;
        const fallback = {
            400: "Confira os dados e tente novamente.",
            401: "Entre com sua conta para continuar.",
            403: "Esta ação não está disponível para sua conta.",
            404: "O item não foi encontrado.",
            409: errors.slot_unavailable,
            429: errors.booking_rate_limited
        };
        super(errors[code] ?? details[0] ?? fallback[status] ?? "Não foi possível concluir agora. Tente novamente.");
        this.status = status;
        this.code = code;
        this.details = details;
    }
}

export async function request(path, { method = "GET", body, signal } = {}) {
    const headers = { Accept: "application/json" };
    if (method !== "GET") {
        const { requestToken } = await request("/api/auth/antiforgery", { signal });
        headers["X-CSRF-TOKEN"] = requestToken;
    }
    if (body !== undefined) {
        headers["Content-Type"] = "application/json";
    }

    let response;
    try {
        response = await fetch(path, {
            method,
            credentials: "same-origin",
            cache: "no-store",
            headers,
            body: body === undefined ? undefined : JSON.stringify(body),
            signal
        });
    } catch (error) {
        if (error.name === "AbortError") throw error;
        throw new Error("Não foi possível conectar. Verifique a conexão e tente novamente.");
    }

    const payload = response.headers.get("Content-Type")?.includes("json") ? await response.json() : null;
    if (!response.ok) throw new ApiError(response.status, payload);
    return payload;
}

export function businessDate(offsetDays = 0) {
    const parts = Object.fromEntries(dateParts.formatToParts(new Date()).map(part => [part.type, part.value]));
    const date = new Date(Date.UTC(Number(parts.year), Number(parts.month) - 1, Number(parts.day) + offsetDays));
    return date.toISOString().slice(0, 10);
}

export function formatMoney(cents) {
    if (cents === null || cents === undefined) return "Sob consulta";
    return cents === 0 ? "Grátis" : money.format(cents / 100);
}

export function showMessage(element, message, kind = "error") {
    element.textContent = message ?? "";
    element.dataset.kind = kind;
    element.hidden = !message;
}

export function makeElement(tag, text, className = "") {
    const element = document.createElement(tag);
    if (text !== null && text !== undefined) element.textContent = text;
    if (className) element.className = className;
    return element;
}
