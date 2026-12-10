#!/usr/bin/env bash
# scripts/verificar-docker-compose.sh — Smoke test del despliegue solo con Docker.
#
# Valida:
#   1. Hacia fuera solo se publica nginx (client, puerto 5000).
#   2. Redis exige contraseña y la API la usa.
#   3. Los comandos healthcheck no contienen secretos literales.
#   4. Desde ausencia de .env, scripts/iniciar-docker.sh levanta el stack
#      con COMPOSE_PROJECT_NAME exclusivo.
#   5. migrator termina con código 0 (one-shot).
#   6. Los cinco servicios largos (postgres, mongo, redis, api, client)
#      figuran healthy.
#   7. GET http://localhost:5000/api/health = Healthy / 200.
#   8. Segunda ejecución del migrador: idempotente, termina 0.
#   9. Degraded / 200 al detener Mongo y al detener Redis (restaurando después).
#  10. Unhealthy / 503 al detener PostgreSQL (restaurando después).
#
# El trap solo ejecuta docker compose down -v --remove-orphans sobre el
# nombre de proyecto usado y elimina únicamente el .env temporal que él creó.
# Si detecta un .env previo, no lo borra ni modifica.
set -euo pipefail

cd "$(dirname "$0")/.."

# Nombre exclusivo del proyecto de Compose para este smoke.
PROJECT_NAME="menus-smoke-$(date +%s)-$$"
export COMPOSE_PROJECT_NAME="$PROJECT_NAME"

tmp=$(mktemp -d)
env_temporal=false

# Devuelve el campo STATUS del contenedor del servicio dado, o vacío si no existe.
# docker compose ps de esta versión no soporta filtros --filter, así que se busca por
# el nombre del contenedor (<proyecto>_<servicio>-1).
estado_servicio() {
    # --all incluye contenedores ya detenidos (p. ej. el migrator one-shot, restart: no).
    # Se busca por el nombre del servicio (columna SERVICE), no por el nombre del contenedor.
    docker compose -p "$PROJECT_NAME" ps --all --format "{{.Service}} {{.Status}}" 2>/dev/null \
        | grep "^$1 " | head -1 | cut -d' ' -f2-
}

limpiar() {
    docker compose -p "$PROJECT_NAME" down -v --remove-orphans > /dev/null 2>&1 || true
    if $env_temporal; then
        rm -f .env
    fi
    rm -rf "$tmp"
}
trap limpiar EXIT

# ---------------------------------------------------------------------------
# 0. Si no existe .env, crear uno temporal a partir de .env.example con
#    credenciales de prueba (no valores secretos reales). Nunca tocar un .env
#    previo.
# ---------------------------------------------------------------------------
if [[ ! -f .env ]]; then
    cp .env.example .env
    env_temporal=true
    # Credenciales de prueba fijas (no secretos reales) para el smoke.
    sed -i 's|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=smoke_postgres_pw|' .env
    sed -i 's|^MONGO_PASSWORD=.*|MONGO_PASSWORD=smoke_mongo_pw|' .env
    sed -i 's|^REDIS_PASSWORD=.*|REDIS_PASSWORD=smoke_redis_pw|' .env
    sed -i 's|^Jwt__Key=.*|Jwt__Key=smoke_jwt_key_de_al_menos_treinta_y_dos_bytes|' .env
    sed -i 's|^AuthBootstrap__Password=.*|AuthBootstrap__Password=smoke_bootstrap_pw|' .env
    sed -i 's|^ConnectionStrings__Postgres=.*|ConnectionStrings__Postgres=Host=postgres;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=smoke_postgres_pw|' .env
    sed -i 's|^ConnectionStrings__Mongo=.*|ConnectionStrings__Mongo=mongodb://menus_app:smoke_mongo_pw@mongo:27017/fichas_nutricionales?authSource=admin|' .env
    sed -i 's|^ConnectionStrings__Redis=.*|ConnectionStrings__Redis=redis:6379,password=smoke_redis_pw|' .env
fi

# ---------------------------------------------------------------------------
# 1. Verificación estática: docker-compose config sin secretos literales
#    en los healthcheck; solo nginx publicado hacia fuera.
# ---------------------------------------------------------------------------
docker compose -f docker-compose.yml config --format json > "$tmp/base.json"
docker compose -f docker-compose.yml -f docker-compose.dev.yml config --format json > "$tmp/dev.json"

