FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY Ascenso.Programas.Domain/Ascenso.Programas.Domain.csproj Ascenso.Programas.Domain/
COPY Ascenso.Programas.Domain/packages.lock.json Ascenso.Programas.Domain/
COPY Ascenso.Programas.Application/Ascenso.Programas.Application.csproj Ascenso.Programas.Application/
COPY Ascenso.Programas.Application/packages.lock.json Ascenso.Programas.Application/
COPY Ascenso.Programas.Infrastructure/Ascenso.Programas.Infrastructure.csproj Ascenso.Programas.Infrastructure/
COPY Ascenso.Programas.Infrastructure/packages.lock.json Ascenso.Programas.Infrastructure/
COPY Ascenso.Programas.Api/Ascenso.Programas.Api.csproj Ascenso.Programas.Api/
COPY Ascenso.Programas.Api/packages.lock.json Ascenso.Programas.Api/

RUN dotnet restore Ascenso.Programas.Api/Ascenso.Programas.Api.csproj --locked-mode

COPY . .
RUN dotnet publish Ascenso.Programas.Api/Ascenso.Programas.Api.csproj \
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

ENTRYPOINT ["dotnet", "Ascenso.Programas.Api.dll"]
