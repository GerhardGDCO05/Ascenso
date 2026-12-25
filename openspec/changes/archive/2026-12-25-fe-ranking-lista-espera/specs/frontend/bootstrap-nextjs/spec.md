# Spec Delta

## MODIFIED Requirements

### Requirement: Visibilidad de Evaluación y Comité según Permisos del Usuario
El sistema SHALL mostrar el ítem **Evaluación y Comité** en el Topbar únicamente a usuarios cuyos permisos incluyan alguno de los permisos del módulo (`rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:calificar`, `conflictos_interes:gestionar`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`) cuando la sesión declara permisos.

#### Scenario: Usuario interno sin permisos de evaluación
- **GIVEN** un usuario interno autenticado con permisos distintos a los del módulo de evaluación
- **WHEN** se renderiza el Topbar
- **THEN** el ítem **Evaluación y Comité** no se muestra ni en el menú de escritorio ni en el móvil, sin afectar los demás ítems.

#### Scenario: Usuario con al menos un permiso del módulo
- **GIVEN** un usuario con alguno de los siete permisos del módulo
- **WHEN** selecciona **Evaluación y Comité**
- **THEN** el enlace resuelve a la primera pantalla permitida por prioridad (`/rubricas`, `/comites`, `/evaluaciones`, `/conflictos-interes` o `/ranking`) y el ítem se marca como activo en cualquiera de las cinco rutas.

#### Scenario: Perfil con solo permiso de lectura de resultados o consolidación accede desde el Topbar
- **GIVEN** un usuario interno autenticado (por ejemplo con perfil de auditoría interna) cuyos permisos incluyen `evaluaciones:leer_resultados` o `evaluaciones:consolidar` y no incluyen `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:calificar` ni `conflictos_interes:gestionar`
- **WHEN** visualiza el Topbar y selecciona **Evaluación y Comité**
- **THEN** el ítem **Evaluación y Comité** se muestra visible, resuelve directamente a `/ranking` y permanece resaltado como activo en dicha ruta.

#### Scenario: Sesión sin permisos declarados
- **GIVEN** una sesión cuyo arreglo de permisos está vacío
- **WHEN** se renderiza el Topbar
- **THEN** se conserva el comportamiento actual para no ocultar módulos por una sesión incompleta, y la protección de rutas sigue a cargo del middleware y de cada pantalla.
