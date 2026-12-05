// Utilidades de interfaz para Accesibilidad.Web (tema, preferencias y diálogo modal nativo).
// Todo acceso a localStorage va en try/catch: puede no estar disponible (modo privado, bloqueo de sitio).
window.interfazAcc = {
    temaActual() {
        return document.documentElement.getAttribute("data-theme") === "light" ? "light" : "dark";
    },
    establecerTema(tema) {
        const t = tema === "light" ? "light" : "dark";
        document.documentElement.setAttribute("data-theme", t);
        try { localStorage.setItem("acc-tema", t); } catch (e) { /* sin persistencia */ }
        return t;
    },
    leer(clave) {
        try { return localStorage.getItem(clave); } catch (e) { return null; }
    },
    guardar(clave, valor) {
        try { localStorage.setItem(clave, valor); } catch (e) { /* sin persistencia */ }
    },
    // <dialog> nativo: showModal() aísla el fondo, atrapa el foco, cierra con Esc y devuelve el foco al cerrar.
    abrirDialogo(dialogo, referencia) {
        if (!dialogo || dialogo.open) return;
        dialogo.returnValue = "";
        dialogo.addEventListener("close", () => {
            referencia.invokeMethodAsync("AlCerrarDialogo", dialogo.returnValue || "cancelar");
        }, { once: true });
        dialogo.showModal();
    },
    // Modal "Antes de comenzar": Tab y Shift+Tab giran entre los controles del diálogo y no salen a la barra del
    // navegador (showModal ya deja el fondo inerte). Se registra una sola vez por diálogo.
    atraparTab(dialogo) {
        if (!dialogo || dialogo.dataset.atrapaTab) return;
        dialogo.dataset.atrapaTab = "1";
        dialogo.addEventListener("keydown", (e) => {
            if (e.key !== "Tab") return;
            const focoables = [...dialogo.querySelectorAll(
                'button, [href], input, select, textarea, summary, [tabindex]:not([tabindex="-1"])')]
                .filter((x) => !x.disabled && x.getClientRects().length > 0);
            if (focoables.length === 0) return;
            const primero = focoables[0], ultimo = focoables[focoables.length - 1];
            const dentro = dialogo.contains(document.activeElement);
            if (e.shiftKey && (document.activeElement === primero || !dentro)) { e.preventDefault(); ultimo.focus(); }
            else if (!e.shiftKey && (document.activeElement === ultimo || !dentro)) { e.preventDefault(); primero.focus(); }
        });
    },
    cerrarDialogo(dialogo, valor) {
        if (dialogo && dialogo.open) dialogo.close(valor);
    },
};
