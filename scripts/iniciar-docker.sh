#!/usr/bin/env bash
# scripts/iniciar-docker.sh — Única orden documentada de arranque del sistema.
#
# Requisitos: Git, Docker y un shell. No necesita .NET SDK.
#
# Si no existe .env, lo crea a partir de .env.example en un archivo temporal
# de mktemp (modo 0600, en la raíz del repositorio), genera dentro de Docker
# las cinco credenciales fuente (POSTGRES_PASSWORD, MONGO_PASSWORD,
# REDIS_PASSWORD, Jwt__Key, AuthBootstrap__Password), las sustituye solo en esas
# variables, valida que queden completas y publica el archivo con mv de forma
# atómica al final. Las cadenas de conexión conservan sus referencias ${...} y
# ninguna contraseña se duplica. Nunca lee, repara, cambia ni sobrescribe un
# .env existente, y nunca imprime los valores generados. Un trap elimina el
# temporal ante cualquier error. Luego ejecuta el stack completo con
# `docker compose up --build -d` (levantar api/client por separado reactivaría
# el depends_on del migrator one-shot y fallaría).
# La imagen para generar secretos queda fijada por digest verificado: alpine 3.20.

# Uso:
#   scripts/iniciar-docker.sh                      Arranque local (cliente en http://localhost:5000).
#   scripts/iniciar-docker.sh --produccion HOST    Despliegue con TLS (ADR-023): además de lo anterior, deja en el
#                                                  .env nuevo COMPOSE_FILE y PUBLIC_HOST=HOST, de modo que cualquier
#                                                  `docker compose ...` posterior usa docker-compose.prod.yml. HOST es
#                                                  UNA sola IP o dominio. Solo vale al crear el .env: uno existente no
#                                                  se toca, así que con él la opción se rechaza.
set -euo pipefail

cd "$(dirname "$0")/.."

PRODUCCION_HOST=""
while [[ $# -gt 0 ]]; do
    case "$1" in
        --produccion)
            PRODUCCION_HOST="${2:-}"
            if [[ -z "$PRODUCCION_HOST" || "$PRODUCCION_HOST" == -* || "$PRODUCCION_HOST" =~ [[:space:],] ]]; then
                echo "--produccion necesita UNA sola IP o dominio (sin espacios ni comas)." >&2
                exit 2
            fi
            shift 2
            ;;
        -h|--help)
            sed -n '2,/^set -euo/p' "$0" | sed '$d' | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "Opción desconocida: $1 (ver --help)." >&2
            exit 2
            ;;
    esac
done

IMAGEN_ALEATORIA="alpine@sha256:d9e853e87e55526f6b2917df91a2115c36dd7c696a35be12163d44e6e2a4b6bc"

# Genera un secreto alfanumérico de 32 caracteres dentro de la imagen fijada.
aleatorio_docker() {
    docker run --rm "$IMAGEN_ALEATORIA" sh -c 'LC_ALL=C tr -dc "A-Za-z0-9" < /dev/urandom | head -c 32; echo'
}

source "$(dirname "$0")/estado-servicio.sh"

# Si ya hay .env, no se toca: ni se lee, ni se repara, ni se cambia, ni se
# sobrescribe; se levanta el stack directamente sobre el existente.
if [[ -f .env ]]; then
    if [[ -n "$PRODUCCION_HOST" ]]; then
        echo ".env ya existe y este script no lo modifica: --produccion solo vale al crearlo." >&2
        echo "Añade a mano COMPOSE_FILE=docker-compose.yml:docker-compose.prod.yml y PUBLIC_HOST (ver .env.example)." >&2
        exit 2
    fi
    echo ".env ya existe: no se regenera; se levanta el stack sobre el existente."
    docker compose up --build -d
    exit 0
fi

tmp=""
limpiar() {
    [[ -n "$tmp" ]] && rm -f "$tmp" || true
}
trap limpiar EXIT

# Genera primero los cinco secretos dentro de Docker.
POSTGRES_PASSWORD=$(aleatorio_docker)
MONGO_PASSWORD=$(aleatorio_docker)
REDIS_PASSWORD=$(aleatorio_docker)
JWT_KEY=$(aleatorio_docker)
AUTH_BOOTSTRAP_PASSWORD=$(aleatorio_docker)

# Copia el ejemplo en un temporal con modo 0600 y sustituye solo las cinco
# variables fuente. Las cadenas de conexión dejan sus referencias ${...}.
tmp=$(mktemp .env.temporal.XXXXXX)
chmod 600 "$tmp"
cp .env.example "$tmp"

