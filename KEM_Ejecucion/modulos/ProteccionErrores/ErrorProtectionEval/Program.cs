using ErrorProtectionEval.Data;
using ErrorProtectionEval.Models;
using ErrorProtectionEval.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Base de datos: SQLite por defecto (igual que antes). Integración con KEM: BaseDatos:Proveedor = "PostgreSql" y
// ConnectionStrings:ProteccionErrores (solo en user secrets o variables de entorno; nunca en appsettings).
var proveedorBd = (builder.Configuration["BaseDatos:Proveedor"] ?? "Sqlite").Trim().ToLowerInvariant();
switch (proveedorBd)
{
    case "sqlite":
        var dbPath = Path.Combine(builder.Environment.ContentRootPath, "evaluaciones.db");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
        break;
    case "postgresql":
        var cadenaPg = builder.Configuration.GetConnectionString("ProteccionErrores");
        if (string.IsNullOrWhiteSpace(cadenaPg))
            throw new InvalidOperationException("BaseDatos:Proveedor = PostgreSql requiere ConnectionStrings:ProteccionErrores (user secrets).");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(cadenaPg));
        break;
    default:
        throw new InvalidOperationException($"BaseDatos:Proveedor '{proveedorBd}' no soportado. Use 'Sqlite' o 'PostgreSql'.");
}
builder.Services.Configure<GroqOptions>(builder.Configuration.GetSection("Groq"));
builder.Services.AddHttpClient<GroqService>(c => c.Timeout = TimeSpan.FromMinutes(5));
builder.Services.AddScoped<FileParserService>();
builder.Services.AddSingleton<CalculoService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

app.UseDefaultFiles();
app.UseStaticFiles();

static IResult Fallo(string mensaje, int status = 400) => Results.Json(new { error = mensaje }, statusCode: status);
static IResult NoEncontrado(string que = "Evaluación") => Fallo($"{que} no encontrada.", 404);

string[] estadosValidos = ["en_progreso", "fase_a", "fase_b", "completada"];

// Prompt por defecto (para pre-llenar la UI). La API key nunca sale del servidor.
app.MapGet("/api/prompt-default", () => Results.Ok(new { prompt = GroqService.PromptDefault }));

var api = app.MapGroup("/api/evaluaciones");

// ---------------- Evaluaciones ----------------

api.MapGet("/", async (AppDbContext db) =>
    await db.Evaluaciones
        .OrderByDescending(e => e.FechaCreacion)
        .Select(e => new
        {
            e.Id, e.Nombre, e.Version, e.Evaluador, e.DocumentoFuente, e.FechaCreacion, e.Estado,
            e.NivelProteccion, e.PromedioGeneral,
            TotalErrores = e.Errores.Count
        })
        .ToListAsync());

api.MapPost("/", async (CrearEvaluacionDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Nombre)) return Fallo("El nombre del sistema es obligatorio.");
    var ev = new Evaluacion
    {
        Nombre = dto.Nombre.Trim(),
        Version = dto.Version?.Trim(),
        Evaluador = dto.Evaluador?.Trim(),
        FechaCreacion = DateTime.Now,
        Estado = "en_progreso"
    };
    db.Evaluaciones.Add(ev);
    await db.SaveChangesAsync();
    return Results.Created($"/api/evaluaciones/{ev.Id}", ev);
});

api.MapGet("/{id:int}", async (int id, AppDbContext db) =>
{
    var ev = await db.Evaluaciones
        .Include(e => e.Pasos.OrderBy(p => p.Id))
        .Include(e => e.Errores.OrderBy(x => x.Id))
        .AsSplitQuery()
        .FirstOrDefaultAsync(e => e.Id == id);
    return ev is null ? NoEncontrado() : Results.Ok(ev);
});

