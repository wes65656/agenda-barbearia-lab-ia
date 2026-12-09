import { resetAgenda, startAgenda } from "./staff-agenda.js";
import { loadCatalog, resetCatalog } from "./staff-catalog.js";
import { initializeStaffSession } from "./staff-session.js";

initializeStaffSession(({ isBarber, isShopAdmin }) => {
    resetAgenda(isBarber);
    resetCatalog(isShopAdmin);

    if (isBarber) startAgenda();
    if (isShopAdmin) void loadCatalog();
});
