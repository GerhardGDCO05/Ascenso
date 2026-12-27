# Design

## Context

Ver [proposal.md](./proposal.md) para la motivación y alcance. En el estado actual de `MS-PRG`:

- `ProgramaBeca` ya persiste `Estado` (`EstadoProgramaBeca`: `Borrador`, `Configurado`, `Activo`, `Cerrado`, `Archivado`) y `CriteriosElegibilidad` (`CriteriosElegibilidadPrograma?`, con `UniversidadesElegiblesIds` y `CarrerasElegiblesIds` en columnas `jsonb`).
- `UniversidadAliada` ya persiste `Estado` (`EstadoUniversidad`: `Activa`, `Inactiva`), `UsuarioEnlaceId` (`Guid?`) y su colección `Convenios` (`Convenio` con `Estado` y `FechaFin`), exponiendo el método de dominio `TieneConvenioVigente(DateOnly? fechaReferencia = null)`.
- `ProgramasInternosController` concentra los contratos S2S bajo `/internal/v1/programas` protegidos con PBAC (`PermisosPrograma.Leer` = `"programas:leer"`), usando `IProgramaInternoReader` (`ProgramaInternoReader` con `AsNoTracking`) e `IRelojConvocatorias` (inyectado como `RelojSistema` basado en `DateTimeOffset.UtcNow` en producción y sustituible por reloj fijo en pruebas).
- `ManejadorExcepcionesDominio` traduce `ArgumentException` a `400 Bad Request` (`codigo = "SOLICITUD_INVALIDA"`) y `DomainException` a su `EstadoHttp` y `Codigo` en `ProblemDetails`.
- `MS-PLT` confirmó la **Opción A**: el JWT del rol `ENLACE_UNIVERSIDAD` incluirá el claim `universidad_id` (UUID de `UniversidadAliada` en `MS-PRG`), lo que permite a `MS-BEC` consultar directamente este endpoint con `(programaBecaId, universidadId)` y contrastar opcionalmente `sub == usuarioEnlaceId`.

## Goals / Non-Goals

**Goals:**
- Exponer `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo` en `ProgramasInternosController` siguiendo estrictamente la Arquitectura Hexagonal y CQRS-Lite de `MS-PRG`.
- Definir con precisión y sin ambigüedad la semántica de `programaEstado`, `universidadActiva`, `tieneConvenioVigente`, `vinculadaAlPrograma` y `usuarioEnlaceId` bajo fecha UTC del servidor.
- Garantizar cero migraciones EF Core y compatibilidad 100% hacia atrás con todos los contratos internos y excepciones existentes de `MS-PRG`.
- Dejar documentación contractual y un handoff accionable en `docs/contratos/ms-prg/vinculo-programa-universidad.md` y `docs/contratos/ms-bec/acuerdos-pendientes.md` para desbloquear `MS-BEC` y alinear `MS-PLT`.

**Non-Goals:**
- No implementar ni modificar código en `Apps/services/ms-becas/`, `Apps/services/ms-plt/` ni `frontend/`.
- No validar pertenencia de la universidad a una `Beca` concreta (la entidad `Beca` pertenece al bounded context `MS-BEC`, que deberá validar dicha pertenencia localmente antes o después de consultar a `MS-PRG`).
- No modificar el esquema de base de datos ni crear tablas espejo o migraciones EF Core.
- No exponer `usuarioEnlaceId` en `UniversidadesInternasController`, endpoints `/api/v1/...`, eventos Outbox/RabbitMQ ni logs de aplicación.

## Decisions

### 1. Semántica exacta de `programaEstado` (devolver `200 OK` con el estado real)
- **Decisión:** El endpoint devuelve `200 OK` para cualquier `ProgramaBeca` existente, proyectando `programa.Estado.ACodigo()` cuyos valores canónicos son `BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO` (correspondientes a los 5 valores reales de `EstadoProgramaBeca`; no existe estado `PAUSADO` en `MS-PRG`, pues las pausas pertenecen a la entidad `Beca` en `MS-BEC`).
- **Razón:** A diferencia de contratos de oferta/renovación que exigen programa operativo y responden `404 PROGRAMA_BECA_INACTIVO`, en el seguimiento académico de becas históricas o en transición `MS-BEC` necesita conocer el estado real del programa para aplicar sus propias reglas de autorización y auditoría sin confundir un programa cerrado/borrador con un recurso inexistente.
- **Alternativa descartada:** Responder `404` cuando `Estado != Activo`. Descartada porque ocultaría a `MS-BEC` la diferencia entre inexistencia real y programa cerrado/borrador, impidiendo decisiones diferenciadas en `IUniversidadBecaAutorizacion`.

