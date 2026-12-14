# Despliegue con HTTPS (VPS o servidor propio)

Decisión y límites: [ADR-023](decisions/ADR-023-despliegue-a-produccion-con-tls.md). Hacia fuera solo sale Caddy (80 y 443); el cliente (nginx), la API y las bases quedan en la red interna de Docker.

## Requisitos

- Linux con Git, Docker y Compose 2.24 o posterior (`docker compose version`; el override de producción usa `!reset`). No hace falta el SDK de .NET.
- 2 GB de RAM como mínimo para construir las imágenes.
- Para que se pueda entrar **desde internet**: una IP pública propia (no detrás de CGNAT) con los puertos 80 y 443 abiertos en el cortafuegos del servidor (`sudo ufw allow 80/tcp && sudo ufw allow 443/tcp`) y en el del proveedor. Un equipo doméstico tras CGNAT no sirve: abrir puertos en el router no hace llegar el tráfico (ver «Alcance»).

## Primer despliegue

```bash
git clone https://github.com/Team-Bales/Menus-Nutricionales.git && cd Menus-Nutricionales
scripts/iniciar-docker.sh --produccion <IP o dominio del servidor>
```

El script crea el `.env` (modo 0600) con contraseñas aleatorias, fija `COMPOSE_FILE` y `PUBLIC_HOST`, construye, espera al migrator, a la API, al cliente y a Caddy, y termina diciendo la URL. A partir de ahí, cualquier `docker compose ...` ejecutado en esa carpeta ya usa el override de producción, sin `-f`.

- `PUBLIC_HOST` es **una sola** dirección y debe ser la misma que se escribe en el navegador: el certificado se emite para ella. Si se entra por otra IP o nombre, el navegador mostrará un error de nombre aunque se confíe en la CA.
- El Admin inicial es `AuthBootstrap__Email` (por defecto, el de ejemplo) y su contraseña está en `AuthBootstrap__Password` dentro de `.env`. Cámbiala tras el primer acceso.
- Para cambiar los puertos de Caddy (por ejemplo, si el 443 está ocupado) define `CADDY_HTTPS_PORT` y `CADDY_HTTP_PORT` en `.env` y repite `docker compose up -d`. No uses el nombre `HTTPS_PORT`: ASP.NET lo lee para redirigir. Con un puerto distinto de 443, la redirección automática de Caddy desde el puerto 80 apunta al 443: entra directamente por `https://<PUBLIC_HOST>:<CADDY_HTTPS_PORT>`.
- Si ya existe un `.env`, el script no lo toca y rechaza `--produccion`; añade a mano `COMPOSE_FILE=docker-compose.yml:docker-compose.prod.yml` y `PUBLIC_HOST` (ver `.env.example`).

Abre `https://<IP>/`.

## Confiar en el certificado (una sola vez)

Caddy emite el certificado con su propia CA, así que el navegador avisa. Descarga su raíz e impórtala en el navegador o en el sistema de quien vaya a usar la aplicación:

```bash
docker compose exec caddy cat /data/caddy/pki/authorities/local/root.crt > caddy-root.crt
```

Esa CA vive en el volumen `caddy_data`: si se borra, habrá que volver a confiar. Con un dominio propio, cambia `PUBLIC_HOST` por el dominio y quita `tls internal` de `deploy/Caddyfile` para obtener un certificado público.

## Comprobaciones

```bash
curl -k https://<IP>/api/health      # Healthy
docker compose ps                    # solo caddy publica puertos
```

Desde otra máquina, `http://<IP>:5000` no debe responder: nginx no se publica.

## Actualizar

```bash
git pull
docker compose up -d --build
```

Las migraciones las aplica el servicio `migrator` al arrancar.

## Retirar el despliegue

```bash
docker compose down -v --rmi local   # contenedores, volúmenes (borra los datos) e imágenes construidas
```

## Copias de seguridad (manuales)

```bash
docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" "$POSTGRES_DB"' > respaldo-postgres.sql
```

Las fichas nutricionales viven en MongoDB (Redis es solo caché y no necesita copia); haz la copia de MongoDB con `mongodump` desde el contenedor `mongo` con el usuario de `.env`. No hay copias automáticas ni se ha probado la restauración.

## Alcance

- Verificado en un portátil Linux real, por Tailscale: stack sano, HTTPS con las cabeceras de seguridad, login del Admin y rutas protegidas respondiendo 401 sin token.
- **No verificado**: el acceso desde internet a un servidor con IP pública. En ese caso el diseño es el mismo (Caddy escucha en 80 y 443 en todas las interfaces), pero hay que comprobarlo en el servidor real.
- No hay dominio, así que el certificado es autofirmado y el acceso depende de que la IP del servidor no cambie.
