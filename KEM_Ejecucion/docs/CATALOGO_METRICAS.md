# Catálogo de métricas — versión 2026.12-inc8 (historial en `CatalogoMetricasEstatico.Historial`, D-32)

Adaptador: `src/KEM.Infraestructura/Catalogo/CatalogoMetricasEstatico.cs`.
Característica **Usabilidad** (ISO/IEC 25010:2011); medidas ISO/IEC 25023:2016. IDs y nombres ISO verificados contra
`Documentacion/ISO_IEC_25023_2016(en) (2).pdf`. Nombres en español, fórmulas e indicaciones copiados de los prototipos.
Disponibilidad «Implementada»: **ULe-1-G y UAp-1-G** (incremento 3) **ULe-2-S** y **ULe-4-S** (incremento 4) **UOp-4-S**, **UOp-5-S**, **UOp-6-S** y **UOp-7-S** (incremento 5) **UOp-8-S** y **UOp-9-S** (incremento 6) **UAp-2-S**, **UAp-3-S**, **ULe-3-S**, **UOp-1-G**, **UOp-2-G** y **UIn-1-S** (incremento 7). **UOp-3-S** (2026.12-inc8). Las 17 métricas tienen prototipo e implementación .NET.

Inventario real: **10 prototipos HTML** (el entregable menciona 11 pero enumera 10; la carpeta `Aesthetics` está vacía). Desde 2026.12-inc8: 17 prototipos, uno por métrica.

| Subcaracterística | ID | Nombre | Prototipo | Fórmula registrada | Disponibilidad |
|---|---|---|---|---|---|
| Reconocimiento de la adecuación | UAp-1-G | Completitud de la descripción | AR_M1 | X = A/B (A: funciones descritas en el SRS; B: funciones existentes) · A-01 | **Implementada v1** |
| | UAp-2-S | Cobertura de demostraciones | UAp-2-S_Demonstration_Coverage_SIGES (2) | X = A / B | **Implementada v1** (inc. 7) |
| | UAp-3-S | Claridad de los puntos de entrada | UAp-3-S_Entry_Point_SIGES | X = A / B | **Implementada v1** (inc. 7) |
| Capacidad de aprendizaje | ULe-1-G | Completitud de la documentación de usuario | L_M1 | X = A/B (confirmada por la autora) | **Implementada v1** |
| | ULe-2-S | Valores predeterminados de entrada | L_M2 ¹ | X = A / B (A: campos «tiene» con llenado automático verificado; B: «tiene» + «no tiene, pero debería»; B = 0 → No aplica) | **Implementada v1** |
| | ULe-3-S | Comprensibilidad de los mensajes de error | ULe-3-S_Error_Messages_Understandability | X = A / B | **Implementada v1** (inc. 7) |
| | ULe-4-S | Interfaz autoexplicativa | L_M4 | X = A / B (A: pasos completados sin ayuda; B: pasos de las tareas seleccionadas; proporción con 2 decimales, como el prototipo) | **Implementada v1** |
| Operabilidad | UOp-1-G | Consistencia operativa | UOp-1-G_Operational_Consistency | X = 1 − A / B | **Implementada v1** (inc. 7) |
| | UOp-2-G | Claridad de los mensajes | M2_Message_Clarity | X = A / B | **Implementada v1** (inc. 7) |
| | UOp-3-S | Personalización funcional | UOp-3-S_Functional_Customizability | X = A / B | **Implementada v1** (2026.12-inc8) |
| | UOp-4-S | User interface customizability | M4 | X = A / B (A: pantallas «Es personalizable»; B: A + «No es personalizable, pero debería serlo»; B = 0 → No aplica; unidad: pantalla, M-02) | **Implementada v1** |
| | UOp-5-S | Monitoreo del estado de funciones | M5 | X = A / B (A: funciones marcadas Sí; B: funciones registradas que necesitan monitoreo) | **Implementada v1** |
| | UOp-6-S | Capacidad de deshacer | M6 | X = A / B (A: tareas que permiten deshacer o piden confirmación; B: A + tareas sin ninguna opción que deberían tenerla; B = 0 → No aplica) | **Implementada v1** |
| | UOp-7-S | Categorización comprensible | M7 | X = A / B (A: estructuras familiares y convenientes; B: total de estructuras) | **Implementada v1** |
| | UOp-8-S | Consistencia de la apariencia | M8 | X = 1 − A/B (A: pantallas discordantes; B: pantallas en grupos de comparación) | **Implementada v1** |
| | UOp-9-S | Soporte de dispositivos de entrada | M9 ² | X = A / B (A: funciones revisadas con ≥ 1 forma soportada y ninguna faltante; B: funciones del alcance) | **Implementada v1** |
| Estética de la interfaz de usuario | UIn-1-S | Estética de la interfaz | A1_Estetica_CALISTA_Flota | X = A / B | **Implementada v1** (inc. 7; umbral P-I7-01) |

¹ El ID no aparece en el HTML de L_M2; proviene de la especificación y la ISO.
² El HTML se identifica como «Métrica 9»; el ID proviene de la especificación y la ISO.

Notas:
- Las métricas sin prototipo usan el nombre ISO en inglés (no se traduce para no inventar textos).
- «Estética de la interfaz de usuario» (ISO: *User interface aesthetics*, id interno `Aesthetics`): la ISO 25023 solo
  define UIn-1-S; el catálogo puede ampliarse cuando lleguen prototipos o una decisión metodológica.
- La fórmula del catálogo es informativa; los cálculos de las métricas implementadas viven en el Dominio
  (`ResultadoProporcion`).
- UOp-4-S: implementada con la unidad del prototipo (pantalla; M-02 abierto, A-05); capturas reemplazables en `datos-demostracion/UOp-4-S/imagenes/`.
