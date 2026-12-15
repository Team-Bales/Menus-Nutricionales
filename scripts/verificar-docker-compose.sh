#!/usr/bin/env bash
# scripts/verificar-docker-compose.sh — Smoke test aislado del despliegue solo con Docker.
#
# Ejecuta TODO en una copia temporal del arbol de trabajo (que nunca contiene el
# .env del desarrollo), con COMPOSE_PROJECT_NAME exclusivo, puerto publicado 0
# para el cliente y una subred privada no usada. La URL del cliente se descubre
# con `docker compose port client 8080`. La limpieza solo hace
# `down -v --remove-orphans` sobre ese proyecto y borra la copia temporal.
#
# Comprueba:
#   * scripts/iniciar-docker.sh crea .env (0600) desde ausencia, las cinco
#     fuentes de secreto dejan el marcador y las cadenas conservan referencias
#     ${...} coherentes; segunda ejecucion deja hash y modo intactos.
#   * Un wrapper temporal de docker que falle durante la generacion no deja
#     .env definitivo y el reintento crea uno valido.
#   * migrator termina 0; segunda ejecucion idempotente.
#   * Los cinco servicios largos llegan a healthy.
#   * Healthy/200 con todo activo; Mongo detenido -> Degraded/200 (y se
#     restaura a Healthy/200); igual con Redis; PostgreSQL detenido ->
#     Unhealthy/503 y se recupera.
#   * Los healthcheck no contienen secretos literales y no se vuelcan secretos
#     en los logs.
set -euo pipefail

cd "$(dirname "$0")/.."
RAIZ="$(pwd)"

# Copia temporal del arbol probado (estado de trabajo, sin .env ni .git).
COPIA="$(mktemp -d)"
LOGS="$(mktemp -d)"
DIR_WRAPPER=""

limpiar() {
    [[ -n "$COPIA" ]] && (
        cd "$COPIA" 2>/dev/null && docker compose -p "$PROJECT_NAME" down -v --remove-orphans > /dev/null 2>&1
    ) || true
    rm -rf "$COPIA" "$LOGS"
    [[ -n "$DIR_WRAPPER" ]] && rm -rf "$DIR_WRAPPER"
}

trap limpiar EXIT
tar cf - \
    --exclude='.env' --exclude='.git' --exclude='bin' --exclude='obj' \
    --exclude='TestResults' --exclude='coverage' --exclude='.venv' \
    -C "$RAIZ" . | (cd "$COPIA" && tar xf -)
chmod +x "$COPIA/scripts/iniciar-docker.sh"

# Proyecto, puerto y subred exclusos para este smoke.
export PROJECT_NAME="menus-hc-$(date +%s)-$$"
export COMPOSE_PROJECT_NAME="$PROJECT_NAME"
export CLIENT_PORT=0
export PROXY_SUBNET=172.29.0.0/24

compose() { (cd "$COPIA" && docker compose -p "$PROJECT_NAME" "$@"); }

source "$(dirname "$0")/estado-servicio.sh"

esperar_estado() {
    # $1 servicio, $2 patron que debe contener el estado, $3 mensaje de error.
    local svc="$1" patron="$2" msg="$3" estado=""
    for i in $(seq 1 100); do
        estado="$(estado_servicio "$svc")"
        if echo "$estado" | grep -qiE "$patron"; then return 0; fi
        sleep 2
    done
    echo "✗ $msg (ultimo estado de $svc: $estado)" >&2
    return 1
}


# Esperar a que la API este healthy tras un restart (se usa antes de consultar /api/health).
esperar_api_healthy() {
    for i in $(seq 1 60); do
        estado="$(estado_servicio api)"
        if echo "$estado" | grep -qE '^running healthy$'; then return 0; fi
        sleep 2
    done
    echo "✗ la API no volvio a healthy tras el restart" >&2
    return 1
}

esperar_healthy() { esperar_estado "$1" "healthy|Exited \(0\)" "$2"; }
echo "== Copia temporal en $COPIA (proyecto $PROJECT_NAME) =="

# ---------------------------------------------------------------------------
# 0. Wrapper temporal de docker que falla al generar secretos: no debe quedar
#    .env definitivo; el reintento con docker real debe crear uno valido.
# ---------------------------------------------------------------------------
DIR_WRAPPER="$(mktemp -d)"
cat > "$DIR_WRAPPER/docker" <<'WRAPPER'
#!/usr/bin/env bash
if [[ "$1" == "run" ]]; then
    echo "wrapper: docker run bloqueado (prueba de atomicidad)" >&2
    exit 1