### 2. Semántica exacta de `vinculadaAlPrograma` (fallo cerrado y relación con `CarrerasElegiblesIds`)
- **Decisión:**
  ```csharp
  var vinculadaAlPrograma = programa.CriteriosElegibilidad is not null
      && programa.CriteriosElegibilidad.UniversidadesElegiblesIds.Contains(universidad.Id);
  ```
- **Comportamiento cuando `CriteriosElegibilidad` es `null` o `UniversidadesElegiblesIds` está vacía:** Devuelve **`false`** (fallo cerrado). En el dominio de `MS-PRG`, `CriteriosElegibilidadPrograma` exige al menos una universidad elegible válida en su constructor; por lo tanto, una lista vacía o criterios nulos (programa en `BORRADOR` sin configurar) **nunca** significan "abierto a todas las universidades".
- **Relación con `CarrerasElegiblesIds`:** No se habilita `vinculadaAlPrograma = true` de forma indirecta por `CarrerasElegiblesIds`. En `ProgramaBeca.ConfigurarElegibilidadYPermanencia` (HU-11.3), el invariante exige que todas las carreras de `CarrerasElegiblesIds` pertenezcan a las universidades de `UniversidadesElegiblesIds`. Evaluar únicamente `UniversidadesElegiblesIds` mantiene una única fuente autoritativa, evita cargar la colección `Carreras` en esta consulta y previene autorizar por carreras huérfanas si existieran datos legados inconsistentes.
- **Alternativa descartada:** Considerar `UniversidadesElegiblesIds.Count == 0` como `true` o hacer unión con `CarrerasElegiblesIds`. Descartada por violar el principio de fallo cerrado y el invariante de `CriteriosElegibilidadPrograma`.

### 3. Semántica de `universidadActiva`, `tieneConvenioVigente` y reloj UTC del servidor
- **Decisión:** Se inyecta `IRelojConvocatorias` (implementado por `RelojSistema` → `DateTimeOffset.UtcNow`) y se obtiene `var fechaReferenciaUtc = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);`:
  - `universidadActiva = universidad.Estado == EstadoUniversidad.Activa;`
  - `tieneConvenioVigente = universidad.TieneConvenioVigente(fechaReferenciaUtc);` (evalúa `Estado == EstadoUniversidad.Activa` y `_convenios.Any(c => c.Estado == EstadoConvenio.Vigente && c.FechaFin >= fechaReferenciaUtc)`).
- **Razón:** Reutiliza exactamente la regla de dominio existente (`UniversidadAliada.TieneConvenioVigente`) y el mismo patrón de reloj determinista (`IRelojConvocatorias`) ya utilizado en `ObtenerCondicionesProgramaInternoQueryHandler` y `ValidarUniversidadInternoQueryHandler`.
- **Alternativa descartada:** Usar `DateTime.UtcNow` o `DateTimeOffset.UtcNow` directamente dentro del handler. Descartada porque impediría pruebas deterministas en límites de fecha (`FechaFin == hoy` vs `FechaFin < hoy`).

### 4. Diferenciación de códigos `404` sin romper contratos existentes
- **Decisión:**
  - Si `ProgramaBeca` no existe → lanzar `ProgramaBecaNoEncontradoException(query.ProgramaBecaId)` (`404`, `codigo = "PROGRAMA_BECA_NO_ENCONTRADO"`).
  - Si `ProgramaBeca` existe pero `UniversidadAliada` no existe → lanzar `UniversidadAliadaNoEncontradaException` con código `"UNIVERSIDAD_ALIADA_NO_ENCONTRADA"` mediante una sobrecarga o método fábrica estático `UniversidadAliadaNoEncontradaException.ParaVinculoInterno(Guid universidadId)` (manteniendo `CodigoError = "UNIVERSIDAD_NO_ENCONTRADA"` en el constructor actual).
