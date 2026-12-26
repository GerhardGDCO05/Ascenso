# Spec Delta

## ADDED Requirements

### Requirement: Protección de Ruta `/indicadores` en Middleware con Control PBAC
El sistema SHALL registrar `/indicadores` dentro de `RUTAS_SOLO_EQUIPO_INTERNO` y `/indicadores/:path*` en `config.matcher` de `frontend/src/middleware.ts`, exigiendo sesión autenticada, bloqueando perfiles exclusivos de Postulante y redirigiendo a `/` cuando la sesión declare permisos sin `reportes:leer_institucional`.

#### Scenario: Redirección de visitantes anónimos y perfiles exclusivos de Postulante
- **GIVEN** un visitante sin sesión válida o una sesión exclusiva de Postulante
- **WHEN** navega a `/indicadores` o a cualquier subruta `/indicadores/...`
- **THEN** el middleware redirige al visitante no autenticado hacia `/login` preservando `callbackUrl`
- **AND** redirige al perfil exclusivo de Postulante hacia `/convocatorias-abiertas`.

#### Scenario: Validación de permiso `reportes:leer_institucional` en `/indicadores`
- **GIVEN** un usuario interno autenticado cuya sesión declara un listado no vacío de permisos
- **WHEN** intenta acceder a `/indicadores` sin incluir `reportes:leer_institucional`
- **THEN** el middleware redirige la solicitud hacia `/`
- **WHEN** el listado de permisos incluye `reportes:leer_institucional`
- **THEN** el middleware permite continuar hacia la ruta `/indicadores`.

### Requirement: Entrada de Navegación Indicadores en `Topbar` Exclusiva por Permiso
El `Topbar` SHALL incluir el ítem **Indicadores** apuntando a `/indicadores`, resaltado como activo en dicha ruta y visible únicamente cuando la sesión posea el permiso `reportes:leer_institucional`, integrándose con el menú **Más** en escritorio y el menú desplegable móvil sin alterar los demás módulos.

#### Scenario: Visibilidad exclusiva de Indicadores para sesiones con `reportes:leer_institucional`
- **GIVEN** un usuario interno autenticado cuyos permisos incluyen `reportes:leer_institucional`
- **WHEN** se renderiza el `Topbar` en escritorio o móvil
- **THEN** muestra el enlace **Indicadores** hacia `/indicadores` (en la barra principal o dentro del menú **Más** según el ancho disponible) y lo marca como activo cuando la ruta es `/indicadores`.

#### Scenario: Ocultamiento de Indicadores sin el permiso requerido
- **GIVEN** un usuario interno autenticado sin el permiso `reportes:leer_institucional`, una sesión sin permisos declarados o una sesión externa del portal del Postulante
- **WHEN** se renderiza el `Topbar`
- **THEN** el ítem **Indicadores** no se renderiza ni en la barra de escritorio, ni en el menú **Más**, ni en el menú móvil.
