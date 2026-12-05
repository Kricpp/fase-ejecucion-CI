"""
Recorrido automático de los criterios de aceptación de Accesibilidad.Web, a través de la interfaz real
(Edge o Chrome headless controlado por el protocolo DevTools). Crea datos SINTÉTICOS en la API.

Requisitos: API y Web en ejecución; Python con websocket-client; navegador headless con puerto de depuración:

    "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe" --headless=new --remote-debugging-port=9333 ^
        --user-data-dir=%TEMP%\\edge-recorrido about:blank
    python herramientas/recorrido_ui.py http://localhost:5080 9333

Imprime OK/FALLO por criterio y termina con código 1 ante el primer fallo. Incluye comprobaciones de
accesibilidad de la interfaz: aria-current, foco en el diálogo, Esc, radios con flechas, tema y barra.
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.stdout.reconfigure(encoding="utf-8")

from cdp_edge import Navegador  # noqa: E402


def comprobar(cond, msg):
    print(("OK   " if cond else "FALLO") + " " + msg)
    if not cond:
        raise SystemExit(1)


b = Navegador(sys.argv[1], sys.argv[2])
b.dispositivo(1440, 900)

# a) Crear evaluación.
b.ir("/evaluaciones/nueva", "Crear evaluación")
b.esperar("document.querySelectorAll('#nivel option').length > 1", "opciones del selector de objetivo")
b.escribir("#sistema", "Sistema sintético de prueba")
b.escribir("#nivel", "Medio")  # Medio evalúa A
b.clic("#perfil-Visual")
b.clic("button[type=submit]")
b.esperar("location.pathname.endsWith('/funciones')", "navegación a Funciones tras crear")
id_eval = b.js("location.pathname.split('/')[2]")
b.esperar("document.querySelector('nav.migas') !== null", "breadcrumb")
migas = " ".join(b.texto("nav.migas").split())
comprobar(migas == "Evaluaciones › Sistema sintético de prueba › Funciones" or
          ("Evaluaciones" in migas and "Sistema sintético de prueba" in migas and "Funciones" in migas),
          f"breadcrumb: {migas}")
comprobar("Nivel A" in b.texto() and id_eval in b.texto(), "encabezado con nivel objetivo e id")
comprobar(b.js("document.querySelector('a.nav-item[aria-current=page]').innerText.trim()") == "Evaluaciones",
          "aria-current=page en «Evaluaciones» de la barra lateral")
comprobar(b.js("document.querySelector('.paso[aria-current=step]').innerText").startswith("1") or
          "Funciones" in b.js("document.querySelector('.paso[aria-current=step]').innerText"),
          "aria-current=step en el paso Funciones")

# c) Agregar F-01 (el modo por defecto es el automático: se cambia al manual).
comprobar(b.js("document.querySelector('#modo-extraer').checked"), "modo automático seleccionado por defecto")
b.clic("#modo-manual")
b.escribir("#f-id", "F-01")
b.escribir("#f-nombre", "Función sintética F-01")
b.clic("button[type=submit]")
b.esperar("document.querySelector('main').innerText.includes('Función F-01 agregada')", "F-01 agregada")
comprobar("Agregada" in b.texto("tbody") and "Origen" not in b.texto("table"), "F-01 con estado Agregada y sin columna Origen")
comprobar(b.js("document.querySelector('[data-continuar-matriz]').disabled") is True, "«Ir a la matriz» deshabilitado sin confirmadas")
# Solo las confirmadas entran en la matriz: se confirma F-01.
b.clic_texto("tbody button", "Confirmar", prefijo=True)
b.clic_texto("dialog[open] button", "Confirmar función")
b.esperar("document.querySelector('main').innerText.includes('Función F-01 confirmada')", "F-01 confirmada")
comprobar(b.js("document.querySelector('[data-continuar-matriz]').disabled") is False, "«Ir a la matriz» habilitado con una confirmada")

# f) Resultados antes de responder: panel «Faltan respuestas», no error.
b.ir(f"/evaluaciones/{id_eval}/resultados", "Resultados")
b.esperar("document.querySelector('main').innerText.includes('Faltan respuestas')", "panel de pendientes")
t = b.texto()
comprobar("Pares pendientes (24)" in t and b.js("document.querySelector('.panel-peligro')") is None
          and "Ir a la matriz" in t, "422 mostrado como «Faltan respuestas» con 24 pendientes y botón a la matriz")

# d) Idiomas.
b.ir(f"/evaluaciones/{id_eval}/idiomas", "Editar lista")
b.clic_texto("button", "Agregar idioma")
b.clic_texto("button", "Agregar idioma")
b.escribir("#cod-0", "es")
b.escribir("#cod-1", "en")
b.clic("#imp-0")
b.clic_texto("button", "Guardar idiomas")
b.esperar("document.querySelector('[role=status]') && document.querySelector('main').innerText.includes('Idiomas guardados')", "idiomas guardados")
t = b.texto()
comprobar("No implementado" in t and "Implementado" in t, "idiomas con estado implementado / no implementado")

# e) Matriz.
b.ir(f"/evaluaciones/{id_eval}/respuestas", "Matriz de respuestas")
b.esperar("document.querySelectorAll('fieldset.segmentado').length === 24", "24 filas de F-01")
time.sleep(0.8)  # el modal "Antes de comenzar" se abre tras el primer render y deja el fondo inerte
if b.js("!!document.querySelector('dialog.dialogo-antes[open]')"):
    b.clic_texto("dialog[open] button", "Aceptar")
pend = b.js("[...document.querySelectorAll('.estadistica')].find(e => e.innerText.includes('Pares pendientes')).querySelector('.valor').innerText")
comprobar(pend == "24", "tarjeta de resumen: 24 pares pendientes")
# Teclado: flecha derecha dentro del grupo de radios cambia la selección.
b.js("document.querySelector('#r-F-01-1_1_1-Cumple').focus()")
b.tecla("ArrowRight", 39)
time.sleep(0.4)
comprobar(b.js("document.querySelector('#r-F-01-1_1_1-NoCumple').checked") is True, "radios operables con flechas del teclado")
comprobar("Cambios sin guardar: 1" in b.texto(), "indicador «Cambios sin guardar»")
b.clic("#r-F-01-1_1_1-Cumple")
b.clic_texto("button", "Cumple")
b.clic("#r-F-01-2_1_1-NoCumple")
b.escribir("#o-F-01-2_1_1", "Observación sintética: no se puede usar solo con teclado.")
b.clic_texto("button", "Guardar")
b.esperar("document.querySelector('main').innerText.includes('Registradas')", "resultado del guardado")
vivo = b.js("[...document.querySelectorAll('[aria-live=polite]')].map(e => e.innerText).join(' ')")
comprobar("Registradas: 24" in vivo and "Actualizadas: 0" in vivo, "aviso en región aria-live: 24 registradas, 0 actualizadas")

# f) Resultados: x21 = 0, Básico, X22 = 0,5, índice 25 %.
b.ir(f"/evaluaciones/{id_eval}/resultados", "Perfil Visual")
valores = tuple(b.js(f"document.querySelector('[data-prueba={k}]').innerText.trim()") for k in ("x21-perfil", "rango", "x22", "indice"))
comprobar(valores == ("0", "Básico", "0,5", "25 %"), f"1.ª consulta: x21, rango, X22, índice = {valores}")
chip = b.js("document.querySelector('[data-prueba=rango-chip] .chip').className")
comprobar("chip-peligro" in chip and "Básico" in b.texto("[data-prueba=rango-chip]"), "chip de rango Básico con color de peligro y texto")
t = b.texto()
comprobar("Umbral pendiente de definir" in t and "2.1.1" in t and "Observación sintética" in t, "umbral pendiente e incumplimiento 2.1.1")

# e) Cambiar 2.1.1 a Cumple.
b.ir(f"/evaluaciones/{id_eval}/respuestas", "Matriz de respuestas")
b.esperar("document.querySelectorAll('fieldset.segmentado').length === 24", "filas cargadas")
b.clic("#r-F-01-2_1_1-Cumple")
b.clic_texto("button", "Guardar")
b.esperar("document.querySelector('main').innerText.includes('Actualizadas')", "resultado del guardado")
comprobar("Registradas: 0" in b.texto() and "Actualizadas: 1" in b.texto(), "guardado 0 registradas, 1 actualizada")

b.ir(f"/evaluaciones/{id_eval}/resultados", "Perfil Visual")
valores = tuple(b.js(f"document.querySelector('[data-prueba={k}]').innerText.trim()") for k in ("x21-perfil", "rango", "indice"))
comprobar(valores == ("1", "Medio", "75 %"), f"2.ª consulta: x21, rango, índice = {valores}")
comprobar("Completo" in b.texto(".stepper") and b.texto(".stepper").count("Completo") == 4, "stepper: los 4 pasos completos")

# g) Reporte.
b.ir(f"/evaluaciones/{id_eval}/reporte", "Pendientes abiertos del modelo")
t = b.texto()
comprobar("Funciones evaluadas" in t and "P1" in t and "Descargar CSV" in t, "reporte con contadores y pendientes abiertos")

# Lista de evaluaciones con la tarjeta creada.
b.ir("/evaluaciones", "Mis evaluaciones")
b.esperar("document.querySelector('article.tarjeta-eval') !== null", "tarjetas")
comprobar("Sistema sintético de prueba" in b.texto() and "Evaluación de accesibilidad según WCAG 2.2 e ISO/IEC 25023" in b.texto(),
          "tarjeta de la evaluación en «Mis evaluaciones»")

# Catálogo.
b.ir("/catalogo", "Catálogo de criterios")
b.esperar("document.querySelector('caption') && document.querySelector('caption').innerText.includes('86')", "86 criterios")
b.escribir("#f-nivel", "A")
b.esperar("document.querySelector('caption').innerText.startsWith('31')", "31 de nivel A")
b.escribir("#f-perfil", "Visual")
b.esperar("document.querySelector('caption').innerText.startsWith('24')", "24 A + Visual")
comprobar(True, "catálogo filtra 86 -> 31 (A) -> 24 (A, Visual)")

# Diálogo accesible: foco dentro, Esc cierra y devuelve el foco; luego confirmar el descarte.
b.ir(f"/evaluaciones/{id_eval}/funciones", "Agregar funciones")
b.js("[...document.querySelectorAll('button')].find(x => x.innerText.trim().startsWith('Descartar')).focus()")
b.clic_texto("button", "Descartar", prefijo=True)
b.esperar("document.querySelector('dialog[open]') !== null", "diálogo abierto")
comprobar(b.js("document.querySelector('dialog[open]').contains(document.activeElement)") is True, "el foco entra en el diálogo")
b.tecla("Escape", 27)
comprobar(b.js("document.querySelector('dialog[open]')") is None, "Esc cierra el diálogo")
comprobar(b.js("document.activeElement.innerText.trim().startsWith('Descartar')") is True, "el foco vuelve al botón que abrió el diálogo")
comprobar("Descartada" not in b.texto("tbody"), "cancelar no descarta la función")
b.clic_texto("button", "Descartar", prefijo=True)
b.esperar("document.querySelector('dialog[open]') !== null", "diálogo abierto")
b.clic_texto("dialog[open] button", "Descartar función")
b.esperar("document.querySelector('main').innerText.includes('Función F-01 descartada')", "F-01 descartada")
comprobar("Descartada" in b.texto("tbody"), "F-01 queda Descartada tras confirmar en el diálogo")

# Error junto al campo.
b.clic("#modo-manual")
b.escribir("#f-id", "F 99 inválido")
b.escribir("#f-nombre", "x")
b.clic("button[type=submit]")
b.esperar("document.querySelector('#err-id') !== null", "error junto al campo id")
comprobar(b.js("document.querySelector('#f-id').getAttribute('aria-invalid')") == "true"
          and "obligatorio" in b.texto("#err-id"), f"error del campo id: {b.texto('#err-id').strip()[:90]}")

# Tema y barra lateral.
b.clic_texto("button", "Modo claro")
comprobar(b.js("document.documentElement.getAttribute('data-theme')") == "light"
          and b.js("[...document.querySelectorAll('button[aria-pressed]')][0].getAttribute('aria-pressed')") == "true",
          "«Modo claro» cambia data-theme y aria-pressed")
b.clic_texto("button", "Modo claro")
comprobar(b.js("document.documentElement.getAttribute('data-theme')") == "dark", "vuelve al modo oscuro")
b.clic(".boton-colapsar")
comprobar(b.js("document.querySelector('.app').classList.contains('colapsada')")
          and b.js("document.querySelector('.boton-colapsar').getAttribute('aria-expanded')") == "false",
          "barra lateral colapsable (aria-expanded=false)")
b.clic(".boton-colapsar")

print("\nRECORRIDO COMPLETO. Evaluación sintética:", id_eval)
