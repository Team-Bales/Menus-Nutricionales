# Auditoría reproducible del estado integrado de #96 — checklist final IS

**Repositorio:** Team-Bales/Menus-Nutricionales (proyecto `menus`, tipo `equipo`)
**Issue:** #96 — `chore: checklist final IS — patrones, arquitectura, buenas prácticas`
**Rama de trabajo:** `chore/96-checklist-final-is`
**SHA auditado (final):** `2fd7ab61ce8740771d7a923933b5bcf728776a7f`
**Fecha del SHA:** 2026-12-11 09:30 (-05)
**Origen:** `origin/main` (merge de PR #559, `fix/issue-547-rs11-nombra-dietas`)
**Worktree local:** `<worktree-de-auditoria>` (creado con `git worktree add -b chore/96-checklist-final-is <ruta> origin/main`; no se tocó el checkout principal)

## Estado global del checklist

| Criterio | Estado |
|---|---|
| (1) 2+ patrones de diseño implementados, con código, composición y pruebas | CUMPLE |
| (2) Clean Architecture desacoplada y dirección de dependencias entre capas | CUMPLE (diseño estático) |
| (3) Docker Compose funcional, arranque/smoke repetible e idempotente | FALTA |
| (4) Sin secretos confirmados en archivos rastreados ni historial; ejemplos con marcadores seguros | CUMPLE |
| (5) Cadenas visibles de la UI sin faltas ortográficas, corpus y excepciones documentados | CUMPLE |
| Build (`dotnet build` por proyecto) | 0 errores de compilación; el `.slnx` da 2 NETSDK1226 de entorno (§8) |
| Tests no E2E (`dotnet test` por proyecto) | 3.894 pasados, 0 fallidos (§8); E2E no re-ejecutados aquí |

**Resultado del checklist: BLOCKED** — porque el criterio (3) Docker está FALTA. Por tanto este documento y su PR usan `Refs #96` (sin `Closes #96`) y enumeran el issue/PR dueño (§10). No se fusiona, cierra ni etiqueta nada.

## 1. Snapshot del estado integrado auditado

- SHA: `2fd7ab61ce8740771d7a923933b5bcf728776a7f` (merge commit de PR #559)
- Fecha: vie 11 dic 2026 09:30 -05
- Rama base: `origin/main`
- Branch de auditoría: `chore/96-checklist-final-is`
- Worktree: `<worktree-de-auditoria>`
- Trazabilidad: `git fetch -q origin` (exit 0); `git worktree add -b chore/96-checklist-final-is <ruta> origin/main` (exit 0)

La rama de esta PR, `chore/96-checklist-final-is`, sí existe en `origin`, pero no es la fuente de la auditoría: el SHA auditado es `origin/main`. Tampoco se usa el checkout principal de trabajo. El worktree se borra al cerrar la auditoría.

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

Dirección de dependencias verificada estáticamente sobre los `.csproj` (y por reflexión de ensamblados cargados): `Domain → ∅`, `Application → Domain`, `Client → ∅ (servidor)`, `Infrastructure → Domain, Application`, `Api → Application, Infrastructure`. Sin referencias ciclíclicas ni capas internas que conozcan externas.

**Guarda automática ausente:** `tests/Menus.Architecture.Tests` no existe en `origin/main` (PR #554, `test/539-dependencia-entre-capas`, cierra #539, ABIERTO). Mientras siga abierto no se copia ni cuenta su código. Se registra falta de guarda automática de dependencias entre capas; el diseño estático cumple ADR-001 pero no está protegido por prueba automatizada en el repo.

## 5. Docker

### 5.1 Inspección del YAML sin resolver (antes de levantar nada)

`docker-compose.yml` (estado integrado, no se modifica):
- `container_name` fijo en los 5 servicios: `menus_postgres`, `menus_mongo`, `menus_redis`, `menus_api`, `menus_client` → bloquea aislamiento con `COMPOSE_PROJECT_NAME`.
- Puerto publicado: `client` → `${CLIENT_PORT:-5000}:8080` (nginx sin root escucha en 8080).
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
gitleaks v8.30.0 en su imagen Docker oficial (no instalado en el sistema), ejecutado con la imagen `zricethezav/gitleaks:v8.30.0` sobre `origin/main` (`git --redact --log-opts=origin/main`): 757 commits, ~32,7 MB, 4 hallazgos (ver §6.2). La cifra anterior (798 commits, ~17,9 MB) no se reproduce. Revisión adicional de `.env.example`, `.github/workflows/` (build.yml, e2e.yml, pr.yml), `docker-compose.yml` y el documento final.

### 6.2 Resultados
- Archivos rastreados: 2 hallazgos, ambos en `docs/plantilla/plantilla-informe-tecnico.tex`:
  - L572: `"password": "contrasenaSegura123"` (ejemplo de cuerpo de respuesta de `POST /api/v1/auth/login`, en `lstlisting` de documentación).
  - L575: `"token": "eyJhbGciOiJIUzI1NiIs..."` (mismo ejemplo, token JWT ficticio de ilustración).
  - Clasificación: **falso positivo justificado** — valores inventados de documentación de ejemplo (request/respuesta de API), no credenciales reales ni secretos del sistema; aparecen en una plantilla de informe técnico (LaTeX) como ilustración de formato.
- Historial de `origin/main` (757 commits): 4 hallazgos, los mismos dos líneas (L572 y L575) en dos commits: `bcb24bfa` (2026-11-20, `docs(plantilla): plantilla oficial del informe técnico en LaTeX`) y `e47f5bd0` (2026-12-08).
- `.env.example`: solo marcadores seguros (`change_me`, `change_me_to_a_long_random_secret_at_least_32_bytes`, `cambiar_por_password_seguro_min_8_chars`, `IA__ApiKey=` vacío). Nunca valores reales.
- Workflows y Compose: sin secretos literales (usan `${VAR}` y `$$VAR`; `REDIS_PASSWORD` con `:?` falla si falta, sin imprimir el valor).

### 6.3 Conclusión
**Cero secretos confirmados.** Se escaneó archivos rastreados + historial completo con `--redact`; los únicos hallazgos son ejemplos documentados justificados como falsos positivos.

## 7. Ortografía de la UI

### 7.1 Corpus
Extraído con el script del anexo B sobre `src/Menus.Client/**/*.razor`, `*.cs` y `wwwroot/**/*.json` de `2fd7ab6`: **6.025 cadenas brutas** (literales entre comillas, texto entre etiquetas y valores JSON), de las que quedan **1.224 palabras distintas** de 4 o más letras tras descartar URLs, correos, CSS/HTML, hexadecimales e identificadores en camelCase. Con el mismo script, `82413aa` da 5.983 y 1.219. Las cifras de la versión anterior de este documento (10.952 y 6.870) no se reproducen con ningún método documentado y se retiran.

### 7.2 Herramienta y versión
Entorno efímero: venv temporal fuera del repo, Python 3.14. Diccionario español: `wordfreq==3.1.1` (lista `es`) y `pyspellchecker==0.7.3` (`language='es'`). Una palabra es válida si `zipf_frequency(w, 'es') > 0` o si está en el diccionario de `pyspellchecker`.

### 7.3 Hallazgos
En `2fd7ab6` salen **27 palabras** fuera del diccionario, las mismas 27 que en `82413aa`: `authorize blazor breadcrumb caloricos clipboard descending deserializada desinscribir desinscrito ienumerable logout muted navbar noopener nowrap oninput ordenable paginada repinten revalorizacion semibold toggler topbar truncate typeof unstyled utensils`.

Todas son código, CSS, URL, inglés técnico o claves de código. Casos revisados a mano:
- `caloricos`: solo aparece dentro de rutas (`api/nomencladores/niveles-caloricos`), no en texto visible. El texto visible usa «calóricos».
- `repinten`: solo en un comentario `///` (`ColaDePendientes.cs`), no visible.
- `revalorizacion` (sin tilde): clave de diccionario de pluralización en `src/Menus.Client/Inicio/Pendientes.cs:L23` y `src/Menus.Client/Pages/Home.razor:L215` — código, no texto visible.
- `desinscrito` (`src/Menus.Client/Pages/DetallePaciente.razor:L154`, `"Paciente desinscrito de la dieta."`): voz válida del español (RAE), no falta.
- `ordenable`/`ordenables`/`paginada`/`paginadas`: léxico de dominio informático aceptado, no faltas ortográficas.

**Criterio ortografía: CUMPLE** — sin faltas en cadenas visibles de la UI. El conteo incluye comentarios XML, así que es una cota superior de candidatas, no el número exacto de cadenas visibles.

## 8. Build y tests

Ejecutado en `2fd7ab6` (worktree de re-auditoría) con el SDK de .NET 10.0.114.

- `dotnet build` de cada proyecto de `src/` y `tests/`: **compila sin errores**.
- `dotnet build MenusNutricionales.slnx`: **2 errores NETSDK1226** («no se encontraron los datos del paquete de eliminación Microsoft.AspNetCore.App») en `Menus.Api.Tests`. Es un problema de datos de paquetes del SDK de este equipo, no del código: el proyecto compila por separado y el CI de la PR compila y pasa. No se corrige aquí.
- `dotnet test` por proyecto con `--filter "FullyQualifiedName!~Menus.E2E.Tests"`:

| Ensamblado | Pasados | Fallidos | Total |
|---|---|---|---|
| Menus.Domain.Tests | 370 | 0 | 370 |
| Menus.Application.Tests | 1316 | 0 | 1316 |
| Menus.Application.Tests.Auth | 12 | 0 | 12 |
| Menus.Client.Tests | 1265 | 0 | 1265 |
| Menus.Api.Tests | 411 | 0 | 411 |
| Menus.Infrastructure.Tests | 146 | 0 | 146 |
| Menus.Infrastructure.IntegrationTests | 349 | 0 | 349 |
| Menus.Infrastructure.IntegrationTests.Auth | 25 | 0 | 25 |

Total no-E2E: **3.894 pasados, 0 fallidos**. La versión anterior de este documento decía 4.249, cifra que tampoco coincidía con su propia tabla (que suma 3.849).

Las pruebas de integración usan Testcontainers y necesitan Docker en el equipo que las ejecuta.

**E2E:** no ejecutados en esta re-auditoría. Requieren `MENUS_E2E_PASSWORD`, Chromium y el stack completo. El job «Pruebas E2E (Playwright)» de la PR pasa en CI.

## 9. Límites y riesgos

- **Docker sin aislar:** nombres de contenedor fijos, puerto fijo `5000:80`, red fija `172.28.0.0/24`, volúmenes sin prefijo de proyecto; `docker compose config --quiet` falla sin `.env` (no versionado). No se levantó nada ni se borró recurso externo. Debido a #550 abierto, el criterio (3) es FALTA y se devuelve al dueño (issue #535 / PR #550).
- **Guarda de arquitectura ausente:** `Menus.Architecture.Tests` no existe (PR #554 abierto). El diseño estático cumple ADR-001 pero no está protegido por prueba automatizada.
- **E2E no verificables localmente:** requieren credencial de demo (`MENUS_E2E_PASSWORD`), Chromium y stack Docker; se dejan al CI.
- **Ortografía:** revisión asistida por diccionario + lectura manual; posible subregistro de términos muy especializados del dominio nutricional, pero los términos clave están verificados.
- **Secretos:** ausencia confirmada en rastreo e historial completo con `--redact`; no se garantiza sobre ramas no rastreadas ni secretos fuera del repo (user-secrets, CI secrets).

## 10. Conclusión y PR

Cuatro de cinco criterios están CUMPLE (patrones, arquitectura estática, secretos, ortografía) y los tests no E2E pasan (§8). El criterio (3) Docker está FALTA porque #550 (cierra #535) no está fusionado y el Compose integrado no permite aislamiento efectivo. Por tanto:

- La auditoría entrega **BLOCKED/FALTA**.
- El documento y el PR usan **`Refs #96` sin `Closes #96`**.
- Issue/PR dueño del defecto: **issue #535 / PR #550** (QuiquiMatCom2004, autor de la PR y asignado al issue #535), rama `chore/535-levantar-solo-con-docker`.
- Nunca se fusiona, cierra ni etiqueta PRs/issues.

La evidencia corresponde al SHA final auditado `2fd7ab61ce8740771d7a923933b5bcf728776a7f`. Tras cualquier cambio en `origin/main`, la rama se actualiza y se re-ancla la evidencia; si el SHA cambia, se repiten las comprobaciones afectadas (siempre build y tests).

## Anexo — método reproducible

**A. Secretos (gitleaks):** desde la raíz del repositorio, con el SHA a auditar en `origin/main`:

```bash
mkdir -p /tmp/gitleaks-out
docker run --rm -v "$PWD:/repo:ro" -v /tmp/gitleaks-out:/out -w /repo zricethezav/gitleaks:v8.30.0 \
  git --redact --no-banner --log-opts="origin/main" --report-format json --report-path /out/gitleaks.json .
# Los hallazgos quedan en /tmp/gitleaks-out/gitleaks.json. gitleaks sale con código 1 cuando encuentra algo (aquí, 4 hallazgos).
```

Resultado en `2fd7ab6`: 757 commits, 4 hallazgos (generic-api-key) en `docs/plantilla/plantilla-informe-tecnico.tex`, L572 y L575, en los commits `bcb24bfa` y `e47f5bd0`.

**B. Ortografía:** en un venv temporal fuera del repo (`pip install wordfreq==3.1.1 pyspellchecker==0.7.3`), con el worktree del SHA como argumento:

```python
import re, os, sys, glob
from wordfreq import zipf_frequency
from spellchecker import SpellChecker

root = sys.argv[1]
cadenas = []
for pat in ['src/Menus.Client/**/*.razor', 'src/Menus.Client/**/*.cs']:
    for f in glob.glob(os.path.join(root, pat), recursive=True):
        t = open(f, encoding='utf-8', errors='ignore').read()
        cadenas += re.findall(r'"((?:[^"\\\n]|\\.)*)"', t)
        cadenas += re.findall(r'@"((?:[^"]|"")*)"', t)
        cadenas += re.findall(r'>([^<>{}@\n][^<>{}\n]{2,})<', t)
for f in glob.glob(os.path.join(root, 'src/Menus.Client/**/wwwroot/**/*.json'), recursive=True):
    cadenas += re.findall(r'"([^"]{2,})"', open(f, encoding='utf-8').read())

palabras = set()
for c in cadenas:
    if re.search(r'https?://|@|\.(cs|razor|css|js)\b|#[0-9a-fA-F]{3,8}\b|[{};]|class=|style=', c):
        continue
    for w in re.findall(r'[A-Za-zÁÉÍÓÚÜÑáéíóúüñ]{4,}', c):
        if re.search(r'[a-z][A-Z]', w):
            continue
        palabras.add(w.lower())

sp = SpellChecker(language='es')
fuera = sorted(w for w in palabras if zipf_frequency(w, 'es') == 0 and w not in sp)
print(f"cadenas_brutas={len(cadenas)} palabras_distintas={len(palabras)} fuera_diccionario={len(fuera)}")
print(' '.join(fuera))
```

Salida en `2fd7ab6`: `cadenas_brutas=6025 palabras_distintas=1224 fuera_diccionario=27`.

**C. Tests:** por proyecto, `dotnet test tests/<Proyecto>/<Proyecto>.csproj --filter "FullyQualifiedName!~Menus.E2E.Tests"`, y se suman los «Superado».
