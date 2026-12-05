"""
Siembra evaluaciones SINTÉTICAS en la API y toma capturas de escritorio (1440 px) y móvil (390 px) de cada
página de Accesibilidad.Web con Edge headless (CDP).

    python herramientas/capturas_ui.py <url_web> <url_api> <puerto_cdp> <carpeta_salida>
    p. ej.: python herramientas/capturas_ui.py http://localhost:5080 http://localhost:5099 9333 docs/capturas

Use una API con una base de datos vacía (las capturas muestran todas las evaluaciones que existan).
"""
import json
import os
import sys
import time
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.stdout.reconfigure(encoding="utf-8")

from cdp_edge import Navegador  # noqa: E402

WEB, API, CDP, SALIDA = sys.argv[1], sys.argv[2].rstrip("/"), sys.argv[3], sys.argv[4]


def api(metodo, ruta, cuerpo=None):
    req = urllib.request.Request(API + ruta, method=metodo,
                                 data=None if cuerpo is None else json.dumps(cuerpo).encode(),
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req) as r:
            return json.loads(r.read() or b"null")
    except urllib.error.HTTPError as e:
        return json.loads(e.read() or b"null")


def crear(sistema, nivel, perfiles, evaluador, funciones, idiomas):
    ev = api("POST", "/evaluaciones", {"sistema": sistema, "nivelObjetivo": nivel, "perfilesEvaluados": perfiles,
                                       "evaluador": evaluador, "urlAmbiente": "https://sintetico.invalid",
                                       "documentoOrigen": "SRS sintético.pdf"})
    for fid, nombre in funciones:
        api("POST", f"/evaluaciones/{ev['id']}/funciones", {"id": fid, "nombre": nombre, "descripcion": "Dato sintético."})
    api("PUT", f"/evaluaciones/{ev['id']}/idiomas", {"idiomas": idiomas})
    return ev["id"]


def responder(id_eval, valor_de):
    pend = api("GET", f"/evaluaciones/{id_eval}/pendientes")["pendientes"]
    lote = []
    for p in pend:
        v = valor_de(p)
        if v:
            lote.append({"funcionId": p["funcionId"], "criterioId": p["criterioId"], "valor": v,
                         "observacion": "Observación sintética." if v == "NoCumple" else None})
    if lote:
        api("PUT", f"/evaluaciones/{id_eval}/respuestas", {"respuestas": lote})


# ---------- Datos sintéticos ----------
es_en = [{"codigo": "es", "requerido": True, "implementado": True}, {"codigo": "en", "requerido": True, "implementado": False}]

e1 = crear("Portal de trámites (sintético)", "A", ["Visual"], "Evaluador sintético 1",
           [("F-01", "Iniciar sesión")], es_en)
responder(e1, lambda p: "NoCumple" if p["criterioId"] == "2.1.1" else "Cumple")

e2 = crear("Campus virtual (sintético)", "AA", ["Visual", "Cognitiva"], "Evaluador sintético 2",
           [("F-01", "Iniciar sesión"), ("F-02", "Consultar notas"), ("F-03", "Enviar tarea")],
           [{"codigo": "es", "requerido": True, "implementado": True}])
responder(e2, lambda p: "NoCumple" if (p["funcionId"], p["criterioId"]) in {("F-02", "1.4.3"), ("F-03", "3.3.2")}
          else "NoAplica" if p["criterioId"].startswith("1.2") else "Cumple")

e3 = crear("Biblioteca digital (sintético)", "AAA", ["Fisica", "AuditivaHabla"], "Evaluador sintético 3",
           [("F-01", "Buscar libro"), ("F-02", "Reservar ejemplar")], es_en)
responder(e3, lambda p: "Cumple" if p["funcionId"] == "F-01" else None)  # F-02 queda pendiente

e4 = crear("Mesa de ayuda (sintético)", "A", ["Cognitiva"], "", [("F-01", "Registrar incidencia")], es_en)
responder(e4, lambda p: "NoAplica")

