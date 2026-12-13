# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Menus.Client/Menus.Client.csproj src/Menus.Client/
RUN dotnet restore src/Menus.Client/Menus.Client.csproj

COPY src/Menus.Client/ src/Menus.Client/
RUN dotnet publish src/Menus.Client/Menus.Client.csproj -c Release -o /app/publish --no-restore

FROM nginxinc/nginx-unprivileged:1.31.7-alpine3.24 AS runtime
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
COPY src/Menus.Client/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 8080
