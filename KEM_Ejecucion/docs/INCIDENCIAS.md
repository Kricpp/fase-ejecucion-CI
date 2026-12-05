# Registro de incidencias — KEM · Fase de ejecución

## I-01 · Posible contaminación de estado entre ULe-1-G y UAp-1-G

| Campo | Valor |
|---|---|
| Detectada | Retest del incremento 3 (informe de la autora: «Correcciones funcionales y retesting del incremento 3») |
| Estado | **Corregida** (2026-12-04) · pendiente de validación de la autora |
| Severidad | Alta: el panel podía mostrar un estado de una métrica que no correspondía a su contenido |
| Decisión | D-29 |

### Reproducción (antes de corregir)
1. **Navegador** (ejecución sintética `01a242e4…`): ambas métricas en «Revisar» con funciones de **igual nombre** y
   respuestas/observaciones opuestas; tres idas y vueltas ULe ↔ UAp. Cada métrica mostró solo lo suyo: el estado en
   memoria y la navegación **no** mezclaban datos.
2. **Base de datos** (consultas de solo lectura): `EvaluacionesRevisionFunciones` (PK ejecución+métrica),
   `FuncionesInventario` (Id propio + FK compuesta) y `Evidencias` (por ejecución+métrica) estaban aisladas. En la
   ejecución de la autora `01a242cd…` los datos de cada métrica eran coherentes.
3. **Concurrencia** (sonda sintética contra la API, 40 ejecuciones): acciones casi simultáneas en ULe y UAp →
   **1 de 40** ejecuciones con el panel distinto del contenido real (UAp «En progreso» tras su reinicio, porque la
   operación de ULe reescribió el avance de UAp). Además, dos primeras escrituras simultáneas de la misma métrica
   producían **HTTP 500** (`23505` clave duplicada en `EvaluacionesRevisionFunciones`).
4. **Interfaz**: con clics rápidos, una acción enviada mientras otra estaba en curso se **descartaba** sin aviso
   (3 de 4 verificaciones guardadas); una observación escrita en ese intervalo podía perderse.

### Qué se compartía y causa raíz
- Compartido legítimamente: origen del inventario de demostración (mismos nombres sintéticos), componentes visuales,
  lectura de documentos, servicios de persistencia y cálculo. Nada de esto mezclaba datos.
- **Causa raíz:** `ServicioRevisionFunciones.SincronizarProgresoAsync` guardaba la **ejecución completa** con
  `IRepositorioEjecuciones.ActualizarAsync`, cuyo `Copiar` eliminaba y reescribía **todas** las filas de
  `ProgresoMetricas` a partir de la copia leída al inicio de la solicitud. Una operación de ULe-1-G que empezaba antes
  y terminaba después de una de UAp-1-G restauraba el avance antiguo de UAp-1-G (o lo borraba), y viceversa
  (*lost update* entre métricas). Las operaciones no eran atómicas (evidencia, evaluación y avance en `SaveChanges`
  separados) ni serializadas por métrica.
- Factores contribuyentes: alta concurrente sin bloqueo (23505); en la Web, descarte de acciones con `ocupado`, carga
  del flujo en cada render del contenedor y ausencia de `@key` por métrica.

### Corrección (sin duplicar componentes ni cambiar la arquitectura)
| Capa | Cambio |
|---|---|
| Aplicación (puertos) | `IRepositorioEjecuciones.GuardarProgresoMetricaAsync(ejecución, métrica, progreso?)`; nuevo puerto `ITransaccionesMetrica` |
| Aplicación (casos de uso) | `ModificarAsync` carga, modifica y guarda dentro de la transacción de (ejecución, métrica); el avance se guarda solo para esa métrica. `ServicioEjecuciones.RegistrarProgresoAsync` usa el mismo método |
| Infraestructura | `RepositorioEjecucionesEf`: `INSERT … ON CONFLICT` / `DELETE` de una fila; `ActualizarAsync` ya no toca el avance; la fecha de la ejecución solo avanza. `TransaccionesMetricaPostgreSql`: transacción + `pg_advisory_xact_lock(clave)` (SHA-256 de ejecución/métrica) |
| Web | `EjecucionMetrica.razor`: `@key` por ejecución/métrica y descarte de respuestas de navegación tardías. `FlujoRevisionFunciones.razor`: estado local reiniciado al cambiar de métrica, recarga solo si cambia la métrica, respuestas tardías descartadas, acciones **en cola** (`SemaphoreSlim`) en vez de descartadas |
| Esquema | Sin cambios para esta incidencia |

### Datos existentes
Consultas de solo lectura sobre `kem_ejecucion`: **no se encontraron registros afectados** en la ejecución de la
autora (`01a242cd…`: ULe-1-G 5 funciones, «En progreso»; UAp-1-G 4 funciones revisadas, «Evaluada»; ambos
coherentes con su contenido). La única divergencia observada se produjo en una ejecución sintética de la sonda, que
la reproducía a propósito. **No se modificó ni eliminó ningún registro.** Las ejecuciones sintéticas de diagnóstico
siguen en la base (P-10).

### Verificación
- Pruebas nuevas (`Integracion/AislamientoMetricasPruebas.cs`): CP-01…CP-08, operaciones concurrentes en ambas
  métricas (5 rondas, panel = contenido real, sin 500) y primeras escrituras concurrentes (sin 23505).
- Sonda de concurrencia original contra la API corregida: **0 de 40** divergencias; sin errores en el registro.
- Navegador: respuestas/observaciones opuestas en funciones de igual nombre; navegación interna (sin recarga) ULe ↔ UAp
  y recarga completa: cada métrica conserva solo lo suyo.

## I-02 · Identificadores cortos repetidos (prefijo de UUIDv7)

| Campo | Valor |
|---|---|
| Detectada | 2026-12-04, prueba de integración de UOp-8-S (dos «＋ Crear grupo» seguidos → 422 «Los grupos tienen identificadores repetidos.») |
| Estado | **Corregida** (2026-12-04) |
| Severidad | Media: impedía crear el segundo elemento si se creaba poco después del primero (UOp-4-S: ~65 s; UOp-7-S/UOp-8-S: ~0,25 s); en UOp-5-S podía producir funciones con id repetido |
| Causa raíz | `IGeneradorIds` devuelve UUIDv7, cuyos primeros 12 dígitos hexadecimales son la marca de tiempo; los procedimientos tomaban `ToString("N")[..n]` |
| Corrección | Sufijo aleatorio `[^n..]` en `ProcedimientoPersonalizacionInterfaz`, `ProcedimientoMonitoreoEstado`, `ProcedimientoCategorizacion`, `ProcedimientoConsistenciaApariencia`; `EvaluacionMonitoreoEstado.AgregarFuncion` rechaza ids repetidos |
| Datos existentes | Consulta de solo lectura (`BEGIN READ ONLY`) a `EstadosMetrica`: ningún id repetido; no se modificó ningún registro |
| Prueba | `ConsistenciaAparienciaApiPruebas` (dos grupos creados consecutivamente) |
