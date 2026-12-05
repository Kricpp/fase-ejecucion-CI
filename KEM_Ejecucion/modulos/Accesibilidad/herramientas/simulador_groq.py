"""Simulador LOCAL de chat/completions (compatible con OpenAI/Groq) para probar la Web sin llamar a un LLM real.

    python -I herramientas/simulador_groq.py 5199
    API: --ExtractorLlm:UrlBase=http://127.0.0.1:5199/ --GROQ_API_KEY=clave-sintetica-local
POST /control/fallar hace que responda 429 (Retry-After: 0); POST /control/normal lo restablece. Datos sintéticos."""
import json
import sys
from http.server import BaseHTTPRequestHandler, HTTPServer

MODO = {"fallar": False}
LLAMADAS = []


class Manejador(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def do_POST(self):
        cuerpo = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}")
        LLAMADAS.append({"ruta": self.path, "auth": self.headers.get("Authorization", "")[:12], "modelo": cuerpo.get("model")})
        if self.path == "/control/fallar":
            MODO["fallar"] = True
            return self._json(200, {"ok": True})
        if self.path == "/control/normal":
            MODO["fallar"] = False
            return self._json(200, {"ok": True})
        if MODO["fallar"]:
            self.send_response(429)
            self.send_header("Retry-After", "0")
            self.end_headers()
            return
        contenido = {
            "funciones": [
                {"id": "F01", "nombre": "Iniciar sesión", "descripcion": "Ingreso con usuario y contraseña.", "actor": "Lector registrado"},
                {"id": "F02", "nombre": "Buscar libro", "descripcion": "Búsqueda por título o autor.", "actor": "Lector"},
                {"id": "F03", "nombre": "Reservar ejemplar", "descripcion": "Reserva de un ejemplar disponible.", "actor": "Lector registrado"},
            ],
            "idiomas_requeridos": [{"codigo": "es", "nombre": "Español"}, {"codigo": "en", "nombre": "Inglés"}],
            "notas": ["Respuesta del simulador local (sintética).", "El documento no indica el formato de exportación."],
        }
        self._json(200, {"id": "sim", "choices": [{"index": 0, "message": {"role": "assistant", "content": json.dumps(contenido, ensure_ascii=False)}}]})

    def do_GET(self):
        self._json(200, LLAMADAS)

    def _json(self, codigo, datos):
        b = json.dumps(datos, ensure_ascii=False).encode()
        self.send_response(codigo)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(b)))
        self.end_headers()
        self.wfile.write(b)


HTTPServer(("127.0.0.1", int(sys.argv[1])), Manejador).serve_forever()