api.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
{
    var ev = await db.Evaluaciones.FindAsync(id);
    if (ev is null) return NoEncontrado();
    db.Evaluaciones.Remove(ev);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

api.MapPut("/{id:int}/estado", async (int id, EstadoDto dto, AppDbContext db) =>
{
    if (!estadosValidos.Contains(dto.Estado)) return Fallo("Estado no válido.");
    var ev = await db.Evaluaciones.FindAsync(id);
    if (ev is null) return NoEncontrado();
    ev.Estado = dto.Estado;
    await db.SaveChangesAsync();
    return Results.Ok(new { ev.Id, ev.Estado });
});

// ---------------- Fase A: generación con Groq ----------------

api.MapPost("/{id:int}/generar", async (int id, HttpRequest req, AppDbContext db,
    FileParserService parser, GroqService groq, ILogger<Program> log, CancellationToken ct) =>
{
    var ev = await db.Evaluaciones.FindAsync([id], ct);
    if (ev is null) return NoEncontrado();
    if (!req.HasFormContentType) return Fallo("Se esperaba un formulario multipart con el archivo.");

    var form = await req.ReadFormAsync(ct);
    // Acepta el campo "file" o "archivo" (o el primer archivo del formulario)
    var archivo = form.Files.GetFile("file") ?? form.Files.GetFile("archivo") ?? form.Files.FirstOrDefault();
    if (archivo is null) return Fallo("No se recibió ningún archivo.");
    var prompt = form["prompt"].ToString();

    string texto;
    try { texto = await parser.ExtraerTextoAsync(archivo); }
    catch (ArchivoInvalidoException ex) { return Fallo(ex.Message); }

    if (string.IsNullOrWhiteSpace(texto))
        return Fallo("No se pudo extraer texto del documento (¿es un PDF escaneado sin texto?).");

    MatrizGenerada matriz;
    try { matriz = await groq.GenerarMatrizAsync(texto, prompt, ct); }
    catch (GroqException ex)
    {
        log.LogWarning("Fallo al generar matriz ({Tipo}): {Msg}", ex.Tipo, ex.Message);
        var status = ex.Tipo switch
        {
            GroqFallo.RateLimit => 429,
            GroqFallo.Timeout => 504,
            GroqFallo.Configuracion => 500,
            _ => 502
        };
        return Results.Json(new { error = ex.Message, tipo = ex.Tipo.ToString() }, statusCode: status);
    }

    // Reemplaza la matriz previa de forma atómica: si algo falla, se conserva la anterior.
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    await db.Pasos.Where(p => p.EvaluacionId == id).ExecuteDeleteAsync(ct);
    await db.Errores.Where(e => e.EvaluacionId == id).ExecuteDeleteAsync(ct);

    var pasosNuevos = matriz.Hta.Select(h => new Paso
    {
        EvaluacionId = id, TareaId = h.TareaId, Tarea = h.Tarea, PasoId = h.PasoId, Accion = h.Accion
    }).ToList();
    db.Pasos.AddRange(pasosNuevos);

    // ValidarYNormalizar ya garantiza IDs únicos y referencias válidas
    var cadenas = matriz.Cadenas.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
    var erroresNuevos = new List<ErrorItem>();
    foreach (var h in matriz.Hea)
    {
        cadenas.TryGetValue(h.Id, out var c);
        erroresNuevos.Add(new ErrorItem
        {
            EvaluacionId = id,
            ErrorId = h.Id,
            PasoId = h.PasoId,
            CodigoSherpa = h.Codigo,
            Descripcion = h.Error,
            Consecuencia = h.Consecuencia,
            Mecanismo = h.Mecanismo,
            OrigenId = c?.OrigenId,
            DerivadoIds = c is null || c.DerivadoIds.Count == 0 ? null : string.Join(", ", c.DerivadoIds),
            PuntoRecuperacion = c?.PuntoRecuperacion
        });
    }
    db.Errores.AddRange(erroresNuevos);

    ev.DocumentoFuente = archivo.FileName;
    ev.Estado = "fase_a";
    ev.UEp1G = ev.UEp2S = ev.UEp3S = ev.PromedioGeneral = null;
    ev.NivelProteccion = null;
    await db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);

    var enCadena = erroresNuevos.Count(e => e.OrigenId is not null || e.DerivadoIds is not null);
    return Results.Ok(new
    {
        pasos = pasosNuevos,
        errores = erroresNuevos,
        resumen = new
        {
            tareas = pasosNuevos.Select(p => p.TareaId).Distinct().Count(),
            pasos = pasosNuevos.Count,
            errores = erroresNuevos.Count,
            erroresEnCadena = enCadena,
            porcentajeEnCadena = erroresNuevos.Count == 0 ? 0 : Math.Round(100.0 * enCadena / erroresNuevos.Count),
            codigos = erroresNuevos.GroupBy(e => e.CodigoSherpa).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count()),
            mecanismos = erroresNuevos.GroupBy(e => e.Mecanismo).ToDictionary(g => g.Key, g => g.Count())
        },
        advertencias = matriz.Advertencias,
        truncado = matriz.Truncado,
        caracteresEnviados = matriz.CaracteresEnviados,
        caracteresDocumento = texto.Length
    });
});

