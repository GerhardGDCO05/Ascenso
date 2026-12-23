import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";
import {
  esServicioValido,
  obtenerNombreVariableServicio,
  obtenerUrlBaseServicio,
} from "@/lib/api/config";

const HEADERS_SOLICITUD_PERMITIDOS = [
  "content-type",
  "accept",
  "idempotency-key",
  "if-match",
  "x-correlation-id",
  "x-autorizacion-otp-id",
];

type RouteContext = {
  params: Promise<{
    service: string;
    path: string[];
  }>;
};

async function reenviarSolicitud(request: NextRequest, context: RouteContext): Promise<Response> {
  const { service, path } = await context.params;

  if (!esServicioValido(service)) {
    return NextResponse.json(
      {
        status: 404,
        title: "Servicio no encontrado",
        detail: `El identificador de servicio '${service}' no está habilitado en el proxy BFF.`,
        codigo: "SERVICIO_NO_PERMITIDO",
      },
      { status: 404 },
    );
  }

  const baseUrl = obtenerUrlBaseServicio(service);
  if (!baseUrl) {
    return NextResponse.json(
      {
        status: 503,
        title: "Servicio no configurado",
        detail: `La variable ${obtenerNombreVariableServicio(service)} no está configurada en el servidor.`,
        codigo: "SERVICIO_NO_CONFIGURADO",
      },
      { status: 503 },
    );
  }

  const rutaSegura = path.join("/");
  if (rutaSegura.includes("..")) {
    return NextResponse.json(
      {
        status: 400,
        title: "Ruta inválida",
        detail: "La ruta solicitada no es válida.",
        codigo: "RUTA_INVALIDA",
      },
      { status: 400 },
    );
  }

  const urlDestino = new URL(`${baseUrl}/${rutaSegura}`);
  request.nextUrl.searchParams.forEach((value, key) => {
    urlDestino.searchParams.append(key, value);
  });

  const headers = new Headers();
  for (const header of HEADERS_SOLICITUD_PERMITIDOS) {
    const valor = request.headers.get(header);
    if (valor) {
      headers.set(header, valor);
    }
  }

  const token = await getToken({
    req: request,
    secret: process.env.AUTH_SECRET,
  });

  if (token?.accessToken) {
    headers.set("Authorization", `Bearer ${token.accessToken}`);
  }

  const tieneBody = request.method !== "GET" && request.method !== "HEAD";
  const body = tieneBody ? await request.arrayBuffer() : undefined;

  try {
    const upstream = await fetch(urlDestino.toString(), {
      method: request.method,
      headers,
      body: body && body.byteLength > 0 ? body : undefined,
      cache: "no-store",
    });

    const responseHeaders = new Headers();
    const contentType = upstream.headers.get("content-type");
    if (contentType) {
      responseHeaders.set("content-type", contentType);
    }

    const etag = upstream.headers.get("etag");
    if (etag) {
      responseHeaders.set("etag", etag);
    }

    return new Response(upstream.body, {
      status: upstream.status,
      statusText: upstream.statusText,
      headers: responseHeaders,
    });
  } catch {
    return NextResponse.json(
      {
        status: 502,
        title: "Servicio temporalmente no disponible",
        detail: `No se pudo conectar con el microservicio '${service}'.`,
        codigo: "UPSTREAM_NO_DISPONIBLE",
      },
      { status: 502 },
    );
  }
}

export const GET = reenviarSolicitud;
export const POST = reenviarSolicitud;
export const PUT = reenviarSolicitud;
export const PATCH = reenviarSolicitud;
export const DELETE = reenviarSolicitud;
