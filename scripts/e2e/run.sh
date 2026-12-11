#!/usr/bin/env bash
# scripts/e2e/run.sh - Único punto de entrada reproducible para las pruebas E2E (#92).
#
# Requisitos: Docker y .NET SDK 10. Se levanta PostgreSQL/MongoDB/Redis/API/Cliente con Docker Compose,
# se aplican las migraciones, se cargan los datos de ejemplo y se ejecutan sólo las pruebas
# Menus.E2E.Tests con Playwright (Chromium). Al terminar (éxito o fallo) se detienen los contenedores
# con `down -v` para que cada ejecución empiece con volúmenes nuevos.
set -euo pipefail

if ! command -v docker >/dev/null 2>&1; then
    echo "Docker es obligatorio para ejecutar las pruebas E2E." >&2
    exit 1
fi
if ! docker info >/dev/null 2>&1; then
    echo "El demonio de Docker no está disponible." >&2
    exit 1
fi

CARPETA="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RAIZ="$(cd "$CARPETA/../.." && pwd)"

# Credencial de los usuarios de demostración que carga scripts/datos-ejemplo. Si no se da por variable de
# entorno, se toma de la línea «Contraseña de todos» de su README (entorno de demostración, ya documentada
# allí), para no escribirla de nuevo en el código de las pruebas ni exigir un secreto de GitHub.
if [ -z "${MENUS_E2E_PASSWORD:-}" ]; then
    MENUS_E2E_PASSWORD="$(sed -n '/^Contraseña de todos/ s/.*\*\*`\(.*\)`\*\*.*/\1/p' "$RAIZ/scripts/datos-ejemplo/README.md" | head -1)"
fi
if [ -z "${MENUS_E2E_PASSWORD:-}" ]; then
    echo "No se encontró la credencial de demostración: define MENUS_E2E_PASSWORD o revisa scripts/datos-ejemplo/README.md." >&2
    exit 1
fi
export MENUS_E2E_PASSWORD
# Nombres de contenedor del proyecto E2E (-p menus-e2e, sin container_name en el compose).
# Docker Compose los nombra como menus-e2e-<servicio>-1; se pasan a cargar.sh.
export CONTENEDOR_POSTGRES="menus-e2e-postgres-1"
export CONTENEDOR_MONGO="menus-e2e-mongo-1"
export CONTENEDOR_REDIS="menus-e2e-redis-1"
# Carpeta de artefactos de fallo (traces y capturas): en la raíz, donde la busca el workflow.
export E2E_ARTIFACTS="$RAIZ/test-results"

# .env temporal con valores de prueba no sensibles y una clave JWT de al menos 32 bytes.
# Ni este archivo ni sus secretos se versionan; la clave JWT nunca se imprime por consola.
ENV_TMP="$(mktemp)"
JWT_KEY="$(head -c 32 /dev/urandom | base64 -w0)"
COMPOSE=(docker compose -f "$RAIZ/docker-compose.e2e.yml" --env-file "$ENV_TMP" -p menus-e2e)

cat > "$ENV_TMP" <<EOF
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://+:8080

POSTGRES_HOST=postgres
POSTGRES_PORT=5432
POSTGRES_DB=menus_nutricionales
POSTGRES_USER=menus_app
POSTGRES_PASSWORD=menus_app_pw

MONGO_HOST=mongo
MONGO_PORT=27017
MONGO_DB=fichas_nutricionales
MONGO_USER=menus_app
MONGO_PASSWORD=mongo_pw

REDIS_HOST=redis
REDIS_PORT=6379
REDIS_PASSWORD=redis_pw

# La API corre dentro de Docker: ve las bases por el nombre de su servicio, no por localhost.
# (Las herramientas del anfitrión, dotnet ef y los wait_for, usan sus propias cadenas con localhost.)
ConnectionStrings__Postgres=Host=postgres;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=menus_app_pw
ConnectionStrings__Mongo=mongodb://menus_app:mongo_pw@mongo:27017/fichas_nutricionales?authSource=admin
ConnectionStrings__Redis=redis:6379,password=redis_pw

Jwt__Key=$JWT_KEY
Jwt__Issuer=menus-nutricionales-api
Jwt__Audience=menus-nutricionales-api
Jwt__ExpiresMinutes=15
Jwt__ClockSkewSeconds=30

AuthBootstrap__Email=admin@ejemplo.com
AuthBootstrap__Password=bootstrap_pw_min_8_chars

IA__Habilitada=false
EOF

# El servicio api de docker-compose.yml declara `env_file: .env` (relativo a la raíz): hay que dejar ahí el .env
# temporal durante la ejecución. Si el desarrollador ya tiene un .env propio, se aparta y se restaura al salir.
ENV_RAIZ="$RAIZ/.env"
ENV_RESPALDO=""
if [ -e "$ENV_RAIZ" ]; then
    ENV_RESPALDO="$(mktemp)"
    cp -p "$ENV_RAIZ" "$ENV_RESPALDO"
