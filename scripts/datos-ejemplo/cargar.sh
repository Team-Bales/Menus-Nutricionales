#!/usr/bin/env bash
# Carga los datos de ejemplo (#284) en los contenedores de docker compose: PostgreSQL y MongoDB.
#
# Requisitos: el stack levantado con `docker compose` (desde la raiz del repositorio)
# y las migraciones aplicadas (el servicio `migrator` termina 0; ver README).
# Lee credenciales y bases del archivo de variables (por defecto ../../.env).
# Variables opcionales:
#   ENV_FILE         otro archivo de variables (por defecto, ../../.env)
#   CONTENEDOR_POSTGRES   ID/nombre explícito del contenedor de postgres (flujo E2E de run.sh).
#   CONTENEDOR_MONGO      ID/nombre explícito del contenedor de mongo (flujo E2E de run.sh).
#
# Si CONTENEDOR_POSTGRES / CONTENEDOR_MONGO están definidos se usan como
# IDs/nombres explícitos (contrato de scripts/e2e/run.sh). Si no, se resuelve
# cada servicio con `docker compose --env-file "$ENV_FILE" ps -q postgres|mongo`
# (flujo normal de Compose). Cada resolución debe producir exactamente un
# contenedor, de lo contrario falla con un mensaje que no revela secretos.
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

# Resuelve el contenedor de un servicio: si la variable CONTENEDOR_* está
# definida se usa como ID/nombre explícito (flujo E2E de run.sh); en caso
# contrario se resuelve con `docker compose ps -q` (flujo normal de Compose).
# Cada resolución debe producir exactamente un contenedor.
resolver_contenedor() {
    local servicio="$1" variable="$2" id n
    if [[ -n "${!variable:-}" ]]; then
        id="${!variable}"
    else
        id="$(docker compose --env-file "$ENV_FILE" ps -q "$servicio")"
    fi
    if [[ -z "$id" ]]; then
        echo "No se encontro exactamente un contenedor para el servicio '$servicio'. Levante el stack con docker compose." >&2
        exit 1
    fi
    n="$(printf '%s\n' "$id" | grep -c .)"
    if [[ "$n" -ne 1 ]]; then
        echo "Se espero exactamente un contenedor para '$servicio' pero se resolvieron $n." >&2
        exit 1
    fi
    printf '%s\n' "$id"
}

ID_POSTGRES="$(resolver_contenedor postgres CONTENEDOR_POSTGRES)"
ID_MONGO="$(resolver_contenedor mongo CONTENEDOR_MONGO)"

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
# Como archivo y no por la entrada estándar: así mongosh no lo trata como una sesión interactiva.
# Las rutas del contenedor en `docker exec` van con doble barra: en Windows, Git Bash convierte en ruta de Windows un
# argumento que empieza por una sola / (y mongosh no encontraría el archivo); en Linux, //tmp es lo mismo que /tmp.
docker cp -q "$CARPETA/fichas-nutricionales.js" "$ID_MONGO:/tmp/fichas-nutricionales.js"
docker exec "$ID_MONGO" mongosh --quiet \
    "mongodb://$MONGO_USER:$MONGO_PASSWORD@localhost:27017/$MONGO_DB?authSource=admin" \
    --file //tmp/fichas-nutricionales.js
docker exec "$ID_MONGO" rm -f //tmp/fichas-nutricionales.js

echo "Listo. Usuarios de ejemplo: contraseña Demo1234! (ver README)."
