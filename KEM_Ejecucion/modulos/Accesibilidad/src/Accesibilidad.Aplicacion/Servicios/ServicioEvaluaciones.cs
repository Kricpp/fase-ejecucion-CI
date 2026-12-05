using System.Security.Cryptography;
using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Evaluaciones;
using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Aplicacion.Reportes;
using Accesibilidad.Dominio;
using Microsoft.Extensions.Logging;

namespace Accesibilidad.Aplicacion.Servicios;

/// <summary>Casos de uso de la evaluación. Valida reglas del dominio y delega las fórmulas a CalculadorMetricas.</summary>
public sealed class ServicioEvaluaciones
{
    public const string OrigenImportado = "ImportadoJson";
    public const string OrigenManual = "Manual";

    /// <summary>El formulario ya no pide evaluador: la columna se rellena con este valor.</summary>
    public const string EvaluadorAnonimo = "Anónimo";

    public const int MaxUsuarioAmbiente = 200;
    public const int MaxContrasenaAmbiente = 200;
    private const int MaxContrasenaCifrada = 500;

    /// <summary>Límites de la edición de una función (Funciones › Editar).</summary>
    public const int MaxNombreEditado = 80;
    public const int MaxDescripcionEditada = 300;

    private readonly IRepositorioEvaluaciones _repositorio;
    private readonly ICatalogoCriterios _catalogo;
    private readonly IFuentesFunciones _fuenteFunciones;
    private readonly CalculadorMetricas _calculador;
    private readonly GeneradorReporte _generadorReporte;
    private readonly ValidadorEvidencia _validadorEvidencia;
    private readonly TimeProvider _reloj;
    private readonly IProtectorCredenciales _protector;
    private readonly ILogger<ServicioEvaluaciones> _log;

    public ServicioEvaluaciones(
        IRepositorioEvaluaciones repositorio,
        ICatalogoCriterios catalogo,
        IFuentesFunciones fuenteFunciones,
        CalculadorMetricas calculador,
        GeneradorReporte generadorReporte,
        ValidadorEvidencia validadorEvidencia,
        TimeProvider reloj,
        IProtectorCredenciales protector,
        ILogger<ServicioEvaluaciones> log)
    {
        _repositorio = repositorio;
        _catalogo = catalogo;
        _fuenteFunciones = fuenteFunciones;
        _calculador = calculador;
        _generadorReporte = generadorReporte;
        _validadorEvidencia = validadorEvidencia;
        _reloj = reloj;
        _protector = protector;
        _log = log;
    }

    private DateTime Ahora => _reloj.GetUtcNow().UtcDateTime;

