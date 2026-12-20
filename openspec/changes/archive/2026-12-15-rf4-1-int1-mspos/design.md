# Design: Validación Automática de Reglas Básicas de Elegibilidad (HU 4.1)

## Context

`MS-POS` ya formaliza el envío de postulaciones (HU 3.3), gestiona la revisión/subsanación documental en `EN_VERIFICACION` (HU 3.4), consulta convocatorias y políticas de programa en `MS-PRG` (`IConvocatoriasClient`, `IProgramasClient`, `ICatalogoAcademicoClient`) y becas activas en `MS-BEC` (`IBecasActivasClient`), todos configurados con timeout de 3 segundos (`ServiciosExternosOptions.TimeoutSegundos = 3`).

HU 4.1 conecta el motor automático de elegibilidad (`RF-04`) de forma síncrona dentro de la misma transacción del envío formal (`DEC-02`, `DEC-09`, `RN-POS-08`) con política *fail-closed* (`C8`).

## Goals / Non-Goals

**Goals:**
- Evaluar automáticamente 7 reglas excluyentes sobre datos estructurados sin OCR: `UNIVERSIDAD_CONVENIO_VIGENTE`, `CARRERA_ELEGIBLE`, `CONDICION_ACADEMICA`, `PROMEDIO_MINIMO`, `EDAD_RANGO`, `TOPE_INGRESO_FAMILIAR` y `NO_DOBLE_BENEFICIO` (`DEC-05`).
- Persistir el dictamen inmutable `VerificacionElegibilidad` con todos los `DetalleReglaEvaluada` (`codigo`, `cumple`, `esExcluyente`, `valorEsperado`, `valorObtenido`, `mensaje`) y `motivoNoElegibilidad`.
- Preservar estrictamente los 7 estados oficiales del PRD (`RECIBIDA → EN_VERIFICACION → NO_ELEGIBLE | EN_VERIFICACION | EN_EVALUACION`) y `causaNoElegibilidad = REGLA_ELEGIBILIDAD`.
- Mantener la **Opción A** (defensa en profundidad): `EnviarPostulacionCommandHandler` conserva el rechazo previo `422 DOBLE_BENEFICIO` de HU 3.3 Criterio 2 y además ejecuta `MotorElegibilidadBasica` incluyendo la evaluación y registro de `NO_DOBLE_BENEFICIO`.
- Aplicar política *fail-closed* (`C8`): ante timeout o fallo de `MS-PRG` o `MS-BEC`, abortar la transacción y responder `503 Service Unavailable`.
- Publicar post-commit auditoría RF-35 y el evento `PostulacionDictaminadaNoElegibleEvento` o `PostulacionElegibleParaEvaluacionEvento`.

**Non-Goals:**
- No implementa la anulación excepcional de elegibilidad por coordinador (HU 4.3), pero deja los campos de anulación en `VerificacionElegibilidad` listos en BD y dominio.
- No implementa notificaciones por correo en `MS-PLT` (HU 4.2); solo publica los eventos desde `MS-POS`.
- No realiza OCR ni lectura de PDFs.

## Decisions

1. **Retrocompatibilidad de `FechaNacimiento` en `Postulante`:**
   - Se añade `DateOnly? FechaNacimiento` (opcional, por defecto `null`) a `Postulante.Crear(...)` y a `RegistrarPostulanteCommand` / `RegistrarPostulanteRequest`, mapeada como columna `fecha_nacimiento date NULL` en `postulaciones.postulantes`.
   - Para calcular la edad, `Postulante.CalcularEdadEn(DateTimeOffset fechaReferenciaUtc)` convierte `fechaReferenciaUtc` a `UTC-4` (`TimeSpan.FromHours(-4)`), obtiene `DateOnly.FromDateTime(...)` y calcula años cumplidos exactos (ajustando si aún no cumple años en el año calendario).
   - En `MotorElegibilidadBasica`: si `EdadMinima > 0 || EdadMaxima > 0` y `FechaNacimiento` es `null`, la regla `EDAD_RANGO` falla explícitamente (`cumple = false`, `valorObtenido = "SIN_REGISTRO"`). Si `EdadMinima == 0 && EdadMaxima == 0`, la regla se marca cumplida (`"Sin restricción de edad"`).
2. **Estructura de persistencia de `VerificacionElegibilidad` y `DetalleReglaEvaluada`:**
   - `VerificacionElegibilidad` hereda de `EntidadInmutable` y se almacena en `postulaciones.verificaciones_elegibilidad` (FK a `postulaciones.postulaciones`).
   - Sus detalles se almacenan en la tabla normalizada `postulaciones.detalles_reglas_evaluadas` (FK a `verificaciones_elegibilidad`, índice único `(verificacion_elegibilidad_id, codigo_regla)`) mediante `OwnsMany` o entidad interna, manteniendo `DetalleReglaEvaluada` como Value Object inmutable en el dominio.
3. **Política fail-closed (`C8`):**
   - `EnviarPostulacionCommandHandler` realiza todas las llamadas síncronas (`IConvocatoriasClient`, `IProgramasClient`, `IBecasActivasClient`, `ICatalogoAcademicoClient`) **antes** de `IUnitOfWork.GuardarCambiosAsync`. Si cualquier cliente lanza `DependenciaNoDisponibleException`, `HttpRequestException` o `TaskCanceledException` por timeout, el flujo aborta sin persistir ni modificar el borrador y `ManejadorExcepcionesDominio` responde `503 Service Unavailable`.
4. **Eventos post-commit:**
   - Se extiende `IPublicadorEventosPostulacion` con `PublicarPostulacionDictaminadaNoElegibleAsync` y `PublicarPostulacionElegibleParaEvaluacionAsync`, y `EventoAuditoriaRevisionDocumental` (o un nuevo `EventoAuditoriaVerificacionElegibilidad`) con `AccionElegibilidadDictaminada` (`VERIFICACION_ELEGIBILIDAD_DICTAMINADA`).
