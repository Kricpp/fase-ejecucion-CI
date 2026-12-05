# Extracción de funciones desde un SRS o manual (vía automática del paso 2)

`POST /evaluaciones/{id}/funciones/extraer` recibe un **.docx o .pdf (máx. 10 MB)** y devuelve una **propuesta** con
el contrato de `/importar`. **No crea funciones.** El evaluador la revisa, la edita y la envía a
`POST /evaluaciones/{id}/funciones/importar`. El modo manual (JSON o formulario) no cambia.

> Esta vía **no es el pendiente P4**: P4 es el análisis automático de *criterios* con Axe-Core y sigue abierto.

## Componentes

| Archivo | Rol |
|---|---|
| `LectorDocumentoDocx.cs` | Texto de un .docx con DocumentFormat.OpenXml (MIT): párrafos y tablas (celdas separadas por ` \| `). |
| `LectorDocumentoPdf.cs` | Texto de un .pdf con PdfPig (Apache-2.0), por página (`--- Página n ---`). |
| `GroqHttpClient.cs` | Cliente tipado (IHttpClientFactory) a `https://api.groq.com/openai/v1/chat/completions`. |
| `ExtractorFuncionesGroq.cs` | Implementa `IExtractorFuncionesDesdeDocumento`: prompt, reintento único y mapeo al contrato de `/importar`. |
| `ExtractorFuncionesNulo.cs` | Extractor desactivado: el endpoint responde **501**. |

## Esquema que se pide al LLM

El prompt de sistema (`ExtractorFuncionesGroq.PromptSistema`) tiene tres partes: el rol de analista de requisitos
("extrae únicamente lo que el documento describe explícitamente"), el esquema (`EsquemaEsperado`) y siete reglas.
El mensaje de usuario solo lleva el texto del documento. El esquema es:

```json
{
  "funciones": [
    { "id": "F01", "nombre": "Iniciar sesión", "descripcion": "Permite al usuario acceder con su correo y contraseña" }
  ],
  "idiomas_requeridos": [ { "codigo": "es", "nombre": "Español" } ],
  "notas": ["Ambigüedades o información faltante detectada en el documento"]
}
```

Las reglas piden:
- solo funciones que el sistema ofrece al usuario, sin inventarlas ni deducirlas de buenas prácticas, con nombre
  verbo + objeto de 6 palabras como máximo y una frase de descripción;
- unir las duplicadas en una sola entrada;
- ids correlativos (F01, F02, …);
- solo los idiomas que el documento exige o menciona, con el código ISO 639-1 y el nombre completo en español;
- `"idiomas_requeridos": []` y una nota si el documento no menciona idiomas;
- llevar a `notas` lo ambiguo, en vez de descartarlo;
- responder siempre en español.

Cómo lo lee el parser:
- **Idiomas:** acepta objetos `{ "codigo", "nombre" }` y también la forma anterior, con cadenas `"es"`. Solo usa el
  `codigo`; un idioma sin código válido se descarta con una advertencia (no se deduce del nombre).
- **Notas:** acepta un arreglo (se une con saltos de línea; la Web muestra una nota por línea) o una sola cadena.
- **Reglas de negocio:** el prompt ya no las pide. Si el modelo las devuelve igual, se muestran como informativas.
- El contrato de salida de `/extraer` no cambia.
- No pide página ni ninguna otra referencia a la ubicación en el documento.
- Si el modelo devuelve igual un `pagina_fuente` (o `paginaFuente`), el parser lo descarta sin error y la propuesta
  sale sin página fuente.
- **Actor:** el prompt ya no lo pide. Si el modelo lo devuelve igual, el parser lo ignora: no se muestra ni se
  guarda. Las descripciones guardadas antes con "… Actor: X." al final se conservan en la base, pero la Web no
  muestra ese sufijo (`Formato.SinActor`).
- Los marcadores `--- Página n ---` del lector de PDF son parte del texto del documento, no una instrucción.

## Cómo activarlo

