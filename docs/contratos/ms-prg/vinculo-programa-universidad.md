# Contrato Interno: Vínculo Programa–Universidad (`ENLACE_UNIVERSIDAD`)

**Estado de este documento: implementado en `MS-PRG`.**
Este documento define el contrato interno expuesto por `MS-PRG` y la decisión acordada con `MS-PLT` (**Opción A**: claim `universidad_id` en el JWT del rol `ENLACE_UNIVERSIDAD`) para destrabar la autorización de reportes académicos en `MS-BEC`.

## Contexto y datos que modela `MS-PRG`

`MS-PRG` es el propietario de los agregados `ProgramaBeca` y `UniversidadAliada` y persiste toda la información requerida sin tablas espejo ni migraciones adicionales:

- `ProgramaBeca.Estado`: estado real del programa (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO`, `ARCHIVADO`).
- `ProgramaBeca.CriteriosElegibilidad.UniversidadesElegiblesIds` (`jsonb` `criterio_universidades_elegibles_ids` en `programas.programas_beca`): listado oficial de universidades aliadas vinculadas al programa.
- `UniversidadAliada.UsuarioEnlaceId` (`Guid?`): identificador del usuario institucional de enlace asignado a la universidad.
- `UniversidadAliada.Estado` y `UniversidadAliada.TieneConvenioVigente(fechaReferenciaUtc)`: vigencia operativa y contractual de la universidad aliada.

## Contrato interno implementado en `MS-PRG`

### Endpoint de verificación de vínculo programa–universidad

- **Ruta:** `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`
- **Autorización:** token S2S de Keycloak con permiso PBAC `programas:leer` y cabecera `X-Correlation-ID`.
  - Sin token autenticado → `401 Unauthorized`.
  - Sin permiso `programas:leer` → `403 Forbidden` (`ProblemDetails` con `codigo: "PERMISO_DENEGADO"`).
- **Respuesta `200 OK`:**

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "universidadAliadaId": "019abcde-0000-7000-8000-000000000009",
  "programaEstado": "ACTIVO",
  "universidadActiva": true,
  "tieneConvenioVigente": true,
  "vinculadaAlPrograma": true,
  "usuarioEnlaceId": "019abcde-0000-7000-8000-000000000042"
}
```

- **Errores (`ProblemDetails`):**
  - `400 Bad Request` (`codigo: "SOLICITUD_INVALIDA"`): `programaBecaId` o `universidadAliadaId` igual a `00000000-0000-0000-8000-000000000000` (`Guid.Empty`).
  - `404 Not Found` (`codigo: "PROGRAMA_BECA_NO_ENCONTRADO"`): el `programaBecaId` no existe en `MS-PRG`.
  - `404 Not Found` (`codigo: "UNIVERSIDAD_ALIADA_NO_ENCONTRADA"`): el programa existe, pero `universidadAliadaId` no existe en `MS-PRG`.

## Semántica exacta, reloj UTC y privacidad

1. **Fecha de referencia UTC del servidor:** `MS-PRG` evalúa la vigencia contra la fecha calendario UTC del servidor (`DateOnly.FromDateTime(DateTimeOffset.UtcNow)` vía `IRelojConvocatorias`), sin depender de zonas horarias del cliente.
2. **`programaEstado`:** devuelve siempre `200 OK` con el código canónico real del estado de `ProgramaBeca` (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO`). No devuelve `404` por programa inactivo para que `MS-BEC` aplique su propia regla de autorización y auditoría.
3. **`universidadActiva`:** `true` únicamente cuando `UniversidadAliada.Estado == Activa`.
4. **`tieneConvenioVigente`:** `true` únicamente cuando `universidadActiva == true` y existe al menos un `Convenio` en estado `VIGENTE` con `FechaFin >= fechaUtcServidor` (el día exacto de `FechaFin` se considera vigente; al día siguiente UTC pasa a `false`).
5. **`vinculadaAlPrograma` (fallo cerrado):**
   - `true` únicamente si `ProgramaBeca.CriteriosElegibilidad` está configurado y `UniversidadesElegiblesIds` contiene `universidadAliadaId`.
   - `false` si `CriteriosElegibilidad` es `null` (p. ej. programa en `BORRADOR`), si `UniversidadesElegiblesIds` está vacía o si no incluye `universidadAliadaId`. Una lista vacía **nunca** significa acceso abierto.
   - No habilita vínculos indirectos por `CarrerasElegiblesIds` fuera de `UniversidadesElegiblesIds` (el invariante de dominio garantiza que toda carrera elegible pertenece a una universidad elegible).
6. **Privacidad de `usuarioEnlaceId`:** `usuarioEnlaceId` (`uuid | null`) se entrega **exclusivamente** por esta API interna S2S. Nunca se registra en `ILogger`, nunca se publica en eventos de integración (Outbox/RabbitMQ) y nunca se expone en endpoints públicos (`/api/v1/...`) ni en el frontend.
7. **Límite de responsabilidad de `MS-PRG` vs. `MS-BEC`:** este endpoint certifica el vínculo institucional **programa–universidad**. `MS-BEC` debe validar además localmente que la `universidadId` del actor pertenezca a la **`Beca` concreta** (`becaId`) sobre la cual se entrega el reporte académico.

## Decisión de identidad confirmada (`MS-PLT` — Opción A)

`MS-PLT` confirmó la **Opción A**:
- El JWT emitido para el rol `ENLACE_UNIVERSIDAD` incluye el claim `universidad_id` con el UUID exacto de `UniversidadAliada` en `MS-PRG` (sin 2FA obligatorio para este rol).
- `MS-BEC` lee `universidad_id` del JWT del actor, consulta este endpoint en `MS-PRG` y, cuando `usuarioEnlaceId` no es `null`, puede contrastar adicionalmente `sub == usuarioEnlaceId`.

---

## Resumen de integración (Handoff para MS-BEC y MS-PLT)

### 1. Qué entrega `MS-PRG` y qué se puede consumir ya
- **Ruta lista en `MS-PRG`:**
  `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`
  con token S2S (`programas:leer`) y cabecera `X-Correlation-ID`.
- **Ejemplo de solicitud:**
  ```http
  GET /internal/v1/programas/019abcde-0000-7000-8000-000000000001/universidades/019abcde-0000-7000-8000-000000000009/vinculo HTTP/1.1
  Authorization: Bearer <token-s2s-programas-leer>
  X-Correlation-ID: 019abcde-0000-7000-8000-000000000099
  ```
- **Ejemplo de respuesta `200 OK`:**
  ```json
  {
    "programaBecaId": "019abcde-0000-7000-8000-000000000001",
    "universidadAliadaId": "019abcde-0000-7000-8000-000000000009",
    "programaEstado": "ACTIVO",
    "universidadActiva": true,
    "tieneConvenioVigente": true,
    "vinculadaAlPrograma": true,
    "usuarioEnlaceId": "019abcde-0000-7000-8000-000000000042"
  }
  ```
- **Códigos de error garantizados:** `400 SOLICITUD_INVALIDA`, `401 Unauthorized`, `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO` y `404 UNIVERSIDAD_ALIADA_NO_ENCONTRADA`.
- **Evaluación:** reloj UTC del servidor, `programaEstado` real en `200 OK`, `vinculadaAlPrograma` en fallo cerrado sobre `UniversidadesElegiblesIds`, y `usuarioEnlaceId` restringido únicamente a esta respuesta S2S.

### 2. Qué habilita para `MS-BEC` (pasos accionables)
1. Implementar el cliente HTTP interno hacia `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo` (token S2S con `programas:leer`, timeout 3s, fallo cerrado ante `404`/`5xx`).
2. Reemplazar `UniversidadBecaAutorizacionNoDisponible` por la implementación real de `IUniversidadBecaAutorizacion`:
   - Extraer `universidad_id` del JWT del actor `ENLACE_UNIVERSIDAD` (rechazar con `403` si falta o no es UUID válido).
   - Verificar localmente en `MS-BEC` que `universidad_id` corresponda a la universidad de la `Beca` concreta (`becaId`).
   - Consultar el endpoint de `MS-PRG` con `(beca.ProgramaBecaId, universidadId)` y validar `programaEstado`, `universidadActiva == true`, `tieneConvenioVigente == true` y `vinculadaAlPrograma == true`.
   - Si `usuarioEnlaceId != null`, contrastar `sub == usuarioEnlaceId` según la política acordada (sin loguear `usuarioEnlaceId`).
3. Habilitar el acceso del rol `ENLACE_UNIVERSIDAD` en `POST /api/v1/becas/{becaId}/reportes-academicos`.
4. Ejecutar la prueba de integración y E2E completa: `ENLACE_UNIVERSIDAD → MS-BEC → MS-PRG`.

### 3. Qué requiere / alinea con `MS-PLT`
1. Emitir el claim `universidad_id` en el JWT del rol `ENLACE_UNIVERSIDAD` con el **UUID exacto** de `UniversidadAliada` registrado en `MS-PRG` (sin 2FA obligatorio para este rol).
2. Mantener coherencia entre el `sub` del usuario en Keycloak y el campo `UniversidadAliada.UsuarioEnlaceId` en `MS-PRG` cuando la universidad tenga un usuario enlace asignado explícitamente.
