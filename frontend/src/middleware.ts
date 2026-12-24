import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";

const RUTAS_PROTEGIDAS = [
  "/programas",
  "/presupuesto",
  "/donantes",
  "/universidades",
  "/rubricas",
  "/comites",
  "/evaluaciones",
  "/conflictos-interes",
  "/convocatorias",
  "/administracion",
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
    "/convocatorias/:path*",
    "/administracion/:path*",
  ],
};