1. En `src/Accesibilidad.Api/appsettings.json` (o en `appsettings.Development.json`):

   ```json
   "ExtractorLlm": {
     "ProveedorNombre": "Groq",
     "Modelo": "llama-3.3-70b-versatile",
     "TimeoutSegundos": 30,
     "MaxCaracteresDocumento": 60000
   }
   ```

   Cualquier otro valor de `ProveedorNombre` (p. ej. `"Nulo"`) **desactiva** el extractor (501).

   `ExtractorLlm:UsarResponseFormatJson` (opcional; por defecto `true`) controla el modo JSON del proveedor:

   | Valor | Qué envía | Cuándo usarlo |
   |---|---|---|
   | `true` | `response_format: {"type":"json_object"}` y el prompt de sistema tal cual. | Modelos que aceptan el modo JSON (p. ej. `llama-3.3-70b-versatile`). |
   | `false` | **No** envía `response_format`. Agrega al prompt de sistema: *"Tu respuesta tiene que ser únicamente el JSON, sin backticks, sin \`\`\`json ni texto antes o después."* | Modelos que rechazan `response_format` (Groq responde 400 y la extracción da **502**), p. ej. `openai/gpt-oss-20b`. |

   En los dos casos, antes de parsear se quita un bloque ```` ```json … ``` ```` y cualquier texto fuera de las
   llaves `{ … }`. Si aun así no es JSON válido, se reintenta una vez y luego responde **502**, como siempre.

   ```json
   "ExtractorLlm": {
     "ProveedorNombre": "Groq",
     "Modelo": "openai/gpt-oss-20b",
     "UsarResponseFormatJson": false
   }
   ```

   **Modelos de razonamiento** (p. ej. `openai/gpt-oss-20b` y `openai/gpt-oss-120b`): gastan tokens en un campo interno
   `reasoning` antes de escribir `content`. Si se agota el tope, `content` llega vacío y la extracción falla.

   | Opción | Por defecto | Qué envía | Notas |
   |---|---|---|---|
   | `EsfuerzoRazonamiento` | `"low"` | `reasoning_effort` con ese valor (`low`, `medium` o `high`). Con `null` o `""` no se envía. | Para modelos **sin** razonamiento (p. ej. `llama-3.3-70b-versatile`), póngalo en `null` o `""`: pueden rechazar el campo. Otro valor detiene el arranque. |
   | `MaxTokensRespuesta` | `8000` | `max_completion_tokens` con ese valor. | Cubre el razonamiento **y** el JSON. Debe estar entre 256 y 131072. Solo se envía `max_completion_tokens`, porque en Groq `max_tokens` está obsoleto. |

   Configuración recomendada para extraer funciones de un SRS con GPT-OSS:

   ```json
   "ExtractorLlm": {
     "ProveedorNombre": "Groq",
     "Modelo": "openai/gpt-oss-20b",
     "UsarResponseFormatJson": false,
     "EsfuerzoRazonamiento": "low",
     "MaxTokensRespuesta": 8000
   }
   ```

   Si `content` llega vacío, el extractor busca el JSON en `message.reasoning`: primero aplica la misma limpieza que
   con `content` y después prueba el último objeto `{"funciones": …}` del razonamiento. Si tampoco lo encuentra,
   responde **502** con `finish_reason`, `completion_tokens` y `reasoning_tokens` (si Groq lo informa) en el `detail`:

   - `finish_reason=length` → se agotó el tope: aumente `MaxTokensRespuesta`.
   - `finish_reason=stop` con `reasoning_tokens` alto → razonó demasiado: baje `EsfuerzoRazonamiento` a `low`.

   Los logs registran por intento `finish_reason`, `completion_tokens` y `reasoning_tokens`, además del estado HTTP y
   los ms. Nunca registran el contenido, el razonamiento ni el texto del documento.
   `ExtractorLlm:UrlBase` (opcional; por defecto `https://api.groq.com/openai/v1/`) solo se cambia para pruebas locales
   con `herramientas/simulador_groq.py` o para un proxy.

2. Configure la clave `GROQ_API_KEY` (ver la sección siguiente).

## Configurar la clave de Groq

La clave se llama `GROQ_API_KEY` en todos los orígenes (plana, no anidada) y **nunca** va en el código ni en
`appsettings*.json`. Use uno de estos tres caminos, en este orden de preferencia:

1. **Recomendado: `dotnet user-secrets`** (desarrollo local; persiste entre terminales y vive fuera del repositorio,
   en `%APPDATA%\Microsoft\UserSecrets\accesibilidad-api-tesis\secrets.json`):

   ```powershell
   cd src\Accesibilidad.Api
   dotnet user-secrets init
   dotnet user-secrets set "GROQ_API_KEY" "gsk_..."
   dotnet user-secrets list
   ```

   El proyecto ya tiene `<UserSecretsId>accesibilidad-api-tesis</UserSecretsId>`, así que `init` solo confirma ese id.
   Los user-secrets se cargan **solo en el entorno Development** (el perfil por defecto de `dotnet run`).
   Ojo: `list` muestra la clave en pantalla.

