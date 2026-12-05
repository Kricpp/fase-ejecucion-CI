"""
Recorrido de la vía automática del paso 2 por la interfaz real (Edge headless + CDP), SIN llamar a un LLM real:
la API debe apuntar al simulador local (herramientas/simulador_groq.py).

    python -I herramientas/simulador_groq.py 5199
    dotnet <bin>/Accesibilidad.Api.dll --urls http://localhost:5099 --ExtractorLlm:ProveedorNombre=Groq \
        --ExtractorLlm:UrlBase=http://127.0.0.1:5199/ --GROQ_API_KEY=clave-sintetica-local
    (Web en 5080 con --ApiBaseUrl http://localhost:5099; Edge con --remote-debugging-port=9333)
    python herramientas/recorrido_extraccion_ui.py http://localhost:5080 http://localhost:5099 http://127.0.0.1:5199 9333 [carpeta_capturas]
"""
import json
import os
import sys
import time
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.stdout.reconfigure(encoding="utf-8")

from cdp_edge import Navegador  # noqa: E402

WEB, API, SIM, CDP = sys.argv[1], sys.argv[2].rstrip("/"), sys.argv[3].rstrip("/"), sys.argv[4]
CAPTURAS = sys.argv[5] if len(sys.argv) > 5 else None
FIXTURES = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "tests", "fixtures"))


def post(url, datos):
    req = urllib.request.Request(url, method="POST", data=json.dumps(datos).encode(), headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read() or b"null")


def comprobar(cond, msg):
    print(("OK   " if cond else "FALLO") + " " + msg)
    if not cond:
        raise SystemExit(1)


def captura(b, nombre, ancho, alto, movil=False):
    if not CAPTURAS:
        return
    carpeta = os.path.join(CAPTURAS, "movil" if movil else "escritorio")
    os.makedirs(carpeta, exist_ok=True)
    b.dispositivo(ancho, alto, movil=movil)
    time.sleep(0.6)
    b.js("document.querySelector('#t-agregar').scrollIntoView()")
    time.sleep(0.3)
    b.captura(os.path.join(carpeta, nombre + ".jpg"), pagina_completa=False)
    b.dispositivo(1440, 900)
    time.sleep(0.4)


post(SIM + "/control/normal", {})
ev = post(API + "/evaluaciones", {"sistema": "Biblioteca Sintética (sintético)", "nivelObjetivo": "Medio", "perfilesEvaluados": ["Visual"]})
id_eval = ev["id"]

b = Navegador(WEB, CDP)
b.dispositivo(1440, 900)
b.ir(f"/evaluaciones/{id_eval}/funciones", "Agregar funciones")

# Modo extraer (por defecto): subir el manual sintético .docx.
comprobar(b.js("document.querySelector('#modo-extraer').checked"), "el modo automático está seleccionado por defecto")
comprobar(b.js("document.querySelector('#archivo-srs').offsetParent !== null"), "el selector de archivo aparece en el modo «Cargar SRS o manual y extraer con IA»")
comprobar(b.js("document.querySelector('label[for=archivo-srs]') !== null"), "el selector de archivo tiene etiqueta visible")
b.subir_archivo("#archivo-srs", os.path.join(FIXTURES, "manual_sintetico.docx"))
b.esperar("document.querySelector('main').innerText.includes('Propuesta extraída de')", "propuesta del extractor", limite=60)
t = b.texto()
comprobar(b.js("document.querySelectorAll('.tabla-propuesta tbody tr').length") == 3, "3 funciones propuestas en la tabla")
cab = b.js("[...document.querySelectorAll('.tabla-propuesta thead th')].map(t => t.innerText.trim().toUpperCase())")
comprobar(cab == ["ID", "FUNCIÓN", "DESCRIPCIÓN", "ESTADO", "ORIGEN", "ACCIONES"], f"columnas de la vista previa: {cab}")
comprobar("Lector registrado" not in b.texto() and not b.js("/\\bactor\\b/i.test(document.querySelector('main').innerText)"),
          "el actor que devuelve el simulador no aparece en la pantalla")
comprobar("Extraído de documento" in t and "Respuesta del simulador local" in t, "fuente «Extraído de documento» y notas del LLM visibles")
comprobar(b.js("[...document.querySelectorAll('.chip-idioma')].map(c => c.innerText.trim()).join('|')") == "Español|Inglés",
          "idiomas propuestos como chips con nombre completo: Español, Inglés")
comprobar("El documento no indica el formato de exportación." in t, "notas del LLM como lista (una por línea)")
comprobar(not b.js("document.querySelector('main').innerText.includes('Reglas de negocio detectadas')"),
          "sin reglas de negocio: el prompt actual no las pide")