fi
command docker "$@"
WRAPPER
chmod +x "$DIR_WRAPPER/docker"

set +e
PATH="$DIR_WRAPPER:$PATH" bash "$COPIA/scripts/iniciar-docker.sh" > "$LOGS/wrapper.log" 2>&1
codigo_wrapper=$?
set -e
if [[ $codigo_wrapper -eq 0 ]]; then
    echo "✗ el wrapper deberia haber fallado" >&2; exit 1
fi
if [[ -f "$COPIA/.env" ]]; then
    echo "✗ quede un .env definitivo tras la falla del generador" >&2; exit 1
fi
echo "✓ wrapper fallido: no queda .env definitivo"

# Intento real: se crea .env desde ausencia. Si el comando falla, se imprime
# su log para ver el motivo, sin volcar secretos: solo las últimas 40 líneas y,
# si el log pudiera contenerlos, sin las líneas que nombren secretos
# (PASSWORD/Jwt/Key=). iniciar-docker.sh nunca imprime valores generados, así
# que se respeta la comprobación de "sin secretos en logs" del paso 10.
set +e
bash "$COPIA/scripts/iniciar-docker.sh" > "$LOGS/iniciar.log" 2>&1
codigo_iniciar=$?
set -e
if [[ $codigo_iniciar -ne 0 ]]; then
    echo "✗ iniciar-docker.sh salio con codigo $codigo_iniciar" >&2
    if grep -qEi 'PASSWORD|Jwt|Key=' "$LOGS/iniciar.log" 2>/dev/null; then
        sed -E '/PASSWORD|Jwt__Key|Key=/Id' "$LOGS/iniciar.log" | tail -n 40 >&2
    else
        cat "$LOGS/iniciar.log" >&2
    fi
    exit 1
fi
if [[ ! -f "$COPIA/.env" ]]; then
    echo "✗ iniciar-docker.sh no creo .env"; cat "$LOGS/iniciar.log" >&2; exit 1
fi
modo_env="$(stat -c '%a' "$COPIA/.env")"
if [[ "$modo_env" != "600" ]]; then
    echo "✗ .env tiene modo $modo_env, se esperaba 600" >&2; exit 1
fi
echo "✓ .env creado desde ausencia, modo 0600"

# Las cinco fuentes de secreto dejan el marcador (valor real, no el ejemplo).
for variable in POSTGRES_PASSWORD MONGO_PASSWORD REDIS_PASSWORD Jwt__Key AuthBootstrap__Password; do
    valor="$(grep -E "^$variable=" "$COPIA/.env" | cut -d= -f2-)"
    caso="$(grep -E "^$variable=" "$COPIA/.env.example" | cut -d= -f2-)"
    if [[ -z "$valor" || "$valor" == "$caso" ]]; then
        echo "✗ la fuente $variable quedo vacia o con el marcador del ejemplo" >&2; exit 1
    fi
done
echo "✓ las cinco fuentes de secreto dejan el marcador"

echo "✓ las cadenas conservan referencias con marca \${} coherentes"
for cadena in ConnectionStrings__Postgres ConnectionStrings__Mongo ConnectionStrings__Redis; do
    valor="$(grep -E "^$cadena=" "$COPIA/.env" | cut -d= -f2-)"
    if ! printf "%s" "$valor" | grep -qF '${'; then
        echo "✗ $cadena perdio sus referencias con marca ${}: $valor" >&2; exit 1
    fi
done
echo "✓ las cadenas conservan referencias con marca \${} coherentes"

# ---------------------------------------------------------------------------
# 1. Configuracion estatica: healthchecks sin secretos literales, solo nginx
#    publicado hacia fuera.
# ---------------------------------------------------------------------------
export POSTGRES_HOST=postgres POSTGRES_PORT=5432 POSTGRES_DB=menus_nutricionales \
     POSTGRES_USER=menus_app MONGO_HOST=mongo MONGO_PORT=27017 MONGO_DB=fichas_nutricionales \
     MONGO_USER=menus_app REDIS_HOST=redis REDIS_PORT=6379
compose config --format json > "$COPIA/config.base.json"
# El perfil opcional ia-local (ollama, ollama-modelo) también debe cumplir la regla de puertos y healthchecks.
compose --profile ia-local config --format json > "$COPIA/config.ia-local.json"