2. **Alternativa: variable de entorno de usuario** (persistente; es la forma de producción):

   ```powershell
   [Environment]::SetEnvironmentVariable("GROQ_API_KEY", "gsk_...", "User")
   ```

   Solo la ven las terminales y programas abiertos **después** de ejecutarla (cierre y abra VS Code o la terminal).

3. **Variable de sesión** (solo para una prueba; se pierde al cerrar la terminal):

   ```powershell
   $env:GROQ_API_KEY = "gsk_..."
   ```

Después de cualquiera de los tres, **reinicie la API**. Si la clave está en más de un lugar, gana el de mayor
precedencia: línea de comandos &gt; variables de entorno &gt; user-secrets &gt; `appsettings.Development.json` &gt;
`appsettings.json`.

### Comprobar que la clave llegó

Con la API en Development, abra `GET http://localhost:5062/api/diagnostico/extractor-llm` (también en Swagger, grupo
**Diagnóstico**):

```json
{
  "proveedor": "Groq",
  "modelo": "llama-3.3-70b-versatile",
  "claveConfigurada": true,
  "longitudClave": 56,
  "prefijoClave": "gsk_",
  "origenProbable": "UserSecrets"
}
```

- **`claveConfigurada: false`** → la clave nunca llegó a la API. Revise el nombre exacto (`GROQ_API_KEY`), que la API
  corra en Development (para user-secrets) y que la haya reiniciado.
- **`claveConfigurada: true`, pero `/extraer` responde 502** porque Groq devolvió 401 → la clave llega, pero **Groq no
  la acepta** (revocada, mal copiada o de otra cuenta). Genere una nueva en la consola de Groq.
- **`longitudClave`** distinta de la esperada (las de Groq suelen tener 56 caracteres) o **`prefijoClave`** distinto de
  `gsk_` → la copia tiene espacios o comillas de más, o quedó incompleta.
- **`origenProbable`** dice qué fuente aportó el valor: `UserSecrets`, `EnvironmentVariables`, `AppSettings`,
  `CommandLine`, `Otro` u `NoConfigurada`. Sirve para descubrir, por ejemplo, una variable de entorno vieja que tapa
  al user-secret.

El endpoint **nunca** devuelve la clave: solo su longitud y sus 4 primeros caracteres (y ni eso si mide menos de 8).
Fuera de Development responde **404**.

Sin la clave, `POST …/funciones/extraer` responde **503** "Falta la clave del proveedor" y la Web muestra "El
extractor LLM no está disponible en este momento".

## Errores (ProblemDetails)

| Código | Cuándo |
|---|---|
| 400 | Falta el archivo, la extensión no es .docx/.pdf, pesa más de 10 MB, el MIME o la firma del archivo no coinciden, el archivo está dañado o no tiene texto (PDF escaneado). |
| 404 | La evaluación no existe. |
| 501 | Extractor desactivado (`ProveedorNombre` ≠ `Groq`). |
| 502 | El LLM devolvió JSON inválido tras **un** reintento, o el proveedor rechazó la clave o respondió con otro error. |
| 503 | Timeout, 429 o 503 del proveedor tras **un** reintento (se respeta `Retry-After`, con un tope igual al timeout), error de red o clave ausente. |

Que el LLM devuelva `funciones: []` no es un error: la respuesta es 200, con la lista vacía y las `notas` del LLM.

## Privacidad y registros

- El archivo se procesa **en memoria** y se descarta al terminar. Nunca se guarda con la evaluación.
- Se envía al proveedor **solo el texto** del documento (truncado a `MaxCaracteresDocumento`), no el nombre del archivo.
- Los logs registran el tamaño, el modelo, el intento, el estado HTTP y la duración. **Nunca** la clave ni el texto.
- La clave tampoco aparece en respuestas HTTP ni en mensajes de error. La única excepción son sus 4 primeros
  caracteres en el endpoint de diagnóstico, que solo existe en Development.
- Use solo documentos sintéticos o autorizados: el texto sale hacia un servicio externo.
