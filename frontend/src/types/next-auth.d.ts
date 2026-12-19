import "next-auth";
import "next-auth/jwt";

export type AuthSessionError = "RefreshAccessTokenError";

declare module "next-auth" {
  interface Session {
    user: {
      id: string;
      name?: string | null;
      email?: string | null;
      image?: string | null;
      roles: string[];
      permissions: string[];
    };
    error?: AuthSessionError;
  }
}

declare module "next-auth/jwt" {
  interface JWT {
    sub?: string;
    accessToken?: string;
    refreshToken?: string;
    idToken?: string;
    expiresAt?: number;
    roles?: string[];
    permissions?: string[];
    error?: AuthSessionError;
  }
}