python3 - "$tmp/base.json" "$tmp/dev.json" <<'PY'
import json, sys, re

base = json.load(open(sys.argv[1]))["services"]
dev = json.load(open(sys.argv[2]))["services"]
fallos = []

# 1a. Hacia fuera solo se publica nginx.
for nombre, servicio in base.items():
    puertos = servicio.get("ports", [])
    if nombre == "client":
        if [p.get("target") for p in puertos] != [80]:
            fallos.append(f"client debe publicar solo el puerto 80 de nginx; publica {puertos}")
    elif puertos:
        fallos.append(f"{nombre} no debe publicar puertos en docker-compose.yml; publica {puertos}")

# 1b. Redis exige contraseña y la API la usa.
comando = base["redis"].get("command") or []
clave = comando[comando.index("--requirepass") + 1] if "--requirepass" in comando[:-1] else ""
if not clave.strip():
    fallos.append(f"redis debe arrancar con --requirepass y una contraseña; command = {comando}")
cadena = base["api"].get("environment", {}).get("ConnectionStrings__Redis", "")
if "password=" not in cadena:
    fallos.append("la API debe conectarse a Redis con password= en ConnectionStrings__Redis")

# 1c. Los healthcheck no contienen secretos literales.
patrones_sospechosos = ["change_me", "smoke_", "cambiar_por", "tu-clave"]
for nombre, servicio in base.items():
    hc = servicio.get("healthcheck")
    if not hc:
        continue
    test = hc.get("test", [])
    texto = " ".join(str(t) for t in test)
    for p in patrones_sospechosos:
        if p in texto:
            fallos.append(f"healthcheck de {nombre} contiene literal sospechoso '{p}': {test}")
    # Credenciales no deben interpolar literales: solo $$VAR o variables de entorno.
    if re.search(r'(?<!\$)\$(POSTGRES|MONGO|REDIS|Jwt|AuthBootstrap)_', texto):
        fallos.append(f"healthcheck de {nombre} interpola variable de entorno sin $$: {test}")

# 1d. Para desarrollar, las bases se publican solo en 127.0.0.1.
for nombre, servicio in dev.items():
    for puerto in servicio.get("ports", []):
        if nombre != "client" and puerto.get("host_ip") != "127.0.0.1":
            fallos.append(f"docker-compose.dev.yml publica {nombre}:{puerto.get('published')} fuera de 127.0.0.1")

for fallo in fallos:
    print("✗", fallo)
if fallos:
    sys.exit(1)
print("✓ docker-compose: solo nginx publicado, Redis con contraseña, healthchecks sin secretos literales, bases de desarrollo en 127.0.0.1")
PY

# ---------------------------------------------------------------------------
# 2. Levantar el stack con scripts/iniciar-docker.sh (desde ausencia de .env).
# ---------------------------------------------------------------------------
echo "→ Levantando stack con scripts/iniciar-docker.sh (proyecto $PROJECT_NAME)..."
bash scripts/iniciar-docker.sh

# Segunda ejecución: no debe sobrescribir ni tocar el .env ya creado.
env_antes=$(sha256sum .env | cut -d' ' -f1)
modo_antes=$(stat -c '%a' .env)
bash scripts/iniciar-docker.sh > /dev/null
env_despues=$(sha256sum .env | cut -d' ' -f1)
modo_despues=$(stat -c '%a' .env)
if [[ "$env_antes" != "$env_despues" || "$modo_antes" != "$modo_despues" ]]; then
    echo "✗ La segunda ejecución de iniciar-docker.sh modificó el .env"
    exit 1
fi
echo "✓ .env intacto tras segunda ejecución de iniciar-docker.sh (modo $modo_despues)"

# ---------------------------------------------------------------------------
# 3. Esperar a que migrator termine (exited 0).
# ---------------------------------------------------------------------------
echo "→ Esperando a que migrator termine (one-shot)..."
migrador_ok=false
for i in $(seq 1 60); do
    estado=$(estado_servicio migrator)
    if echo "$estado" | grep -qi "Exited (0)"; then
        migrador_ok=true
        break
    fi
    if echo "$estado" | grep -qi "Exited (1\|Error\|Fail"; then
        echo "✗ migrator terminó con error: $estado"
        exit 1
    fi
    sleep 2
