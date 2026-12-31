## ADDED Requirements

### Requirement: Gestión de desembolsos sin UUIDs en /becas/desembolsos

La pantalla `/becas/desembolsos` SHALL consumir `GET /api/v1/becas/desembolsos` y `GET /api/v1/becas/{becaId}/datos-pago` para operar programación de calendarios, datos de pago con OTP, ejecución de cuotas, registro/resolución de incidencias, reintentos y confirmación OTP sin exigir pegar identificadores UUID.

#### Scenario: Resolución de incidencia y ejecución usando selectores reales

- **GIVEN** un usuario con rol `ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA` en `/becas/desembolsos`
- **WHEN** abre una cuota con incidencia abierta o registra una ejecución al becario
- **THEN** la vista envía `incidenciaAbiertaId` o el `datosPagoBecarioId` seleccionado por banco y últimos dígitos
- **AND** para confirmar pagos o actualizar datos de pago solicita el código de verificación en dos pasos (OTP) vía `MS-PLT`.

### Requirement: Gestión de renovaciones y pausas sin UUIDs

Las pantallas `/becas/renovaciones` y `/becas/pausas` SHALL consumir los listados paginados `GET /api/v1/becas/renovaciones` y `GET /api/v1/pausas`, mostrando filtros legibles por programa, periodo y estado, validación en vivo y confirmaciones explícitas en cada dictamen.

#### Scenario: Reactivación de pausa seleccionando reporte académico

- **GIVEN** un coordinador en `/becas/pausas` con una pausa aprobada
- **WHEN** abre **Reactivar**
- **THEN** selecciona un reporte académico real de la beca desde `GET /api/v1/becas/reportes-academicos` sin pegar UUIDs.

### Requirement: Directorio y ficha de historial sin UUIDs en /becas/historial

`/becas/historial` SHALL mostrar el directorio paginado de becarios desde `MS-AUD` (`GET /api/v1/historial/becarios`) enriquecido con códigos y nombres legibles de `MS-BEC`, `MS-PRG` y `MS-PLT`, y SHALL enlazar al detalle en `/becas/historial/[id]` consumiendo `GET /api/v1/historial/becarios/{postulanteId}` con línea de tiempo paginada y alertas de doble beneficio.

#### Scenario: Navegación del directorio a la ficha integral

- **GIVEN** un usuario interno autorizado en `/becas/historial`
- **WHEN** filtra por programa o periodo por nombre y selecciona **Ver historial** en una fila
- **THEN** navega a `/becas/historial/[id]` mostrando todas sus becas, hechos cronológicos y alertas de doble beneficio sin exponer UUIDs en texto visible.

### Requirement: Reportes de seguimiento académico e institucionales en /becas/reportes

`/becas/reportes` SHALL ofrecer dos pestañas alineadas al DDD: **Seguimiento Académico** (`MS-BEC` `GET /api/v1/becas/reportes-academicos` con evaluar/confirmar/aplicar consecuencia y OTP en revocación) y **Reportes Institucionales** (`MS-AUD` `GET /api/v1/reportes/institucional` con filtros reales por Programa, Periodo, Universidad y Carrera), sin consumir stubs inexistentes.

#### Scenario: Consulta de indicadores institucionales reales

- **GIVEN** un usuario interno autorizado en la pestaña **Reportes Institucionales** de `/becas/reportes`
- **WHEN** selecciona programa, periodo, universidad o carrera por nombre
- **THEN** la vista muestra los indicadores y balance presupuestario devueltos por `MS-AUD`.

### Requirement: Trámites del becario integrados en /mis-becas sin UUIDs

La vista `frontend/src/components/becas/mis-becas-view.tsx` SHALL integrar las acciones del becario **Solicitar renovación**, **Solicitar pausa** y **Registrar reporte académico** (más lectura de sus propios registros por `becaId`), usando selectores de Periodo (`MS-PLT`) y Universidad Aliada (`MS-PRG`), validación en vivo y preservando las guardas RBAC de `roles-portal.ts` y `beca-session.ts`.

#### Scenario: Becario solicita renovación o registra reporte sin pegar UUIDs

- **GIVEN** un becario autenticado con una beca en estado `ACTIVA` en `/mis-becas`
- **WHEN** abre **Solicitar renovación**, **Solicitar pausa** o **Reporte académico**
- **THEN** elige periodo académico y universidad aliada por nombre desde catálogos reales, valida montos/promedios/PDF en vivo (`onBlur`/`onChange`) y envía el comando sin ningún campo UUID.
