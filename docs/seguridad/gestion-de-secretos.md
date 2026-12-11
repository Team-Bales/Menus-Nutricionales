# Gestión de secretos

Fuente para la sección «Gestión de secretos» (§13.4) del informe técnico. Issue #295.

## Regla

Ningún secreto real se versiona. En el repositorio solo hay marcadores (`change_me`, `cambiar_…`) en
`.env.example`, y los `appsettings*.json` dejan vacíos los valores sensibles. Si un valor real llega a subirse, se
rota la credencial: borrar el commit no basta.

## Secretos de la aplicación

| Variable | Para qué | Obligatoria |
|---|---|---|
| `POSTGRES_PASSWORD` (en `ConnectionStrings__Postgres`) | Base relacional | Sí |
| `MONGO_PASSWORD` (en `ConnectionStrings__Mongo`) | Fichas nutricionales | Solo si se usa MongoDB |
| `REDIS_PASSWORD` (en `ConnectionStrings__Redis`) | Caché | Sí con Docker: Redis no arranca sin ella |
| `Jwt__Key` | Firma de los tokens (mínimo 32 bytes) | Sí: la API no arranca sin ella |
| `AuthBootstrap__Password` | Primer usuario Admin | Solo para crear ese usuario |
| `IA__ApiKey` | Proveedor de IA | Solo si el proveedor la exige |

La lista completa de variables, secretas o no, está en [`.env.example`](../../.env.example).

## Dónde va cada secreto según el entorno

| Entorno | Mecanismo |
|---|---|
| Docker Compose | Fichero `.env` en la raíz, copiado de `.env.example`. Está en `.gitignore`. |
| Desarrollo con `dotnet run` | Variables de entorno o `dotnet user-secrets` en `src/Menus.Api` (solo se leen en `Development`). |
| Migraciones (`dotnet ef`) | `--connection` o la variable `ConnectionStrings__Postgres`; el código no lleva contraseña. |
| Integración continua | Secretos del repositorio en GitHub (`SONAR_TOKEN`, `CODECOV_TOKEN`). |
| Despliegue | Variables de entorno del servidor o del orquestador; no se usa `user-secrets`. |

Para generar valores: `openssl rand -base64 48` (clave JWT) y `openssl rand -hex 32` (contraseñas).

## Auditoría (#295)

Se revisaron los ficheros versionados y el historial de git en busca de contraseñas, claves, tokens y cadenas de
conexión.

- No se encontraron secretos reales. El único `.env` que ha estado en el historial es `.env.example`.
- La mayoría de las coincidencias de una búsqueda por palabras son código que maneja contraseñas o tokens (hash,
  login, JWT) y librerías de terceros, sin ningún valor escrito.
- `MenusDbContextFactory` llevaba una contraseña de desarrollo escrita en el código; se quitó.
- Las pruebas usan claves y contraseñas fijas e inventadas, que no dan acceso a nada. Se mantienen.
- Los [datos de ejemplo](../../scripts/datos-ejemplo/README.md) crean usuarios con una contraseña de demostración
  publicada: **no deben cargarse en un entorno real**.

## Comprobación automática

`SecretosYConfiguracionTests` (en `Menus.Api.Tests`) falla si un `appsettings*.json` trae un valor sensible, si
`.env.example` trae algo distinto de un marcador en un secreto, o si una opción de configuración no está
documentada en `.env.example`.