- **Razón:** Cumple exactamente el código contractual `UNIVERSIDAD_ALIADA_NO_ENCONTRADA` acordado con `MS-BEC` sin romper pruebas ni consumidores previos de `/api/v1/universidades` o `/internal/v1/universidades` que esperan `UNIVERSIDAD_NO_ENCONTRADA`.
- **Orden de evaluación:** Primero validar `Guid.Empty` (`400 SOLICITUD_INVALIDA`), luego existencia de `ProgramaBeca` (`404 PROGRAMA_BECA_NO_ENCONTRADO`), luego existencia de `UniversidadAliada` (`404 UNIVERSIDAD_ALIADA_NO_ENCONTRADA`).

### 5. Consulta optimizada de lectura (`IProgramaInternoReader` / `ProgramaInternoReader`)
- **Decisión:** Agregar el registro `DatosVinculoProgramaUniversidadInterno(ProgramaBeca Programa, UniversidadAliada? Universidad)` y el método:
  ```csharp
  Task<DatosVinculoProgramaUniversidadInterno?> ObtenerDatosVinculoUniversidadAsync(
      Guid programaBecaId,
      Guid universidadAliadaId,
      CancellationToken cancellationToken = default);
  ```
  En `ProgramaInternoReader`:
  1. Consultar `ProgramasBeca.AsNoTracking().SingleOrDefaultAsync(p => p.Id == programaBecaId, cancellationToken)`. Si es `null`, retornar `null`.
  2. Consultar `UniversidadesAliadas.AsNoTracking().Include(u => u.Convenios).SingleOrDefaultAsync(u => u.Id == universidadAliadaId, cancellationToken)`.
  3. Retornar `new DatosVinculoProgramaUniversidadInterno(programa, universidad)`.
- **Razón:** Sigue exactamente el patrón de `ObtenerDatosCondicionesAsync` y demás métodos de `ProgramaInternoReader`, evitando cargar colecciones innecesarias (`Carreras`, `Reservas`, `Movimientos`) y garantizando `AsNoTracking` + propagación de `CancellationToken`.

### 6. Privacidad de `usuarioEnlaceId`
- **Decisión:** El handler y el controlador no inyectan ni registran `usuarioEnlaceId` en `ILogger`, no emiten eventos de dominio ni integración, y exponen `usuarioEnlaceId` únicamente en `VinculoProgramaUniversidadInternoDto` bajo ruta `/internal/v1/...` protegida por S2S + PBAC `programas:leer`.
- **Razón:** Evita fuga de identificadores de usuarios institucionales en trazas, logs centralizados, bus de mensajería o respuestas al navegador.

## Risks / Trade-offs

- **[Inconsistencia entre `UNIVERSIDADES` y `CARRERAS` en datos legados]** → Mitigado por el invariante de `ProgramaBeca.ConfigurarElegibilidadYPermanencia` que exige que toda carrera elegible pertenezca a una universidad elegible, y documentado explícitamente como fallo cerrado basado en `UniversidadesElegiblesIds`.
- **[Desfase horario si un consumidor compara fechas locales contra `FechaFin` del convenio]** → Mitigado al fijar explícitamente en spec y documentación que `tieneConvenioVigente` se evalúa siempre con la fecha UTC del servidor en `MS-PRG`.
- **[Confusión de `MS-BEC` al omitir validación de pertenencia de la universidad a la beca concreta]** → Mitigado documentando en `docs/contratos/ms-prg/vinculo-programa-universidad.md` (y en el Handoff) que `MS-PRG` valida únicamente el vínculo institucional programa–universidad, y que `MS-BEC` debe verificar adicionalmente que la `universidadId` corresponda a la beca específica consultada.
- **[Posible exposición accidental de `usuarioEnlaceId` en logs o extensiones futuras]** → Mitigado prohibiendo explícitamente su registro en `ILogger`, eventos y APIs públicas en spec, diseño y revisión de PR.

## Migration Plan

- **Base de datos:** No requiere migraciones EF Core ni cambios de esquema (cero tablas o columnas nuevas).
- **Despliegue:** Aditivo y 100% compatible hacia atrás; puede desplegarse en `MS-PRG` de forma independiente antes de habilitar el cliente en `MS-BEC` o el claim `universidad_id` en `MS-PLT`.
- **Rollback:** Revertir el PR elimina únicamente la ruta nueva sin impacto en rutas, datos ni contratos existentes.
