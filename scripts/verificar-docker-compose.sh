#!/usr/bin/env bash
# Comprueba que el despliegue con Docker no expone los servicios internos (#426, ADR-005, ADR-013):
#   - docker-compose.yml solo publica nginx (el servicio client); PostgreSQL, MongoDB, Redis y la API quedan en la
#     red interna;
#   - Redis exige contraseña y la API se conecta con ella;
#   - docker-compose.dev.yml, el que publica las bases para desarrollar, solo lo hace en 127.0.0.1.
# Lo ejecuta el job «Docker · API» del CI. En local: scripts/verificar-docker-compose.sh desde la raíz.
set -euo pipefail
cd "$(dirname "$0")/.."

tmp=$(mktemp -d)
env_temporal=false
limpiar() { rm -rf "$tmp"; if $env_temporal; then rm -f .env; fi; }
trap limpiar EXIT

# docker compose config necesita el .env del servicio api; si no hay uno, usa el de ejemplo y lo borra al terminar.
if [[ ! -f .env ]]; then
  cp .env.example .env
  env_temporal=true
fi

docker compose -f docker-compose.yml config --format json > "$tmp/base.json"
docker compose -f docker-compose.yml -f docker-compose.dev.yml config --format json > "$tmp/dev.json"

python3 - "$tmp/base.json" "$tmp/dev.json" <<'PY'
import json, sys

base = json.load(open(sys.argv[1]))["services"]
dev = json.load(open(sys.argv[2]))["services"]
fallos = []

# 1. Hacia fuera solo se publica nginx.
for nombre, servicio in base.items():
    puertos = servicio.get("ports", [])
    if nombre == "client":
        if [p.get("target") for p in puertos] != [80]:
            fallos.append(f"client debe publicar solo el puerto 80 de nginx; publica {puertos}")
    elif puertos:
        fallos.append(f"{nombre} no debe publicar puertos en docker-compose.yml; publica {puertos}")

# 2. Redis exige contraseña y la API la usa.
comando = base["redis"].get("command") or []
clave = comando[comando.index("--requirepass") + 1] if "--requirepass" in comando[:-1] else ""
if not clave.strip():
    fallos.append(f"redis debe arrancar con --requirepass y una contraseña; command = {comando}")
cadena = base["api"].get("environment", {}).get("ConnectionStrings__Redis", "")
if "password=" not in cadena:
    fallos.append("la API debe conectarse a Redis con password= en ConnectionStrings__Redis")

# 3. Para desarrollar, las bases se publican solo en 127.0.0.1.
for nombre, servicio in dev.items():
    for puerto in servicio.get("ports", []):
        if nombre != "client" and puerto.get("host_ip") != "127.0.0.1":
            fallos.append(f"docker-compose.dev.yml publica {nombre}:{puerto.get('published')} fuera de 127.0.0.1")

for fallo in fallos:
    print("✗", fallo)
if fallos:
    sys.exit(1)
print("✓ docker-compose: solo nginx publicado, Redis con contraseña y las bases de desarrollo en 127.0.0.1")
PY