sed -i "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$POSTGRES_PASSWORD|" "$tmp"
sed -i "s|^MONGO_PASSWORD=.*|MONGO_PASSWORD=$MONGO_PASSWORD|" "$tmp"
sed -i "s|^REDIS_PASSWORD=.*|REDIS_PASSWORD=$REDIS_PASSWORD|" "$tmp"
sed -i "s|^Jwt__Key=.*|Jwt__Key=$JWT_KEY|" "$tmp"
sed -i "s|^AuthBootstrap__Password=.*|AuthBootstrap__Password=$AUTH_BOOTSTRAP_PASSWORD|" "$tmp"

# Despliegue con TLS: COMPOSE_FILE hace que todo `docker compose` posterior use el override de producción.
if [[ -n "$PRODUCCION_HOST" ]]; then
    {
        echo ""
        echo "# --- Despliegue con TLS (scripts/iniciar-docker.sh --produccion; ADR-023) ---"
        echo "COMPOSE_FILE=docker-compose.yml:docker-compose.prod.yml"
        echo "PUBLIC_HOST=$PRODUCCION_HOST"
    } >> "$tmp"
fi

# Valida que las cinco fuentes quedaron completas.
for variable in POSTGRES_PASSWORD MONGO_PASSWORD REDIS_PASSWORD Jwt__Key AuthBootstrap__Password; do
    valor="$(grep -E "^$variable=" "$tmp" | cut -d= -f2-)"
    if [[ -z "$valor" ]]; then
        echo "El secreto $variable no quedo completo en el .env temporal" >&2
        exit 1
    fi
done

# Publica de forma atomica solo al final y sin errores.
mv "$tmp" .env
tmp=""

echo ".env creado (modo 0600) a partir de .env.example; se levanta el stack."
# Se levanta todo el proyecto junto: el migrator one-shot aplica las migraciones
# y termina (codigo 0, idempotente); api y client quedan levantados. Levantar
# api/client por separado reactivaria el depends_on del migrator y fallaría.
docker compose up --build -d

# Esperar a que el migrator one-shot termine con exited (0).
estado_migrador=""
for i in $(seq 1 60); do
    estado_migrador="$(estado_servicio migrator)"
    if echo "$estado_migrador" | grep -q 'Exited (0)'; then break; fi
    if echo "$estado_migrador" | grep -qiE 'Exited \([1-9]|Error|Fail'; then
        echo "El migrator termino con error: $estado_migrador" >&2
        docker compose logs --no-color migrator --tail 20 >&2 || true
        exit 1
    fi
    sleep 2
done
if ! echo "$estado_migrador" | grep -q 'Exited (0)'; then
    echo "El migrator no termino con exited (0): $estado_migrador" >&2
    exit 1
fi

# Esperar a que api y client estén healthy.
for svc in api client; do
    estado=""
    for i in $(seq 1 60); do
        estado="$(estado_servicio "$svc")"
        if echo "$estado" | grep -qE '^running healthy$'; then break; fi
        sleep 2
    done
    if ! echo "$estado" | grep -qE '^running healthy$'; then
        echo "El servicio $svc no llego a healthy: $estado" >&2
        id_svc="$(docker compose ps -aq "$svc" 2>/dev/null || true)"
        if [[ -n "$id_svc" ]]; then
            echo "--- docker inspect State.Health de $svc ---" >&2
            docker inspect --format '{{json .State.Health}}' $id_svc >&2 || true
        fi
        echo "--- docker compose logs (tail 30) de $svc ---" >&2
        docker compose logs --no-color --tail 30 "$svc" >&2 || true
        exit 1
    fi
done

if [[ -n "$PRODUCCION_HOST" ]]; then
    estado=""
    for i in $(seq 1 30); do
        estado="$(estado_servicio caddy)"
        if [[ "$estado" == running* ]]; then break; fi
        sleep 2
    done
    if [[ "$estado" != running* ]]; then
        echo "Caddy no quedó en ejecución: $estado" >&2
        docker compose logs --no-color --tail 30 caddy >&2 || true
        exit 1
    fi
    echo "Stack levantado: migrator exited (0), api y client healthy, caddy en ejecución."
    echo "Entra por https://$PRODUCCION_HOST/ (el navegador avisará hasta confiar en la CA; ver docs/despliegue-produccion.md)."
else
    echo "Stack levantado: migrator exited (0), api y client healthy."
fi