fi
cp "$ENV_TMP" "$ENV_RAIZ"

cleanup() {
    local rc=$?
    if [ "$rc" -ne 0 ]; then
        echo "=== run.sh falló (código $rc): estado y final de los logs de la pila ===" >&2
        "${COMPOSE[@]}" ps -a >&2 2>&1 || true
        "${COMPOSE[@]}" logs --no-color --tail 80 api client >&2 2>&1 || true
    fi
    "${COMPOSE[@]}" down -v --remove-orphans >/dev/null 2>&1 || true
    if [ -n "$ENV_RESPALDO" ]; then
        mv -f "$ENV_RESPALDO" "$ENV_RAIZ"
    else
        rm -f "$ENV_RAIZ"
    fi
    rm -f "$ENV_TMP"
}
trap cleanup EXIT

# Cada ejecución empieza con volúmenes nuevos.
"${COMPOSE[@]}" down -v --remove-orphans

# Levanta primero solo las bases: la API no aplica las migraciones al arrancar y, sin las tablas, no llega a estar
# lista. Después de migrar y sembrar se levantan la API y el cliente (que expone el puerto 5000).
"${COMPOSE[@]}" up -d postgres mongo redis

# Espera de readiness con reintentos acotados (sin healthchecks de producción).
wait_for() {
    local desc="$1"; shift
    local max=30
    for i in $(seq 1 "$max"); do
        if eval "$@" >/dev/null 2>&1; then
            echo "Listo: $desc"
            return 0
        fi
        echo "Esperando $desc ($i/$max)..."
        sleep 2
    done
    echo "No se pudo confirmar la disponibilidad de $desc." >&2
    return 1
}

export PGPASSWORD=menus_app_pw
export MONGO_PASSWORD=mongo_pw
export REDIS_PASSWORD=redis_pw

wait_for PostgreSQL "pg_isready -h 127.0.0.1 -p 5432"
wait_for MongoDB "docker exec \"$CONTENEDOR_MONGO\" mongosh \"mongodb://menus_app:mongo_pw@localhost:27017/fichas_nutricionales?authSource=admin\" --quiet --eval 'db.runCommand({ping:1}).ok' | grep -q 1"
wait_for Redis "docker exec \"$CONTENEDOR_REDIS\" redis-cli -a \"$REDIS_PASSWORD\" ping | grep -q PONG"

# Aplica migraciones a PostgreSQL (la API no las aplica al arrancar).
# dotnet-ef viene fijado en dotnet-tools.json: se restaura por si el runner no lo tiene instalado.
dotnet tool restore >/dev/null
# dotnet ef necesita el project.assets.json de Infrastructure, que el restore del proyecto E2E no genera.
dotnet restore "$RAIZ/src/Menus.Infrastructure/Menus.Infrastructure.csproj" >/dev/null
dotnet ef database update \
    --project "$RAIZ/src/Menus.Infrastructure" \
    --startup-project "$RAIZ/src/Menus.Infrastructure" \
    --connection "Host=localhost;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=menus_app_pw"

# Carga los datos de ejemplo (lee el .env temporal).
ENV_FILE="$ENV_TMP" CONTENEDOR_POSTGRES="$CONTENEDOR_POSTGRES" CONTENEDOR_MONGO="$CONTENEDOR_MONGO" "$RAIZ/scripts/datos-ejemplo/cargar.sh"

# Con la base migrada y sembrada, levanta la API y el cliente y espera a que respondan.
"${COMPOSE[@]}" up -d api client
# Respuesta satisfactoria de la API: el servidor responde (código HTTP, sin imprimir cuerpo ni credenciales).
wait_for API "curl -s -o /dev/null --max-time 5 http://127.0.0.1:8080/api/auth/login"
# Respuesta satisfactoria del cliente en http://localhost:5000
wait_for Cliente "curl -sf http://localhost:5000/ | grep -qi 'menus'"

# Compila el proyecto E2E, instala Chromium con el playwright.ps1 generado en su salida y ejecuta solo ese ensamblado.
dotnet build "$RAIZ/tests/Menus.E2E.Tests/Menus.E2E.Tests.csproj" -c Release
PLAYWRIGHT_PS1="$RAIZ/tests/Menus.E2E.Tests/bin/Release/net10.0/playwright.ps1"
if [ -f "$PLAYWRIGHT_PS1" ] && command -v pwsh >/dev/null 2>&1; then
    pwsh "$PLAYWRIGHT_PS1" install --with-deps chromium
fi

dotnet test "$RAIZ/tests/Menus.E2E.Tests/Menus.E2E.Tests.csproj" -c Release --no-build
