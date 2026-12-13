# Menús Nutricionales

[![CI](https://github.com/Team-Bales/Menus-Nutricionales/actions/workflows/build.yml/badge.svg)](https://github.com/Team-Bales/Menus-Nutricionales/actions/workflows/build.yml)
[![Quality Gate](https://sonarcloud.io/api/project_badges/measure?project=Team-Bales_Menus-Nutricionales&metric=alert_status)](https://sonarcloud.io/project/overview?id=Team-Bales_Menus-Nutricionales)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Team-Bales_Menus-Nutricionales&metric=coverage)](https://sonarcloud.io/project/overview?id=Team-Bales_Menus-Nutricionales)
[![codecov](https://codecov.io/gh/Team-Bales/Menus-Nutricionales/branch/main/graph/badge.svg)](https://codecov.io/gh/Team-Bales/Menus-Nutricionales)

Sistema web para la gestión de la generación automática de menús nutricionales en una institución de salud — administra alimentos y platos, dietas, nutricionistas, pacientes, y el flujo de generación, validación y valoración de menús.

Proyecto conjunto de las asignaturas **Bases de Datos II** e **Ingeniería de Software**, Quinto Semestre, Ciencias de la Computación — Curso 2026-2027.

## Equipo — Team-Bales

| Integrante | Rol | GitHub |
|---|---|---|
| Enrique Alejandro Gonzalez Moreira | Project Manager | @QuiquiMatCom2004 |
| Javier Fontes Basabe | QA | @FontesHabana|
| Heily Rodriguez Rodriguez | Data Base Engineer | @heilyrodriguez225|
| Ernesto Alejandro Soler Choong | Backend Engineer| @solerch5510|
| Mauricio Bridon Carbo | Frontend Engineer | @Mackandal04 |

## Arquitectura

Clean Architecture (Onion) en 4 capas — Dominio, Aplicación, Infraestructura, Presentación — con persistencia poliglota: PostgreSQL para los datos relacionales del dominio y MongoDB para la ficha nutricional ampliada de cada alimento (estructura variable/anidada, no tabular). Patrones aplicados: Repository, Strategy, Unit of Work. Detalle completo de las decisiones y su justificación en el documento de propuesta técnica del equipo (fuera de este repositorio).

## Stack técnico

| Capa | Tecnología |
|---|---|
| Backend | ASP.NET Core Web API (C#) |
| Frontend | Blazor WebAssembly (hospedado) |
| ORM relacional | Entity Framework Core |
| Base de datos relacional | PostgreSQL |
| Base de datos NoSQL | MongoDB |
| Caché | Redis |
| Contenedores | Docker + Docker Compose |
| Testing | xUnit + Moq/NSubstitute (backend), bUnit (frontend) |

## Estructura del repositorio

```
/src
  /Menus.Domain          # Entidades, reglas de negocio, interfaces (IRepository, IUnitOfWork, Strategy)
  /Menus.Application      # Casos de uso, orquestación
  /Menus.Infrastructure    # Implementación de repositorios, EF Core, driver Mongo, Redis
  /Menus.Api               # Presentación — API REST, endpoints de comando y de consulta (CQRS-lite)
  /Menus.Client            # Blazor WebAssembly
/tests
  /Menus.Domain.Tests
  /Menus.Application.Tests
  /Menus.Client.Tests
  /Menus.Architecture.Tests  # Reglas de dependencia entre capas (#539)
docker-compose.yml
scripts/iniciar-docker.sh
scripts/verificar-docker-compose.sh
```

## Cómo levantar el sistema (solo Docker)

Requisitos previos: **solo Git, Docker y un shell**. No se necesita el SDK de .NET.

- Docker Engine con **Compose v2** (el comando es `docker compose`, con espacio).
- Conexión a internet la primera vez, para descargar las imágenes base y construir `api` y `client`.
- El puerto **5000** libre en el equipo, o el que definas con `CLIENT_PORT`.

Pasos:

```bash
git clone https://github.com/Team-Bales/Menus-Nutricionales.git
cd Menus-Nutricionales
bash scripts/iniciar-docker.sh
```

El script `scripts/iniciar-docker.sh` es la única orden documentada de arranque:

1. Si no existe `.env`, lo crea a partir de `.env.example` con modo `0600` y rellena las credenciales locales
   (`POSTGRES_PASSWORD`, `MONGO_PASSWORD`, `REDIS_PASSWORD`, `Jwt__Key`, `AuthBootstrap__Password`) con
   aleatoriedad generada dentro de una imagen Docker fijada (`alpine:3.20`). No imprime los valores y nunca
   sobrescribe un `.env` existente.
2. Ejecuta `docker compose up --build -d`.

El archivo `.env` queda en la raíz del repositorio (ignorado por Git, nunca se versiona). Las migraciones se
aplican desde `docker compose` mediante el servicio `migrator`, que termina con código `0` cuando no hay
cambios que aplicar.

Servicios que levanta `docker-compose.yml`: `api` (ASP.NET Core), `client` (Blazor WebAssembly servido por nginx),
`postgres`, `mongo`, `redis` y `migrator` (uno-shot, aplica las migraciones EF).

**Solo se publica nginx** (puerto 5000 por defecto, parametrizable con `CLIENT_PORT`), que sirve el cliente y
pasa `/api/` a la API. La subred de proxy se parametriza con `PROXY_SUBNET` (por defecto `172.28.0.0/24`).
PostgreSQL, MongoDB, Redis y la API quedan en la red interna de Docker y no se alcanzan desde fuera del equipo.

### Estado y comprobación de salud

Después de levantar, compruebe el estado con:

```bash
docker compose ps
```

Todos los servicios de larga duración (`postgres`, `mongo`, `redis`, `api`, `client`) deben figurar como
`healthy`. El servicio `migrator` figura como `exited (0)`: es un servicio de ejecución única que aplica las
migraciones y termina; no es de larga duración.

El endpoint `GET /api/health` (anónimo, sin token) responde:

- `Healthy` (200): todo disponible (PostgreSQL, migraciones EF aplicadas, MongoDB, Redis).
- `Degraded` (200): falta MongoDB o Redis.
- `Unhealthy` (503): falta PostgreSQL o hay migraciones EF pendientes.

### Primer acceso

Con el stack `healthy`, abre `http://localhost:5000` (o el puerto de `CLIENT_PORT`) y entra por `/login`.

- **Administrador inicial.** Al arrancar, la API crea un Admin con `AuthBootstrap__Email` (por defecto
  `admin@ejemplo.com`) y `AuthBootstrap__Password`. `scripts/iniciar-docker.sh` genera esa contraseña al azar y la
  deja en el `.env`; para verla: `grep '^AuthBootstrap__Password=' .env`. Solo se crea si todavía no existe ningún
  Admin; si ya hay uno, el arranque lo omite y lo avisa en el log.
- **Todos los roles con datos.** Para recorrer la aplicación como nutricionista o paciente, carga los
  [datos de ejemplo](#datos-de-ejemplo). Son solo para demostración y comparten una contraseña conocida.

### Variables de entorno

`.env.example` es la plantilla comentada; `scripts/iniciar-docker.sh` la copia a `.env` y rellena las credenciales.
Resumen de los grupos:

| Variables | Para qué | Quién las rellena |
|---|---|---|
| `POSTGRES_*`, `ConnectionStrings__Postgres` | PostgreSQL (datos relacionales) | El script genera `POSTGRES_PASSWORD` |
| `MONGO_*`, `ConnectionStrings__Mongo` | MongoDB (fichas nutricionales) | El script genera `MONGO_PASSWORD` |
| `REDIS_*`, `ConnectionStrings__Redis` | Redis (caché); la contraseña es obligatoria | El script genera `REDIS_PASSWORD` |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpiresMinutes`, `Jwt__ClockSkewSeconds` | Tokens de autenticación; la clave exige al menos 32 bytes | El script genera `Jwt__Key` |
| `AuthBootstrap__Email`, `AuthBootstrap__Password` | Admin inicial (ver [Primer acceso](#primer-acceso)) | El script genera la contraseña |
| `CLIENT_PORT`, `PROXY_SUBNET` | Puerto publicado por nginx (5000) y subred de la red de Docker (`172.28.0.0/24`) | Opcionales |
| `IA__*`, `IA_LOCAL_MODEL` | Asistente de IA, apagado por defecto (ver [Configurar el asistente de IA](#configurar-el-asistente-de-ia)) | Tú, si la activas |
| `DOCKER_MTU` | MTU de la red de Docker, 1500 por defecto (ver [Solución de problemas](#solución-de-problemas)) | Opcional |
| `Cors__*`, `Seguridad__*`, `RateLimiting__*`, `Conciliacion__*` | Ajustes opcionales, comentados en `.env.example` con sus valores por defecto | Opcionales |

El `.env` nunca se versiona y el script no lo sobrescribe si ya existe. Si lo borras, el script genera
contraseñas nuevas, pero PostgreSQL y MongoDB conservan las que tenían al crearse sus volúmenes y la API dejará de
conectar. En ese caso hay que recrear también los volúmenes con `docker compose down -v`, que **borra los datos**.

### Solución de problemas

- **La IA externa tarda mucho o cae siempre a la explicación automática.** Si el equipo sale a internet por una
  interfaz con MTU menor que 1500 (Tailscale u otra VPN usan 1280), las respuestas grandes se pierden y la API agota
  el timeout sin mostrar ningún error. Define `DOCKER_MTU=1280` en `.env` y recrea los contenedores:
  `docker compose up -d --force-recreate`.
- **Tras cambiar la red o `DOCKER_MTU`, `migrator` falla al conectar con `postgres`.** Con un `up -d` normal Compose
  no vuelve a registrar los nombres de servicio en el DNS de la red nueva. Usa `--force-recreate`.
- **Un servicio no llega a `healthy`.** `docker compose ps` muestra cuál es, y `docker compose logs --tail 50 <servicio>`
  su último error.

### Desarrollo con SDK (flujo aparte)

Para desarrollar con el SDK de .NET, se conserva el flujo con `docker-compose.dev.yml`, que publica PostgreSQL,
MongoDB, Redis y la API solo en `127.0.0.1`:

```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

Las pruebas de integración (`tests/Menus.Infrastructure.IntegrationTests`) necesitan Docker y se ejecutan en CI;
sin Docker se excluyen con el filtro `FullyQualifiedName!~IntegrationTests`.

`scripts/verificar-docker-compose.sh` comprueba que hacia fuera solo se publica nginx y que los healthcheck no
contienen secretos literales; lo ejecuta el CI.

### Aplicar las migraciones

Las migraciones se aplican desde `docker compose` mediante el servicio `migrator`, sin necesidad del SDK de .NET.
El migrator construye un EF migrations bundle y se ejecuta una sola vez. Una segunda ejecución secuencial termina
con código `0` sin cambios.

### Correr la API y el cliente sin Docker (desarrollo)

Para depurar la API o trabajar en el cliente con recarga, se corren los dos con `dotnet run`. Las bases pueden
seguir en Docker.

1. **Levantar las bases**:

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d postgres mongo redis
   ```

   Sirve también un PostgreSQL propio. Mongo y Redis son opcionales: sin sus cadenas de conexión, la API arranca
   sin fichas nutricionales y sin caché.

2. **Ejecutar el migrator** antes de correr la API:

   ```bash
   docker compose up migrator
   ```

   Termina con código `0` y es idempotente.

3. **Correr la API** (se queda en primer plano, en `http://localhost:5119`). Necesita al menos `Jwt__Key` y la
   cadena de PostgreSQL. Sin la clave se cae al arrancar con «La clave JWT (Jwt:Key) no está configurada».

   ```bash
   export Jwt__Key="$(openssl rand -base64 48)"
   export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=change_me"
   # Opcionales:
   # export ConnectionStrings__Mongo="mongodb://menus_app:change_me@localhost:27017/fichas_nutricionales?authSource=admin"
   # export ConnectionStrings__Redis="localhost:6379,password=<REDIS_PASSWORD de tu .env>"
   # export AuthBootstrap__Email="admin@ejemplo.com" AuthBootstrap__Password="cambiar_por_password_seguro"
   dotnet run --project src/Menus.Api --launch-profile http
   ```

   En PowerShell, cada variable se define con `$env:Jwt__Key = "..."`.

   Para no repetir los secretos en cada terminal, se pueden guardar fuera del repositorio con `user-secrets`
   (la API los lee en `Development`; los nombres usan `:` en lugar de `__`):

   ```bash
   dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project src/Menus.Api
   dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=change_me" --project src/Menus.Api
   ```

   Qué es secreto y dónde va en cada entorno: [gestión de secretos](docs/seguridad/gestion-de-secretos.md).

3. **Correr el cliente** en otra terminal:

   ```bash
   dotnet run --project src/Menus.Client --launch-profile http
   ```

   y abrirlo en **http://localhost:5134**. Tiene que ser ese origen: la API solo acepta llamadas del cliente desde ahí
   (`Cors:OrigenesDelCliente` en `appsettings.Development.json`). Con el perfil `https` (`https://localhost:7290`),
   CORS bloquea las llamadas y el login muestra «No se pudo conectar con el servidor», lo mismo que si la API no
   está corriendo.

4. **Iniciar sesión** con el Admin de `AuthBootstrap__*` o con un usuario de los [datos de ejemplo](#datos-de-ejemplo).

El cliente toma la dirección de la API de `src/Menus.Client/wwwroot/appsettings.Development.json`
(`http://localhost:5119/`). En Docker usa `appsettings.json`, que apunta al mismo origen, y nginx pasa `/api/` al
contenedor de la API.

### Configurar el asistente de IA

La IA queda deshabilitada por defecto. Para desarrollo local con Ollama, configura `IA__Habilitada=true`, una URL
local (`IA__BaseUrl=http://localhost:11434/v1`) y el modelo, sin incluir claves en el repositorio. Para una clave
local, usa `user-secrets` en vez de archivos versionados:

```bash
dotnet user-secrets set "IA:ApiKey" "tu-clave-local" --project src/Menus.Api
```

Cuentan como locales `localhost`, `127.0.0.1` y el servicio `ollama` de Docker. Si la API corre en Docker y Ollama
en el equipo (`http://host.docker.internal:11434/v1`), el sistema lo trata como un proveedor externo y exige los
términos: es lo seguro, porque desde la API no se puede saber que esa dirección es local.

Un proveedor externo solo puede habilitarse tras aceptar el texto vigente de [los términos de la integración](docs/ia/contrato-iasistenteia.md#81-términos-de-uso-y-condiciones-de-la-configuración-de-ia) y desactivar en ese proveedor la retención y el entrenamiento. Entonces deben definirse `IA__Terminos__Version=1`, `IA__Terminos__AceptadoPor`, `IA__Terminos__Fecha` e `IA__Terminos__RetencionDesactivada=true`. La API falla al arrancar si falta una de esas confirmaciones. No publiques ni compartas la API key.

### Datos de ejemplo

Para recorrer la aplicación con todos los roles y ejecutar las 6 consultas con resultados, hay un banco de datos
completo (dietas, pacientes, menús, consumos, valoraciones, usuarios y fichas de MongoDB) en
[`scripts/datos-ejemplo/`](scripts/datos-ejemplo/README.md). Con los contenedores de `postgres` y `mongo`
levantados y después de aplicar las migraciones:

```bash
scripts/datos-ejemplo/cargar.sh
```

Las credenciales de los usuarios de ejemplo están en [`scripts/datos-ejemplo/README.md`](scripts/datos-ejemplo/README.md);
son solo para entornos de demostración.

### Compilar y probar sin `sudo` ni Docker

Si no tienes permisos de administrador o no quieres instalar Docker, puedes instalar el SDK de .NET en tu
directorio personal y ejecutar las pruebas de dominio (las de integración necesitan Docker y corren en CI):

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH   # añadir a ~/.bashrc
dotnet build MenusNutricionales.slnx
dotnet test MenusNutricionales.slnx --filter "FullyQualifiedName!~IntegrationTests&FullyQualifiedName!~Menus.Api.Tests.Health&FullyQualifiedName!~Menus.E2E.Tests"
```

**Nota:** Las pruebas de `tests/Menus.Infrastructure.IntegrationTests` (Testcontainers) y de
`tests/Menus.Api.Tests.Health` (PostgreSQL real con Testcontainers) necesitan Docker y se ejecutan en CI;
sin Docker se excluyen con el filtro anterior. `tests/Menus.E2E.Tests` (Playwright contra el stack real)
también corre con Docker en CI. La ejecución completa (`dotnet test MenusNutricionales.slnx`) falla sin Docker
en esos proyectos.

### Pruebas E2E (issue #92)

Las pruebas end-to-end con Playwright .NET cubren los flujos críticos de `#92` (generación y aprobación de menú,
registro de consumo, solicitud y ejecución de revalorización) contra la API y el cliente reales, con autenticación
y persistencia de verdad.

Requisitos:
- [Docker](https://docs.docker.com/get-docker/) y Docker Compose.
- [.NET SDK 10.0](https://dotnet.microsoft.com/download).
- La variable de entorno `MENUS_E2E_PASSWORD` con la contraseña de los usuarios de prueba (solo para entornos de
  demostración; opcional: si no se define, `scripts/e2e/run.sh` la toma de la línea «Contraseña de todos» de
  `scripts/datos-ejemplo/README.md`; su valor nunca se graba en el repositorio ni se menciona aquí).

Único punto de entrada:

```bash
bash scripts/e2e/run.sh
```

Qué hace `scripts/e2e/run.sh`:
1. Exige Docker y levanta PostgreSQL, MongoDB, Redis, API y cliente con `docker compose` (volúmenes nuevos cada
   ejecución: `down -v --remove-orphans`).
2. Genera un `.env` temporal con valores de prueba no sensibles y una clave JWT de al menos 32 bytes (nunca se imprime).
3. Aplica las migraciones con `dotnet ef database update` y carga `scripts/datos-ejemplo/cargar.sh`.
4. Espera explícitamente (reintentos acotados, sin healthchecks de producción) que la API y `http://localhost:5000`
   respondan.
5. Instala/usa Chromium y ejecuta solo `tests/Menus.E2E.Tests`.
6. Con `trap`, detiene todo con `down -v` aunque falle.

Autenticación: cada escenario inicia sesión por API antes de tocar la UI y usa un `storageState` temporal por
actor; ni la contraseña ni los JWT/tokens se escriben en consola, repositorio ni artefactos, y los estados
autenticados se eliminan al terminar. Si el JWT expira, se renueva el estado por escenario; los tres casos no se
encadenan en una sola sesión.

Evidencia de fallos: trace y captura de pantalla solo se conservan al fallar (no hay vídeo). En CI
(`.github/workflows/e2e.yml`), `scripts/e2e/run.sh` se ejecuta en PR y push a `main`, y si falla se suben traces
y capturas con retención de 7 días. El secreto `MENUS_E2E_PASSWORD` es opcional: si no está definido, el script lo
toma de `scripts/datos-ejemplo/README.md`; en CI se configura como secreto del repositorio.

## Flujo de trabajo del equipo

Metodología Scrumban, tablero en GitHub Projects, ramas por issue (`tipo/numero-descripcion`), commits en formato
[Conventional Commits](https://www.conventionalcommits.org/), Pull Request con al menos 1 revisión antes de mergear
a `main` (sin squash, para conservar la evidencia de aporte individual por commit). Detalle completo en el
documento de propuesta técnica del equipo.

## Licencia

Todos los derechos reservados — proyecto académico del equipo Team-Bales, sin licencia de reutilización pública.