    public async Task<Resultado<EvaluacionDto>> CrearAsync(CrearEvaluacionSolicitud s, CancellationToken ct)
    {
        var errores = new Errores();
        if (string.IsNullOrWhiteSpace(s.Sistema)) errores.Agregar("sistema", "El sistema evaluado es obligatorio.");
        NivelWcag nivel = default;
        var objetivoDeclarado = ObjetivoEvaluacion.Medio;
        try
        {
            (nivel, objetivoDeclarado) = ObjetivoEvaluacion.MapearObjetivoSeleccionado(s.NivelObjetivo);
        }
        catch (ArgumentException)
        {
            errores.Agregar("nivelObjetivo",
                $"El nivel objetivo es obligatorio y debe ser {string.Join(", ", ObjetivoEvaluacion.Valores)} (D4).");
        }
        var hayUrl = !string.IsNullOrWhiteSpace(s.UrlAmbiente);
        if (hayUrl && !(Uri.TryCreate(s.UrlAmbiente, UriKind.Absolute, out var url) && url.Scheme is "http" or "https"))
            errores.Agregar("urlAmbiente", "La URL del ambiente debe ser absoluta (http o https).");

        // Los mensajes nunca repiten el valor de las credenciales.
        var usuario = string.IsNullOrWhiteSpace(s.UsuarioAmbientePrueba) ? null : s.UsuarioAmbientePrueba.Trim();
        var contrasena = string.IsNullOrEmpty(s.ContrasenaAmbientePrueba) ? null : s.ContrasenaAmbientePrueba;
        if ((usuario is not null || contrasena is not null) && !hayUrl)
            errores.Agregar("urlAmbiente", "Las credenciales del ambiente requieren la URL del ambiente de prueba.");
        if (usuario?.Length > MaxUsuarioAmbiente)
            errores.Agregar("usuarioAmbientePrueba", $"El usuario admite hasta {MaxUsuarioAmbiente} caracteres.");
        if (contrasena?.Length > MaxContrasenaAmbiente)
            errores.Agregar("contrasenaAmbientePrueba", $"La contraseña admite hasta {MaxContrasenaAmbiente} caracteres.");

        var perfiles = new List<PerfilDiscapacidad>();
        if (s.PerfilesEvaluados is null || s.PerfilesEvaluados.Count == 0)
            errores.Agregar("perfilesEvaluados", "Debe elegir al menos un perfil: " + TextoDominio.Valores<PerfilDiscapacidad>() + ".");
        else
            foreach (var texto in s.PerfilesEvaluados)
            {
                if (!TextoDominio.TryPerfil(texto, out var p))
                    errores.Agregar("perfilesEvaluados", $"Perfil desconocido '{texto}'. Valores: {TextoDominio.Valores<PerfilDiscapacidad>()}.");
                else if (!perfiles.Contains(p)) perfiles.Add(p);
            }

        var cifrada = contrasena is null || errores.Hay ? null : _protector.Proteger(contrasena);
        if (cifrada?.Length > MaxContrasenaCifrada)
            errores.Agregar("contrasenaAmbientePrueba", "La contraseña es demasiado larga para guardarse cifrada.");

        if (errores.Hay) return Resultado<EvaluacionDto>.Invalido("La evaluación no es válida.", errores.ComoDiccionario());

        var evaluacion = new Evaluacion
        {
            Id = Guid.NewGuid(),
            Sistema = s.Sistema!.Trim(),
            UrlAmbiente = s.UrlAmbiente?.Trim() ?? string.Empty,
            Fecha = Ahora,
            Evaluador = EvaluadorAnonimo,
            DocumentoOrigen = string.Empty, // el documento se sube en "Agregar funciones"
            NivelObjetivo = nivel,
            ObjetivoDeclarado = objetivoDeclarado,
            UsuarioAmbientePrueba = usuario,
            ContrasenaAmbientePruebaCifrada = cifrada,
            PerfilesEvaluados = perfiles,
        };
        await _repositorio.AgregarAsync(evaluacion, ct);
        await _repositorio.GuardarCambiosAsync(ct);
        _log.LogInformation(
            "Evaluación {EvaluacionId} creada: objetivo {ObjetivoDeclarado} (nivel {NivelObjetivo}); usuario del ambiente: {TieneUsuario}; contraseña del ambiente: {TieneContrasena}.",
            evaluacion.Id, objetivoDeclarado, nivel, usuario is not null, cifrada is not null);
        return Resultado<EvaluacionDto>.Ok(EvaluacionDto.Desde(evaluacion));
    }

