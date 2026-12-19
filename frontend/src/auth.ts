import NextAuth from "next-auth";
import type { JWT } from "next-auth/jwt";
import Keycloak from "next-auth/providers/keycloak";
import { extraerClaimsDesdeAccessToken } from "@/lib/auth/token";

const MARGEN_EXPIRACION_SEGUNDOS = 30;

async function refrescarAccessToken(token: JWT): Promise<JWT> {
  const issuer = process.env.AUTH_KEYCLOAK_ISSUER?.replace(/\/+$/, "");
  const clientId = process.env.AUTH_KEYCLOAK_ID ?? "ascenso-web";

  if (!issuer || !token.refreshToken) {
    return { ...token, error: "RefreshAccessTokenError" };
  }

  try {
    const response = await fetch(`${issuer}/protocol/openid-connect/token`, {
      method: "POST",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({
        client_id: clientId,
        grant_type: "refresh_token",
        refresh_token: token.refreshToken,
      }),
    });

    if (!response.ok) {
      return { ...token, error: "RefreshAccessTokenError" };
    }

    const datos = (await response.json()) as {
      access_token: string;
      refresh_token?: string;
      id_token?: string;
      expires_in?: number;
    };

    const claims = extraerClaimsDesdeAccessToken(datos.access_token);
    const ahoraSegundos = Math.floor(Date.now() / 1000);

    return {
      ...token,
      accessToken: datos.access_token,
      refreshToken: datos.refresh_token ?? token.refreshToken,
      idToken: datos.id_token ?? token.idToken,
      expiresAt: ahoraSegundos + (datos.expires_in ?? 300),
      roles: claims.roles,
      permissions: claims.permissions,
      sub: claims.sub ?? token.sub,
      error: undefined,
    };
  } catch {
    return { ...token, error: "RefreshAccessTokenError" };
  }
}

export const { handlers, auth, signIn, signOut } = NextAuth({
  session: {
    strategy: "jwt",
  },
  pages: {
    signIn: "/login",
  },
  providers: [
    Keycloak({
      clientId: process.env.AUTH_KEYCLOAK_ID ?? "ascenso-web",
      clientSecret: "",
      issuer: process.env.AUTH_KEYCLOAK_ISSUER ?? "http://localhost:8080/realms/ascenso",
      checks: ["pkce", "state"],
      client: {
        token_endpoint_auth_method: "none",
      },
    }),
  ],
  callbacks: {
    async jwt({ token, account }) {
      if (account?.access_token) {
        const claims = extraerClaimsDesdeAccessToken(account.access_token);
        const ahoraSegundos = Math.floor(Date.now() / 1000);

        return {
          ...token,
          sub: claims.sub ?? token.sub,
          accessToken: account.access_token,
          refreshToken: account.refresh_token,
          idToken: account.id_token,
          expiresAt: account.expires_at ?? ahoraSegundos + 300,
          roles: claims.roles,
          permissions: claims.permissions,
          error: undefined,
        };
      }

      const ahoraSegundos = Math.floor(Date.now() / 1000);
      if (token.expiresAt && ahoraSegundos < token.expiresAt - MARGEN_EXPIRACION_SEGUNDOS) {
        return token;
      }

      return refrescarAccessToken(token);
    },
    async session({ session, token }) {
      session.user.id = token.sub ?? "";
      session.user.roles = token.roles ?? [];
      session.user.permissions = token.permissions ?? [];
      session.error = token.error;
      return session;
    },
  },
});
