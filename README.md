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
  /Menus.Domain            # Entidades, reglas de negocio, interfaces (IRepository, IUnitOfWork, Strategy)
  /Menus.Application       # Casos de uso, orquestación
  /Menus.Infrastructure    # Implementación de repositorios, EF Core, driver Mongo, Redis
  /Menus.Api               # Presentación — API REST, endpoints de comando y de consulta (CQRS-lite)
  /Menus.Client            # Blazor WebAssembly (y su nginx.conf)
/tests
  /Menus.Domain.Tests
  /Menus.Application.Tests
  /Menus.Application.Tests.Auth
  /Menus.Infrastructure.Tests
  /Menus.Infrastructure.IntegrationTests        # Testcontainers: necesitan Docker
  /Menus.Infrastructure.IntegrationTests.Auth   # Testcontainers: necesitan Docker
  /Menus.Api.Tests
  /Menus.Client.Tests
  /Menus.E2E.Tests                              # Playwright: necesitan el sistema levantado (scripts/e2e/run.sh)
/docs                      # Informe de la base de datos, ADR (decisions/), IA, seguridad y el informe técnico (plantilla/)
/scripts                   # verificar-docker-compose.sh, datos-ejemplo/ y e2e/
docker-compose.yml, docker-compose.dev.yml, docker-compose.e2e.yml, .env.example
```

## Cómo levantar el sistema

Requisitos previos:
- [.NET SDK 10.0](https://dotnet.microsoft.com/download) (LTS)
- [Docker](https://docs.docker.com/get-docker/) y Docker Compose

Pasos:

```bash
git clone https://github.com/Team-Bales/Menus-Nutricionales.git
cd Menus-Nutricionales
cp .env.example .env   # completar valores locales, nunca versionar .env
openssl rand -base64 48   # copiar el resultado en Jwt__Key, dentro de .env
docker compose up --build
```

La API no arranca con el marcador de ejemplo (`change_me_to_a_long_random_secret_at_least_32_bytes`): hay que
sustituir `Jwt__Key` en `.env`. En Docker la API toma esa variable solo de `.env`; una exportada en la terminal no
llega al contenedor.

Servicios que levanta `docker-compose.yml`: `api` (ASP.NET Core), `client` (Blazor WebAssembly servido por nginx), `postgres`, `mongo`, `redis`.

**Solo se publica nginx** (puerto 5000), que sirve el cliente y pasa `/api/` a la API. PostgreSQL, MongoDB, Redis y la API quedan en la red interna de Docker y no se alcanzan desde fuera del equipo. Redis exige contraseña: `REDIS_PASSWORD` es obligatoria en `.env` (sin ella, `docker compose up` se detiene con un aviso) y la API la toma de `ConnectionStrings__Redis`.

Para desarrollar con las bases accesibles desde el equipo (aplicar las migraciones, correr la API con `dotnet run` o abrirlas con un cliente), se añade `docker-compose.dev.yml`, que publica PostgreSQL, MongoDB, Redis y la API **solo en `127.0.0.1`**:

```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

`scripts/verificar-docker-compose.sh` comprueba estas reglas; lo ejecuta el CI.

