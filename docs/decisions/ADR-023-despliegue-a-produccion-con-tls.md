# ADR-023: Despliegue a producción con Caddy y TLS

**Estado:** Aceptado
**Fecha:** 2026-12-12

## Contexto

El compose base (ADR-005, ADR-013) publica solo nginx, pero por HTTP plano en el puerto 5000: sirve para una red interna, no para un servicio al que el personal y los pacientes entran por internet. Sin TLS, el token JWT y las contraseñas viajarían en claro. Los registros de nutricionistas y de pacientes ya exigen el rol Admin, así que exponer el servicio no abre altas anónimas; el único endpoint anónimo de negocio es el inicio de sesión, con límite de peticiones.

El servidor de despliegue es un VPS sin dominio, al que se accede por IP.

## Decisión

1. **Caddy delante de nginx**, en `docker-compose.prod.yml`, que se usa junto al compose base. Solo Caddy publica puertos (80 y 443); el cliente (nginx), la API y las bases quedan en la red interna. El override retira el puerto 5000 del servicio `client` con `!reset`.
2. **Certificado de la CA interna de Caddy (`tls internal`)** porque no hay dominio y las autoridades públicas no emiten certificados para una IP de forma fiable. El tráfico va cifrado; el navegador avisa hasta que se confíe en la CA del servidor, una sola vez. Con un dominio, basta cambiar `PUBLIC_HOST` y quitar `tls internal` para obtener un certificado público.
3. **`PUBLIC_HOST` obligatorio** en `.env` (IP o dominio); el compose falla si falta. La CA y los certificados persisten en el volumen `caddy_data`.
4. **nginx no cambia y la API solo ajusta un valor.** nginx ya emite HSTS y la CSP, y la API ya procesa `X-Forwarded-*` desde la red de proxy. Con Caddy delante, la cadena `X-Forwarded-For` llega como «cliente, Caddy», así que la API necesita contar dos saltos de proxy (`Seguridad__SaltosDeProxy=2`, fijado en `docker-compose.prod.yml`; el valor por defecto sigue siendo 1). Sin ese ajuste, el límite de peticiones de login vería siempre la IP de Caddy y todos los usuarios compartirían un único cupo.
5. **La API corre en `Production`** en este compose (`ASPNETCORE_ENVIRONMENT`), aunque `.env.example` traiga `Development`.
6. **Un solo comando:** `scripts/iniciar-docker.sh --produccion HOST` crea el `.env` con `COMPOSE_FILE` y `PUBLIC_HOST`, de modo que el resto de órdenes `docker compose` no necesitan `-f`.
7. **Imagen fijada** (`caddy:2.11.9-alpine`), como el resto.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| HTTP plano por IP y puerto | Credenciales y token en claro por internet; solo válido para una prueba rápida |
| Túnel SSH | No sirve si pacientes y personal entran desde internet |
| Let's Encrypt con dominio | No hay dominio; queda como mejora (basta `PUBLIC_HOST` y quitar `tls internal`) |
| TLS dentro del propio nginx del cliente | Mezcla la gestión de certificados con la imagen del cliente y obliga a montarlos a mano |

## Consecuencias

- `PUBLIC_HOST` es una sola dirección y debe coincidir con la que se escribe en el navegador; el certificado se emite para ella y Caddy necesita `default_sni` para servirlo cuando se entra por IP.
- Los puertos se llaman `CADDY_HTTP_PORT` y `CADDY_HTTPS_PORT`: ASP.NET lee `HTTPS_PORT` para redirigir y la API carga `.env` completo.
- El primer acceso muestra una advertencia del navegador hasta importar la CA (ver `docs/despliegue-produccion.md`).
- Con IP no hay revocación ni renovación de CA pública; la CA interna dura años y vive en `caddy_data`: perder el volumen obliga a volver a confiar.

## Limitaciones conocidas

- Se verificó en local (Caddy con CA interna delante del stack: cliente y `/api/health` responden por HTTPS con las cabeceras de seguridad). **No se ha desplegado aún en el VPS**, así que el informe no debe afirmarlo hasta hacerlo.
- No hay copias de seguridad automáticas: la guía solo documenta los comandos manuales.
- Sin dominio no hay correo ni DNS; el acceso depende de que la IP del VPS no cambie.
