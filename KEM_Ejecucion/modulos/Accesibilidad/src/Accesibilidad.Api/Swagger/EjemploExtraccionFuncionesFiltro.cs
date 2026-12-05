using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Accesibilidad.Api.Swagger;

/// <summary>
/// Documenta en Swagger POST /evaluaciones/{id}/funciones/extraer: descripción del campo multipart "archivo" y un
/// ejemplo de respuesta 200 con datos SINTÉTICOS.
/// </summary>
public sealed class EjemploExtraccionFuncionesFiltro : IOperationFilter
{
    public const string EjemploRespuesta = """
        {
          "importacion": {
            "evaluacionId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
            "funciones": [
              { "id": "F01", "nombre": "Iniciar sesión", "descripcion": "Permite al usuario acceder con su correo y contraseña.", "estado": "Propuesta" },
              { "id": "F02", "nombre": "Buscar libro", "descripcion": "Busca libros por título o autor.", "estado": "Propuesta" }
            ],
            "idiomasRequeridos": [ "es", "en" ]
          },
          "fuente": "ExtraidoDeDocumento",
          "reglasDeNegocio": [],
          "notas": "El documento no indica el idioma por defecto.",
          "advertencias": [],
          "proveedor": "Groq",
          "modelo": "llama-3.3-70b-versatile",
          "nombreArchivo": "manual_sintetico.docx",
          "caracteresDocumento": 1830,
          "caracteresEnviados": 1830,
          "truncado": false
        }
        """;

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.Name != "ExtraerFunciones") return;

        operation.Summary = "Extrae funciones candidatas desde un SRS o manual (.docx o .pdf) con el LLM, sin persistir nada.";

        if (operation.RequestBody?.Content is { } contenido
            && contenido.TryGetValue("multipart/form-data", out var multipart)
            && multipart.Schema?.Properties is { } propiedades
            && propiedades.TryGetValue("archivo", out var archivo)
            && archivo is OpenApiSchema esquemaArchivo)
        {
            esquemaArchivo.Description = "SRS o manual de usuario en .docx o .pdf, máximo 10 MB. Solo datos de prueba o autorizados.";
        }

        if (operation.Responses is { } respuestas
            && respuestas.TryGetValue("200", out var ok)
            && ok.Content is { } tipos
            && tipos.TryGetValue("application/json", out var json))
        {
            json.Example = JsonNode.Parse(EjemploRespuesta);
        }
    }
}