La API **no aplica las migraciones al arrancar**. La primera vez, y después de cada migración nueva, hay que aplicarlas a la base del contenedor como se explica en [Aplicar las migraciones](#aplicar-las-migraciones). Mientras no estén aplicadas, el contenedor `menus_api` se reinicia una y otra vez (`docker compose logs api` muestra `relation "usuarios" does not exist`): es lo esperado, y arranca solo en cuanto existen las tablas. Después, la aplicación queda en http://localhost:5000.

### Aplicar las migraciones

Con la herramienta `dotnet-ef` en la versión que fija el repositorio (`dotnet-tools.json`) y los valores de `POSTGRES_*` de tu `.env`:

```bash
dotnet build src/Menus.Infrastructure   # en un clon nuevo: descarga los paquetes, que dotnet ef necesita
dotnet tool restore                     # una sola vez: instala dotnet-ef 10.0.13 para este repositorio
dotnet ef database update \
  --project src/Menus.Infrastructure --startup-project src/Menus.Infrastructure \
  --connection "Host=localhost;Port=5432;Database=menus_nutricionales;Username=menus_app;Password=change_me"
```

Termina con `Done.`. Con Docker, PostgreSQL solo escucha en `localhost:5432` si se levantó con `docker-compose.dev.yml` (ver arriba); sin Docker, con un PostgreSQL propio, el comando es el mismo.

### Correr la API y el cliente sin Docker (desarrollo)

Para depurar la API o trabajar en el cliente con recarga, se corren los dos con `dotnet run`. Las bases pueden seguir en Docker.

1. **Levantar las bases** y [aplicar las migraciones](#aplicar-las-migraciones):

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d postgres mongo redis
   ```

   Sirve también un PostgreSQL propio. Mongo y Redis son opcionales: sin sus cadenas de conexión, la API arranca sin fichas nutricionales y sin caché.

2. **Correr la API** (se queda en primer plano, en `http://localhost:5119`). Necesita al menos `Jwt__Key` y la cadena de PostgreSQL. Sin la clave se cae al arrancar con «La clave JWT (Jwt:Key) no está configurada».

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

   y abrirlo en **http://localhost:5134**. Tiene que ser ese origen: la API solo acepta llamadas del cliente desde ahí (`Cors:OrigenesDelCliente` en `appsettings.Development.json`). Con el perfil `https` (`https://localhost:7290`), CORS bloquea las llamadas y el login muestra «No se pudo conectar con el servidor», lo mismo que si la API no está corriendo.

4. **Iniciar sesión** con el Admin de `AuthBootstrap__*` o con un usuario de los [datos de ejemplo](#datos-de-ejemplo).

El cliente toma la dirección de la API de `src/Menus.Client/wwwroot/appsettings.Development.json` (`http://localhost:5119/`). En Docker usa `appsettings.json`, que apunta al mismo origen, y nginx pasa `/api/` al contenedor de la API.

### Configurar el asistente de IA

La IA queda deshabilitada por defecto. Para desarrollo local con Ollama, configura `IA__Habilitada=true`, una URL local (`IA__BaseUrl=http://localhost:11434/v1`) y el modelo, sin incluir claves en el repositorio. Para una clave local, usa `user-secrets` en vez de archivos versionados:

```bash
dotnet user-secrets set "IA:ApiKey" "tu-clave-local" --project src/Menus.Api
```

Cuentan como locales `localhost`, `127.0.0.1` y el servicio `ollama` de Docker. Si la API corre en Docker y Ollama en el equipo (`http://host.docker.internal:11434/v1`), el sistema lo trata como un proveedor externo y exige los términos: es lo seguro, porque desde la API no se puede saber que esa dirección es local.

Un proveedor externo solo puede habilitarse tras aceptar el texto vigente de [los términos de la integración](docs/ia/contrato-iasistenteia.md#81-términos-de-uso-y-condiciones-de-la-configuración-de-ia) y desactivar en ese proveedor la retención y el entrenamiento. Entonces deben definirse `IA__Terminos__Version=1`, `IA__Terminos__AceptadoPor`, `IA__Terminos__Fecha` e `IA__Terminos__RetencionDesactivada=true`. La API falla al arrancar si falta una de esas confirmaciones. No publiques ni compartas la API key.

### Datos de ejemplo

Para recorrer la aplicación con todos los roles y ejecutar las 6 consultas con resultados, hay un banco de datos completo (dietas, pacientes, menús, consumos, valoraciones, usuarios y fichas de MongoDB) en [`scripts/datos-ejemplo/`](scripts/datos-ejemplo/README.md). Con los contenedores de `postgres` y `mongo` levantados y después de [aplicar las migraciones](#aplicar-las-migraciones):

```bash
scripts/datos-ejemplo/cargar.sh
```

Las credenciales de los usuarios de ejemplo están en [`scripts/datos-ejemplo/README.md`](scripts/datos-ejemplo/README.md); son solo para entornos de demostración.

### Compilar y probar sin `sudo` ni Docker

Si no tienes permisos de administrador o no quieres instalar Docker, puedes instalar el SDK de .NET en tu directorio personal y ejecutar las pruebas de dominio (las de integración necesitan Docker y corren en CI):

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH   # añadir a ~/.bashrc
dotnet build MenusNutricionales.slnx
dotnet test MenusNutricionales.slnx --filter "FullyQualifiedName!~IntegrationTests&FullyQualifiedName!~Menus.E2E.Tests"
```

**Nota:** Las pruebas de `tests/Menus.Infrastructure.IntegrationTests` necesitan Docker (Testcontainers) y se ejecutan en CI; sin Docker se excluyen con el filtro anterior, el mismo del CI. También excluye `tests/Menus.E2E.Tests`, que necesita el sistema levantado y se ejecuta con `scripts/e2e/run.sh` (ver [Pruebas E2E](#pruebas-e2e-issue-92)). La ejecución completa (`dotnet test MenusNutricionales.slnx`) falla sin Docker en esos proyectos.

### Pruebas E2E (issue #92)

Las pruebas end-to-end con Playwright .NET cubren los flujos críticos de `#92` (generación y aprobación de menú, registro de consumo, solicitud y ejecución de revalorización) contra la API y el cliente reales, con autenticación y persistencia de verdad.

Requisitos:
- [Docker](https://docs.docker.com/get-docker/) y Docker Compose.
- [.NET SDK 10.0](https://dotnet.microsoft.com/download).
- La variable de entorno `MENUS_E2E_PASSWORD` con la contraseña de los usuarios de prueba (solo para entornos de demostración; opcional: si no se define, `scripts/e2e/run.sh` la toma de la línea «Contraseña de todos» de `scripts/datos-ejemplo/README.md`; su valor nunca se graba en el repositorio ni se menciona aquí).

Único punto de entrada:

```bash
bash scripts/e2e/run.sh
```

Qué hace `scripts/e2e/run.sh`:
1. Exige Docker y levanta PostgreSQL, MongoDB, Redis, API y cliente con `docker compose` (volúmenes nuevos cada ejecución: `down -v --remove-orphans`).
2. Genera un `.env` temporal con valores de prueba no sensibles y una clave JWT de al menos 32 bytes (nunca se imprime).
3. Aplica las migraciones con `dotnet ef database update` y carga `scripts/datos-ejemplo/cargar.sh`.
4. Espera explícitamente (reintentos acotados, sin healthchecks de producción) que la API y `http://localhost:5000` respondan.
5. Instala/usa Chromium y ejecuta solo `tests/Menus.E2E.Tests`.
6. Con `trap`, detiene todo con `down -v` aunque falle.

Autenticación: cada escenario inicia sesión por API antes de tocar la UI y usa un `storageState` temporal por actor; ni la contraseña ni los JWT/tokens se escriben en consola, repositorio ni artefactos, y los estados autenticados se eliminan al terminar. Si el JWT expira, se renueva el estado por escenario; los tres casos no se encadenan en una sola sesión.

Evidencia de fallos: trace y captura de pantalla solo se conservan al fallar (no hay vídeo). En CI (`.github/workflows/e2e.yml`), `scripts/e2e/run.sh` se ejecuta en PR y push a `main`, y si falla se suben traces y capturas con retención de 7 días. El secreto `MENUS_E2E_PASSWORD` es opcional: si no está definido, el script lo toma de `scripts/datos-ejemplo/README.md`; en CI se configura como secreto del repositorio.

## Flujo de trabajo del equipo

Metodología Scrumban, tablero en GitHub Projects, ramas por issue (`tipo/numero-descripcion`), commits en formato [Conventional Commits](https://www.conventionalcommits.org/), Pull Request con al menos 1 revisión antes de mergear a `main` (sin squash, para conservar la evidencia de aporte individual por commit). Detalle completo en el documento de propuesta técnica del equipo.

## Licencia

Todos los derechos reservados — proyecto académico del equipo Team-Bales, sin licencia de reutilización pública.
