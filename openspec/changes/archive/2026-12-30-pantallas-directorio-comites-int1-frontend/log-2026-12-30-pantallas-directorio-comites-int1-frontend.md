# Registro de Auditoría — Cambio: pantallas-directorio-comites-int1-frontend

- **Fecha de cierre:** 30 de diciembre de 2026 (UTC-4)
- **Cambio:** `pantallas-directorio-comites-int1-frontend`
- **Rama original:** `feature/frontend-directorio-comites-int1`
- **Commit mergeado en `develop`:** `1bb5bef1` (`Merge pull request #179 from GerhardGDCO05/feature/frontend-directorio-comites-int1`)
- **Integrante:** 1 (`int1`)
- **Alcance:** `frontend` (`/comites`) y consulta restringida de identidad en `ms-plt` (`MS-PLT`)

## Resumen de Entregables

- Consulta restringida de cuentas habilitadas en `MS-PLT` para la selección de personas del comité evaluador (`RF-06`).
- Selección por nombre, usuario, correo o documento registrado en jefatura y membresía de `/comites`, enviando a `MS-POS` únicamente el identificador de la cuenta seleccionada.
- Validación de permisos, filtros, compilación y prueba de directorio de comité en Keycloak (PR `#179`).
- Tareas completadas: `4/4` (`[x]`) en `tasks.md`.

## Decisión sobre Sincronización de Specs

- Se archiva **sin crear** `openspec/specs/frontend/spec.md` suelto porque la delta fue colocada en la ruta genérica `specs/frontend/spec.md`, mientras que la especificación oficial de esta capacidad ya existe y se mantiene en `openspec/specs/frontend/gestion-comites/spec.md`.
- Se agrega `.openspec.yaml` (`schema: spec-driven`) para cumplir los requisitos de archivo del repositorio.