sim = json.loads(urllib.request.urlopen(SIM).read())
modelo = json.loads(urllib.request.urlopen(API + "/api/diagnostico/extractor-llm").read())["modelo"]  # API en Development
comprobar(sim[-1]["auth"].startswith("Bearer ") and sim[-1]["modelo"] == modelo,
          "la API llamó al proveedor con Bearer y el modelo configurado")
captura(b, "18-extraccion-propuesta", 1440, 900)
captura(b, "14-extraccion-propuesta", 390, 844, movil=True)

# Confirmar, editar y descartar antes de importar.
def boton_fila(fila, texto):
    b.js(f"[...document.querySelectorAll('.tabla-propuesta tbody tr')[{fila}].querySelectorAll('button')]"
         f".find(x => x.innerText.trim().startsWith({json.dumps(texto)}) || x.getAttribute('aria-label') === {json.dumps(texto)}).click()")
    time.sleep(0.35)
boton_fila(0, "Confirmar")
boton_fila(1, "Editar F02")
b.escribir("#px-nom-1", "Buscar libro por autor")
boton_fila(1, "Listo")
boton_fila(1, "Confirmar")
boton_fila(2, "Descartar")
comprobar("apagada" in b.js("document.querySelectorAll('.tabla-propuesta tbody tr')[2].className"), "la fila descartada queda atenuada")
comprobar("3 funciones · 1 descartadas" in b.texto("[data-contador-propuesta]"), "el contador refleja la descartada")
comprobar(b.js("document.querySelector('main').innerText.includes('Agregada')") is False and
          b.js("document.querySelectorAll('tbody tr').length") >= 1, "nada se importó todavía")
antes = json.loads(urllib.request.urlopen(f"{API}/evaluaciones/{id_eval}").read())
comprobar(len(antes["funciones"]) == 0, "/extraer no creó funciones en la API")

b.clic_texto("button", "Confirmar e importar")
b.esperar("document.querySelector('dialog[open]') !== null", "diálogo de confirmación")
comprobar(b.js("document.querySelector('dialog[open]').contains(document.activeElement)") is True, "el foco entra en el diálogo")
b.clic_texto("dialog[open] button", "Confirmar e importar")
b.esperar("document.querySelector('main').innerText.includes('Se importaron 3 funciones y 2 idiomas')", "importación", limite=30)
despues = json.loads(urllib.request.urlopen(f"{API}/evaluaciones/{id_eval}").read())
estados = {f["nombre"]: f["estado"] for f in despues["funciones"]}
comprobar(estados == {"Iniciar sesión": "Confirmada", "Buscar libro por autor": "Confirmada", "Reservar ejemplar": "Descartada"},
          f"/importar creó las funciones con el estado de su casilla: {estados}")
comprobar(not any("Actor" in (f["descripcion"] or "") for f in despues["funciones"]), "no se guarda el actor en la descripción")
comprobar(sorted(i["codigo"] for i in despues["idiomas"]) == ["en", "es"], "idiomas requeridos registrados")

# Fallo del proveedor (429 tras reintento → 503): ProblemDetails visible y el archivo se conserva.
post(SIM + "/control/fallar", {})
b.subir_archivo("#archivo-srs", os.path.join(FIXTURES, "srs_sintetico.pdf"))
b.esperar("document.querySelector('main .panel-peligro') !== null", "ProblemDetails del extractor", limite=60)
err = b.texto("main .panel-peligro")
comprobar("503" in err and "no está disponible" in err, f"503 legible: {' '.join(err.split())[:110]}")
captura(b, "19-extraccion-error", 1440, 900)
b.clic("#modo-manual")
comprobar(b.js("document.querySelector('#f-id').offsetParent !== null"), "se puede cambiar al modo manual")
b.clic("#modo-extraer")
comprobar("srs_sintetico.pdf" in b.texto(), "al volver, el archivo cargado sigue disponible")
post(SIM + "/control/normal", {})
b.clic_texto("button", "Volver a extraer")
b.esperar("document.querySelector('main').innerText.includes('Propuesta extraída de «srs_sintetico.pdf»')", "reintento con el mismo archivo", limite=60)
comprobar(True, "«Volver a extraer» reutiliza el archivo conservado")

# Archivo no admitido: validación junto al campo.
tmp = os.path.join(os.environ.get("TEMP", "."), "requisitos_sinteticos.txt")
with open(tmp, "w", encoding="utf-8") as f:
    f.write("texto sintético")
b.subir_archivo("#archivo-srs", tmp)
b.esperar("document.querySelector('#err-archivo-local') !== null", "error junto al campo")
comprobar("no es .docx ni .pdf" in b.texto("#err-archivo-local"), "un .txt se rechaza junto al campo")
os.remove(tmp)

print("\nRECORRIDO DE EXTRACCIÓN COMPLETO. Evaluación sintética:", id_eval)