api.MapGet("/{id:int}/matriz", async (int id, AppDbContext db) =>
{
    if (!await db.Evaluaciones.AnyAsync(e => e.Id == id)) return NoEncontrado();
    var pasos = await db.Pasos.Where(p => p.EvaluacionId == id).OrderBy(p => p.Id).ToListAsync();
    var errores = await db.Errores.Where(e => e.EvaluacionId == id).OrderBy(e => e.Id).ToListAsync();
    return Results.Ok(new { pasos, errores });
});

// ---------------- Edición de la matriz ----------------

api.MapPost("/{id:int}/pasos", async (int id, PasoDto dto, AppDbContext db) =>
{
    if (!await db.Evaluaciones.AnyAsync(e => e.Id == id)) return NoEncontrado();
    var pasoId = (dto.PasoId ?? "").Trim();
    if (pasoId.Length == 0 || string.IsNullOrWhiteSpace(dto.Accion)) return Fallo("El ID de paso y la acción son obligatorios.");
    if (await db.Pasos.AnyAsync(p => p.EvaluacionId == id && p.PasoId == pasoId)) return Fallo($"Ya existe el paso {pasoId}.", 409);
    var paso = new Paso { EvaluacionId = id, PasoId = pasoId, TareaId = dto.TareaId?.Trim() ?? "", Tarea = dto.Tarea?.Trim() ?? "", Accion = dto.Accion.Trim() };
    db.Pasos.Add(paso);
    await db.SaveChangesAsync();
    return Results.Created($"/api/evaluaciones/{id}/pasos/{paso.Id}", paso);
});

