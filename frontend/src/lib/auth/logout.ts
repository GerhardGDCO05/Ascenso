export interface ParametrosLogoutFederado {
  issuer: string;
  clientId: string;
  postLogoutRedirectUri: string;
  idTokenHint?: string;
}

/**
 * Construye la URL de RP-Initiated Logout (`end_session_endpoint`) de Keycloak.
 */
export function construirUrlLogoutFederado({
  issuer,
  clientId,
  postLogoutRedirectUri,
  idTokenHint,
}: ParametrosLogoutFederado): string {
  const baseIssuer = issuer.replace(/\/+$/, "");
  const url = new URL(`${baseIssuer}/protocol/openid-connect/logout`);
  url.searchParams.set("client_id", clientId);
  url.searchParams.set("post_logout_redirect_uri", postLogoutRedirectUri);

  if (idTokenHint) {
    url.searchParams.set("id_token_hint", idTokenHint);
  }

  return url.toString();
}
