# Actualización exclusiva ULe-4-S

22 pasos, cuatro tareas. Cada paso dispone de imagen local o referencia directa a imagen real verificada del manual de soporte. No se han podido descargar los ocho recursos remotos desde ChatGPT; descargar una sola vez en el equipo local antes de integrar. No usar OCR ni IA. Las referencias de menú, fila de producto y guardado son comunes a las variantes de venta o compra; no prueban su ejecución en Plazafer. La captura de entrega diferida muestra el selector con inmediata seleccionada: orienta dónde cambiarlo, no demuestra el estado posterior. Validar en QA.

## Integración
- Mantener alcance.json y ayudas-por-paso.json como fuente precargada, adaptar al DTO actual. Asociar por identificador de paso.
- Ejecutar descargar-imagenes.ps1 desde esta carpeta para copiar las ocho imágenes del soporte a imagenes/. Si falla alguna descarga, informar y no inventar una captura. Las imágenes remotas se pueden visualizar por URL directa si está permitido.
- Mostrar dentro de KEM solo texto e imágenes del paso actual, no el manual entero. No mostrar soluciones al participante antes de pedir ayuda. Registrar uso de ayuda una vez por paso, persistirlo y bloquear clasificación sin ayuda. No asumir que el paso se completó por consultar ayuda. Mantener la fórmula existente.
- Mantener respuestas y datos previos; para una evaluación iniciada aplicar cambios de alcance con confirmación.
- Verificar los 22 diálogos y sus imágenes, compilación y pruebas. No modificar otras métricas.