api.MapPost("/{id:int}/errores", async (int id, ErrorUpdateDto dto, string? errorId, AppDbContext db) =>
{
    if (!await db.Evaluaciones.AnyAsync(e => e.Id == id)) return NoEncontrado();
    if (string.IsNullOrWhiteSpace(dto.PasoId) || string.IsNullOrWhiteSpace(dto.Descripcion)) return Fallo("El paso y la descripción del error son obligatorios.");
    var existentes = await db.Errores.Where(e => e.EvaluacionId == id).Select(e => e.ErrorId).ToListAsync();
    var nuevoId = errorId?.Trim();
    if (string.IsNullOrEmpty(nuevoId))
    {
        // Siguiente E### libre
        var max = existentes.Select(x => x.Length > 1 && x[0] == 'E' && int.TryParse(x[1..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        nuevoId = $"E{max + 1:000}";
    }
    else if (existentes.Contains(nuevoId)) return Fallo($"Ya existe el error {nuevoId}.", 409);

    var e = new ErrorItem
    {
        EvaluacionId = id, ErrorId = nuevoId, PasoId = dto.PasoId.Trim(),
        CodigoSherpa = (dto.CodigoSherpa ?? "").Trim().ToUpperInvariant(),
        Descripcion = dto.Descripcion.Trim(), Consecuencia = dto.Consecuencia?.Trim() ?? "",
        Mecanismo = (dto.Mecanismo ?? "").Trim().ToLowerInvariant(),
        OrigenId = string.IsNullOrWhiteSpace(dto.OrigenId) ? null : dto.OrigenId.Trim(),
        DerivadoIds = string.IsNullOrWhiteSpace(dto.DerivadoIds) ? null : string.Join(", ", CalculoService.SplitIds(dto.DerivadoIds)),
        PuntoRecuperacion = string.IsNullOrWhiteSpace(dto.PuntoRecuperacion) ? null : dto.PuntoRecuperacion.Trim()
    };
    db.Errores.Add(e);
    await db.SaveChangesAsync();
    return Results.Created($"/api/evaluaciones/{id}/errores/{e.Id}", e);
});

api.MapPut("/{id:int}/pasos/{pasoDbId:int}", async (int id, int pasoDbId, PasoDto dto, AppDbContext db) =>
{
    var paso = await db.Pasos.FirstOrDefaultAsync(p => p.Id == pasoDbId && p.EvaluacionId == id);
    if (paso is null) return NoEncontrado("Paso");
    var nuevoPasoId = (dto.PasoId ?? "").Trim();
    if (nuevoPasoId.Length > 0 && nuevoPasoId != paso.PasoId)
    {
        // Mantener la referencia lógica de los errores al renombrar un paso
        var errores = await db.Errores.Where(e => e.EvaluacionId == id && e.PasoId == paso.PasoId).ToListAsync();
        foreach (var e in errores) e.PasoId = nuevoPasoId;
        paso.PasoId = nuevoPasoId;
    }
    paso.TareaId = dto.TareaId?.Trim() ?? paso.TareaId;
    paso.Tarea = dto.Tarea ?? paso.Tarea;
    paso.Accion = dto.Accion ?? paso.Accion;
    await db.SaveChangesAsync();
    return Results.Ok(paso);
});

api.MapDelete("/{id:int}/pasos/{pasoDbId:int}", async (int id, int pasoDbId, bool? conErrores, AppDbContext db) =>
{
    var paso = await db.Pasos.FirstOrDefaultAsync(p => p.Id == pasoDbId && p.EvaluacionId == id);
    if (paso is null) return NoEncontrado("Paso");
    var eliminados = 0;
    if (conErrores == true)
        eliminados = await db.Errores.Where(e => e.EvaluacionId == id && e.PasoId == paso.PasoId).ExecuteDeleteAsync();
    db.Pasos.Remove(paso);
    await db.SaveChangesAsync();
    return Results.Ok(new { erroresEliminados = eliminados });
});

api.MapPut("/{id:int}/errores/{errorId:int}", async (int id, int errorId, ErrorUpdateDto dto, AppDbContext db) =>
{
    var e = await db.Errores.FirstOrDefaultAsync(x => x.Id == errorId && x.EvaluacionId == id);
    if (e is null) return NoEncontrado("Error");

    // Campos de la matriz (Fase A)
    if (dto.PasoId is not null) e.PasoId = dto.PasoId.Trim();
    if (dto.CodigoSherpa is not null) e.CodigoSherpa = dto.CodigoSherpa.Trim().ToUpperInvariant();
    if (dto.Descripcion is not null) e.Descripcion = dto.Descripcion;
    if (dto.Consecuencia is not null) e.Consecuencia = dto.Consecuencia;
    if (dto.Mecanismo is not null) e.Mecanismo = dto.Mecanismo.Trim().ToLowerInvariant();
    e.OrigenId = string.IsNullOrWhiteSpace(dto.OrigenId) ? null : dto.OrigenId.Trim();
    e.DerivadoIds = string.IsNullOrWhiteSpace(dto.DerivadoIds) ? null : string.Join(", ", CalculoService.SplitIds(dto.DerivadoIds));
    e.PuntoRecuperacion = string.IsNullOrWhiteSpace(dto.PuntoRecuperacion) ? null : dto.PuntoRecuperacion.Trim();

    // Fase B (el cliente envía el objeto completo en cada autoguardado)
    e.Q1 = dto.Q1; e.Q2 = dto.Q2; e.Q3 = dto.Q3; e.Q4 = dto.Q4; e.Q5 = dto.Q5; e.Q6 = dto.Q6;
    e.ComentarioQ1 = dto.ComentarioQ1; e.ComentarioQ2 = dto.ComentarioQ2; e.ComentarioQ3 = dto.ComentarioQ3;
    e.ComentarioQ4 = dto.ComentarioQ4; e.ComentarioQ5 = dto.ComentarioQ5; e.ComentarioQ6 = dto.ComentarioQ6;
    e.Probabilidad = dto.Probabilidad;
    e.Severidad = dto.Severidad;

    CalculoService.Normalizar(e); // aplica dependencias Q2/Q4/Q6 y calcula criticidad
    await db.SaveChangesAsync();
    return Results.Ok(e);
});

api.MapDelete("/{id:int}/errores/{errorId:int}", async (int id, int errorId, AppDbContext db) =>
{
    var e = await db.Errores.FirstOrDefaultAsync(x => x.Id == errorId && x.EvaluacionId == id);
    if (e is null) return NoEncontrado("Error");
    db.Errores.Remove(e);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

// ---------------- Cálculo y reporte ----------------

api.MapPost("/{id:int}/calcular", async (int id, AppDbContext db, CalculoService calc) =>
{
    var ev = await db.Evaluaciones.Include(e => e.Errores).FirstOrDefaultAsync(e => e.Id == id);
    if (ev is null) return NoEncontrado();
    if (ev.Errores.Count == 0) return Fallo("La evaluación no tiene errores para evaluar.");

    foreach (var e in ev.Errores) CalculoService.Normalizar(e);
    var pendientes = ev.Errores.Where(e => !CalculoService.EstaRespondido(e)).Select(e => e.ErrorId).ToList();
    if (pendientes.Count > 0)
        return Fallo($"Faltan respuestas en {pendientes.Count} error(es): {string.Join(", ", pendientes.Take(15))}{(pendientes.Count > 15 ? "…" : "")}");

    var r = calc.Calcular(ev.Errores);
    ev.UEp1G = r.UEp1G.Valor;
    ev.UEp2S = r.UEp2S.Valor;
    ev.UEp3S = r.UEp3S.Valor;
    ev.PromedioGeneral = r.PromedioGeneral;
    ev.NivelProteccion = r.NivelProteccion;
    ev.Estado = "completada";
    await db.SaveChangesAsync();
    return Results.Ok(r);
});

api.MapGet("/{id:int}/reporte", async (int id, AppDbContext db, CalculoService calc) =>
{
    var ev = await db.Evaluaciones
        .Include(e => e.Pasos.OrderBy(p => p.Id))
        .Include(e => e.Errores.OrderBy(x => x.Id))
        .AsSplitQuery()
        .FirstOrDefaultAsync(e => e.Id == id);
    if (ev is null) return NoEncontrado();

    var resultado = calc.Calcular(ev.Errores);
    var acciones = ev.Pasos.GroupBy(p => p.PasoId).ToDictionary(g => g.Key, g => g.First().Accion);

    var sinProteccion = ev.Errores.Where(CalculoService.EsSinProteccion).Select(e => new
    {
        e.Id, e.ErrorId, e.PasoId, Accion = acciones.GetValueOrDefault(e.PasoId), e.CodigoSherpa, e.Descripcion, e.Consecuencia,
        e.Probabilidad, e.Severidad, e.Criticidad,
        Motivo = string.Join(" y ", new[]
        {
            e.Q1 == true && e.Q2 == false ? "sin protección preventiva (Q1=Sí, Q2=No)" : null,
            e.Q5 == true && e.Q6 == false ? "sin recuperación (Q5=Sí, Q6=No)" : null
        }.Where(x => x is not null))
    })
    .OrderByDescending(e => CalculoService.IndiceNivel(e.Criticidad))
    .ToList();

    return Results.Ok(new
    {
        evaluacion = new
        {
            ev.Id, ev.Nombre, ev.Version, ev.Evaluador, ev.DocumentoFuente, ev.FechaCreacion, ev.Estado,
            ev.UEp1G, ev.UEp2S, ev.UEp3S, ev.PromedioGeneral, ev.NivelProteccion
        },
        resultado,
        sinProteccion,
        cadenas = calc.ConstruirCadenas(ev.Errores),
        pasos = ev.Pasos,
        errores = ev.Errores,
        generado = DateTime.Now
    });
});

app.MapFallbackToFile("index.html");

app.Run();

// ---------------- DTOs ----------------

record CrearEvaluacionDto(string Nombre, string? Version, string? Evaluador);
record EstadoDto(string Estado);
record PasoDto(string? TareaId, string? Tarea, string? PasoId, string? Accion);
record ErrorUpdateDto(
    string? PasoId, string? CodigoSherpa, string? Descripcion, string? Consecuencia, string? Mecanismo,
    string? OrigenId, string? DerivadoIds, string? PuntoRecuperacion,
    bool? Q1, bool? Q2, bool? Q3, bool? Q4, bool? Q5, bool? Q6,
    string? ComentarioQ1, string? ComentarioQ2, string? ComentarioQ3,
    string? ComentarioQ4, string? ComentarioQ5, string? ComentarioQ6,
    string? Probabilidad, string? Severidad);