done
if ! $migrador_ok; then
    echo "✗ migrator no terminó con exited (0) en el tiempo esperado"
    docker compose -p "$PROJECT_NAME" ps migrator >&2 || true
    exit 1
fi
echo "✓ migrator terminó con exited (0)"

# ---------------------------------------------------------------------------
# 4. Esperar a que los cinco servicios largos estén healthy.
# ---------------------------------------------------------------------------
SERVICIOS_LARGOS="postgres mongo redis api client"
echo "→ Esperando a que los servicios largos estén healthy: $SERVICIOS_LARGOS"
todos_healthy=false
for i in $(seq 1 120); do
    todos_healthy=true
    for svc in $SERVICIOS_LARGOS; do
        estado=$(estado_servicio "$svc")
        if ! echo "$estado" | grep -qi "healthy"; then
            todos_healthy=false
            break
        fi
    done
    if $todos_healthy; then
        break
    fi
    sleep 3
done
if ! $todos_healthy; then
    echo "✗ No todos los servicios largos están healthy"
    docker compose -p "$PROJECT_NAME" ps >&2 || true
    exit 1
fi
echo "✓ Los cinco servicios largos están healthy"

# ---------------------------------------------------------------------------
# 5. Verificar migrator figura como exited (0) en docker compose ps.
# ---------------------------------------------------------------------------
estado_migrador=$(estado_servicio migrator)
if ! echo "$estado_migrador" | grep -qi "Exited (0)"; then
    echo "✗ migrator no figura como exited (0): $estado_migrador"
    exit 1
fi
echo "✓ migrator figura como exited (0)"

