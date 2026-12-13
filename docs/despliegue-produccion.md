# Despliegue a producción (VPS con HTTPS)

Decisión y límites: [ADR-023](decisions/ADR-023-despliegue-a-produccion-con-tls.md). Hacia fuera solo sale Caddy (80 y 443); el resto queda en la red interna de Docker.

## Requisitos del servidor

- Linux con Git, Docker y Compose v2 (`docker compose version`). No hace falta el SDK de .NET.
- Puertos 80 y 443 abiertos en el cortafuegos del VPS y del proveedor (el 80 solo redirige a HTTPS).
- 2 GB de RAM como mínimo para construir las imágenes.

## Primer despliegue

```bash
git clone https://github.com/Team-Bales/Menus-Nutricionales.git && cd Menus-Nutricionales
cp .env.example .env
```

Edita `.env` y define, como mínimo: las contraseñas de PostgreSQL, MongoDB y Redis, `Jwt__Key` (32 caracteres o más), `AuthBootstrap__Email` y `AuthBootstrap__Password` del primer Admin, y

```env
PUBLIC_HOST=<IP pública del servidor>
```

`PUBLIC_HOST` es una sola dirección y debe ser la misma que se escribe en el navegador: el certificado se emite para ella. Si se entra por otra IP o nombre, el navegador mostrará un error de nombre incluso después de confiar en la CA.

Después:

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.yml -f docker-compose.prod.yml ps
```

Abre `https://<IP>/`. El navegador avisará de que el certificado no es de confianza (ver abajo).

## Confiar en el certificado (una sola vez)

Caddy emite el certificado con su propia CA. Descarga su raíz e impórtala en el navegador o en el sistema de quien vaya a usar la aplicación:

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml exec caddy cat /data/caddy/pki/authorities/local/root.crt > caddy-root.crt
```

Esa CA vive en el volumen `caddy_data`: si se borra, habrá que volver a confiar. Con un dominio propio, cambia `PUBLIC_HOST` por el dominio y quita `tls internal` de `deploy/Caddyfile` para obtener un certificado público.

## Comprobaciones

```bash
curl -k https://<IP>/api/health          # debe responder Healthy
docker compose -f docker-compose.yml -f docker-compose.prod.yml port client 8080   # no debe mostrar puerto publicado
```

Desde otra máquina, `http://<IP>:5000` no debe responder: nginx ya no se publica.

## Actualizar

```bash
git pull
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
```

Las migraciones las aplica el servicio `migrator` al arrancar.

## Copias de seguridad (manuales)

```bash
docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" "$POSTGRES_DB"' > respaldo-postgres.sql
```

Las fichas nutricionales viven en MongoDB y las colas en Redis; haz la copia de MongoDB con `mongodump` desde el contenedor `mongo` usando el usuario de `.env`. No hay copias automáticas ni se ha probado la restauración.

## Qué no cubre

- No hay dominio, así que el certificado es autofirmado y el acceso depende de la IP del servidor.
- Se verificó en local que Caddy sirve el cliente y `/api/health` por HTTPS con las cabeceras de seguridad. El despliegue en el VPS real se documenta aquí pero hay que ejecutarlo y comprobarlo.
