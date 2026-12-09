import { makeElement } from "./api.js";

export const get = id => document.getElementById(id);

export function actionButton(label, onClick) {
    const button = makeElement("button", label, "button button-outline");
    button.type = "button";
    button.addEventListener("click", onClick);
    return button;
}

export function errorMessage(error, fallback) {
    if (error.status === 401) return "Sua sessão terminou. Entre novamente.";
    if (error.status === 403) return "Seu perfil não tem permissão para essa operação.";
    return error.details?.[0] ?? error.message ?? fallback;
}
