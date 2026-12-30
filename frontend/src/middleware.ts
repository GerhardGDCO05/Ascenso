import { compactarRuta } from "@/lib/referencia-ruta";
import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";
import {
  esSesionExclusivamenteExterna,
  evaluarAccesoRutaInternaPorRol,
  resolverRedireccionRutaInternaParaExterno,
} from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

const PERMISOS_REVISION_POSTULACIONES = [
  "postulaciones:leer_todas",
  "postulaciones:revisar_documentos",
] as const;

const PERMISOS_RUBRICAS = [
  "rubricas:gestionar",
  "evaluaciones:calificar",
] as const;

const PERMISOS_COMITES = [
  "comites:gestionar",
  "asignaciones:autorizar_excepcion",
] as const;

const PERMISOS_EVALUACIONES = [
  "evaluaciones:calificar",
  "comites:gestionar",
] as const;

const PERMISOS_CONFLICTOS_INTERES = [
  "conflictos_interes:gestionar",
  "comites:gestionar",
] as const;

const PERMISOS_RANKING = [
  "evaluaciones:leer_resultados",
  "evaluaciones:consolidar",
] as const;

const PERMISOS_MENSAJERIA = [
  "mensajeria:atender_postulaciones",
  "mensajeria:atender_becas",
] as const;

const RUTAS_SOLO_EQUIPO_INTERNO = [
  "/becas",
  "/programas",
  "/presupuesto",
  "/donantes",
  "/universidades",
  "/rubricas",
  "/comites",
  "/evaluaciones",
  "/conflictos-interes",
  "/ranking",
  "/convocatorias",
  "/postulaciones",
  "/administracion",
  "/indicadores",
  "/auditoria",
];

const RUTAS_PORTAL_POSTULANTE = [
  "/mi-perfil",
  "/convocatorias-abiertas",
  "/mis-postulaciones",
  "/mis-ofertas",
  "/mis-becas",
];

const RUTAS_PROTEGIDAS = [
  ...RUTAS_SOLO_EQUIPO_INTERNO,
  ...RUTAS_PORTAL_POSTULANTE,
  "/consultas",
  // RF-29 / RF-30: bandeja compartida por el equipo interno y por postulantes y becarios.
  "/notificaciones",
];

function coincidePrefijo(pathname: string, ruta: string): boolean {
  return pathname === ruta || pathname.startsWith(`${ruta}/`);
}

function tieneAlguno(permisos: readonly string[], requeridos: readonly string[]): boolean {
  return requeridos.some((permiso) => permisos.includes(permiso));
}

function resolverRutaFallbackInterna(permisos: readonly string[]): string {
  if (permisos.includes("convocatorias:leer")) {
    return "/convocatorias";
  }
  if (tieneAlguno(permisos, PERMISOS_REVISION_POSTULACIONES)) {
    return "/postulaciones";
  }
  if (permisos.includes("evaluaciones:calificar")) {
    return "/evaluaciones";
  }
  if (permisos.includes("rubricas:gestionar")) {
    return "/rubricas";
  }
  if (tieneAlguno(permisos, PERMISOS_COMITES)) {
    return "/comites";
  }
  if (tieneAlguno(permisos, PERMISOS_RANKING)) {
    return "/ranking";
  }
  if (tieneAlguno(permisos, PERMISOS_MENSAJERIA)) {
    return "/consultas";
  }
  return "/programas";
}

