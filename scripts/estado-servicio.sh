# Estado del contenedor del servicio (estado, salud y codigo de salida), vacio si no existe.
# Usa `compose` cuando esta definida (smoke test en copia temporal) y `docker compose`
# cuando no (arranque real), para que ambos scripts compartan la misma implementacion.
estado_servicio() {
    local id
    if declare -f -F compose > /dev/null 2>&1; then
        id="$(compose ps -aq "$1" 2>/dev/null | head -1 || true)"
    else
        id="$(docker compose ps -aq "$1" 2>/dev/null | head -1 || true)"
    fi
    [[ -z "$id" ]] && return 0
    docker inspect --format '{{.State.Status}}{{if .State.Health}} {{.State.Health.Status}}{{end}}{{if eq .State.Status "exited"}} Exited ({{.State.ExitCode}}){{end}}' "$id" 2>/dev/null || true
}
