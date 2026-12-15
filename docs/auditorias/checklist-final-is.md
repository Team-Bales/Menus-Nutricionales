# Auditoría reproducible del estado integrado de #96 — checklist final IS

**Repositorio:** Team-Bales/Menus-Nutricionales
**Issue:** #96 — `chore: checklist final IS — patrones, arquitectura, buenas prácticas`
**SHA auditado:** `84870f3c3eda28dfa06f1a742124704a06d19048` (merge de la PR #572)
**Fecha del SHA:** 2026-12-12 22:10 (-05)
**Corrida de CI sobre ese SHA:** `CI` id 49060114904 y `E2E` id 49060114944, las dos en verde.
**Versión del documento:** 2 (13/12/2026). La versión 1 auditó `2fd7ab6` (11/12/2026) y concluyó BLOQUEADO por Docker.

## Estado global del checklist

| Criterio | Estado |
|---|---|
| (1) 2+ patrones de diseño implementados, con código, composición y pruebas | CUMPLE |
| (2) Arquitectura desacoplada (Clean Architecture) y dirección de dependencias entre capas | CUMPLE, ahora con guarda automática |
| (3) Docker Compose funcional, arranque y smoke repetibles e idempotentes | CUMPLE |
| (4) Sin secretos en el repositorio; ejemplos con marcadores seguros | CUMPLE (con la limitación del §6.4) |
| (5) Cadenas visibles de la UI sin faltas ortográficas | CUMPLE |
| Build y pruebas | 4.169 pruebas no E2E pasan, 6 pruebas E2E pasan, 0 fallos (§8) |

**Resultado del checklist: CUMPLE.** Este documento y su PR usan `Closes #96`.

## 0. Qué cambió desde la versión 1

La versión 1 dejó el criterio (3) en FALTA y lo asignó a #535 / PR #550. Desde entonces se fusionaron las PR que cerraban los defectos señalados:

| PR | Qué resolvió | Criterio |
|---|---|---|
| #550 | Arranque solo con Docker: `/api/health`, migrador de un solo uso y healthchecks | (3) |
| #565 | Contenedores sin root y cliente construido en el CI | (3) |
| #554 | `Menus.Architecture.Tests`: guarda automática de la dirección de dependencias | (2) |
| #568 | `TreatWarningsAsErrors`: el build de la CI ya no admite avisos | calidad |

## 1. Snapshot auditado

- SHA: `84870f3c3eda28dfa06f1a742124704a06d19048`, historial de 1.286 commits.
- La evidencia sale del código de ese SHA (worktree desechable) y de la corrida de CI sobre él. El checkout principal de trabajo no se usó.
- Trazabilidad: `git fetch -q origin`; `git worktree add --detach <ruta> 84870f3`.

## 2. Matriz CUMPLE / FALTA

| # | Criterio del issue | Estado | Evidencia |
|---|---|---|---|
| 1 | 2+ patrones de diseño con código, composición y pruebas | CUMPLE | §3 |
| 2 | Clean Architecture desacoplada | CUMPLE | §4 |
| 3 | Docker Compose funcional, arranque/smoke repetible e idempotente | CUMPLE | §5 |
| 4 | Sin secretos en el repositorio | CUMPLE | §6 |
| 5 | Cadenas visibles de la UI sin faltas ortográficas | CUMPLE | §7 |

## 3. Patrones de diseño (ADR → tipos → composición → pruebas)

### 3.1 Strategy — ADR-014 (Aceptado)

- **Tipos:** `src/Menus.Application/GeneracionDeMenus/IEstrategiaGeneracionMenu.cs:L12` (contrato con `SeleccionarItems`, L26). Dos implementaciones: `EstrategiaGeneracionAleatoria.cs:L13` y `EstrategiaEquilibradaPorNivelCalorico.cs:L15`. Un selector, `EstrategiaDeGeneracion.cs:L12` (enumeración) y `L22`/`L30` (`IEstrategiasDeGeneracion.Obtener(...)`), elige la estrategia en tiempo de ejecución.
- **Composición (DI):** `src/Menus.Application/DependencyInjection.cs:L57-L59` registra las dos estrategias y el selector.
- **Uso:** `GenerarMenuAutomaticamenteHandler.cs:L21` recibe `IEstrategiasDeGeneracion` por constructor y delega en `estrategias.Obtener(solicitud.Estrategia)` (L54); la elección viaja en el comando como parámetro opcional.
- **Pruebas:** `tests/Menus.Application.Tests/GeneracionDeMenus/EstrategiaGeneracionAleatoriaTests.cs`, `EstrategiaEquilibradaPorNivelCaloricoTests.cs` y `ConversorDeEstrategiaDeGeneracionTests.cs`.

Con la versión 1 había una sola implementación; ahora hay dos intercambiables, que es lo que hace que el patrón se vea y no solo se declare.

### 3.2 Mediator — ADR-019 (Propuesto) y ADR-010

- **Tipos:** `src/Menus.Application/Comun/Despachador.cs:L10` (`IDespachador`, `EnviarAsync`, L20) y su implementación `Despachador`.
- **Composición (DI):** `src/Menus.Application/DependencyInjection.cs:L40` registra `IDespachador`; L45 registra por reflexión todos los `IHandler<,>`.
- **Uso:** los controladores de `src/Menus.Api/Controladores/` reciben `IDespachador` (`MenusController.cs:L38`, `DietasController.cs:L27`, …).
- **Pruebas:** `tests/Menus.Application.Tests/Comun/DespachadorTests.cs`.
- **Observación no bloqueante:** el ADR-019 sigue en estado «Propuesto». El patrón está implementado y probado; falta que el equipo confirme el estado, como se hizo con el ADR-018.

### 3.3 Repository y Unit of Work — ADR-004 (Aceptado)

- **Tipos:** `src/Menus.Domain/Abstractions/IRepository.cs:L10` e `IUnitOfWork.cs:L9`; repositorios en `src/Menus.Infrastructure/Persistence/Repositories/`.
- **Composición:** `src/Menus.Infrastructure/DependencyInjection.cs:L70` (`IUnitOfWork` → `UnitOfWork`, cuyo `CommitAsync` está en `UnitOfWork.cs:L10`).
- **Pruebas:** `tests/Menus.Infrastructure.Tests` y `tests/Menus.Infrastructure.IntegrationTests` (Testcontainers, en la CI).

El enunciado exige al menos dos patrones: hay tres, cada uno con ADR, código, registro y pruebas.

## 4. Arquitectura — cinco `.csproj` contra ADR-001

ADR-001 (Aceptado): el dominio no depende de nada; la aplicación solo del dominio; el cliente no usa el servidor; la infraestructura no usa la API ni el cliente; la API no usa el cliente.

| Proyecto | Referencias a proyectos | Paquetes declarados | ¿Cumple? |
|---|---|---|---|
| `Menus.Domain` | ninguna | ninguno | CUMPLE |
| `Menus.Application` | `Menus.Domain` | FluentValidation y abstracciones de `Microsoft.Extensions` (opciones y logging) | CUMPLE |
| `Menus.Client` | ninguna | Blazor WebAssembly, autorización de componentes y validación | CUMPLE |
| `Menus.Infrastructure` | `Menus.Domain`, `Menus.Application` | EF Core, Npgsql, MongoDB, Redis, BCrypt, JwtBearer | CUMPLE |
| `Menus.Api` | `Menus.Application`, `Menus.Infrastructure` | OpenAPI | CUMPLE |

**Guarda automática (nueva):** `tests/Menus.Architecture.Tests` (PR #554) tiene 15 pruebas que pasan en la CI: 12 reglas de dependencia (por ejemplo, `El_dominio_no_declara_referencias_a_otros_proyectos`, `La_aplicacion_solo_declara_una_referencia_a_otro_proyecto_el_dominio`, `La_api_no_usa_el_cliente`) y 3 que comprueban el detector. La versión 1 señalaba la falta de esta guarda como riesgo; ya no lo es.

## 5. Docker — criterio (3)

### 5.1 Configuración

`docker-compose.yml` no fija `container_name` (la nota de cabecera lo dice: `COMPOSE_PROJECT_NAME` aísla stacks), parametriza el puerto del cliente (`CLIENT_PORT`, L136) y la subred (`PROXY_SUBNET`, L117 y L162), y solo publica nginx; el servicio de IA local (perfil `ia-local`) no se levanta por defecto. La versión 1 describía nombres, puerto y subred fijos; eso ya no es así.

### 5.2 Smoke test en la CI

El job «Docker · API» ejecuta `scripts/verificar-docker-compose.sh` y pasó en la corrida 49060114904. El script trabaja sobre una copia aislada, con proyecto, puerto y subred exclusivos. Resultado, comprobación por comprobación:

- Un wrapper de Docker que falla no deja un `.env` definitivo.
- El `.env` se crea desde cero con modo 0600 y las cinco fuentes de secreto quedan rellenas.
- Las cadenas de conexión conservan referencias coherentes.
- Solo nginx publica puertos, las imágenes están fijadas y los healthchecks no llevan secretos literales; esto incluye el perfil `ia-local`.
- Una segunda ejecución deja el `.env` intacto (misma huella y modo 0600): arranque idempotente.
- El migrador termina con código 0 y su segunda ejecución también: migración idempotente.
- Los cinco servicios largos (`postgres`, `mongo`, `redis`, `api`, `client`) llegan a `healthy`.
- La API corre como uid 1654 y el cliente como uid 101: sin root.
- `/api/health`: Healthy/200 con todo activo; con MongoDB o Redis caídos, Degraded/200; con PostgreSQL caído, Unhealthy/503; y vuelve a Healthy/200 al restaurarlos.
- Sin secretos en los registros.
- Resultado final: «Smoke test Docker aislado completado con éxito».

### 5.3 Límite

El demonio de Docker no estaba disponible en el equipo de esta re-auditoría, así que este criterio se apoya en la corrida de CI sobre el mismo SHA y no en una ejecución local. Esa corrida es reproducible desde el repositorio con `scripts/verificar-docker-compose.sh`.

## 6. Secretos — criterio (4)

### 6.1 Método

- **Versión 1:** gitleaks v8.30.0 sobre 757 commits y archivos rastreados: 4 hallazgos, todos falsos positivos (dos líneas de ejemplo ficticio en la plantilla del informe, vistas en dos commits).
- **Esta versión:** gitleaks no se pudo ejecutar de nuevo (requiere Docker, §5.3). Se hizo un escaneo alternativo, **más limitado**, sobre las líneas añadidas de los 1.286 commits de `main`, con siete patrones (anexo A). No sustituye a gitleaks.

### 6.2 Resultados

| Patrón | Coincidencias |
|---|---|
| Clave privada (PEM/OpenSSH) | 0 |
| Clave de acceso de AWS | 0 |
| Token de GitHub | 0 |
| Clave de API de proveedor (`nvapi-`, `sk-`) | 0 |
| JWT completo | 0 |
| URL con credenciales | 17 en 7 archivos |
| Asignación sospechosa (`password`, `secret`, `apikey`, `token` con valor largo) | 22 en 11 archivos |

Además, `.env` no se versionó nunca (`git log --diff-filter=A -- .env` vacío) y `.gitignore` lo excluye (`.env` y `.env.*`).

### 6.3 Clasificación de las 39 coincidencias genéricas

- **Marcadores seguros:** `.env.example`, `README.md` y `scripts/datos-ejemplo/README.md` usan `change_me`, `cambiar_por_password_seguro…`, `<MONGO_PASSWORD>` o referencias `${VAR}`. Nunca valores reales.
- **Credenciales fijas de pilas efímeras de prueba:** `scripts/e2e/run.sh` (el stack E2E publica sus puertos solo en `127.0.0.1`, `docker-compose.e2e.yml`) y `scripts/verificar-docker-compose.sh` (copia aislada, proyecto y puerto exclusivos). Son valores de pruebas que se crean y se destruyen con el stack; no abren ningún sistema real. También las contraseñas de prueba de `AuthEndpointsTests`.
- **Falsos positivos de código:** `cancellationToken`, `GenerateToken`, `CrearToken`, `ClaveDelToken` (el nombre de una clave de almacenamiento del navegador, no un valor secreto).
- **Ejemplo ficticio de documentación:** dos líneas (L572 y L575) de `docs/plantilla/plantilla-informe-tecnico.tex` muestran el cuerpo de ejemplo de un inicio de sesión (contraseña y token inventados). Son los mismos dos hallazgos de gitleaks de la versión 1. Este documento no reproduce los valores, para no generar nuevos hallazgos.
- Los workflows solo usan secretos mediante el contexto `secrets` (`SONAR_TOKEN`, `CODECOV_TOKEN`, `MENUS_E2E_PASSWORD`, `GITHUB_TOKEN`); no hay literales.

### 6.4 Conclusión y limitación

**Cero secretos reales encontrados.** La limitación: el escaneo alternativo cubre patrones conocidos y genéricos, no la entropía de cadenas, y no reemplaza a gitleaks. Conviene repetir gitleaks (anexo A) en un equipo con Docker antes de la entrega.

## 7. Ortografía de la UI — criterio (5)

### 7.1 Método y corpus

El del anexo B, sobre `src/Menus.Client` del SHA auditado: **6.223 cadenas brutas** y **1.252 palabras distintas** de cuatro o más letras (en la versión 1, 6.025 y 1.224). Herramienta: `wordfreq==3.1.1` y `pyspellchecker==0.7.3` (lista `es`), en un entorno temporal fuera del repositorio.

### 7.2 Hallazgos

**27 palabras** fuera del diccionario, las mismas que en la versión 1 aunque la interfaz creció: `authorize blazor breadcrumb caloricos clipboard descending deserializada desinscribir desinscrito ienumerable logout muted navbar noopener nowrap oninput ordenable paginada repinten revalorizacion semibold toggler topbar truncate typeof unstyled utensils`. Todas son código, CSS, inglés técnico o léxico informático aceptado (por ejemplo, `desinscrito` es una voz válida del español). No apareció ninguna palabra nueva.

### 7.3 Comprobación complementaria de tildes

El diccionario no detecta una tilde que falta en una palabra que también existe sin ella. Se buscaron formas sin tilde de palabras comunes (`menu`, `pagina`, `dia`, `valoracion`, `informacion`, `-cion`, etc.) en el texto visible de los `.razor`: las coincidencias son plurales correctos en `-ciones` o identificadores de código dentro de expresiones (`@valoracion.MenuId`, `@_restriccion.Nombre`), no texto visible. Ningún hallazgo real.

**Criterio ortografía: CUMPLE.** El conteo incluye comentarios XML, así que es una cota superior de candidatas.

## 8. Build y pruebas (corrida de CI sobre el SHA auditado)

- **Build:** compila en Release y el CI rechaza cualquier aviso (`Directory.Build.props`, #568).
- **Pruebas no E2E**, por ensamblado (job «Build · Tests · Análisis»):

| Ensamblado | Pasadas | Fallidas |
|---|---|---|
| Menus.Domain.Tests | 396 | 0 |
| Menus.Application.Tests | 1.404 | 0 |
| Menus.Application.Tests.Auth | 12 | 0 |
| Menus.Architecture.Tests | 15 | 0 |
| Menus.Infrastructure.Tests | 139 | 0 |
| Menus.Infrastructure.IntegrationTests | 364 | 0 |
| Menus.Infrastructure.IntegrationTests.Auth | 25 | 0 |
| Menus.Api.Tests | 480 | 0 |
| Menus.Client.Tests | 1.334 | 0 |
| **Total** | **4.169** | **0** |

- **E2E (Playwright):** 6 pruebas pasadas, 0 fallidas (corrida `E2E` 49060114944).
- La cifra de la versión 1 (3.894) no es comparable: entonces no estaban `Menus.Architecture.Tests` ni los cambios posteriores.
- Las pruebas de integración y los `Menus.Api.Tests.Health` usan Testcontainers y necesitan Docker; en la CI lo hay.

## 9. Límites y riesgos

- **Docker y E2E no se ejecutaron en el equipo de esta auditoría:** se apoyan en la CI sobre el mismo SHA.
- **Secretos:** escaneo alternativo, no gitleaks (§6.4). No se garantiza nada sobre ramas no rastreadas ni sobre secretos fuera del repositorio (user-secrets, secretos de la CI).
- **Ortografía:** revisión asistida por diccionario más una comprobación de tildes; posible subregistro de términos muy especializados del dominio nutricional.
- **Estado de los ADR:** el ADR-019 sigue «Propuesto» (§3.2).
- **Evidencia anclada a un SHA:** si `main` cambia, se repiten las comprobaciones afectadas (siempre build y pruebas).

## 10. Conclusión

Los cinco criterios están en CUMPLE. El defecto de la versión 1 (Docker) se resolvió con #550 y #565, y la falta de guarda de arquitectura con #554. La evidencia corresponde al SHA `84870f3c3eda28dfa06f1a742124704a06d19048`, con la CI en verde.

Recomendaciones no bloqueantes antes de la entrega:

1. Confirmar el estado del ADR-019 y, si procede, pasarlo a «Aceptado».
2. Repetir gitleaks (anexo A) en un equipo con Docker.
3. Sustituir el ejemplo ficticio de inicio de sesión de la plantilla cuando se redacte la sección de la API (#438).

## Anexo — método reproducible

**A. Secretos.** Con Docker, gitleaks sobre el SHA:

```bash
mkdir -p /tmp/gitleaks-out
docker run --rm -v "$PWD:/repo:ro" -v /tmp/gitleaks-out:/out -w /repo zricethezav/gitleaks:v8.30.0 \
  git --redact --no-banner --log-opts="origin/main" --report-format json --report-path /out/gitleaks.json .
```

Sin Docker, el escaneo alternativo recorre `git log -p --diff-filter=AM` y busca, en las líneas añadidas, estos patrones: clave privada (`-----BEGIN … PRIVATE KEY-----`), `AKIA[0-9A-Z]{16}`, `ghp_…` / `github_pat_…`, `nvapi-…` / `sk-…`, JWT (`eyJ….….…`), URL con credenciales (`://usuario:clave@`) y asignaciones de `password`, `secret`, `api_key` o `token` con un valor de 16 o más caracteres. Se imprime solo archivo, commit y recuento, nunca el valor.

**B. Ortografía.** En un entorno temporal fuera del repositorio (`pip install wordfreq==3.1.1 pyspellchecker==0.7.3`):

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

Salida en `84870f3`: `cadenas_brutas=6223 palabras_distintas=1252 fuera_diccionario=27`.

**C. Pruebas.** Las cifras del §8 salen de la corrida de CI sobre el SHA (`gh run view <id> --log`, líneas «Passed!» por ensamblado). En local, por proyecto: `dotnet test tests/<Proyecto>/<Proyecto>.csproj --filter "FullyQualifiedName!~Menus.E2E.Tests"`.
