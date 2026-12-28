FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY Ascenso.Postulaciones.Domain/Ascenso.Postulaciones.Domain.csproj Ascenso.Postulaciones.Domain/
COPY Ascenso.Postulaciones.Domain/packages.lock.json Ascenso.Postulaciones.Domain/
COPY Ascenso.Postulaciones.Application/Ascenso.Postulaciones.Application.csproj Ascenso.Postulaciones.Application/
COPY Ascenso.Postulaciones.Application/packages.lock.json Ascenso.Postulaciones.Application/
COPY Ascenso.Postulaciones.Infrastructure/Ascenso.Postulaciones.Infrastructure.csproj Ascenso.Postulaciones.Infrastructure/
COPY Ascenso.Postulaciones.Infrastructure/packages.lock.json Ascenso.Postulaciones.Infrastructure/
COPY Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj Ascenso.Postulaciones.Api/
COPY Ascenso.Postulaciones.Api/packages.lock.json Ascenso.Postulaciones.Api/

RUN dotnet restore Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj --locked-mode

COPY . .
RUN dotnet restore Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj --locked-mode
RUN dotnet publish Ascenso.Postulaciones.Api/Ascenso.Postulaciones.Api.csproj \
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

ENTRYPOINT ["dotnet", "Ascenso.Postulaciones.Api.dll"]
