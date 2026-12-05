"""
Control mínimo de Edge/Chrome en modo headless por el protocolo DevTools (CDP), usado por
recorrido_ui.py y capturas_ui.py. Requiere el paquete websocket-client.

Inicie el navegador antes, con un perfil temporal:
    msedge.exe --headless=new --remote-debugging-port=9333 --user-data-dir=%TEMP%\\edge-cdp about:blank
"""
import base64
import json
import time
import urllib.request

import websocket


class Navegador:
    def __init__(self, web, puerto_cdp):
        self.web = web.rstrip("/")
        objetivos = json.load(urllib.request.urlopen(f"http://127.0.0.1:{puerto_cdp}/json"))
        # Edge abre páginas internas de extensiones (chrome-extension://…) que pueden cerrarse solas: se ignoran.
        pagina = next(t for t in objetivos
                      if t["type"] == "page" and not t.get("url", "").startswith(("chrome-extension://", "edge://")))
        self.ws = websocket.create_connection(pagina["webSocketDebuggerUrl"], timeout=60)
        self.n = 0
        self.enviar("Page.enable")
        self.enviar("Runtime.enable")

    # ---- Protocolo ----
    def enviar(self, metodo, parametros=None):
        self.n += 1
        self.ws.send(json.dumps({"id": self.n, "method": metodo, "params": parametros or {}}))
        while True:
            m = json.loads(self.ws.recv())
            if m.get("id") == self.n:
                if "error" in m:
                    raise RuntimeError(m["error"])
                return m.get("result", {})

    def js(self, codigo):
        r = self.enviar("Runtime.evaluate", {"expression": codigo, "returnByValue": True, "awaitPromise": True})
        if "exceptionDetails" in r:
            raise RuntimeError(r["exceptionDetails"])
        return r["result"].get("value")

    # ---- Espera y navegación ----
    def esperar(self, condicion, descripcion, limite=20):
        fin = time.time() + limite
        while time.time() < fin:
            try:
                if self.js(condicion):
                    return
            except RuntimeError:
                pass
            time.sleep(0.25)
        raise AssertionError(f"Tiempo agotado esperando: {descripcion}\n--- texto ---\n{self.texto()[:3000]}")

    def ir(self, ruta, esperar_texto):
        self.enviar("Page.navigate", {"url": self.web + ruta})
        self.esperar(f"document.querySelector('main') && document.querySelector('main').innerText.includes({json.dumps(esperar_texto)})",
                     f"{ruta} contiene '{esperar_texto}'")
        time.sleep(0.3)

    def texto(self, selector="main"):
        return self.js(f"(document.querySelector({json.dumps(selector)}) || document.body).innerText") or ""

    # ---- Interacción ----
    def escribir(self, selector, valor, evento="change"):
        self.js(f"""(() => {{ const e = document.querySelector({json.dumps(selector)});
            e.value = {json.dumps(valor)}; e.dispatchEvent(new Event('{evento}', {{bubbles: true}})); }})()""")
        time.sleep(0.25)

    def clic(self, selector):
        self.js(f"document.querySelector({json.dumps(selector)}).click()")
        time.sleep(0.35)

    def clic_texto(self, etiqueta, texto, prefijo=False):
        cond = "x.innerText.trim().startsWith(t)" if prefijo else "x.innerText.trim() === t"
        ok = self.js(f"""(() => {{ const t = {json.dumps(texto)}; const b = [...document.querySelectorAll({json.dumps(etiqueta)})]
            .find(x => {cond}); if (!b) return false; b.click(); return true; }})()""")
        if not ok:
            raise AssertionError(f"No se encontró {etiqueta} '{texto}'")
        time.sleep(0.35)

    def tecla(self, tecla, codigo):
        """Pulsa una tecla real (keyDown + keyUp), p. ej. ('Escape', 27) o ('ArrowRight', 39)."""
        for tipo in ("rawKeyDown", "keyUp"):
            self.enviar("Input.dispatchKeyEvent", {"type": tipo, "key": tecla, "code": tecla,
                                                   "windowsVirtualKeyCode": codigo, "nativeVirtualKeyCode": codigo})
        time.sleep(0.35)

    def subir_archivo(self, selector, ruta_archivo):
        """Adjunta un archivo local a un <input type=file> (dispara el evento change, como InputFile espera)."""
        raiz = self.enviar("DOM.getDocument", {"depth": 0})["root"]["nodeId"]
        nodo = self.enviar("DOM.querySelector", {"nodeId": raiz, "selector": selector})["nodeId"]
        self.enviar("DOM.setFileInputFiles", {"nodeId": nodo, "files": [ruta_archivo]})
        time.sleep(0.5)

    # ---- Capturas ----
    def dispositivo(self, ancho, alto, movil=False, escala=1):
        self.enviar("Emulation.setDeviceMetricsOverride",
                    {"width": ancho, "height": alto, "deviceScaleFactor": escala, "mobile": movil})

    def captura(self, ruta_archivo, pagina_completa=True, calidad=82):
        parametros = {"format": "jpeg", "quality": calidad}
        if pagina_completa:
            m = self.enviar("Page.getLayoutMetrics")
            tam = m.get("cssContentSize") or m["contentSize"]
            vista = m.get("cssLayoutViewport") or m["layoutViewport"]
            alto = min(int(tam["height"]), 6000)
            parametros.update({"captureBeyondViewport": True,
                               "clip": {"x": 0, "y": 0, "width": vista["clientWidth"], "height": alto, "scale": 1}})
        datos = self.enviar("Page.captureScreenshot", parametros)["data"]
        with open(ruta_archivo, "wb") as f:
            f.write(base64.b64decode(datos))