    public async Task<Resultado<EvaluacionDto>> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        return e is null ? NoExiste<EvaluacionDto>(id) : Resultado<EvaluacionDto>.Ok(EvaluacionDto.Desde(e));
    }

    /// <summary>
    /// Diagnóstico interno (el controlador lo expone solo en Development): descifra la contraseña para comprobar que
    /// se puede, pero devuelve solo su longitud. Registra el acceso sin la contraseña.
    /// </summary>
    public async Task<Resultado<DiagnosticoCredencialesDto>> DiagnosticarCredencialesAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<DiagnosticoCredencialesDto>(id);

        bool? descifrado = null;
        int? longitud = null;
        if (e.ContrasenaAmbientePruebaCifrada is { } cifrada)
        {
            try
            {
                longitud = _protector.Desproteger(cifrada).Length;
                descifrado = true;
            }
            catch (CryptographicException)
            {
                descifrado = false;
            }
        }
        _log.LogWarning(
            "Acceso al diagnóstico de credenciales de la evaluación {EvaluacionId}: usuario {TieneUsuario}, contraseña {TieneContrasena}, descifrado {Descifrado}.",
            id, e.UsuarioAmbientePrueba is not null, e.ContrasenaAmbientePruebaCifrada is not null, descifrado);
        return Resultado<DiagnosticoCredencialesDto>.Ok(new DiagnosticoCredencialesDto(
            e.UsuarioAmbientePrueba, e.ContrasenaAmbientePruebaCifrada is not null, descifrado, longitud));
    }

    /// <summary>Importa funciones e idiomas requeridos desde el contrato JSON (sección 7).</summary>
    public async Task<Resultado<ResultadoImportacionDto>> ImportarFuncionesAsync(
        Guid id, ImportacionFuncionesSolicitud solicitud, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<ResultadoImportacionDto>(id);

        var lectura = _fuenteFunciones.Validar(solicitud);
        if (!lectura.EsValido)
            return Resultado<ResultadoImportacionDto>.Invalido(
                "El archivo de funciones no cumple el contrato.",
                new Dictionary<string, string[]> { ["contrato"] = lectura.Errores.ToArray() });

        var contrato = lectura.Contrato!;
        if (contrato.EvaluacionId != id)
            return Resultado<ResultadoImportacionDto>.Invalido(
                "El contrato pertenece a otra evaluación.",
                new Dictionary<string, string[]> { ["evaluacionId"] = new[] { $"Se esperaba {id} y llegó {contrato.EvaluacionId}." } });

        var repetidas = contrato.Funciones.Select(f => f.Id).Where(fid => e.Funciones.Any(x => x.Id == fid)).ToList();
        if (repetidas.Count > 0)
            return Resultado<ResultadoImportacionDto>.Conflicto(
                "Algunas funciones ya existen en la evaluación; no se importó nada.",
                new Dictionary<string, string[]> { ["funciones"] = repetidas.Select(r => $"La función '{r}' ya existe.").ToArray() });

        var nuevas = contrato.Funciones.Select(f => new Funcion
        {
            Id = f.Id,
            EvaluacionId = id,
            Nombre = f.Nombre,
            Descripcion = f.Descripcion,
            PaginaFuente = f.PaginaFuente,
            Estado = f.Estado,
            Origen = OrigenImportado,
        }).ToList();
        e.Funciones.AddRange(nuevas);

        foreach (var codigo in contrato.IdiomasRequeridos)
        {
            var existente = e.Idiomas.FirstOrDefault(i => i.Codigo == codigo);
            if (existente is null)
                e.Idiomas.Add(new IdiomaEvaluado { EvaluacionId = id, Codigo = codigo, Requerido = true, Fuente = OrigenImportado });
            else
                existente.Requerido = true;
        }

        await _repositorio.GuardarCambiosAsync(ct);
        return Resultado<ResultadoImportacionDto>.Ok(new ResultadoImportacionDto(
            nuevas.Count, contrato.IdiomasRequeridos.Count,
            nuevas.Select(f => FuncionDto.Desde(f)).ToList()));
    }

    /// <summary>El evaluador agrega una función que el SRS no propuso (Estado = Agregada).</summary>
    public async Task<Resultado<FuncionDto>> AgregarFuncionAsync(Guid id, AgregarFuncionSolicitud s, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<FuncionDto>(id);

        var errores = new Errores();
        if (string.IsNullOrWhiteSpace(s.Id) || !Formatos.IdFuncion().IsMatch(s.Id))
            errores.Agregar("id", "El id es obligatorio: 1 a 50 caracteres entre letras, dígitos, '.', '-' o '_'.");
        if (string.IsNullOrWhiteSpace(s.Nombre)) errores.Agregar("nombre", "El nombre es obligatorio.");
        if (errores.Hay) return Resultado<FuncionDto>.Invalido("La función no es válida.", errores.ComoDiccionario());
        if (e.Funciones.Any(f => f.Id == s.Id)) return Resultado<FuncionDto>.Conflicto($"La función '{s.Id}' ya existe.");

        var f = new Funcion
        {
            Id = s.Id!,
            EvaluacionId = id,
            Nombre = s.Nombre!.Trim(),
            Descripcion = s.Descripcion?.Trim() ?? string.Empty,
            PaginaFuente = null, // el alta manual ya no la pide
            Estado = EstadoFuncion.Agregada,
            Origen = OrigenManual,
        };
        e.Funciones.Add(f);
        await _repositorio.GuardarCambiosAsync(ct);
        return Resultado<FuncionDto>.Ok(FuncionDto.Desde(f));
    }

    /// <summary>Confirmar, editar o descartar una función (Ficha › "Pasos del flujo", paso 3).</summary>
    public async Task<Resultado<FuncionDto>> ActualizarFuncionAsync(
        Guid id, string funcionId, ActualizarFuncionSolicitud s, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<FuncionDto>(id);
        var f = e.Funciones.FirstOrDefault(x => x.Id == funcionId);
        if (f is null) return Resultado<FuncionDto>.NoEncontrado($"La función '{funcionId}' no existe en la evaluación.");

        switch (TextoDominio.Normalizar(s.Accion ?? string.Empty))
        {
            case "confirmar":
                f.Estado = EstadoFuncion.Confirmada;
                break;
            case "descartar":
                // Las respuestas de una función descartada se conservan, pero quedan fuera de F (sección 8).
                f.Estado = EstadoFuncion.Descartada;
                break;
            case "editar":
                if (s.Nombre is null && s.Descripcion is null && s.PaginaFuente is null)
                    return Resultado<FuncionDto>.Invalido("Nada que editar.",
                        new Dictionary<string, string[]> { ["accion"] = new[] { "Editar requiere nombre, descripcion o paginaFuente." } });
                var errores = new Errores();
                if (s.Nombre is not null && string.IsNullOrWhiteSpace(s.Nombre))
                    errores.Agregar("nombre", "El nombre de la función es obligatorio y no puede ser solo espacios.");
                else if (s.Nombre?.Trim().Length > MaxNombreEditado)
                    errores.Agregar("nombre", $"El nombre admite hasta {MaxNombreEditado} caracteres.");
                if (s.Descripcion?.Trim().Length > MaxDescripcionEditada)
                    errores.Agregar("descripcion", $"La descripción admite hasta {MaxDescripcionEditada} caracteres.");
                if (errores.Hay) return Resultado<FuncionDto>.Invalido("La función no es válida.", errores.ComoDiccionario());

                // Editar no cambia el id ni el estado, ni toca las respuestas de la matriz (van por id).
                if (s.Nombre is not null) f.Nombre = s.Nombre.Trim();
                if (s.Descripcion is not null) f.Descripcion = s.Descripcion.Trim();
                if (s.PaginaFuente is not null) f.PaginaFuente = s.PaginaFuente.Trim();
                f.FechaUltimaEdicion = Ahora;
                break;
            default:
                return Resultado<FuncionDto>.Invalido("Acción no válida.",
                    new Dictionary<string, string[]> { ["accion"] = new[] { "Use Confirmar, Editar o Descartar." } });
        }

        await _repositorio.GuardarCambiosAsync(ct);
        return Resultado<FuncionDto>.Ok(FuncionDto.Desde(f));
    }

    /// <summary>
    /// Registra un lote de respuestas de forma atómica: si un elemento es inválido no se guarda ninguno.
    /// Reglas: una respuesta por par (D2); criterio dentro de NivelObjetivo (D4); criterio de al menos un
    /// perfil evaluado (sección 5).
    /// </summary>
    public async Task<Resultado<ResultadoLoteRespuestasDto>> RegistrarRespuestasAsync(
        Guid id, LoteRespuestasSolicitud lote, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<ResultadoLoteRespuestasDto>(id);

        var errores = new Errores();
        if (lote.Respuestas is null || lote.Respuestas.Count == 0)
        {
            errores.Agregar("respuestas", "El lote está vacío.");
            return Resultado<ResultadoLoteRespuestasDto>.Invalido("El lote de respuestas no es válido.", errores.ComoDiccionario());
        }

        var validas = new List<(Funcion f, Criterio c, ValorRespuesta v, RespuestaSolicitud s)>();
        var vistos = new HashSet<(string, string)>();
        for (var i = 0; i < lote.Respuestas.Count; i++)
        {
            var s = lote.Respuestas[i];
            var campo = $"respuestas[{i}]";
            var f = e.Funciones.FirstOrDefault(x => x.Id == s.FuncionId);
            var c = s.CriterioId is null ? null : _catalogo.Buscar(s.CriterioId.Trim());
            var ok = true;

            if (f is null) { errores.Agregar($"{campo}.funcionId", $"La función '{s.FuncionId}' no existe en la evaluación."); ok = false; }
            else if (f.Estado == EstadoFuncion.Descartada) { errores.Agregar($"{campo}.funcionId", $"La función '{f.Id}' está descartada."); ok = false; }

            if (c is null) { errores.Agregar($"{campo}.criterioId", $"El criterio '{s.CriterioId}' no está en el catálogo."); ok = false; }
            else
            {
                if (!c.EstaDentroDe(e.NivelObjetivo))
                {
                    errores.Agregar($"{campo}.criterioId",
                        $"El criterio {c.Id} es de nivel {c.Nivel}, superior al nivel objetivo {e.NivelObjetivo} (D4).");
                    ok = false;
                }
                if (!c.PerteneceAAlguno(e.PerfilesEvaluados))
                {
                    errores.Agregar($"{campo}.criterioId",
                        $"El criterio {c.Id} ({string.Join(", ", c.Perfiles)}) no pertenece a ningún perfil evaluado ({string.Join(", ", e.PerfilesEvaluados)}).");
                    ok = false;
                }
            }

            if (!TextoDominio.TryValor(s.Valor, out var valor))
            {
                errores.Agregar($"{campo}.valor", $"Valor '{s.Valor}' no válido. Valores: {TextoDominio.Valores<ValorRespuesta>()} (D3).");
                ok = false;
            }

            if (s.Evidencia is not null && _validadorEvidencia.Validar(s.Evidencia) is { } errorEvidencia)
            {
                errores.Agregar($"{campo}.evidencia", errorEvidencia);
                ok = false;
            }

            if (f is not null && c is not null && !vistos.Add((f.Id, c.Id)))
            {
                errores.Agregar(campo, $"El par ({f.Id}, {c.Id}) aparece más de una vez en el lote (D2).");
                ok = false;
            }

            if (ok) validas.Add((f!, c!, valor, s));
        }

        if (errores.Hay)
            return Resultado<ResultadoLoteRespuestasDto>.Invalido("El lote de respuestas no es válido; no se guardó ninguna.", errores.ComoDiccionario());

        int nuevas = 0, actualizadas = 0;
        var ahora = Ahora;
        foreach (var (f, c, valor, s) in validas)
        {
            var r = e.Respuestas.FirstOrDefault(x => x.FuncionId == f.Id && x.CriterioId == c.Id);
            if (r is null)
            {
                r = new Respuesta { EvaluacionId = id, FuncionId = f.Id, CriterioId = c.Id };
                e.Respuestas.Add(r);
                nuevas++;
            }
            else actualizadas++;

            r.Valor = valor;
            r.Observacion = string.IsNullOrWhiteSpace(s.Observacion) ? null : s.Observacion.Trim();
            r.RutaEvidencia = s.Evidencia?.Trim();
            r.FechaRegistro = ahora;
        }

        await _repositorio.GuardarCambiosAsync(ct);
        return Resultado<ResultadoLoteRespuestasDto>.Ok(new ResultadoLoteRespuestasDto(nuevas, actualizadas));
    }

    /// <summary>Reemplaza la lista de idiomas de la evaluación (Fuente = "Manual").</summary>
    public async Task<Resultado<IReadOnlyList<IdiomaDto>>> ActualizarIdiomasAsync(
        Guid id, LoteIdiomasSolicitud s, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<IReadOnlyList<IdiomaDto>>(id);

        var errores = new Errores();
        var lista = s.Idiomas ?? new List<IdiomaSolicitud>();
        var codigos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < lista.Count; i++)
        {
            var codigo = lista[i].Codigo?.Trim();
            if (string.IsNullOrEmpty(codigo) || !Formatos.CodigoIdioma().IsMatch(codigo))
                errores.Agregar($"idiomas[{i}].codigo", $"Código de idioma '{lista[i].Codigo}' no válido (ej.: es, en, pt-BR).");
            else if (!codigos.Add(codigo))
                errores.Agregar($"idiomas[{i}].codigo", $"El idioma '{codigo}' está repetido.");
        }
        if (errores.Hay) return Resultado<IReadOnlyList<IdiomaDto>>.Invalido("La lista de idiomas no es válida.", errores.ComoDiccionario());

        // Reemplazo completo, actualizando en sitio los que ya existen (misma clave EvaluacionId + Codigo).
        var nuevos = lista.Select(i => (codigo: Formatos.NormalizarIdioma(i.Codigo!), i.Requerido, i.Implementado)).ToList();
        e.Idiomas.RemoveAll(x => nuevos.All(n => n.codigo != x.Codigo));
        foreach (var n in nuevos)
        {
            var existente = e.Idiomas.FirstOrDefault(x => x.Codigo == n.codigo);
            if (existente is null)
            {
                existente = new IdiomaEvaluado { EvaluacionId = id, Codigo = n.codigo };
                e.Idiomas.Add(existente);
            }
            existente.Requerido = n.Requerido;
            existente.Implementado = n.Implementado;
            existente.Fuente = OrigenManual;
        }

        await _repositorio.GuardarCambiosAsync(ct);
        return Resultado<IReadOnlyList<IdiomaDto>>.Ok(
            e.Idiomas.OrderBy(i => i.Codigo).Select(i => new IdiomaDto(i.Codigo, i.Requerido, i.Implementado, i.Fuente)).ToList());
    }

    public async Task<Resultado<PendientesDto>> ObtenerPendientesAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<PendientesDto>(id);
        var pendientes = _calculador.ObtenerPendientes(e);
        return Resultado<PendientesDto>.Ok(new PendientesDto(id, e.NivelObjetivo, pendientes.Count, pendientes));
    }

    public async Task<Resultado<ResultadoMetricas>> CalcularResultadosAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<ResultadoMetricas>(id);
        var calculo = _calculador.Calcular(e);
        return calculo.TienePendientes
            ? Resultado<ResultadoMetricas>.ConPendientes(calculo.Pendientes)
            : Resultado<ResultadoMetricas>.Ok(ConObjetivo(e, calculo.Metricas!));
    }

    public async Task<Resultado<ReporteEvaluacion>> GenerarReporteAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null) return NoExiste<ReporteEvaluacion>(id);
        var calculo = _calculador.Calcular(e);
        return calculo.TienePendientes
            ? Resultado<ReporteEvaluacion>.ConPendientes(calculo.Pendientes)
            : Resultado<ReporteEvaluacion>.Ok(ConObjetivo(e, _generadorReporte.Generar(e, calculo.Metricas!)));
    }

    // Objetivo declarado vs. resultado: se agrega a la salida ya calculada; el cálculo (D7) no cambia.
    private static ResultadoMetricas ConObjetivo(Evaluacion e, ResultadoMetricas m) => m with
    {
        ObjetivoDeclarado = e.ObjetivoDeclarado,
        Perfiles = m.Perfiles.Select(p => p with
        {
            ComparacionObjetivo = ObjetivoEvaluacion.Comparar(e.ObjetivoDeclarado, e.NivelObjetivo, p.Rango, p.RangoEtiqueta),
        }).ToList(),
    };

    private static ReporteEvaluacion ConObjetivo(Evaluacion e, ReporteEvaluacion r) => r with
    {
        Evaluacion = r.Evaluacion with { ObjetivoDeclarado = e.ObjetivoDeclarado, NivelObjetivoWcag = e.NivelObjetivo },
        Perfiles = r.Perfiles.Select(p => p with
        {
            ComparacionObjetivo = ObjetivoEvaluacion.Comparar(e.ObjetivoDeclarado, e.NivelObjetivo, p.Rango, p.RangoEtiqueta),
        }).ToList(),
    };

    private static Resultado<T> NoExiste<T>(Guid id) => Resultado<T>.NoEncontrado($"La evaluación {id} no existe.");
}
