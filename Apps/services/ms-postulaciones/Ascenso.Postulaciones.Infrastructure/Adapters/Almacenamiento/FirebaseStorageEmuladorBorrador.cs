namespace Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;

internal static class FirebaseStorageEmuladorBorrador
{
    public static Uri CrearBaseUri(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        if (!Uri.TryCreate($"http://{host.Trim()}", UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                "El host de Firebase Storage Emulator debe ser un host HTTP sin ruta.");
        }

        return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
    }

    public static string CrearUrlLectura(Uri baseUri, string bucket, string objeto)
        => $"{baseUri.GetLeftPart(UriPartial.Authority)}"
            + $"/v0/b/{Uri.EscapeDataString(bucket)}"
            + $"/o/{Uri.EscapeDataString(objeto)}?alt=media";
}
