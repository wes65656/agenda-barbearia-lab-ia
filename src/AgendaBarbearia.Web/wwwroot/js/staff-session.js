import { request, showMessage } from "./api.js";
import { errorMessage, get } from "./staff-ui.js";

let session = null;

export function getCurrentSession() {
    return session;
}

export function initializeStaffSession(onSessionChange) {
    const loginPanel = get("login-panel");
    const loginForm = get("staff-login");
    const sessionStatus = get("session-status");
    const dashboard = get("staff-dashboard");
    const logoutButton = get("staff-logout");

    function showSession(current) {
        session = current;
        loginPanel.hidden = Boolean(current);
        dashboard.hidden = !current;
        get("staff-intro").hidden = Boolean(current);
        showMessage(sessionStatus, "");

        const isBarber = Boolean(current?.roles.includes("Barber"));
        const isShopAdmin = Boolean(current?.roles.includes("ShopAdmin"));
        const roles = [];
        if (isBarber) roles.push("Barbeiro");
        if (isShopAdmin) roles.push("Administração do catálogo");
        get("staff-name").textContent = current?.displayName ?? "";
        get("staff-roles").textContent = roles.join(" · ") || "Nenhum perfil de equipe foi atribuído a esta conta.";

        onSessionChange({ isBarber, isShopAdmin });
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

    void restoreSession();
}
