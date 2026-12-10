#!/usr/bin/env bash
# Carga los datos de ejemplo (#284) en los contenedores de docker compose: PostgreSQL y MongoDB.
#
# Requisitos: el stack levantado con `docker compose` (desde la raiz del repositorio)
# y las migraciones aplicadas (el servicio `migrator` termina 0; ver README).
# Lee credenciales y bases del archivo de variables (por defecto ../../.env).
# Variables opcionales:
#   ENV_FILE    otro archivo de variables (por defecto, ../../.env)
#
# No usa nombres fijos de contenedor ni CONTENEDOR_*: resuelve los IDs de los
# servicios `postgres` y `mongo` con `docker compose ps -q`, de modo que funciona
# con cualquier COMPOSE_PROJECT_NAME.
set -euo pipefail

CARPETA="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENV_FILE="${ENV_FILE:-$CARPETA/../../.env}"

if [[ ! -f "$ENV_FILE" ]]; then
    echo "No encuentro $ENV_FILE. Copie .env.example a .env y complételo." >&2
    exit 1
fi

leer() { grep -E "^$1=" "$ENV_FILE" | tail -n 1 | cut -d= -f2-; }
POSTGRES_USER="$(leer POSTGRES_USER)"
POSTGRES_DB="$(leer POSTGRES_DB)"
MONGO_USER="$(leer MONGO_USER)"
MONGO_PASSWORD="$(leer MONGO_PASSWORD)"
MONGO_DB="$(leer MONGO_DB)"

# IDs dinamicos de Compose: sin container_name fijo ni overrides CONTENEDOR_*.
ID_POSTGRES="$(docker compose --env-file "$ENV_FILE" ps -q postgres)"
ID_MONGO="$(docker compose --env-file "$ENV_FILE" ps -q mongo)"
if [[ -z "$ID_POSTGRES" ]]; then
    echo "No se encontro el contenedor del servicio postgres. Levante el stack con docker compose." >&2
    exit 1
fi
if [[ -z "$ID_MONGO" ]]; then
    echo "No se encontro el contenedor del servicio mongo. Levante el stack con docker compose." >&2
    exit 1
fi

echo "PostgreSQL ($ID_POSTGRES, base $POSTGRES_DB)"
if ! docker exec "$ID_POSTGRES" psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Atc \
        "SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NOT NULL" | grep -q t; then
    echo "  La base no tiene las migraciones aplicadas. Ejecute el migrator antes (docker compose up migrator)." >&2
    exit 1
fi
docker exec -i "$ID_POSTGRES" psql -q -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" \
    < "$CARPETA/datos-ejemplo.sql"
echo "  Datos cargados."

echo "MongoDB ($ID_MONGO, base $MONGO_DB)"
docker cp -q "$CARPETA/fichas-nutricionales.js" "$ID_MONGO:/tmp/fichas-nutricionales.js"
docker exec "$ID_MONGO" mongosh --quiet \
    "mongodb://$MONGO_USER:$MONGO_PASSWORD@localhost:27017/$MONGO_DB?authSource=admin" \
    --file /tmp/fichas-nutricionales.js
docker exec "$ID_MONGO" rm -f /tmp/fichas-nutricionales.js

echo "Listo. Usuarios de ejemplo: contraseña Demo1234! (ver README)."
