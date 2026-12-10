# Auditoría reproducible del estado integrado de #96 — checklist final IS

**Repositorio:** Team-Bales/Menus-Nutricionales (proyecto `menus`, tipo `equipo`)
**Issue:** #96 — `chore: checklist final IS — patrones, arquitectura, buenas prácticas`
**Rama de trabajo:** `chore/96-checklist-final-is`
**SHA auditado (final):** `82413aa030069c7f3bfef049f700b8a16c2791ae`
**Fecha del SHA:** 2026-12-09 17:41 (-05)
**Origen:** `origin/main` (merge de PR #542, `refactor/529-dividir-icatalogoapi`)
**Worktree local:** `/home/lesli/Proyecto/menus-wt96` (creado con `git worktree add -b chore/96-checklist-final-is ... origin/main`; no se tocó el checkout principal)
**Tarea rastreada:** `menus-i96` (beads, `bd update menus-i96 --claim`)

## Estado global del checklist

| Criterio | Estado |
|---|---|
| (1) 2+ patrones de diseño implementados, con código, composición y pruebas | CUMPLE |
| (2) Clean Architecture desacoplada y dirección de dependencias entre capas | CUMPLE (diseño estático) |
| (3) Docker Compose funcional, arranque/smoke repetible e idempotente | FALTA |
| (4) Sin secretos confirmados en archivos rastreados ni historial; ejemplos con marcadores seguros | CUMPLE |
| (5) Cadenas visibles de la UI sin faltas ortográficas, corpus y excepciones documentados | CUMPLE |
| Build `dotnet build MenusNutricionales.slnx` | 0 errores |
| Tests `dotnet test MenusNutricionales.slnx` | Ver §8; 3 E2E fallan solo por entorno |

**Resultado del checklist: BLOCKED** — porque el criterio (3) Docker está FALTA. Por tanto este documento y su PR usan `Refs #96` (sin `Closes #96`) y enumeran el issue/PR dueño (§10). No se fusiona, cierra ni etiqueta nada.

## 1. Snapshot del estado integrado auditado

- SHA: `82413aa030069c7f3bfef049f700b8a16c2791ae` (merge commit de PR #542)
- Fecha: mié 09 dic 2026 17:41:57 -05
- Rama base: `origin/main`
- Branch de auditoría: `chore/96-checklist-final-is`
- Worktree: `/home/lesli/Proyecto/menus-wt96`
- Trazabilidad: `git fetch -q origin` (exit 0); `git worktree add -b chore/96-checklist-final-is /home/lesli/Proyecto/menus-wt96 origin/main` (exit 0); `bd update menus-i96 --claim` (ok, `IN_PROGRESS`); `graphify update /home/lesli/Proyecto/menus-wt96` (grafo desde `82413aa0`; 11781 nodos, 45455 aristas; `graphify-out/` no se versiona)

No se usa `origin/chore/96-checklist-final-is` (no existe en el remoto) ni el checkout principal de trabajo. El worktree se borra al cerrar (§11).

## 2. Matriz CUMPLE / FALTA

| # | Criterio del issue | Estado | Dueño del defecto (si FALTA) |
|---|---|---|---|
| 1 | 2+ patrones de diseño implementados y demostrados con código, composición y pruebas | CUMPLE | — |
| 2 | Clean Architecture desacoplada y dirección de dependencias entre capas | CUMPLE | — |
| 3 | Docker Compose funcional, arranque/smoke repetible e idempotente | FALTA | issue #535 / PR #550 (abiertos) |
| 4 | Sin secretos confirmados en archivos rastreados ni historial | CUMPLE | — |
| 5 | Cadenas visibles de la UI sin faltas ortográficas | CUMPLE | — |

El criterio 3 bloquea la auditoría completa: con cualquiera FALTA, el documento y el PR dicen BLOCKED/FALTA, usan `Refs #96` sin `Closes`, y enumeran el issue/PR dueño.

## 3. Evidencia observada (ruta/línea/comando/resultado, sanitizado)

### 3.1 Patrón Strategy — ADR-014 → tipos → composición → pruebas

- **ADR:** `docs/decisions/ADR-014-strategy-generacion-automatica-menu.md` (Aceptado), referenciado en el código de la interfaz y la implementación.
- **Tipos:** `src/Menus.Application/GeneracionDeMenus/IEstrategiaGeneracionMenu.cs:L12` (`IEstrategiaGeneracionMenu` con `SeleccionarItems(...)`); `src/Menus.Application/GeneracionDeMenus/EstrategiaGeneracionAleatoria.cs:L13` (`EstrategiaGeneracionAleatoria : IEstrategiaGeneracionMenu`).
- **Composición (DI):** `src/Menus.Application/DependencyInjection.cs:L57` — `services.AddScoped<IEstrategiaGeneracionMenu, EstrategiaGeneracionAleatoria>()`; el caso de uso la recibe inyectada.
- **Uso:** `src/Menus.Application/GeneracionDeMenus/GenerarMenuAutomaticamente/GenerarMenuAutomaticamenteHandler.cs:L21` — inyección por constructor `IEstrategiaGeneracionMenu estrategia` y delegación `estrategia.SeleccionarItems(...)`.
- **Pruebas:** `tests/Menus.Application.Tests/GeneracionDeMenus/EstrategiaGeneracionAleatoriaTests.cs` (cantidad total, proporción por tipo, prioridad de grupos cubiertos); `tests/Menus.Application.Tests/GeneracionDeMenus/ValidadorDeGenerarMenuAutomaticamenteTests.cs:L60` (`La_estrategia_se_registra_con_la_capa_de_aplicacion`).

### 3.2 Patrón Mediator — ADR-019 / ADR-010 → tipos → composición → pruebas

- **ADR:** `docs/decisions/ADR-019-despachador-como-mediador.md` (Propuesto, issue #528) y `docs/decisions/ADR-010-capa-de-aplicacion.md` (§1).
- **Tipos:** `src/Menus.Application/Comun/Despachador.cs:L10` (`IDespachador`, `EnviarAsync<TResultado>`); `:L33` (`Despachador : IDespachador`, mediador con caché de ejecutores); `src/Menus.Application/Comun/Solicitudes.cs:12` (`ISolicitud<TResultado>`); `:32` (`IHandler<in TSolicitud, TResultado>`).
- **Composición (DI):** `src/Menus.Application/DependencyInjection.cs:L40` — `services.AddScoped<IDespachador, Despachador>();` + registro por reflexión de todos los `IHandler<,>` y `IValidator`.
- **Uso:** controladores de `src/Menus.Api/Controladores/` (`MenusController.cs:L38`, `DietasController.cs:L27`, `PlatosController.cs:L25`, …) inyectan `IDespachador`.
- **Pruebas:** `tests/Menus.Application.Tests/Comun/DespachadorTests.cs` (comando válido ejecuta manejador; errores lanzan `ValidationException` sin ejecutar manejador; sin manejador lanza `InvalidOperationException`; registro por alcance y ensamblado); `tests/Menus.Api.Tests/Controladores/DespachadorFalso.cs:L6` (doble `IDespachador` en tests de API).

### 3.3 Patrón Repository / Unit of Work — respaldo (ADR-004)

- **ADR:** `docs/decisions/ADR-004-repository-unit-of-work.md` (Aceptado).
- **Tipos:** `src/Menus.Domain/Abstractions/IRepository.cs`, `src/Menus.Domain/Abstractions/IUnitOfWork.cs`; repositorios en `src/Menus.Infrastructure/Persistence/Repositories/` (menu, dieta, plato, alimento, …).
- **Composición:** `src/Menus.Infrastructure/Persistence/Repositories/UnitOfWork.cs` — `UnitOfWork(MenusDbContext) : IUnitOfWork`, `CommitAsync` = `SaveChangesAsync`.
- **Uso:** `GenerarMenuAutomaticamenteHandler` inyecta `IDietaRepository`, `IItemAlimentarioRepository`, `IMenuRepository`, `INutricionistaRepository`, `IUnitOfWork` y llama a `unidadDeTrabajo.CommitAsync`.
- **Pruebas:** `tests/Menus.Infrastructure.Tests` y `tests/Menus.Infrastructure.IntegrationTests` (Testcontainers, CI).

Cadena de trazabilidad por patrón: ADR → interfaz/tipos → registro DI → caso de uso/controlador → prueba unitaria (y doble de prueba para el mediador). Cada ADR tiene tipos, composición y pruebas; mencionar un ADR sin implementación no cuenta, y aquí no ocurre.

## 4. Arquitectura — cinco `.csproj` contra ADR-001

ADR-001 (`docs/decisions/ADR-001-clean-architecture.md`, Aceptado): Domain sin capas/paquetes externos; Application solo Domain; Client sin servidor; Infrastructure sin Api ni Client; Api sin Client.

| Proyecto | Referencias a proyectos | Paquetes de infraestructura/web declarados | ¿Cumple ADR-001? |
|---|---|---|---|
| `src/Menus.Domain/Menus.Domain.csproj` | (ninguna) | (ninguna) | CUMPLE |
| `src/Menus.Application/Menus.Application.csproj` | `Menus.Domain` | FluentValidation, Microsoft.Extensions.* (solo abstracciones opciones/logging; sin ASP.NET, sin EF Core) | CUMPLE |
| `src/Menus.Client/Menus.Client.csproj` | (ninguna; `Microsoft.NET.Sdk.BlazorWebAssembly`) | Blazor WebAssembly solo (UI, no servidor) | CUMPLE |
| `src/Menus.Infrastructure/Menus.Infrastructure.csproj` | `Menus.Domain`, `Menus.Application` | EF Core, Npgsql, MongoDB, Redis, BCrypt, JwtBearer | CUMPLE (no referencia Api ni Client) |
| `src/Menus.Api/Menus.Api.csproj` | `Menus.Application`, `Menus.Infrastructure` | Microsoft.AspNetCore.OpenApi | CUMPLE (no referencia Client) |

Dirección de dependencias verificada estáticamente sobre los `.csproj` (y por reflexión de ensamblados cargados en `graphify`): `Domain → ∅`, `Application → Domain`, `Client → ∅ (servidor)`, `Infrastructure → Domain, Application`, `Api → Application, Infrastructure`. Sin referencias ciclíclicas ni capas internas que conozcan externas.

**Guarda automática ausente:** `tests/Menus.Architecture.Tests` no existe en `origin/main` (PR #554, `test/539-dependencia-entre-capas`, cierra #539, ABIERTO). Mientras siga abierto no se copia ni cuenta su código. Se registra falta de guarda automática de dependencias entre capas; el diseño estático cumple ADR-001 pero no está protegido por prueba automatizada en el repo.

## 5. Docker

### 5.1 Inspección del YAML sin resolver (antes de levantar nada)

`docker-compose.yml` (estado integrado, no se modifica):
- `container_name` fijo en los 5 servicios: `menus_postgres`, `menus_mongo`, `menus_redis`, `menus_api`, `menus_client` → bloquea aislamiento con `COMPOSE_PROJECT_NAME`.
- Puerto fijo publicado: `client` → `5000:80`.
- Red interna fija: subnet `172.28.0.0/24` (`networks.default.ipam`).
- Volúmenes con nombre fijo: `postgres_data`, `mongo_data` (sin prefijo de proyecto).
- `redis` arranca con `--requirepass "${REDIS_PASSWORD:?...}"`; `env_file: .env` en `api`.

### 5.2 `docker compose config --quiet`

Comando: `docker compose -f docker-compose.yml config --quiet` (sintaxis únicamente; no se captura ni versiona el YAML resuelto). Resultado: exit 1, `required variable REDIS_PASSWORD is missing a value` (`.env` no existe ni se versiona; `.gitignore` excluye `.env`, solo permite `.env.example`). Sin un `.env` real no se puede validar el Compose resuelto, y el brief prohíbe capturar/versionar `docker compose config` resuelto.

### 5.3 Decisión de aislamiento y ejecución del smoke

#550 (`chore/535-levantar-solo-con-docker`, cierra #535) está ABIERTO en `origin` (no fusionado en `origin/main`). El Compose integrado no permite aislamiento efectivo (nombres fijos, puerto fijo, volúmenes sin prefijo de proyecto). Con `docker compose config` fallando sin `.env` y 5 contenedores ya en el daemon del servidor, no se arriesgan recursos: **no se ejecuta `scripts/verificar-docker-compose.sh`**, no se levanta ningún contenedor, no se borra ningún recurso externo.

Estado Docker: **FALTA**. Se devuelve al carril dueño (issue #535 / PR #550).

## 6. Secretos

### 6.1 Método
gitleaks v8.30.0, binario efímero en `/tmp` (no instalado en el sistema, no se commitea), ejecutado contra archivos rastreados e historial completo (798 commits, ~17,9 MB) con `--redact`. Revisión adicional de `.env.example`, `.github/workflows/` (build.yml, e2e.yml, pr.yml), `docker-compose.yml` y el documento final.

### 6.2 Resultados
- Archivos rastreados: 2 hallazgos, ambos en `docs/plantilla/plantilla-informe-tecnico.tex`:
  - L572: `"password": "contrasenaSegura123"` (ejemplo de cuerpo de respuesta de `POST /api/v1/auth/login`, en `lstlisting` de documentación).
  - L575: `"token": "eyJhbGciOiJIUzI1NiIs..."` (mismo ejemplo, token JWT ficticio de ilustración).
  - Clasificación: **falso positivo justificado** — valores inventados de documentación de ejemplo (request/respuesta de API), no credenciales reales ni secretos del sistema; aparecen en una plantilla de informe técnico (LaTeX) como ilustración de formato.
- Historial completo (798 commits): los mismos 2 hallazgos, commit `bcb24bfa` (2026-11-20, `docs(plantilla): plantilla oficial del informe técnico en LaTeX`).
- `.env.example`: solo marcadores seguros (`change_me`, `change_me_to_a_long_random_secret_at_least_32_bytes`, `cambiar_por_password_seguro_min_8_chars`, `IA__ApiKey=` vacío). Nunca valores reales.
- Workflows y Compose: sin secretos literales (usan `${VAR}` y `$$VAR`; `REDIS_PASSWORD` con `:?` falla si falta, sin imprimir el valor).

### 6.3 Conclusión
**Cero secretos confirmados.** Se escaneó archivos rastreados + historial completo con `--redact`; los únicos hallazgos son ejemplos documentados justificados como falsos positivos.

## 7. Ortografía de la UI

### 7.1 Corpus
Extraído de `src/Menus.Client/**/*.razor`, `*.cs` y recursos `wwwroot/*.json`: **10.952 cadenas brutas**. Candidatas en lenguaje natural tras filtro (descartar identificadores, URLs, emails, códigos hex, CSS, HTML, tokens técnicos): **6.870**. Frases multi-palabra (texto visible real): **2.030**.

### 7.2 Herramienta y versión
Entorno efímero: venv en `/tmp/lt-venv`, Python 3.11, sin tocar el sistema. Diccionario español: `wordfreq` 3.1.1 (lista `es`, 342.072 formas) + `pyspellchecker` 0.7.3 (es). Versión fijada en el entorno efímero; diccionario y excepciones documentados aquí. Revisión manual de términos nutricionales y nombres propios: `menú`, `nutricionista`, `valoración`, `dieta`, `alimento`, `paciente`, `revalorización`, `grupos`, `calorías` — todos en el diccionario español.

### 7.3 Hallazgos
27 tokens fuera del diccionario; **todos son código/CSS/URL/inglés técnico o claves de código**, no faltas en cadenas visibles multi-palabra (`muted`, `readonly`, `utensils`, `clipboard`, `descending`, `nowrap`, `oninput`, `typeof`, `nameof`, …). Lista completa en `.opencode-tmp/ortografia-desconocidas.json` (no versionada).

Casos notables revisados manualmente:
- `revalorizacion` (sin tilde): clave de diccionario de pluralización en `src/Menus.Client/Inicio/Pendientes.cs:L23` y `src/Menus.Client/Pages/Home.razor:L215` — código, no texto visible.
- `desinscrito` (`src/Menus.Client/Pages/DetallePaciente.razor:L154`, `"Paciente desinscrito de la dieta."`): voz válida del español (RAE), no falta.
- `ordenable`/`ordenables`/`paginada`/`paginadas`: texto visible multi-palabra; léxico de dominio informático en español aceptado, no faltas ortográficas.

**Criterio ortografía: CUMPLE** — sin faltas en cadenas visibles de la UI; corpus, versión, diccionario y excepciones documentados. No se corrige la UI (fuera de alcance; cualquier falta real dejaría el criterio en FALTA).

## 8. Build y tests

Ejecutado en `/home/lesli/Proyecto/menus-wt96` con `DOTNET_ROOT=$HOME/.dotnet`, .NET 10.0.403.

- `dotnet build MenusNutricionales.slnx` — **0 errores**, 33 advertencias pre-existentes solo en proyectos de prueba (CS0618 obsolete, CS8602/CS8604 nullable, CS0105 using duplicado). Sin prints de debug, sin TODO/FIXME introducidos.
- `dotnet test MenusNutricionales.slnx` (resultados contados del log `/tmp/dotnet-test.log`):

| Ensamblado | Pasados | Fallidos | Saltados | Total |
|---|---|---|---|---|
| Menus.Domain.Tests | 364 | 0 | 0 | 364 |
| Menus.Client.Tests | 1252 | 0 | 0 | 1252 |
| Menus.Application.Tests | 1305 | 0 | 0 | 1305 |
| Menus.Application.Tests.Auth | 12 | 0 | 0 | 12 |
| Menus.Infrastructure.Tests | 146 | 0 | 0 | 146 |
| Menus.Infrastructure.IntegrationTests | 339 | 0 | 0 | 339 |
| Menus.Infrastructure.IntegrationTests.Auth | 25 | 0 | 0 | 25 |
| Menus.Api.Tests | 406 | 0 | 0 | 406 |
| Menus.E2E.Tests | 0 | 3 | 0 | 3 |

Total no-E2E: **4.249 pasados, 0 fallidos**. E2E: 3 fallidos, todos en `Menus.E2E.Tests.CriticalFlowsTests` con error en `E2eAuth.get_DemoPassword()` (`tests/Menus.E2E.Tests/E2eAuth.cs:L27`) — requieren `MENUS_E2E_PASSWORD`, Chromium de Playwright y un stack Docker levantado; son fallos de entorno, no defectos de código de este issue. El CI ejecuta E2E con Chromium instalado y el stack del smoke de Docker.

Evidencia no volcada: no se incluyen volcado de variables de entorno, JWTs, storageState ni contraseñas. Los resultados de tests se citan solo como contados.

## 9. Límites y riesgos

- **Docker sin aislar:** nombres de contenedor fijos, puerto fijo `5000:80`, red fija `172.28.0.0/24`, volúmenes sin prefijo de proyecto; `docker compose config --quiet` falla sin `.env` (no versionado). No se levantó nada ni se borró recurso externo. Debido a #550 abierto, el criterio (3) es FALTA y se devuelve al dueño (issue #535 / PR #550).
- **Guarda de arquitectura ausente:** `Menus.Architecture.Tests` no existe (PR #554 abierto). El diseño estático cumple ADR-001 pero no está protegido por prueba automatizada.
- **E2E no verificables localmente:** requieren credencial de demo (`MENUS_E2E_PASSWORD`), Chromium y stack Docker; se dejan al CI.
- **Ortografía:** revisión asistida por diccionario + lectura manual; posible subregistro de términos muy especializados del dominio nutricional, pero los términos clave están verificados.
- **Secretos:** ausencia confirmada en rastreo e historial completo con `--redact`; no se garantiza sobre ramas no rastreadas ni secretos fuera del repo (user-secrets, CI secrets).

## 10. Conclusión y PR

Cuatro de cinco criterios están CUMPLE (patrones, arquitectura estática, secretos, ortografía) y build/tests pasan (salvo 3 E2E por entorno). El criterio (3) Docker está FALTA porque #550 (cierra #535) no está fusionado y el Compose integrado no permite aislamiento efectivo. Por tanto:

- La auditoría entrega **BLOCKED/FALTA**.
- El documento y el PR usan **`Refs #96` sin `Closes #96`**.
- Issue/PR dueño del defecto: **issue #535 / PR #550** (Mauricio @Mackandal04), rama `chore/535-levantar-solo-con-docker`.
- Nunca se fusiona, cierra ni etiqueta PRs/issues.

La evidencia corresponde al SHA final auditado `82413aa030069c7f3bfef049f700b8a16c2791ae`. Tras cualquier cambio en `origin/main`, la rama se actualiza y se re-ancla la evidencia; si el SHA cambia, se repiten las comprobaciones afectadas (siempre build y tests).
