# Menús Nutricionales

[![CI](https://github.com/Team-Bales/Menus-Nutricionales/actions/workflows/build.yml/badge.svg)](https://github.com/Team-Bales/Menus-Nutricionales/actions/workflows/build.yml)
[![Quality Gate](https://sonarcloud.io/api/project_badges/measure?project=Team-Bales_Menus-Nutricionales&metric=alert_status)](https://sonarcloud.io/project/overview?id=Team-Bales_Menus-Nutricionales)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Team-Bales_Menus-Nutricionales&metric=coverage)](https://sonarcloud.io/project/overview?id=Team-Bales_Menus-Nutricionales)
[![codecov](https://codecov.io/gh/Team-Bales/Menus-Nutricionales/branch/main/graph/badge.svg)](https://codecov.io/gh/Team-Bales/Menus-Nutricionales)

Sistema web para la gestión de la generación automática de menús nutricionales en una institución de salud:
administra alimentos y platos, dietas, nutricionistas, pacientes, y el flujo de generación, validación, asignación
y valoración de menús.

Proyecto conjunto de las asignaturas **Bases de Datos II** e **Ingeniería de Software**, Quinto Semestre, Ciencias
de la Computación — Curso 2026-2027.

## Qué hace

Tres roles, cada uno con su parte del flujo (la matriz completa está en [`docs/seguridad/matriz-rbac.md`](docs/seguridad/matriz-rbac.md)):

| Rol | Qué hace |
|---|---|
| **Admin** | Administra dietas, nomencladores, salas y usuarios (registra nutricionistas y pacientes), publica comunicados y consulta los reportes. No actúa como nutricionista. |
| **Nutricionista** | Mantiene el banco de alimentos y platos con su ficha nutricional; genera menús de forma automática o los confecciona a mano; gestiona pacientes y valoraciones; consulta los reportes y el asistente de IA. El jefe de nutrición valida los menús. |
| **Paciente** | Consulta sus menús asignados, registra qué aceptó o rechazó en cada servicio, ve sus valoraciones y solicita revalorizaciones. |

Funciones principales:

- **Banco de alimentos y platos**, con una ficha nutricional ampliada de estructura variable (en MongoDB).
- **Generación automática de menús** con parámetros inmutables (proporción por tipo de preparación, cobertura de
  grupos nutricionales y tamaño), y **confección manual** bajo criterio del jefe de nutrición.
- **Validación** del menú por un revisor distinto del creador, **asignación** a pacientes inscritos y registro del
  **consumo** de cada servicio.
- **Valoraciones nutricionales** del paciente y **solicitudes de revalorización**.
- **Reportes**: las 6 consultas informacionales del informe, con gráficos y exportación a PDF.
- **Asistente de IA** opcional que explica una valoración, sugiere acciones y prepara un guion para el paciente.
  Está apagado por defecto (ver [Configurar el asistente de IA](#configurar-el-asistente-de-ia)).

## Inicio rápido

Solo hacen falta Git, Docker (con Compose v2) y un shell:

```bash
git clone https://github.com/Team-Bales/Menus-Nutricionales.git
cd Menus-Nutricionales
bash scripts/iniciar-docker.sh
```

Cuando termine, abre **http://localhost:5000** y entra con el Admin inicial (ver [Primer acceso](#primer-acceso)).
Para recorrer la aplicación con todos los roles y datos, carga los [datos de ejemplo](#datos-de-ejemplo).

## Cómo levantar el sistema (solo Docker)

Requisitos previos: **solo Git, Docker y un shell**. No se necesita el SDK de .NET.

- Docker Engine con **Compose v2** (el comando es `docker compose`, con espacio).
- Conexión a internet la primera vez, para descargar las imágenes base y construir `api` y `client`.
- El puerto **5000** libre en el equipo, o el que definas con `CLIENT_PORT`.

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
`postgres`, `mongo`, `redis` y `migrator` (de una sola ejecución, aplica las migraciones EF). Con el perfil
opcional `ia-local` se añaden además `ollama` y `ollama-modelo` (ver [IA local dentro de Docker](#ia-local-dentro-de-docker-opcional)).

**Solo se publica nginx** (puerto 5000 por defecto, parametrizable con `CLIENT_PORT`), que sirve el cliente y
pasa `/api/` a la API. La subred de proxy se parametriza con `PROXY_SUBNET` (por defecto `172.28.0.0/24`).
PostgreSQL, MongoDB, Redis y la API quedan en la red interna de Docker y no se alcanzan desde fuera del equipo.

**Para exponerlo en un servidor con HTTPS** (certificado autofirmado, por IP, sin dominio) existe un despliegue aparte
delante de nginx, con Caddy: `scripts/iniciar-docker.sh --produccion <IP>`. El puerto 5000 deja de publicarse y solo
salen el 80 y el 443. Es opcional y no cambia el arranque local; la guía, con sus límites, está en
[`docs/despliegue-produccion.md`](docs/despliegue-produccion.md) y la decisión en
[ADR-023](docs/decisions/ADR-023-despliegue-a-produccion-con-tls.md).

### Estado y comprobación de salud

Después de levantar, comprueba el estado con:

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
| `COMPOSE_FILE`, `PUBLIC_HOST`, `CADDY_HTTP_PORT`, `CADDY_HTTPS_PORT` | Despliegue con HTTPS: los crea `scripts/iniciar-docker.sh --produccion` (ver [`docs/despliegue-produccion.md`](docs/despliegue-produccion.md)) | Solo en ese despliegue |
| `Cors__*`, `Seguridad__*`, `RateLimiting__*`, `Conciliacion__*` | Ajustes opcionales, comentados en `.env.example` con sus valores por defecto | Opcionales |

El `.env` nunca se versiona y el script no lo sobrescribe si ya existe. Si lo borras, el script genera
contraseñas nuevas, pero PostgreSQL y MongoDB conservan las que tenían al crearse sus volúmenes y la API dejará de
conectar. En ese caso hay que recrear también los volúmenes con `docker compose down -v`, que **borra los datos**.

### Configurar el asistente de IA

La IA queda deshabilitada por defecto (`IA__Habilitada=false`). El sistema habla con cualquier proveedor
compatible con la API de OpenAI (`/v1/chat/completions`) y se conmuta solo por configuración, sin tocar código
([ADR-015](docs/decisions/ADR-015-ia-generativa.md)). Hay tres formas de usarla:

**1. Proveedor externo (por ejemplo, NVIDIA).** Responde en segundos y no necesita GPU. En el `.env`:

```env
IA__Habilitada=true
IA__BaseUrl=https://integrate.api.nvidia.com/v1   # sin /chat/completions: el sistema añade esa ruta
IA__Model=<modelo del catálogo del proveedor>
IA__ApiKey=<tu clave>                              # solo en .env o user-secrets, nunca en el repositorio
IA__TimeoutSegundos=120
```

Un proveedor externo solo puede habilitarse tras aceptar el texto vigente de [los términos de la integración](docs/ia/contrato-iasistenteia.md#81-términos-de-uso-y-condiciones-de-la-configuración-de-ia)
y desactivar en ese proveedor la retención y el entrenamiento. Entonces deben definirse `IA__Terminos__Version=1`,
`IA__Terminos__AceptadoPor`, `IA__Terminos__Fecha` e `IA__Terminos__RetencionDesactivada=true`; esta última es una
declaración, así que solo ponla en `true` si lo has comprobado. La API falla al arrancar si falta alguna de esas
confirmaciones. No publiques ni compartas la API key.

**2. Ollama en tu equipo.** Con `IA__BaseUrl=http://localhost:11434/v1` y `IA__Model` el modelo que tengas descargado.
Cuentan como locales `localhost`, `127.0.0.1` y el servicio `ollama` de Docker, y no exigen términos. Si la API corre
en Docker y Ollama en el equipo (`http://host.docker.internal:11434/v1`), el sistema lo trata como externo y exige los
términos: es lo seguro, porque desde la API no se puede saber que esa dirección es local.

**3. Ollama dentro de Docker** (siguiente apartado).

Para una clave local sin `.env`, usa `user-secrets`:

```bash
dotnet user-secrets set "IA:ApiKey" "tu-clave-local" --project src/Menus.Api
```

#### IA local dentro de Docker (opcional)

Si no quieres un proveedor externo, el compose puede instalar Ollama con un modelo recomendado. Es opt-in: sin el
perfil `ia-local` no se descarga ni arranca nada.

```bash
# .env
IA__Habilitada=true
IA__BaseUrl=http://ollama:11434/v1
IA__Model=qwen3:4b-instruct-2507-q4_K_M
IA__ApiKey=

docker compose --profile ia-local up -d
```

El servicio `ollama-modelo` descarga el modelo (unos 2,5 GB) una sola vez en el volumen `ollama_data`; cambia el
modelo con `IA_LOCAL_MODEL`. `ollama` cuenta como proveedor local, así que no pide aceptar términos. Sin GPU una
consulta puede tardar minutos: sube `IA__TimeoutSegundos`, no lances varias a la vez, y ten en cuenta que el cliente
Blazor espera como máximo 30 s por petición.

### Solución de problemas

- **La IA externa tarda mucho o cae siempre a la explicación automática.** Si el equipo sale a internet por una
  interfaz con MTU menor que 1500 (Tailscale u otra VPN usan 1280), las respuestas grandes se pierden y la API agota
  el timeout sin mostrar ningún error. Define `DOCKER_MTU=1280` en `.env` y recrea los contenedores:
  `docker compose up -d --force-recreate`.
- **Tras cambiar la red o `DOCKER_MTU`, `migrator` falla al conectar con `postgres`.** Con un `up -d` normal Compose
  no vuelve a registrar los nombres de servicio en el DNS de la red nueva. Usa `--force-recreate`.
- **Un servicio no llega a `healthy`.** `docker compose ps` muestra cuál es, y `docker compose logs --tail 50 <servicio>`
  su último error.

## Arquitectura y stack

**Clean Architecture (Onion)** en capas — Dominio, Aplicación, Infraestructura y Presentación (API + cliente) — con
las dependencias apuntando siempre hacia el dominio; `tests/Menus.Architecture.Tests` lo comprueba. La persistencia
es **poliglota**: PostgreSQL para los datos relacionales y MongoDB para la ficha nutricional ampliada de cada
alimento (estructura variable y anidada, no tabular); Redis hace de caché.

Patrones aplicados: Repository y Unit of Work ([ADR-004](docs/decisions/ADR-004-repository-unit-of-work.md)),
Strategy para la generación automática de menús ([ADR-014](docs/decisions/ADR-014-strategy-generacion-automatica-menu.md)),
y un despachador que hace de mediador entre la API y los casos de uso, con comandos y consultas separados
([ADR-019](docs/decisions/ADR-019-despachador-como-mediador.md)). Todas las decisiones y su justificación están en
[`docs/decisions/`](docs/decisions/README.md).

| Capa | Tecnología |
|---|---|
| Backend | ASP.NET Core Web API (C#, .NET 10) |
| Frontend | Blazor WebAssembly, servido por nginx |
| ORM relacional | Entity Framework Core |
| Base de datos relacional | PostgreSQL 16 |
| Base de datos NoSQL | MongoDB 7 |
| Caché | Redis 7 |
| Contenedores | Docker + Docker Compose |
| Pruebas | xUnit + Moq y Testcontainers (backend), bUnit (frontend), Playwright (E2E) |
| Calidad | GitHub Actions, SonarCloud y Codecov |

## Estructura del repositorio

```
/src
  /Menus.Domain          # Entidades, reglas de negocio e interfaces (repositorios, Unit of Work, Strategy)
  /Menus.Application     # Casos de uso, despachador y orquestación (incluida la IA)
  /Menus.Infrastructure  # EF Core, repositorios, driver de Mongo, Redis, adaptador de IA
  /Menus.Api             # Presentación: API REST, autenticación y autorización por rol
  /Menus.Client          # Blazor WebAssembly
/tests
  /Menus.Domain.Tests
  /Menus.Application.Tests            # y Menus.Application.Tests.Auth
  /Menus.Infrastructure.Tests
  /Menus.Infrastructure.IntegrationTests   # contra PostgreSQL, MongoDB y Redis reales (Testcontainers); y .Auth
  /Menus.Api.Tests
  /Menus.Client.Tests                 # bUnit
  /Menus.Architecture.Tests           # reglas de dependencia entre capas
  /Menus.E2E.Tests                    # Playwright contra el stack real
/docs                                 # informe, ADRs, seguridad, IA y consultas (ver abajo)
/scripts
  iniciar-docker.sh                   # arranque con un solo comando
  verificar-docker-compose.sh         # smoke del despliegue (lo ejecuta el CI)
  /datos-ejemplo                      # banco de datos de demostración
  /e2e                                # punto de entrada de las pruebas E2E
docker-compose.yml                    # despliegue
docker-compose.dev.yml                # desarrollo: publica las bases solo en 127.0.0.1
docker-compose.e2e.yml                # lo usa solo scripts/e2e/run.sh
MenusNutricionales.slnx               # solución
```

## Documentación

| Qué buscas | Dónde |
|---|---|
| Informe de diseño de la base de datos (MERX, normalización, restricciones) | [`docs/informe.md`](docs/informe.md) y su [PDF](docs/informe.pdf) |
| Decisiones de arquitectura | [`docs/decisions/`](docs/decisions/README.md) |
| Despliegue en un servidor con HTTPS | [`docs/despliegue-produccion.md`](docs/despliegue-produccion.md) |
| Quién puede hacer qué (matriz de roles) y gestión de secretos | [`docs/seguridad/`](docs/seguridad/matriz-rbac.md) |
| Contrato y términos de la IA | [`docs/ia/contrato-iasistenteia.md`](docs/ia/contrato-iasistenteia.md) |
| Las 6 consultas informacionales | [`docs/consultas/`](docs/consultas) |
| Glosario de dominio y convenciones de modelado | [`docs/Glosario de dominio.md`](docs/Glosario%20de%20dominio.md), [`docs/Convenciones de modelado MERX.md`](docs/Convenciones%20de%20modelado%20MERX.md) |
| Verificación de requisitos | [`docs/verificacion-requisitos.md`](docs/verificacion-requisitos.md) |
| Plantilla del informe técnico (LaTeX) | [`docs/plantilla/`](docs/plantilla/README.md) |

## Desarrollo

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

Scrumban sobre el tablero «Menús Nutricionales — Tablero Scrumban» de GitHub Projects, con un issue por tarea
([plantilla `tarea.md`](.github/ISSUE_TEMPLATE/tarea.md)).

1. **Rama por issue**, creada desde `main` actualizado, con el patrón `tipo/numero-descripcion`
   (`feat`, `fix`, `docs`, `test`, `refactor`, `chore`, `ci`). Ejemplo: `docs/95-readme-despliegue`.
2. **Commits** en formato [Conventional Commits](https://www.conventionalcommits.org/).
3. **Pull Request** con la [plantilla del repositorio](.github/PULL_REQUEST_TEMPLATE.md), que enlaza el issue
   con `Cierra #N`. El título también va en Conventional Commits y una comprobación automática lo valida.
4. **Comprobaciones automáticas** en cada PR: compilación, pruebas y análisis, E2E con Playwright, SonarCloud y
   Codecov. El equipo espera que estén en verde antes de fusionar; GitHub no lo impone, solo exige la revisión.
5. **Revisión:** `main` está protegida y exige al menos 1 aprobación, también para los administradores.
6. **Fusión a `main`** con commit de merge y sin *squash*, por acuerdo del equipo, para conservar la autoría de
   cada commit como evidencia del aporte individual. La rama se borra al fusionar.

## Equipo — Team-Bales

| Integrante | GitHub |
|---|---|
| Enrique Alejandro Gonzalez Moreira | [@QuiquiMatCom2004](https://github.com/QuiquiMatCom2004) |
| Heily Rodriguez Rodriguez | [@heilyrodriguez225](https://github.com/heilyrodriguez225) |
| Ernesto Alejandro Soler Choong | [@solerch5510](https://github.com/solerch5510) |
| Mauricio Bridon Carbo | [@Mackandal04](https://github.com/Mackandal04) |
| Enrique Gonzalez Gonzalez | [@DP-404](https://github.com/DP-404) |
| Ernesto Javier Govea Varona | [@eGovea31](https://github.com/eGovea31) |
| Javier Fontes Basabe (exintegrante) | [@FontesHabana](https://github.com/FontesHabana) |

Javier Fontes Basabe formó parte del equipo y aportó al proyecto (commits y PR fusionados en el historial); ya no participa.

## Licencia

Todos los derechos reservados — proyecto académico del equipo Team-Bales, sin licencia de reutilización pública.
