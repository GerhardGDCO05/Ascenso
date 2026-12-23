FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY Ascenso.Auditoria.Domain/Ascenso.Auditoria.Domain.csproj Ascenso.Auditoria.Domain/
COPY Ascenso.Auditoria.Domain/packages.lock.json Ascenso.Auditoria.Domain/
COPY Ascenso.Auditoria.Application/Ascenso.Auditoria.Application.csproj Ascenso.Auditoria.Application/
COPY Ascenso.Auditoria.Application/packages.lock.json Ascenso.Auditoria.Application/
COPY Ascenso.Auditoria.Infrastructure/Ascenso.Auditoria.Infrastructure.csproj Ascenso.Auditoria.Infrastructure/
COPY Ascenso.Auditoria.Infrastructure/packages.lock.json Ascenso.Auditoria.Infrastructure/
COPY Ascenso.Auditoria.Api/Ascenso.Auditoria.Api.csproj Ascenso.Auditoria.Api/
COPY Ascenso.Auditoria.Api/packages.lock.json Ascenso.Auditoria.Api/

RUN dotnet restore Ascenso.Auditoria.Api/Ascenso.Auditoria.Api.csproj --locked-mode

COPY . .
RUN dotnet publish Ascenso.Auditoria.Api/Ascenso.Auditoria.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production

USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "Ascenso.Auditoria.Api.dll"]