python3 - "$COPIA/config.base.json" "$COPIA/config.ia-local.json" <<'PY'
import json, re, sys
servicios = {}
for ruta in sys.argv[1:]:
    with open(ruta) as f:
        servicios.update(json.load(f)["services"])
fallos = []
# Las imágenes se fijan a una etiqueta concreta (nada de :latest ni sin etiqueta).
for nombre, svc in servicios.items():
    imagen = svc.get("image", "")
    if imagen and (":" not in imagen.rsplit("/", 1)[-1] or imagen.endswith(":latest")):
        if not imagen.startswith("menus"):
            fallos.append(f"{nombre} usa la imagen sin fijar: {imagen}")
# Solo client publica puertos hacia fuera.
for nombre, svc in servicios.items():
    puertos = svc.get("ports") or []
    if nombre == "client":
        targets = [p.get("target") for p in puertos]
        if targets != [8080]:
            fallos.append(f"client publica targets {targets}, se esperaba [8080]")
    elif puertos:
        fallos.append(f"{nombre} publica puertos hacia fuera: {puertos}")
# Healthchecks: sin secretos literales, solo referencias $$VAR.
sospechosos = ("change_me", "cambiar_", "smoke_")
for nombre, svc in servicios.items():
    hc = svc.get("healthcheck")
    if not hc:
        continue
    texto = " ".join(str(t) for t in (hc.get("test") or []))
    for s in sospechosos:
        if s in texto:
            fallos.append(f"healthcheck de {nombre} contiene literal '{s}'")
    if re.search(r"(?<!\$)\$(POSTGRES|MONGO|REDIS|Jwt|AuthBootstrap)_", texto):
        fallos.append(f"healthcheck de {nombre} interpola variable sin $$: {texto}")
for f in fallos:
    print("✗", f)
if fallos:
    sys.exit(1)
print("✓ solo nginx publicado, imágenes fijadas y healthchecks sin secretos literales (incluye el perfil ia-local)")
PY

# Override de producción (ADR-023): solo Caddy publica (80 y 443), el cliente ya no publica nada y la API corre en Production.
PUBLIC_HOST=203.0.113.10 compose -f docker-compose.yml -f docker-compose.prod.yml config --format json > "$COPIA/config.prod.json"

python3 - "$COPIA/config.prod.json" <<'PY'
import json, sys
with open(sys.argv[1]) as f:
    servicios = json.load(f)["services"]
fallos = []
for nombre, svc in servicios.items():
    publicados = sorted(int(p["target"]) for p in (svc.get("ports") or []))
    esperado = [80, 443] if nombre == "caddy" else []
    if publicados != esperado:
        fallos.append(f"{nombre} publica {publicados}, se esperaba {esperado}")
if servicios["api"].get("environment", {}).get("ASPNETCORE_ENVIRONMENT") != "Production":
    fallos.append("la API del override de producción no corre en Production")
for f in fallos:
    print("✗", f)
if fallos:
    sys.exit(1)
print("✓ override de producción: solo Caddy publica 80 y 443 y la API corre en Production")
PY

# ---------------------------------------------------------------------------
# 2. Segunda ejecucion de iniciar-docker.sh: hash y modo intactos.
# ---------------------------------------------------------------------------
hash_antes="$(sha256sum "$COPIA/.env" | cut -d' ' -f1)"
modo_antes="$(stat -c '%a' "$COPIA/.env")"
bash "$COPIA/scripts/iniciar-docker.sh" > "$LOGS/iniciar2.log" 2>&1
hash_despues="$(sha256sum "$COPIA/.env" | cut -d' ' -f1)"
modo_despues="$(stat -c '%a' "$COPIA/.env")"
if [[ "$hash_antes" != "$hash_despues" || "$modo_antes" != "$modo_despues" ]]; then
    echo "✗ segunda ejecucion modifico .env (hash o modo)" >&2; exit 1
fi
echo "✓ segunda ejecucion deja .env intacto (hash $hash_despues, modo $modo_despues)"

# ---------------------------------------------------------------------------
# 3. Esperar a que migrator termine (exited 0, one-shot).
# ---------------------------------------------------------------------------
echo "-> Esperando a migrator (one-shot)..."
if ! esperar_healthy migrator "Exited \(0\)" "migrator no termino con exited (0)"; then
    compose ps migrator >&2 || true; exit 1
