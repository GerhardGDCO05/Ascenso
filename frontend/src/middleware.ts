import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

const RUTAS_SOLO_EQUIPO_INTERNO = [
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
  "/notificaciones",
  "/indicadores",
];

const RUTAS_PORTAL_POSTULANTE = [
  "/mi-perfil",
  "/convocatorias-abiertas",
  "/mis-postulaciones",
];

const RUTAS_PROTEGIDAS = [
  ...RUTAS_SOLO_EQUIPO_INTERNO,
  ...RUTAS_PORTAL_POSTULANTE,
  "/consultas",
];

export async function middleware(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const esRutaProtegida = RUTAS_PROTEGIDAS.some(
    (ruta) => pathname === ruta || pathname.startsWith(`${ruta}/`),
  );

  if (!esRutaProtegida) {
    return NextResponse.next();
  }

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
  const esSoloPostulante =
    rolesFuncionales.length > 0 &&
    rolesFuncionales.every((rol) => rol.trim().toUpperCase() === "POSTULANTE");

  const esRutaInterna = RUTAS_SOLO_EQUIPO_INTERNO.some(
    (ruta) => pathname === ruta || pathname.startsWith(`${ruta}/`),
  );

  if (esSoloPostulante && esRutaInterna) {
    return NextResponse.redirect(new URL("/convocatorias-abiertas", request.url));
  }

  const permisos = Array.isArray(token.permissions)
    ? token.permissions.filter((p): p is string => typeof p === "string")
    : [];

  if (
    permisos.length > 0 &&
    (pathname === "/administracion" || pathname.startsWith("/administracion/"))
  ) {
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

    if (
      (pathname.startsWith("/administracion/calendario") && !tieneCalendario) ||
      (pathname.startsWith("/administracion/roles") && !tieneRoles) ||
      (pathname.startsWith("/administracion/usuarios") && !tieneUsuarios) ||
      (pathname.startsWith("/administracion/recordatorios") && !tieneRecordatorios)
    ) {
      return NextResponse.redirect(new URL(primeraAutorizada ?? "/", request.url));
    }
  }

  if (
    permisos.length > 0 &&
    (pathname === "/indicadores" || pathname.startsWith("/indicadores/")) &&
    !permisos.includes("reportes:leer_institucional")
  ) {
    return NextResponse.redirect(new URL("/", request.url));
  }

  return NextResponse.next();
}

export const config = {
  matcher: [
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
    "/mi-perfil/:path*",
    "/convocatorias-abiertas/:path*",
    "/mis-postulaciones/:path*",
    "/consultas/:path*",
  ],
};
