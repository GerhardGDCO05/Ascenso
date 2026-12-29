import type { MicroserviceKey } from "@/lib/api/config";
import { crearErrorRed, parsearProblemDetails } from "@/lib/api/problem-details";

const TIMEOUT_POR_DEFECTO_MS = 15_000;

export interface ApiRequestOptions extends Omit<RequestInit, "body"> {
  query?: Record<string, string | number | boolean | undefined | null>;
  body?: unknown;
  timeoutMs?: number;
}

export function construirUrlProxy(
  service: MicroserviceKey,
  path: string,
  query?: ApiRequestOptions["query"],
): string {
  const rutaLimpia = path.replace(/^\/+/, "");
  const base = `/api/proxy/${service}/${rutaLimpia}`;

  if (!query) {
    return base;
  }

  const params = new URLSearchParams();
  for (const [clave, valor] of Object.entries(query)) {
    if (valor !== undefined && valor !== null && valor !== "") {
      params.append(clave, String(valor));
    }
  }

  const queryString = params.toString();
  return queryString ? `${base}?${queryString}` : base;
}

/**
 * Cliente HTTP tipado que consume los microservicios a través del proxy BFF.
 * Lanza `ApiProblemError` ante cualquier respuesta no 2xx o fallo de red.
 */
export async function apiRequest<TResponse>(
  service: MicroserviceKey,
  path: string,
  options: ApiRequestOptions = {},
): Promise<TResponse> {
  const { query, body, timeoutMs = TIMEOUT_POR_DEFECTO_MS, headers, signal, ...rest } = options;
  const url = construirUrlProxy(service, path, query);

  const requestHeaders = new Headers(headers);
  if (!requestHeaders.has("Accept")) {
    requestHeaders.set("Accept", "application/json");
  }

  let bodySerializado: BodyInit | undefined;
  if (body !== undefined && body !== null) {
    if (body instanceof FormData || typeof body === "string" || body instanceof Blob) {
      bodySerializado = body;
    } else {
      if (!requestHeaders.has("Content-Type")) {
        requestHeaders.set("Content-Type", "application/json");
      }
      bodySerializado = JSON.stringify(body);
    }
  }

  const controller = new AbortController();
  const timeoutId = setTimeout(() => controller.abort(), timeoutMs);

  const onAbortExterno = () => controller.abort();
  signal?.addEventListener("abort", onAbortExterno);

  try {
    const response = await fetch(url, {
      ...rest,
      headers: requestHeaders,
      body: bodySerializado,
      signal: controller.signal,
    });

    if (!response.ok) {
      throw await parsearProblemDetails(response);
    }

    if (response.status === 204) {
      return undefined as TResponse;
    }

    const contentType = response.headers.get("content-type") ?? "";
    if (!contentType.includes("application/json")) {
      return (await response.text()) as TResponse;
    }

    return (await response.json()) as TResponse;
  } catch (error) {
    if (error instanceof Error && error.name === "ApiProblemError") {
      throw error;
    }

    if (error instanceof Error && error.name === "AbortError") {
      throw crearErrorRed("La solicitud excedió el tiempo límite de espera.");
    }

    throw crearErrorRed(error instanceof Error ? error.message : undefined);
  } finally {
    clearTimeout(timeoutId);
    signal?.removeEventListener("abort", onAbortExterno);
  }
}

export function apiGet<TResponse>(
  service: MicroserviceKey,
  path: string,
  options?: Omit<ApiRequestOptions, "method" | "body">,
): Promise<TResponse> {
  return apiRequest<TResponse>(service, path, { ...options, method: "GET" });
}

export function apiPost<TResponse>(
  service: MicroserviceKey,
  path: string,
  body?: unknown,
  options?: Omit<ApiRequestOptions, "method" | "body">,
): Promise<TResponse> {
  return apiRequest<TResponse>(service, path, { ...options, method: "POST", body });
}

export function apiPut<TResponse>(
  service: MicroserviceKey,
  path: string,
  body?: unknown,
  options?: Omit<ApiRequestOptions, "method" | "body">,
): Promise<TResponse> {
  return apiRequest<TResponse>(service, path, { ...options, method: "PUT", body });
}

export function apiPatch<TResponse>(
  service: MicroserviceKey,
  path: string,
  body?: unknown,
  options?: Omit<ApiRequestOptions, "method" | "body">,
): Promise<TResponse> {
  return apiRequest<TResponse>(service, path, { ...options, method: "PATCH", body });
}

export function apiDelete<TResponse>(
  service: MicroserviceKey,
  path: string,
  options?: Omit<ApiRequestOptions, "method" | "body">,
): Promise<TResponse> {
  return apiRequest<TResponse>(service, path, { ...options, method: "DELETE" });
}