export async function middleware(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const esRutaProtegida = RUTAS_PROTEGIDAS.some((ruta) => coincidePrefijo(pathname, ruta));

  if (!esRutaProtegida) {
    return NextResponse.next();
  }

  // Normaliza también los enlaces antiguos de correos y favoritos antes del login.
  const destino = new URL(request.url);
  if (compactarRuta(destino)) return NextResponse.redirect(destino);

  const token = await getToken({
    req: request,
    secret: process.env.AUTH_SECRET,
  });

  if (!token || token.error === "RefreshAccessTokenError") {
    const loginUrl = new URL("/login", request.url);
    loginUrl.searchParams.set("callbackUrl", `${pathname}${search}`);
    return NextResponse.redirect(loginUrl);
  }

  const roles = Array.isArray(token.roles) ? token.roles : [];
  const rolesFuncionales = obtenerRolesFuncionales(roles);
  const permisos = Array.isArray(token.permissions)
    ? token.permissions.filter((p): p is string => typeof p === "string")
    : [];

  const esSoloExterno = esSesionExclusivamenteExterna(rolesFuncionales, permisos);

  const esRutaInterna = RUTAS_SOLO_EQUIPO_INTERNO.some((ruta) => coincidePrefijo(pathname, ruta));

  if (esSoloExterno && esRutaInterna) {
    const destinoExterno = resolverRedireccionRutaInternaParaExterno(
      pathname,
      search,
      rolesFuncionales,
    );
    return NextResponse.redirect(new URL(destinoExterno, request.url));
  }

  if (!esSoloExterno) {
    const fallbackInterno = resolverRutaFallbackInterna(permisos);
    const destinoPorRol = evaluarAccesoRutaInternaPorRol(
      pathname,
      rolesFuncionales,
      permisos,
      fallbackInterno,
    );
    if (destinoPorRol && !coincidePrefijo(pathname, destinoPorRol)) {
      return NextResponse.redirect(new URL(destinoPorRol, request.url));
    }
  }

  // Administración: fallo cerrado (sin omisión cuando permissions está vacío).
  if (coincidePrefijo(pathname, "/administracion")) {
    const tieneCalendario =
      permisos.includes("calendario:gestionar") ||
      permisos.includes("calendario:activar_periodo");
    const tieneRoles = permisos.includes("roles:gestionar");
    const tieneUsuarios = permisos.includes("usuarios:asignar_roles");
    const tieneRecordatorios = permisos.includes("mensajeria:atender_postulaciones");

    const primeraAutorizada = tieneCalendario
      ? "/administracion/calendario"
      : tieneRoles
        ? "/administracion/roles"
        : tieneUsuarios
          ? "/administracion/usuarios"
          : tieneRecordatorios
            ? "/administracion/recordatorios"
            : null;

    if (!primeraAutorizada) {
      return NextResponse.redirect(new URL(resolverRutaFallbackInterna(permisos), request.url));
    }

    if (
      (coincidePrefijo(pathname, "/administracion/calendario") && !tieneCalendario) ||
      (coincidePrefijo(pathname, "/administracion/roles") && !tieneRoles) ||
      (coincidePrefijo(pathname, "/administracion/usuarios") && !tieneUsuarios) ||
      (coincidePrefijo(pathname, "/administracion/recordatorios") && !tieneRecordatorios)
    ) {
      return NextResponse.redirect(new URL(primeraAutorizada, request.url));
    }
  }

  // Indicadores: fallo cerrado (sin omisión cuando permissions está vacío).
  if (
    coincidePrefijo(pathname, "/indicadores") &&
    !permisos.includes("reportes:leer_institucional")
  ) {
    return NextResponse.redirect(new URL(resolverRutaFallbackInterna(permisos), request.url));
  }

  // Auditoría (MS-AUD): fallo cerrado por pestaña.
  if (coincidePrefijo(pathname, "/auditoria")) {
    const pestanas = [
      { ruta: "/auditoria/impacto-donantes", permiso: "reportes:leer_impacto_donante" },
      { ruta: "/auditoria/externa", permiso: "auditoria:exportar_externa" },
    ];
    const pestana = pestanas.find((p) => coincidePrefijo(pathname, p.ruta));
    const permisoRequerido = pestana?.permiso ?? "auditoria:leer";
    if (!permisos.includes(permisoRequerido)) {
      const alternativa = [{ ruta: "/auditoria", permiso: "auditoria:leer" }, ...pestanas].find((p) =>
        permisos.includes(p.permiso),
      );
      return NextResponse.redirect(
        new URL(alternativa?.ruta ?? resolverRutaFallbackInterna(permisos), request.url),
      );
    }
  }

  // Admisión y Evaluación/Comité: guardas PBAC cuando el token trae permisos.
  if (permisos.length > 0) {
    let destinoNoAutorizado: string | null = null;

    if (
      coincidePrefijo(pathname, "/convocatorias") &&
      !permisos.includes("convocatorias:leer")
    ) {
      destinoNoAutorizado = tieneAlguno(permisos, PERMISOS_REVISION_POSTULACIONES)
        ? "/postulaciones"
        : resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/postulaciones") &&
      !tieneAlguno(permisos, PERMISOS_REVISION_POSTULACIONES)
    ) {
      destinoNoAutorizado = permisos.includes("convocatorias:leer")
        ? "/convocatorias"
        : resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/rubricas") &&
      !tieneAlguno(permisos, PERMISOS_RUBRICAS)
    ) {
      destinoNoAutorizado = resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/comites") &&
      !tieneAlguno(permisos, PERMISOS_COMITES)
    ) {
      destinoNoAutorizado = resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/evaluaciones") &&
      !tieneAlguno(permisos, PERMISOS_EVALUACIONES)
    ) {
      destinoNoAutorizado = resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/conflictos-interes") &&
      !tieneAlguno(permisos, PERMISOS_CONFLICTOS_INTERES)
    ) {
      destinoNoAutorizado = resolverRutaFallbackInterna(permisos);
    } else if (
      coincidePrefijo(pathname, "/ranking") &&
      !tieneAlguno(permisos, PERMISOS_RANKING)
    ) {
      destinoNoAutorizado = resolverRutaFallbackInterna(permisos);
    }

    if (destinoNoAutorizado && !coincidePrefijo(pathname, destinoNoAutorizado)) {
      return NextResponse.redirect(new URL(destinoNoAutorizado, request.url));
    }
  }

  return NextResponse.next();
}

export const config = {
  matcher: [
    "/becas/:path*",
    "/programas/:path*",
    "/presupuesto/:path*",
    "/donantes/:path*",
    "/universidades/:path*",
    "/rubricas/:path*",
    "/comites/:path*",
    "/evaluaciones/:path*",
    "/conflictos-interes/:path*",
    "/ranking/:path*",
    "/convocatorias/:path*",
    "/postulaciones/:path*",
    "/administracion/:path*",
    "/notificaciones/:path*",
    "/indicadores/:path*",
    "/auditoria/:path*",
    "/mi-perfil/:path*",
    "/convocatorias-abiertas/:path*",
    "/mis-postulaciones/:path*",
    "/mis-ofertas/:path*",
    "/mis-becas/:path*",
    "/consultas/:path*",
  ],
};
