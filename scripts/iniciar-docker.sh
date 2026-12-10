#!/usr/bin/env bash
# scripts/iniciar-docker.sh — Única orden documentada de arranque del sistema.
#
# Requisitos: Git, Docker y un shell. No necesita .NET SDK ni openssl.
#
# Si no existe .env, lo crea a partir de .env.example (modo 0600) y rellena
# las credenciales locales con aleatoriedad generada dentro de una imagen Docker
# fijada. Nunca sobrescribe un .env existente ni imprime los valores generados.
# Después ejecuta: docker compose up --build -d

set -euo pipefail

cd "$(dirname "$0")/.."

IMAGEN_ALEATORIA="alpine:3.20"

# Genera un secreto alfanumérico (seguro para shell, sed, URI y Compose) dentro
# de la imagen Docker fijada. Sin símbolos que rompan sed ni las cadenas de conexión.
aleatorio_docker() {
    # Genera exactamente 32 caracteres alfanuméricos (seguro para shell, sed, URI y Compose).
    # Lee /dev/urandom sin límite hasta reunir 32 caracteres del alfabeto permitido.
    docker run --rm "$IMAGEN_ALEATORIA" sh -c 'LC_ALL=C tr -dc "A-Za-z0-9" < /dev/urandom | head -c 32; echo'
}

if [[ ! -f .env ]]; then
    cp .env.example .env
    chmod 600 .env

    # Reemplaza credenciales con valores generados en Docker (sin imprimirlos).
    POSTGRES_PASSWORD=$(aleatorio_docker)
    MONGO_PASSWORD=$(aleatorio_docker)
    REDIS_PASSWORD=$(aleatorio_docker)
    JWT_KEY=$(aleatorio_docker)
    AUTH_BOOTSTRAP_PASSWORD=$(aleatorio_docker)

    sed -i "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$POSTGRES_PASSWORD|" .env
    sed -i "s|^MONGO_PASSWORD=.*|MONGO_PASSWORD=$MONGO_PASSWORD|" .env
    sed -i "s|^REDIS_PASSWORD=.*|REDIS_PASSWORD=$REDIS_PASSWORD|" .env
    sed -i "s|^Jwt__Key=.*|Jwt__Key=$JWT_KEY|" .env
    sed -i "s|^AuthBootstrap__Password=.*|AuthBootstrap__Password=$AUTH_BOOTSTRAP_PASSWORD|" .env

    # Rellena también las contraseñas dentro de las cadenas de conexión.
    sed -i "s|^ConnectionStrings__Postgres=.*|ConnectionStrings__Postgres=Host=postgres;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=$POSTGRES_PASSWORD|" .env
    sed -i "s|^ConnectionStrings__Mongo=.*|ConnectionStrings__Mongo=mongodb://menus_app:$MONGO_PASSWORD@mongo:27017/fichas_nutricionales?authSource=admin|" .env
    sed -i "s|^ConnectionStrings__Redis=.*|ConnectionStrings__Redis=redis:6379,password=$REDIS_PASSWORD|" .env
fi

docker compose up --build -d