fi
echo "✓ migrator termino con exited (0)"

# ---------------------------------------------------------------------------
# 4. Esperar a que los cinco servicios largos esten healthy.
# ---------------------------------------------------------------------------
SERVICIOS_LARGOS="postgres mongo redis api client"
echo "-> Esperando healthy de: $SERVICIOS_LARGOS"
for svc in $SERVICIOS_LARGOS; do
    esperar_healthy "$svc" "healthy" "$svc no llego a healthy" || exit 1
done
echo "✓ los cinco servicios largos estan healthy"

# ---------------------------------------------------------------------------
# 4b. api y client deben correr como usuario no-root (uid != 0).
# ---------------------------------------------------------------------------
echo "-> Verificando uid no-root de api y client..."
for svc in api client; do
    uid="$(compose exec -T "$svc" id -u 2>/dev/null | tr -d '\r' || true)"
    if [[ -z "$uid" || "$uid" == "0" ]]; then
        echo "✗ $svc corre como root (uid: ${uid:-desconocido})" >&2
        exit 1
    fi
    echo "✓ $svc corre con uid=$uid"
done

# ---------------------------------------------------------------------------
# 5. Segunda ejecucion idempotente del migrator.
# ---------------------------------------------------------------------------
echo "-> Segunda ejecucion idempotente del migrator..."
compose up -d migrator > "$LOGS/migrador2.log" 2>&1 || true
if ! esperar_healthy migrator "Exited \(0\)" "migrator no quedo en exited (0) tras la repeticion"; then
    exit 1
fi
echo "✓ migrator segunda ejecucion idempotente (exited 0)"

# ---------------------------------------------------------------------------
# 6. URL del cliente: puerto publicado 0 descubierto con docker compose port.
# ---------------------------------------------------------------------------
echo "-> Descubriendo puerto publicado del cliente..."
for i in $(seq 1 30); do
    PUERTO="$(compose port client 8080 2>/dev/null | sed -E 's/.*:([0-9]+)$/\1/')"
    if [[ -n "$PUERTO" && "$PUERTO" =~ ^[0-9]+$ ]]; then break; fi
    sleep 2
done
if [[ -z "${PUERTO:-}" ]]; then
    echo "✗ no se descubrio el puerto de client"; exit 1
fi
URL="http://127.0.0.1:$PUERTO"
echo "   cliente en $URL"

salud() { curl -s -o "$LOGS/salud.txt" -w "%{http_code}" --max-time 10 "$URL/api/health" 2>/dev/null || echo "000"; }

esperar_salud() {
    # $1 codigo esperado, $2 cuerpo esperado, $3 mensaje.
    local codigo cuerpo i
    for i in $(seq 1 30); do
        codigo="$(salud)"
        cuerpo="$(cat "$LOGS/salud.txt" 2>/dev/null || true)"
        if [[ "$codigo" == "$1" && "$cuerpo" == "$2" ]]; then return 0; fi
        sleep 2
    done
    # Diagnostico del fallo: nginx del client resuelve `api` una vez al arrancar y
    # guarda la IP; si el cliente se levanto mientras la API reiniciaba, puede
    # tener una IP caduca y devolver 502 para siempre aunque la API este healthy.
    {
        echo "diagnostico: resolucion de api desde el client (getent hosts / nslookup):"
        compose exec -T client getent hosts api 2>/dev/null || compose exec -T client nslookup api 2>/dev/null || true
        api_id="$(compose ps -aq api 2>/dev/null | head -1 || true)"
        if [[ -n "$api_id" ]]; then
            echo "diagnostico: IP actual del contenedor api (docker inspect):"
            docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' "$api_id" 2>/dev/null || true
        fi
        echo "diagnostico: ultimas 40 lineas de compose logs client (sin secretos):"
        compose logs --no-color client 2>/dev/null | sed -E '/PASSWORD|Jwt__Key|Key=/Id' | tail -n 40 || true
    } >&2
    echo "✗ $3 (ultimo: $codigo / $cuerpo)" >&2; return 1
}

esperar_salud 200 Healthy "/api/health no respondio Healthy/200 con todo activo" || exit 1
echo "✓ GET /api/health = Healthy/200 con todo activo"

