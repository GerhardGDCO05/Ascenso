import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";

const HEADERS_SIN_CACHE = {
  "Cache-Control": "no-store, no-cache, must-revalidate",
  Pragma: "no-cache",
};

/**
 * Entrega el token de acceso únicamente a sesiones autenticadas para habilitar
 * la conexión en tiempo real con el servicio de mensajería sin exponer secretos.
 */
export async function GET(request: NextRequest): Promise<Response> {
  const token = await getToken({
    req: request,
    secret: process.env.AUTH_SECRET,
  });

  if (!token?.accessToken || token.error === "RefreshAccessTokenError") {
    return NextResponse.json(
      {
        status: 401,
        title: "No autenticado",
        detail: "Inicia sesión para conectarte al canal de consultas en tiempo real.",
        codigo: "NO_AUTENTICADO",
      },
      { status: 401, headers: HEADERS_SIN_CACHE },
    );
  }

  return NextResponse.json(
    { accessToken: token.accessToken },
    { status: 200, headers: HEADERS_SIN_CACHE },
  );
}
