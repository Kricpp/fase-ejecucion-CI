using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.ValoresPredeterminados;

// ULe-2-S · Entry fields defaults (prototipo L_M2_Entry_Fields_Defaults.html). Reglas migradas del JS original:
// validate/validateBox, inventoryReady/classificationReady/resultsReady, addCandidates, markForReview, editField,
// editCapture, restartEvaluation y counts. Unidad: campo de entrada de las pantallas priorizadas.
// A-15: clasificación y verificación se unificaron en una sola etapa con respuesta Sí / No / No aplica.

/// <summary>
/// Forma persistida de la respuesta (objeto <c>classification</c> del prototipo). Se conserva para leer evaluaciones
/// anteriores a A-15; la interfaz y la API usan <see cref="RespuestaLlenado"/>.
/// </summary>
public enum ClasificacionCampo
{
    /// <summary>Requiere valor predeterminado; el llenado se registra en <c>Automatico</c>.</summary>
    Tiene,
    /// <summary>Solo en registros anteriores: «No tiene, pero debería tener» (equivale a «No»).</summary>
    FaltaPeroDeberia,
    /// <summary>«No aplica» (no cuenta en B).</summary>
    NoAplica
}

/// <summary>«¿El campo aparece con un valor ya seleccionado o escrito?»</summary>
public enum RespuestaLlenado { Si, No, NoAplica }

public sealed record CapturaPantalla(string Id, string Nombre, ImagenRef Imagen, bool Revisada);

public sealed record EvidenciaCampo(Guid Id, string Nombre);

public sealed record CampoEntrada(
    string Id,
    string CapturaId,
    string Nombre,
    string Seccion,
    Ubicacion? Ubicacion,
    ClasificacionCampo? Clasificacion,
    bool? Automatico,
    string Observacion,
    EvidenciaCampo? Evidencia)
{
    /// <summary>Respuesta de la etapa única; null = pendiente.</summary>
    public RespuestaLlenado? Respuesta => Clasificacion switch
    {
        ClasificacionCampo.NoAplica => RespuestaLlenado.NoAplica,
        ClasificacionCampo.FaltaPeroDeberia => RespuestaLlenado.No,
        ClasificacionCampo.Tiene => Automatico switch { true => RespuestaLlenado.Si, false => RespuestaLlenado.No, null => null },
        _ => null
    };
}

public sealed record PantallaEntrada(
    string Id,
    string Nombre,
    string Tarea,
    string Frecuencia,
    string Criticidad,
    IReadOnlyList<CapturaPantalla> Capturas,
    IReadOnlyList<CampoEntrada> Campos)
{
    /// <summary><c>s.confirmed</c>: tiene capturas y campos y todas las capturas están revisadas.</summary>
    public bool Confirmada => Capturas.Count > 0 && Campos.Count > 0 && Capturas.All(c => c.Revisada);
}