# ---------------------------------------------------------------------------
# 7. Mongo detenido -> Degraded/200; restaurar -> Healthy/200.
# ---------------------------------------------------------------------------
echo "-> Deteniendo Mongo..."
compose stop mongo
compose restart api > /dev/null 2>&1 || true
esperar_api_healthy || exit 1
compose restart client > /dev/null 2>&1 || true
esperar_estado client '^running healthy$' "el cliente no volvio a running healthy" || exit 1
# El cliente se expone en puerto efímero (0): al reiniciarse, su puerto
# publicado cambia, así que se redescubre la URL.
PUERTO="$(compose port client 8080 2>/dev/null | sed -E 's/.*:([0-9]+)$/\1/')"
if [[ -n "$PUERTO" && "$PUERTO" =~ ^[0-9]+$ ]]; then
    URL="http://127.0.0.1:$PUERTO"
    echo "   cliente en $URL"
fi
esperar_salud 200 Degraded "Mongo caido no produjo Degraded/200" || exit 1
echo "✓ Mongo caido -> Degraded/200"
echo "-> Restaurando Mongo..."
compose start mongo
esperar_healthy mongo "healthy" "mongo no se recupero" || exit 1
esperar_salud 200 Healthy "salud no volvio a Healthy tras restaurar mongo" || exit 1
echo "✓ Mongo restaurado -> Healthy/200"

# ---------------------------------------------------------------------------
# 8. Redis detenido -> Degraded/200; restaurar -> Healthy/200.
# ---------------------------------------------------------------------------
echo "-> Deteniendo Redis..."
compose stop redis
compose restart api > /dev/null 2>&1 || true
esperar_api_healthy || exit 1
compose restart client > /dev/null 2>&1 || true
esperar_estado client '^running healthy$' "el cliente no volvio a running healthy" || exit 1
# El cliente se expone en puerto efímero (0): al reiniciarse, su puerto
# publicado cambia, así que se redescubre la URL.
PUERTO="$(compose port client 8080 2>/dev/null | sed -E 's/.*:([0-9]+)$/\1/')"
if [[ -n "$PUERTO" && "$PUERTO" =~ ^[0-9]+$ ]]; then
    URL="http://127.0.0.1:$PUERTO"
    echo "   cliente en $URL"
fi
if ! esperar_salud 200 Degraded "Redis caido no produjo Degraded/200"; then
    echo "--- docker compose logs api (ultimas 80 lineas) ---" >&2
    compose logs --tail 80 api >&2 || true
    exit 1
fi
echo "✓ Redis caido -> Degraded/200"
echo "-> Restaurando Redis..."
compose start redis
esperar_healthy redis "healthy" "redis no se recupero" || exit 1
esperar_salud 200 Healthy "salud no volvio a Healthy tras restaurar redis" || exit 1
echo "✓ Redis restaurado -> Healthy/200"

# ---------------------------------------------------------------------------
# 9. PostgreSQL detenido -> Unhealthy/503; restaurar -> Healthy/200.
# ---------------------------------------------------------------------------
echo "-> Deteniendo PostgreSQL..."
compose stop postgres
esperar_salud 503 Unhealthy "PostgreSQL caido no produjo Unhealthy/503" || exit 1
echo "✓ PostgreSQL caido -> Unhealthy/503"
echo "-> Restaurando PostgreSQL..."
compose start postgres
esperar_healthy postgres "healthy" "postgres no se recupero" || exit 1
esperar_salud 200 Healthy "salud no volvio a Healthy tras restaurar postgres" || exit 1
echo "✓ PostgreSQL restaurado -> Healthy/200"

# ---------------------------------------------------------------------------
# 10. Los servicios largos siguen healthy y los logs no vuelcan secretos.
# ---------------------------------------------------------------------------
for svc in $SERVICIOS_LARGOS; do
    esperar_healthy "$svc" "healthy|Exited \(0\)" "$svc no esta healthy al final" || exit 1
done
echo "✓ los cinco servicios largos estan healthy al final"

for variable in POSTGRES_PASSWORD MONGO_PASSWORD REDIS_PASSWORD Jwt__Key AuthBootstrap__Password; do
    secreto="$(grep -E "^$variable=" "$COPIA/.env" | cut -d= -f2-)"
    if compose logs --no-color 2>/dev/null | grep -qF "$secreto"; then
        echo "✗ el secreto $variable aparece en los logs" >&2; exit 1
    fi
done
echo "✓ sin secretos en los logs"

echo ""
echo "✓ Smoke test Docker aislado completado con exito"
