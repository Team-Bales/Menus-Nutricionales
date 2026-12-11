# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MenusNutricionales.slnx .
COPY src/Menus.Domain/Menus.Domain.csproj src/Menus.Domain/
COPY src/Menus.Application/Menus.Application.csproj src/Menus.Application/
COPY src/Menus.Infrastructure/Menus.Infrastructure.csproj src/Menus.Infrastructure/
COPY src/Menus.Api/Menus.Api.csproj src/Menus.Api/
RUN dotnet restore src/Menus.Api/Menus.Api.csproj

COPY src/Menus.Domain/ src/Menus.Domain/
COPY src/Menus.Application/ src/Menus.Application/
COPY src/Menus.Infrastructure/ src/Menus.Infrastructure/
COPY src/Menus.Api/ src/Menus.Api/

# dotnet-ef alineado con EF Core 10 (dotnet-tools.json: 10.0.13).
# Se añade al PATH para que esté disponible en la etapa migrator.
RUN dotnet tool install --global dotnet-ef --version 10.0.13
ENV PATH="$PATH:/root/.dotnet/tools"

RUN dotnet publish src/Menus.Api/Menus.Api.csproj -c Release -o /app/publish --no-restore

# Target migrator: construye el bundle de migraciones EF (ejecución única).
# No migra dentro del arranque normal de la API; el servicio migrator lo ejecuta aparte.
FROM build AS migrator
RUN dotnet ef migrations bundle \
    --project src/Menus.Infrastructure \
    --startup-project src/Menus.Infrastructure \
    --configuration Release \
    --output /app/bundle
ENTRYPOINT ["/app/bundle"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# El UID del usuario `app` del image base no se propaga entre stages; se
# redeclara aquí para poder referenciarlo en USER.
ARG APP_UID=1654
# Cliente HTTP mínimo para el healthcheck de la API (curl).
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Menus.Api.dll"]