# ---------- Capturas ----------
PAGINAS = [
    ("01-evaluaciones", "/evaluaciones", "Mis evaluaciones", None),
    ("02-crear-evaluacion", "/evaluaciones/nueva", "Crear evaluación", "document.querySelectorAll('#nivel option').length > 1"),
    ("03-resumen", f"/evaluaciones/{e2}", "Datos de la evaluación", None),
    ("04-funciones", f"/evaluaciones/{e2}/funciones", "Agregar función manual", None),
    ("05-idiomas", f"/evaluaciones/{e1}/idiomas", "Editar lista", None),
    ("06-matriz", f"/evaluaciones/{e3}/respuestas", "Matriz de respuestas", "document.querySelectorAll('fieldset.segmentado').length > 0"),
    ("07-resultados", f"/evaluaciones/{e2}/resultados", "Resultados por perfil", None),
    ("08-resultados-faltan-respuestas", f"/evaluaciones/{e3}/resultados", "Faltan respuestas", None),
    ("09-reporte", f"/evaluaciones/{e1}/reporte", "Pendientes abiertos del modelo", None),
    ("10-catalogo", "/catalogo", "Catálogo de criterios", "document.querySelector('caption') !== null"),
    ("11-metricas", "/metricas", "Métricas", "document.querySelectorAll('article').length >= 4"),
    ("12-configuracion", "/configuracion", "Configuración", "document.querySelector('main').innerText.includes('Conectada')"),
]

b = Navegador(WEB, CDP)
for carpeta, ancho, alto, movil in (("escritorio", 1440, 900, False), ("movil", 390, 844, True)):
    os.makedirs(os.path.join(SALIDA, carpeta), exist_ok=True)
    b.dispositivo(ancho, alto, movil=movil, escala=1)
    for nombre, ruta, texto, extra in PAGINAS:
        b.ir(ruta, texto)
        if extra:
            b.esperar(extra, f"{nombre}: contenido")
        time.sleep(0.4)
        # La matriz tiene scroll propio (70vh): se captura a la altura de la ventana.
        b.captura(os.path.join(SALIDA, carpeta, nombre + ".jpg"), pagina_completa="matriz" not in nombre)
        print("captura", carpeta, nombre)

    # Diálogo de confirmación abierto.
    b.ir(f"/evaluaciones/{e2}/funciones", "Agregar función manual")
    b.clic_texto("button", "Descartar", prefijo=True)
    b.esperar("document.querySelector('dialog[open]') !== null", "diálogo")
    b.captura(os.path.join(SALIDA, carpeta, "13-dialogo-descartar.jpg"), pagina_completa=False)
    b.tecla("Escape", 27)
    print("captura", carpeta, "13-dialogo-descartar")

# Modo claro (escritorio).
b.dispositivo(1440, 900)
b.js("interfazAcc.establecerTema('light')")
for nombre, ruta, texto in (("14-claro-evaluaciones", "/evaluaciones", "Mis evaluaciones"),
                            ("15-claro-resultados", f"/evaluaciones/{e2}/resultados", "Resultados por perfil"),
                            ("16-claro-matriz", f"/evaluaciones/{e3}/respuestas", "Matriz de respuestas")):
    b.ir(ruta, texto)
    time.sleep(0.5)
    b.captura(os.path.join(SALIDA, "escritorio", nombre + ".jpg"), pagina_completa="matriz" not in nombre)
    print("captura escritorio", nombre)

# Barra lateral colapsada (escritorio, tema oscuro).
b.js("interfazAcc.establecerTema('dark')")
b.ir("/evaluaciones", "Mis evaluaciones")
b.clic(".boton-colapsar")
time.sleep(0.4)
b.captura(os.path.join(SALIDA, "escritorio", "17-barra-colapsada.jpg"), pagina_completa=False)
b.clic(".boton-colapsar")
print("captura escritorio 17-barra-colapsada")
print("LISTO")
