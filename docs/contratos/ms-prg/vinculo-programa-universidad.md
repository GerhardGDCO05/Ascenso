# Propuesta de Contrato Interno: Vínculo Programa–Universidad (`ENLACE_UNIVERSIDAD`)

**Estado de este documento: propuesta documental de `MS-PRG` (sin endpoint implementado todavía).**
Este documento define el contrato mínimo que `MS-PRG` puede exponer a partir de los datos que ya modela en su dominio, pendiente de acuerdo formal con `MS-PLT` y `MS-BEC` antes de abrir un cambio de implementación.

## Contexto y datos que ya modela `MS-PRG`

`MS-PRG` es el propietario de los agregados `ProgramaBeca` y `UniversidadAliada` y ya persiste toda la información necesaria para validar el vínculo institucional sin tablas espejo ni migraciones adicionales:

- `ProgramaBeca.CriteriosElegibilidad.UniversidadesElegiblesIds` (`jsonb` `criterio_universidades_elegibles_ids` en `programas.programas_beca`): listado oficial de universidades aliadas asociadas al programa.
- `ProgramaBeca.CriteriosElegibilidad.CarrerasElegiblesIds` (`jsonb` `criterio_carreras_elegibles_ids`): carreras elegibles del programa.
- `UniversidadAliada.UsuarioEnlaceId` (`Guid?`): identificador del usuario institucional de enlace asignado a la universidad.
- `UniversidadAliada.Estado` y `UniversidadAliada.TieneConvenioVigente(fechaReferencia)`: vigencia operativa y contractual de la universidad aliada.

Actualmente `UniversidadesInternasController` solo expone `GET /internal/v1/universidades/activas` y `GET /internal/v1/universidades/{universidadAliadaId:guid}/validar` con `UniversidadInternaCatalogoDto` (`id`, `nombre`, `estado`, `tieneConvenioVigente`, `carreras`), sin `usuarioEnlaceId` ni verificación de pertenencia a un `ProgramaBeca`.

## Contrato mínimo propuesto por `MS-PRG`

### 1. Endpoint interno de verificación de vínculo programa–universidad

- **Ruta propuesta:** `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`
- **Autorización:** token de servicio de Keycloak con permiso PBAC `programas:leer` y cabecera `X-Correlation-ID`.
- **Respuesta `200 OK` propuesta:**

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "universidadAliadaId": "019abcde-0000-7000-8000-000000000009",
  "programaEstado": "ACTIVO",
  "vinculadaAlPrograma": true,
  "universidadActiva": true,
  "tieneConvenioVigente": true,
  "usuarioEnlaceId": "019abcde-0000-7000-8000-000000000042"
}
```

- **Errores propuestos (`ProblemDetails`):**
  - `400 Bad Request` (`SOLICITUD_INVALIDA`): `programaBecaId` o `universidadAliadaId` igual a `Guid.Empty`.
  - `404 Not Found` (`PROGRAMA_BECA_NO_ENCONTRADO` / `UNIVERSIDAD_ALIADA_NO_ENCONTRADA`): el programa o la universidad no existen en `MS-PRG`.

### 2. Extensión aditiva opcional en `UniversidadInternaCatalogoDto`

De forma complementaria (y 100% aditiva respecto a `MS-POS`), `MS-PRG` puede incluir `"usuarioEnlaceId": "uuid | null"` en la respuesta de `GET /internal/v1/universidades/{universidadAliadaId:guid}/validar` si el consumidor necesita contrastar directamente el `sub` del actor contra el usuario enlace registrado en la universidad.

## Dependencias pendientes fuera de `MS-PRG`

Para destrabar de extremo a extremo la entrega de reportes académicos por el rol `ENLACE_UNIVERSIDAD` (`POST /api/v1/becas/{becaId}/reportes-academicos`), permanecen abiertas las siguientes decisiones externas:

1. **`MS-PLT` / Keycloak (identidad del actor universitario):**
   - Definir si el JWT emitido para `ENLACE_UNIVERSIDAD` portará un claim explícito de institución (por ejemplo `universidad_id`) o si la vinculación usuario↔universidad se resolverá comparando el `sub` del JWT contra `UniversidadAliada.UsuarioEnlaceId` en `MS-PRG`.
2. **`MS-BEC` (autorización y habilitación de ruta):**
   - Reemplazar `UniversidadBecaAutorizacionNoDisponible` (que actualmente falla cerrado con `403` en `ReportesAcademicosController`) por una implementación real de `IUniversidadBecaAutorizacion` que verifique:
     - correspondencia del actor (`claim universidad_id` o `sub == usuarioEnlaceId`) con la `universidadId` solicitada;
     - correspondencia entre la beca (`becaId` / `programaBecaId`) y la universidad mediante el contrato acordado con `MS-PRG`.
   - Agregar pruebas de integración y E2E habilitando la ruta para `ENLACE_UNIVERSIDAD`.
