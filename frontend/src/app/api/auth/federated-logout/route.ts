import { NextResponse, type NextRequest } from "next/server";
import { getToken } from "next-auth/jwt";
import { construirUrlLogoutFederado } from "@/lib/auth/logout";

export async function GET(request: NextRequest) {
  const issuer = process.env.AUTH_KEYCLOAK_ISSUER;
  const clientId = process.env.AUTH_KEYCLOAK_ID ?? "ascenso-web";
  const baseAppUrl = process.env.AUTH_URL ?? request.nextUrl.origin;
  const postLogoutRedirectUri = `${baseAppUrl.replace(/\/+$/, "")}/login`;

  if (!issuer) {
    return NextResponse.json({ url: "/login" });
  }

  const token = await getToken({
    req: request,
    secret: process.env.AUTH_SECRET,
  });

  const url = construirUrlLogoutFederado({
    issuer,
    clientId,
    postLogoutRedirectUri,
    idTokenHint: typeof token?.idToken === "string" ? token.idToken : undefined,
  });

  return NextResponse.json({ url });
}