/// <summary>Instantánea persistida (D-31).</summary>
public sealed record EstadoValoresPredeterminados(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    bool Ejemplo,
    OrigenAlcance? Origen,
    IReadOnlyList<PantallaEntrada> Pantallas,
    int Paso,
    string? CampoActual,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>Pantalla del alcance antes del filtro (lo que entrega el inventario de interfaces).</summary>
public sealed record PantallaAlcance(
    string Id, string Nombre, string Tarea, string Frecuencia, string Criticidad, bool Priorizada, bool ConEntradaDatos,
    IReadOnlyList<CapturaPantalla> Capturas, IReadOnlyList<CampoAlcance> Campos);

public sealed record CampoAlcance(string Id, string? CapturaId, string Nombre, string? Seccion, Ubicacion? Ubicacion);

public sealed class EvaluacionValoresPredeterminados : IEvaluacionMetrica
{
    // El valor 1 (antigua etapa de clasificación) queda retirado para leer sin ambigüedad el paso ya persistido.
    public const int PasoInventario = 0, PasoVerificacion = 2, PasoResultados = 3;
    public const int MaximoPantallas = 200, MaximoCampos = 2000, MaximoObservacion = 2000, MaximoNombre = 200;

    private static readonly HashSet<string> FrecuenciasAltas = ["alta", "muy alta", "alto", "muy alto", "high", "very high"];
    private static readonly HashSet<string> CriticidadesAltas = ["alta", "muy alta", "alto", "muy alto", "critica", "critico", "high", "very high", "critical"];

    private EstadoValoresPredeterminados _e;

    private EvaluacionValoresPredeterminados(EstadoValoresPredeterminados e) => _e = e;

    public EstadoValoresPredeterminados Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;
    public IReadOnlyList<PantallaEntrada> Pantallas => _e.Pantallas;

    /// <summary>
    /// Crea la evaluación a partir del alcance aplicando el filtro de <c>validate()</c>: solo pantallas priorizadas,
    /// con entrada de datos y frecuencia y criticidad altas. Ids únicos; campos de la propia pantalla.
    /// </summary>
    public static EvaluacionValoresPredeterminados Crear(Guid ejecucionId, string metricaId, string sistema, bool ejemplo,
        OrigenAlcance? origen, IEnumerable<PantallaAlcance> alcance)
    {
        var pantallas = new List<PantallaEntrada>();
        var idsPantalla = new HashSet<string>(StringComparer.Ordinal);
        var idsCaptura = new HashSet<string>(StringComparer.Ordinal);
        var idsCampo = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in alcance ?? [])
        {
            if (string.IsNullOrWhiteSpace(s.Id) || string.IsNullOrWhiteSpace(s.Nombre) || string.IsNullOrWhiteSpace(s.Tarea)
                || string.IsNullOrWhiteSpace(s.Frecuencia) || string.IsNullOrWhiteSpace(s.Criticidad))
                throw new ErrorDominio("Cada pantalla requiere id, nombre, tarea, frecuencia y criticidad.");
            if (!idsPantalla.Add(s.Id)) throw new ErrorDominio("Hay identificadores de pantalla repetidos.");
            if (!s.Priorizada || !s.ConEntradaDatos || !FrecuenciasAltas.Contains(Texto.Normalizar(s.Frecuencia))
                || !CriticidadesAltas.Contains(Texto.Normalizar(s.Criticidad)))
                continue;
            foreach (var c in s.Capturas)
                if (string.IsNullOrWhiteSpace(c.Id) || !idsCaptura.Add(c.Id) || string.IsNullOrWhiteSpace(c.Nombre))
                    throw new ErrorDominio("Cada captura requiere un id único y un nombre.");
            var campos = new List<CampoEntrada>();
            foreach (var f in s.Campos)
            {
                var captura = f.CapturaId ?? s.Capturas.FirstOrDefault()?.Id;
                if (string.IsNullOrWhiteSpace(f.Id) || !idsCampo.Add(f.Id) || string.IsNullOrWhiteSpace(f.Nombre)
                    || captura is null || s.Capturas.All(c => c.Id != captura))
                    throw new ErrorDominio("Cada campo requiere un id único, un nombre y una captura de su pantalla.");
                campos.Add(new CampoEntrada(f.Id, captura, f.Nombre.Trim(), (f.Seccion ?? "").Trim(), f.Ubicacion, null, null, "", null));
            }
            pantallas.Add(new PantallaEntrada(s.Id, s.Nombre.Trim(), s.Tarea.Trim(), s.Frecuencia.Trim(), s.Criticidad.Trim(),
                s.Capturas.Select(c => c with { Revisada = false }).ToList(), campos));
        }
        if (pantallas.Count > MaximoPantallas || pantallas.Sum(p => p.Campos.Count) > MaximoCampos)
            throw new ErrorDominio("El alcance supera el máximo de pantallas o campos admitidos.");
        return new(new EstadoValoresPredeterminados(ejecucionId, metricaId, (sistema ?? "").Trim(), ejemplo, origen, pantallas,
            PasoInventario, null, false, false));
    }

    public static EvaluacionValoresPredeterminados Rehidratar(EstadoValoresPredeterminados e)
    {
        var r = new EvaluacionValoresPredeterminados(e ?? throw new ErrorDominio("Estado de ULe-2-S vacío."));
        if (e.Paso == 1) r._e = e with { Paso = r.Permitido(PasoVerificacion) ? PasoVerificacion : PasoInventario };
        return r;
    }

    // ───────────── Consultas y reglas de etapa ─────────────

    /// <summary>Campos con su pantalla y captura, en el orden del inventario (<c>fieldEntries</c>).</summary>
    public IEnumerable<(PantallaEntrada Pantalla, CapturaPantalla Captura, CampoEntrada Campo)> Entradas() =>
        _e.Pantallas.SelectMany(s => s.Capturas.SelectMany(c => s.Campos.Where(f => f.CapturaId == c.Id).Select(f => (s, c, f))));

    public bool InventarioListo => _e.Pantallas.Count > 0 && _e.Pantallas.All(s => s.Confirmada);
    public bool ResultadosListos => InventarioListo && Entradas().All(x => x.Campo.Respuesta is not null);

    public bool Permitido(int paso) => paso switch
    {
        PasoInventario => true,
        PasoVerificacion => InventarioListo,
        PasoResultados => ResultadosListos,
        _ => false
    };

    public bool Completa => ResultadosListos;

    public bool TieneDatos => _e.Modificado || _e.Pantallas.Any(s => s.Capturas.Any(c => c.Revisada)
        || s.Campos.Any(f => f.Clasificacion is not null || f.Automatico is not null || f.Observacion.Length > 0 || f.Evidencia is not null));

    /// <summary>A = campos respondidos «Sí»; B = «Sí» + «No». «No aplica» no entra en el denominador.</summary>
    public (int A, int B) Conteos()
    {
        var respuestas = Entradas().Select(x => x.Campo.Respuesta).ToList();
        return (respuestas.Count(r => r == RespuestaLlenado.Si),
                respuestas.Count(r => r is RespuestaLlenado.Si or RespuestaLlenado.No));
    }

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var (a, b) = Conteos();
        return ResultadoMedida.Proporcion(a, b);
    }

    public IEnumerable<Guid> Evidencias() => _e.Pantallas.SelectMany(s =>
        s.Capturas.Where(c => c.Imagen.Origen == OrigenImagen.Evidencia).Select(c => Guid.Parse(c.Imagen.Clave))
            .Concat(s.Campos.Where(f => f.Evidencia is not null).Select(f => f.Evidencia!.Id)));

    // ───────────── Inventario ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary>«+ Añadir capturas»: nuevas capturas sin revisar; la pantalla deja de estar confirmada.</summary>
    public void AgregarCapturas(string pantallaId, IEnumerable<(string Id, string Nombre, ImagenRef Imagen)> capturas)
    {
        var s = Pantalla(pantallaId);
        var nuevas = capturas.Select(c => new CapturaPantalla(c.Id, NombreCaptura(c.Nombre), c.Imagen, false)).ToList();
        if (nuevas.Count == 0) throw new ErrorDominio("Selecciona imágenes PNG, JPG o WEBP de hasta 12 MB.");
        Reemplazar(s with { Capturas = s.Capturas.Concat(nuevas).ToList() });
    }

    /// <summary>
    /// «Editar captura»: renombrar y, opcionalmente, reemplazar la imagen; reemplazarla quita sus campos y respuestas
    /// y la marca para revisión. Devuelve las evidencias liberadas.
    /// </summary>
    public IReadOnlyList<Guid> EditarCaptura(string pantallaId, string capturaId, string? nombre, ImagenRef? nuevaImagen)
    {
        var s = Pantalla(pantallaId);
        var c = Captura(s, capturaId);
        var n = Texto.Requerido(nombre, MaximoNombre, "Indica el nombre de la captura.");
        var liberadas = new List<Guid>();
        if (nuevaImagen is null)
        {
            Reemplazar(s with { Capturas = s.Capturas.Select(x => x.Id == c.Id ? x with { Nombre = n } : x).ToList() });
            return liberadas;
        }
        if (c.Imagen.Origen == OrigenImagen.Evidencia) liberadas.Add(Guid.Parse(c.Imagen.Clave));
        liberadas.AddRange(s.Campos.Where(f => f.CapturaId == c.Id && f.Evidencia is not null).Select(f => f.Evidencia!.Id));
        Reemplazar(s with
        {
            Capturas = s.Capturas.Select(x => x.Id == c.Id ? x with { Nombre = n, Imagen = nuevaImagen, Revisada = false } : x).ToList(),
            Campos = s.Campos.Where(f => f.CapturaId != c.Id).ToList()
        });
        return liberadas;
    }

    /// <summary>«Quitar captura»: se quitan sus campos y respuestas.</summary>
    public IReadOnlyList<Guid> QuitarCaptura(string pantallaId, string capturaId)
    {
        var s = Pantalla(pantallaId);
        var c = Captura(s, capturaId);
        var liberadas = s.Campos.Where(f => f.CapturaId == c.Id && f.Evidencia is not null).Select(f => f.Evidencia!.Id).ToList();
        if (c.Imagen.Origen == OrigenImagen.Evidencia) liberadas.Add(Guid.Parse(c.Imagen.Clave));
        Reemplazar(s with { Capturas = s.Capturas.Where(x => x.Id != c.Id).ToList(), Campos = s.Campos.Where(f => f.CapturaId != c.Id).ToList() });
        if (_e.CampoActual is { } actual && Entradas().All(x => x.Campo.Id != actual)) _e = _e with { CampoActual = null };
        return liberadas;
    }

    /// <summary>«Añadir campo»: la captura queda para revisión.</summary>
    public void AgregarCampo(string pantallaId, string capturaId, string id, string? nombre, string? seccion, Ubicacion? ubicacion)
    {
        var s = Pantalla(pantallaId);
        var c = Captura(s, capturaId);
        if (_e.Pantallas.Sum(p => p.Campos.Count) >= MaximoCampos) throw new ErrorDominio("Se alcanzó el máximo de campos.");
        var f = new CampoEntrada(id, c.Id, Texto.Requerido(nombre, MaximoNombre, "Indica el nombre del campo."),
            Texto.Opcional(seccion, MaximoNombre), ubicacion, null, null, "", null);
        Reemplazar(MarcarRevision(s with { Campos = s.Campos.Append(f).ToList() }, c.Id));
    }

    /// <summary>
    /// «Editar campo»: cualquier cambio marca la captura para revisión; cambiar el nombre o la sección reinicia
    /// clasificación, llenado, observación y evidencia (editField del prototipo).
    /// </summary>
    public IReadOnlyList<Guid> EditarCampo(string campoId, string? nombre, string? seccion, Ubicacion? ubicacion)
    {
        var (s, f) = Campo(campoId);
        var n = Texto.Requerido(nombre, MaximoNombre, "Indica el nombre del campo.");
        var sec = Texto.Opcional(seccion, MaximoNombre);
        var editado = f with { Nombre = n, Seccion = sec, Ubicacion = ubicacion };
        if (editado == f) return [];
        var liberadas = new List<Guid>();
        if (f.Nombre != n || f.Seccion != sec)
        {
            if (f.Evidencia is not null) liberadas.Add(f.Evidencia.Id);
            editado = editado with { Clasificacion = null, Automatico = null, Observacion = "", Evidencia = null };
        }
        Reemplazar(MarcarRevision(s with { Campos = s.Campos.Select(x => x.Id == f.Id ? editado : x).ToList() }, f.CapturaId));
        return liberadas;
    }

    public IReadOnlyList<Guid> QuitarCampo(string campoId)
    {
        var (s, f) = Campo(campoId);
        Reemplazar(MarcarRevision(s with { Campos = s.Campos.Where(x => x.Id != f.Id).ToList() }, f.CapturaId));
        if (_e.CampoActual == f.Id) _e = _e with { CampoActual = null };
        return f.Evidencia is null ? [] : [f.Evidencia.Id];
    }

    /// <summary>
    /// <c>addCandidates</c>: agrega candidatos (detección simulada o JSON pegado) omitiendo duplicados por nombre +
    /// sección normalizados dentro de la captura. Devuelve cuántos se agregaron.
    /// </summary>
    public int AgregarCandidatos(string pantallaId, string capturaId, IEnumerable<(string? Nombre, string? Seccion, Ubicacion? Ubicacion)> candidatos, Func<string> nuevoId)
    {
        var s = Pantalla(pantallaId);
        var c = Captura(s, capturaId);
        var validos = candidatos.Select(x =>
        {
            if (string.IsNullOrWhiteSpace(x.Nombre))
                throw new ErrorDominio("Cada campo requiere un nombre y, si se indica, una ubicación válida.");
            return (Nombre: Texto.Requerido(x.Nombre, MaximoNombre, "Indica el nombre del campo."), Seccion: Texto.Opcional(x.Seccion, MaximoNombre), x.Ubicacion);
        }).ToList();
        static string Clave(string n, string g) => Texto.Normalizar(n) + "\n" + Texto.Normalizar(g);
        var conocidos = s.Campos.Where(f => f.CapturaId == c.Id).Select(f => Clave(f.Nombre, f.Seccion)).ToHashSet();
        var agregados = new List<CampoEntrada>();
        foreach (var v in validos)
            if (conocidos.Add(Clave(v.Nombre, v.Seccion)))
                agregados.Add(new CampoEntrada(nuevoId(), c.Id, v.Nombre, v.Seccion, v.Ubicacion, null, null, "", null));
        if (agregados.Count == 0) return 0;
        if (_e.Pantallas.Sum(p => p.Campos.Count) + agregados.Count > MaximoCampos) throw new ErrorDominio("Se alcanzó el máximo de campos.");
        Reemplazar(MarcarRevision(s with { Campos = s.Campos.Concat(agregados).ToList() }, c.Id));
        return agregados.Count;
    }

    /// <summary>
    /// «Confirmar captura» / «Confirmar pantalla»: marca la captura revisada. La última captura de una pantalla sin
    /// campos no se puede confirmar (botón deshabilitado en el prototipo).
    /// </summary>
    public void ConfirmarCaptura(string pantallaId, string capturaId)
    {
        var s = Pantalla(pantallaId);
        var c = Captura(s, capturaId);
        if (c.Revisada) return;
        var ultima = s.Capturas.All(x => x.Id == c.Id || x.Revisada);
        if (ultima && s.Campos.Count == 0) throw new ErrorDominio("Detecta las etiquetas o añade los campos.");
        Reemplazar(s with { Capturas = s.Capturas.Select(x => x.Id == c.Id ? x with { Revisada = true } : x).ToList() });
    }

    // ───────────── Verificación del llenado ─────────────

    public void Responder(string campoId, RespuestaLlenado respuesta)
    {
        ExigirInventario();
        if (!Enum.IsDefined(respuesta)) throw new ErrorDominio("Selecciona una respuesta válida.");
        CambiarCampo(campoId, f => respuesta == RespuestaLlenado.NoAplica
            ? f with { Clasificacion = ClasificacionCampo.NoAplica, Automatico = null }
            : f with { Clasificacion = ClasificacionCampo.Tiene, Automatico = respuesta == RespuestaLlenado.Si }, avance: true);
    }

    public void Observar(string campoId, string? observacion) =>
        CambiarCampo(campoId, f => f with { Observacion = Texto.Opcional(observacion, MaximoObservacion) }, avance: true);

    /// <summary>Adjunta (o sustituye) la evidencia del campo. Devuelve la evidencia anterior, que se libera.</summary>
    public IReadOnlyList<Guid> AdjuntarEvidencia(string campoId, EvidenciaCampo evidencia)
    {
        ExigirInventario();
        var (_, f) = Campo(campoId);
        CambiarCampo(campoId, x => x with { Evidencia = evidencia }, avance: true);
        return f.Evidencia is null ? [] : [f.Evidencia.Id];
    }

    public IReadOnlyList<Guid> QuitarEvidencia(string campoId)
    {
        var (_, f) = Campo(campoId);
        CambiarCampo(campoId, x => x with { Evidencia = null }, avance: true);
        return f.Evidencia is null ? [] : [f.Evidencia.Id];
    }

    /// <summary><c>go(target, id)</c>: solo etapas habilitadas; en verificación, el campo indicado.</summary>
    public void Navegar(int paso, string? campoId)
    {
        if (!Permitido(paso)) throw new ErrorDominio("Completa la etapa anterior para continuar.");
        if (campoId is not null && Entradas().All(x => x.Campo.Id != campoId)) throw new ErrorDominio("El campo no existe.");
        _e = _e with { Paso = paso, CampoActual = campoId ?? _e.CampoActual };
    }

    /// <summary>
    /// «Reiniciar evaluación»: borra respuestas, observaciones y evidencias y desconfirma las capturas; conserva el
    /// inventario. Devuelve las evidencias liberadas.
    /// </summary>
    public IReadOnlyList<Guid> Reiniciar()
    {
        var liberadas = _e.Pantallas.SelectMany(s => s.Campos).Where(f => f.Evidencia is not null).Select(f => f.Evidencia!.Id).ToList();
        _e = _e with
        {
            Pantallas = _e.Pantallas.Select(s => s with
            {
                Capturas = s.Capturas.Select(c => c with { Revisada = false }).ToList(),
                Campos = s.Campos.Select(f => f with { Clasificacion = null, Automatico = null, Observacion = "", Evidencia = null }).ToList()
            }).ToList(),
            Paso = PasoInventario,
            CampoActual = null
        };
        return liberadas;
    }

    // ───────────── Auxiliares ─────────────

    private void ExigirInventario()
    {
        if (!InventarioListo) throw new ErrorDominio("Confirma todas las pantallas del inventario antes de verificar el llenado.");
    }

    private PantallaEntrada Pantalla(string id) =>
        _e.Pantallas.FirstOrDefault(s => s.Id == id) ?? throw new ErrorDominio("La pantalla no existe.");

    private static CapturaPantalla Captura(PantallaEntrada s, string id) =>
        s.Capturas.FirstOrDefault(c => c.Id == id) ?? throw new ErrorDominio("La captura no existe.");

    private (PantallaEntrada Pantalla, CampoEntrada Campo) Campo(string id)
    {
        foreach (var s in _e.Pantallas)
            if (s.Campos.FirstOrDefault(f => f.Id == id) is { } f) return (s, f);
        throw new ErrorDominio("El campo no existe.");
    }

    private void CambiarCampo(string campoId, Func<CampoEntrada, CampoEntrada> cambio, bool avance)
    {
        var (s, f) = Campo(campoId);
        Reemplazar(s with { Campos = s.Campos.Select(x => x.Id == f.Id ? cambio(x) : x).ToList() }, inventario: !avance);
        _e = _e with { CampoActual = campoId };
    }

    /// <summary><c>markForReview</c>: la captura vuelve a «sin revisar» (y la pantalla deja de estar confirmada).</summary>
    private static PantallaEntrada MarcarRevision(PantallaEntrada s, string capturaId) =>
        s with { Capturas = s.Capturas.Select(c => c.Id == capturaId ? c with { Revisada = false } : c).ToList() };

    private void Reemplazar(PantallaEntrada pantalla, bool inventario = true)
    {
        _e = _e with
        {
            Pantallas = _e.Pantallas.Select(s => s.Id == pantalla.Id ? pantalla : s).ToList(),
            Modificado = _e.Modificado || inventario
        };
        // Si el inventario deja de estar listo, la etapa actual retrocede a una permitida.
        if (!Permitido(_e.Paso)) _e = _e with { Paso = Enumerable.Range(0, PasoResultados + 1).Last(Permitido) };
    }

    private static string NombreCaptura(string? nombre)
    {
        var n = Texto.Opcional(nombre, MaximoNombre);
        return n.Length == 0 ? "Captura" : n;
    }
}