# ---------------------------------------------------------------------------
# 6. GET http://localhost:5000/api/health = Healthy / 200.
# ---------------------------------------------------------------------------
echo "→ Comprobando GET http://localhost:5000/api/health ..."
salud_ok=false
for i in $(seq 1 30); do
    codigo=$(curl -s -o /tmp/salud_cuerpo.txt -w "%{http_code}" http://localhost:5000/api/health 2>/dev/null || echo "000")
    if [[ "$codigo" == "200" ]]; then
        cuerpo=$(cat /tmp/salud_cuerpo.txt)
        if [[ "$cuerpo" == "Healthy" ]]; then
            salud_ok=true
            break
        fi
    fi
    sleep 2
done
if ! $salud_ok; then
    echo "✗ /api/health no respondió Healthy/200 (último código: $codigo)"
    cat /tmp/salud_cuerpo.txt 2>/dev/null || true
    exit 1
fi
echo "✓ GET /api/health = Healthy / 200"

# ---------------------------------------------------------------------------
# 7. Segunda ejecución idempotente del migrador (termina 0 sin cambios).
# ---------------------------------------------------------------------------
echo "→ Segunda ejecución idempotente del migrador..."
docker compose -p "$PROJECT_NAME" up --no-deps --build migrator > "$tmp/migrador2.log" 2>&1
# docker compose up devuelve el código de salida del contenedor del servicio.
# Como migrator es restart: no, up lo ejecuta y espera.
if [[ $? -ne 0 ]]; then
    echo "✗ Segunda ejecución del migrador falló"
    exit 1
fi
echo "✓ Segunda ejecución del migrador terminada (idempotente)"

# ---------------------------------------------------------------------------
# 8. Degraded / 200 al detener Mongo (y restaurar).
# ---------------------------------------------------------------------------
echo "→ Deteniendo Mongo para verificar Degraded / 200..."
docker compose -p "$PROJECT_NAME" stop mongo
degradado_mongo=false
for i in $(seq 1 30); do
    codigo=$(curl -s -o /tmp/salud_cuerpo.txt -w "%{http_code}" http://localhost:5000/api/health 2>/dev/null || echo "000")
    if [[ "$codigo" == "200" ]]; then
        cuerpo=$(cat /tmp/salud_cuerpo.txt)
        if [[ "$cuerpo" == "Degraded" ]]; then
            degradado_mongo=true
            break
        fi
    fi
    sleep 2
done
if ! $degradado_mongo; then
    echo "✗ Mongo caído no produjo Degraded/200 (código: $codigo, cuerpo: $(cat /tmp/salud_cuerpo.txt 2>/dev/null))"
    exit 1
fi
echo "✓ Mongo caído → Degraded / 200"
echo "→ Restaurando Mongo..."
docker compose -p "$PROJECT_NAME" start mongo
for i in $(seq 1 30); do
    estado=$(estado_servicio mongo)
    if echo "$estado" | grep -qi "healthy"; then
        break
    fi
    sleep 2
done

# ---------------------------------------------------------------------------
# 9. Degraded / 200 al detener Redis (y restaurar).
# ---------------------------------------------------------------------------
echo "→ Deteniendo Redis para verificar Degraded / 200..."
docker compose -p "$PROJECT_NAME" stop redis
degradado_redis=false
for i in $(seq 1 30); do
    codigo=$(curl -s -o /tmp/salud_cuerpo.txt -w "%{http_code}" http://localhost:5000/api/health 2>/dev/null || echo "000")
    if [[ "$codigo" == "200" ]]; then
        cuerpo=$(cat /tmp/salud_cuerpo.txt)
        if [[ "$cuerpo" == "Degraded" ]]; then
            degradado_redis=true
            break
        fi
    fi
    sleep 2
done
if ! $degradado_redis; then
    echo "✗ Redis caído no produjo Degraded/200 (código: $codigo, cuerpo: $(cat /tmp/salud_cuerpo.txt 2>/dev/null))"
    exit 1
fi
echo "✓ Redis caído → Degraded / 200"
echo "→ Restaurando Redis..."
docker compose -p "$PROJECT_NAME" start redis
for i in $(seq 1 30); do
    estado=$(estado_servicio redis)
    if echo "$estado" | grep -qi "healthy"; then
        break
    fi
    sleep 2
done

# ---------------------------------------------------------------------------
# 10. Unhealthy / 503 al detener PostgreSQL (y restaurar).
# ---------------------------------------------------------------------------
echo "→ Deteniendo PostgreSQL para verificar Unhealthy / 503..."
docker compose -p "$PROJECT_NAME" stop postgres
insaludable_postgres=false
for i in $(seq 1 30); do
    codigo=$(curl -s -o /tmp/salud_cuerpo.txt -w "%{http_code}" http://localhost:5000/api/health 2>/dev/null || echo "000")
    if [[ "$codigo" == "503" ]]; then
        cuerpo=$(cat /tmp/salud_cuerpo.txt)
        if [[ "$cuerpo" == "Unhealthy" ]]; then
            insaludable_postgres=true
            break
        fi
    fi
    sleep 2
done
if ! $insaludable_postgres; then
    echo "✗ PostgreSQL caído no produjo Unhealthy/503 (código: $codigo, cuerpo: $(cat /tmp/salud_cuerpo.txt 2>/dev/null))"
    exit 1
fi
echo "✓ PostgreSQL caído → Unhealthy / 503"
echo "→ Restaurando PostgreSQL..."
docker compose -p "$PROJECT_NAME" start postgres
for i in $(seq 1 30); do
    estado=$(estado_servicio postgres)
    if echo "$estado" | grep -qi "healthy"; then
        break
    fi
    sleep 2
done

# ---------------------------------------------------------------------------
# 11. Verificar que /api/health vuelve a Healthy tras restaurar todo.
# ---------------------------------------------------------------------------
echo "→ Verificando que /api/health vuelve a Healthy tras restaurar..."
salud_ok=false
for i in $(seq 1 30); do
    codigo=$(curl -s -o /tmp/salud_cuerpo.txt -w "%{http_code}" http://localhost:5000/api/health 2>/dev/null || echo "000")
    if [[ "$codigo" == "200" ]]; then
        cuerpo=$(cat /tmp/salud_cuerpo.txt)
        if [[ "$cuerpo" == "Healthy" ]]; then
            salud_ok=true
            break
        fi
    fi
    sleep 2
done
if ! $salud_ok; then
    echo "✗ /api/health no volvió a Healthy/200 tras restaurar (código: $codigo)"
    exit 1
fi
echo "✓ /api/health = Healthy / 200 tras restaurar todo"

echo ""
echo "✓ Smoke test Docker completado con éxito"
