# Matriz de autorización por roles (RBAC)

> Documento de trabajo para el §13.1 del informe. Se incorporará al
> informe cuando esa sección exista; hasta entonces vive aquí. La tabla se deriva del diccionario `Esperado` de
> `AutorizacionEnLaApiTests`, la fuente única de verdad de qué política tiene cada endpoint: ese test comprueba
> que el diccionario refleja los endpoints reales, y `MatrizDeAutorizacionTests` prueba los accesos negativos y
> que cada política admite a los roles que declara.

## Roles

| Rol | Descripción |
|---|---|
| Anónimo | Sin token. Solo `POST /api/auth/login` (y el documento OpenAPI en Development). |
| Paciente | Consulta lo suyo, registra el consumo de sus servicios, sus valoraciones y solicita revalorizaciones. |
| Nutricionista | Gestiona el banco, los menús, los pacientes y las valoraciones; valida menús si es jefe. |
| Admin | Administra dietas, nomencladores, salas y usuarios. No actúa como nutricionista. |

## Políticas

| Política | Roles que la cumplen |
|---|---|
| `SoloAdmin` | Admin |
| `SoloNutricionista` | Nutricionista |
| `SoloPaciente` | Paciente |
| `NutricionistaOAdmin` | Nutricionista o Admin |
| `NutricionistaOPaciente` | Nutricionista o Paciente (el paciente, solo lo suyo, lo comprueba el caso de uso) |
| `PacientePropioOPersonal` | Paciente dueño, Nutricionista o Admin |
| (reserva) | Cualquier rol autenticado |
| `[AllowAnonymous]` | Sin token |

## Resumen recurso–acción

Vista de alto nivel para el §13.1 del informe. Agrupa las acciones del detalle por endpoint; donde una acción
admite variantes, «·» indica que depende del recurso concreto (por ejemplo, el paciente solo ve lo suyo).

Sin token, todo responde 401 salvo el login (y el OpenAPI en Development). Leyenda: ✓ permitido; ✗ 403;
· depende del recurso.

| Recurso | Acción | Paciente | Nutricionista | Admin |
|---|---|---|---|---|
| Autenticación | Iniciar sesión | ✓ | ✓ | ✓ |
| Autenticación | Consultar el perfil | ✓ | ✓ | ✓ |
| Usuario | Registrar nutricionista o paciente | ✗ | ✗ | ✓ |
| Alimento | Leer | ✓ | ✓ | ✓ |
| Alimento | Crear, editar o borrar | ✗ | ✓ | ✗ |
| Plato | Leer | ✓ | ✓ | ✓ |
| Plato | Crear, editar o borrar | ✗ | ✓ | ✗ |
| Dieta | Leer | ✓ | ✓ | ✓ |
| Dieta | Crear, editar o borrar | ✗ | ✗ | ✓ |
| Menú | Listar | ✗ | ✓ | ✓ |
| Menú | Generar, validar, reemplazar o asignar | ✗ | ✓ | ✗ |
| Servicio y consumo | Registrar | · | ✓ | ✗ |
| Paciente | Listar | ✗ | ✓ | ✓ |
| Paciente | Inscribir en una dieta | ✗ | · | ✓ |
| Paciente | Editar sus datos o retirarlo de una dieta | ✗ | ✗ | ✓ |
| Paciente | Registrar o revocar su consentimiento para la IA | ✗ | · | ✓ |
| Paciente | Ver su ficha, menús, consumos o valoraciones | · | ✓ | ✓ |
| Sala | Leer | ✗ | ✓ | ✓ |
| Sala | Crear, editar o borrar | ✗ | ✗ | ✓ |
| Nomenclador | Leer | ✓ | ✓ | ✓ |
| Nomenclador | Gestionar | ✗ | ✗ | ✓ |
| Nutricionista | Leer una ficha | ✗ | · | ✓ |
| Nutricionista | Gestionar | ✗ | ✗ | ✓ |
| Valoración | Registrar | ✗ | ✓ | ✗ |
| Valoración | Leer | · | ✓ | ✓ |
| Valoración | Explicación determinista | · | ✓ | ✓ |
| IA | Consultar tareas (ExplicarAnalisis, SugerirAcciones, GuionParaPaciente) | ✗ | ✓ | ✗ |
| Revalorización | Solicitar | ✓ | ✗ | ✗ |
| Revalorización | Ver los nutricionistas que puede elegir (id y nombre) | ✓ | ✗ | ✗ |
| Revalorización | Leer | · | ✓ | ✓ |
| Revalorización | Resolver | ✗ | ✓ | ✗ |
| Reporte | Consultar (C1–C6) | ✗ | ✓ | ✓ |

## Detalle por endpoint

Cada fila es un endpoint y su política exacta.

Leyenda: ✓ permitido; ✗ 403; — 401 (sin token); · depende de los datos.

### Autenticación

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `POST /api/auth/login` | ✓ | ✓ | ✓ | ✓ | Anónimo |
| `GET /api/health` | ✓ | ✓ | ✓ | ✓ | Anónimo |
| `POST /api/auth/registro/nutricionista` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/auth/registro/paciente` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/auth/perfil` | — | ✓ | ✓ | ✓ | Autenticado |

### Inicio

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/inicio/resumen` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/inicio/pendientes` | — | ✓ | ✓ | ✓ | Autenticado |

El **resumen** lo pide cualquier usuario con sesión, pero cada rol recibe solo sus métricas (#511). El Admin, los totales del sistema.
El Nutricionista, las de las dietas en las que está autorizado (RF-07); el jefe de nutrición suma los menús por
dictaminar de esas dietas. El Paciente, las propias. Un rol desconocido recibe 403.

Los **pendientes** también los pide cualquier usuario con sesión, y cada rol recibe solo los suyos (#512). El Nutricionista, las
revalorizaciones que le pidieron y las valoraciones nuevas de las dietas en las que está autorizado (RF-07); el jefe de
nutrición suma los menús sin dictamen de esas dietas. El Paciente, sus valoraciones nuevas. El Admin, lo que le falta al catálogo: pacientes sin dieta, nutricionistas sin dietas autorizadas y dietas sin menús. Un
rol desconocido recibe 403.

> «Jefe de nutrición» es `Nutricionista.EsJefe = verdadero` (RD-18, informe §2.1): es el permiso de revisión de RS-03,
> no un rol ni un permiso aparte. La autorización por dieta (RF-07) delimita **qué** menús puede dictaminar; `EsJefe`
> decide **si** puede dictaminarlos. Lo aplican igual `ValidarMenuHandler` y `PendientesDeNutricionista` (#512, ADR-021).

### Alimentos

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/alimentos` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/alimentos/{id}` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/alimentos` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `PUT /api/alimentos/{id}` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `DELETE /api/alimentos/{id}` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `GET /api/alimentos/{id}/ficha` | — | ✓ | ✓ | ✓ | Autenticado |
| `PUT /api/alimentos/{id}/ficha` | — | ✗ | ✓ | ✗ | SoloNutricionista |

> El Admin no crea ni modifica alimentos: no tiene un nutricionista asociado en el token. `PUT` y `DELETE` además
> exigen que el actor sea quien describió el ítem (RS-02, en el caso de uso; borrar, desde el #518). También para
> escribir la ficha nutricional (`PUT .../ficha`, #283, ADR-012).

### Platos

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/platos` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/platos/{id}` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/platos` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `PUT /api/platos/{id}` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `DELETE /api/platos/{id}` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `POST /api/platos/{id}/ingredientes` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `DELETE /api/platos/{id}/ingredientes/{alimentoId}` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `GET /api/platos/{id}/ficha` | — | ✓ | ✓ | ✓ | Autenticado |
| `PUT /api/platos/{id}/ficha` | — | ✗ | ✓ | ✗ | SoloNutricionista |

> Como en los alimentos: `PUT`, `DELETE`, cambiar los ingredientes y escribir la ficha exigen que el actor sea quien
> describió el plato (RS-02 y ADR-012; borrar, desde el #518).

### Dietas

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/dietas` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/dietas/{id}` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/dietas/{id}/disponibilidad-calorica` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/dietas` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `PUT /api/dietas/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/dietas/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/dietas/{id}/grupos` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/dietas/{id}/grupos/{grupoId}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/dietas/{id}/restricciones` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/dietas/{id}/restricciones/{restriccionId}` | — | ✗ | ✗ | ✓ | SoloAdmin |

### Menús

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `POST /api/dietas/{dietaId}/menus/generacion-automatica` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `POST /api/dietas/{dietaId}/menus` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `GET /api/menus` | — | ✗ | · | ✓ | NutricionistaOAdmin |
| `GET /api/menus/{id}` | — | ✗ | · | ✗ | SoloNutricionista |
| `POST /api/menus/{id}/validar` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `POST /api/menus/{id}/reemplazo` | — | ✗ | · | ✗ | SoloNutricionista |
| `POST /api/menus/{id}/asignaciones` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `POST /api/menus/{id}/asignaciones/{pacienteId}/servicios` | — | · | ✓ | ✗ | NutricionistaOPaciente |

> Generar exige estar autorizado para la dieta (RF-06); validar exige además ser jefe (RS-03) y no ser el
> creador (RS-05). Lo comprueban los casos de uso.
>
> Ver los menús, en el listado o en el detalle, también exige estar autorizado en la dieta (RF-07, #410): un
> nutricionista ve los menús de cualquier nutricionista, pero solo de las dietas que atiende. Lo comprueban
> `ListarMenusHandler` y `ObtenerMenuHandler` con `AutorizacionPorDieta`, después del 404 de la dieta o del menú.
>
> El servicio con su consumo lo registra cualquier nutricionista, o el propio paciente (#385). Que un paciente solo
> registre lo suyo lo comprueba `RegistrarServicioHandler`, antes de buscar nada, porque en esta ruta el parámetro
> `id` es el menú y no el paciente; por eso no sirve `PacientePropioOPersonal`, que además dejaría pasar al Admin.
>
> Además, el Admin puede listar los menús de cualquier dieta para el reporte de
> desempeño (#91); el detalle y las acciones siguen siendo del Nutricionista.

### Pacientes

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/pacientes` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/pacientes/{id}` | — | · | ✓ | ✓ | PacientePropioOPersonal |
| `PUT /api/pacientes/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/pacientes/{id}/dietas` | — | ✗ | · | ✓ | NutricionistaOAdmin |
| `DELETE /api/pacientes/{id}/dietas/{dietaId}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/pacientes/{id}/menus` | — | · | ✓ | ✓ | PacientePropioOPersonal |
| `GET /api/pacientes/{id}/consumos` | — | · | ✓ | ✓ | PacientePropioOPersonal |
| `POST /api/pacientes/{id}/consentimiento-ia` | — | ✗ | · | ✓ | NutricionistaOAdmin |
| `DELETE /api/pacientes/{id}/consentimiento-ia` | — | ✗ | · | ✓ | NutricionistaOAdmin |

> En el detalle (`GET /api/pacientes/{id}`), `menus` y `consumos`, el Paciente solo pasa si el `entidad_id`
> del token coincide con el `id` de la ruta; si no, 403 (#77, #285).
>
> La baja de una dieta (`DELETE /api/pacientes/{id}/dietas/{dietaId}`) queda reservada al Admin (#77): el
> nutricionista puede inscribir, pero no retirar la inscripción.
>
> La inscripción (`POST /api/pacientes/{id}/dietas`) la hace el Admin con cualquier paciente y dieta. Un nutricionista
> solo inscribe a los pacientes que ya atiende (autorizado en alguna de sus dietas) y solo en dietas en las que está
> autorizado; si no, 403. Un paciente sin dietas no lo atiende nadie, así que la primera inscripción la hace el Admin.
> Sin esta regla, inscribir a un paciente en una dieta propia bastaba para pasar a atenderlo y gestionar su
> consentimiento (#478).
>
> La edición de los datos del paciente (`PUT /api/pacientes/{id}`: nombre, edad y sala) queda reservada al Admin,
> como el alta (#478).
>
> En el detalle del paciente (`GET /api/pacientes/{id}`), quién registró o revocó el consentimiento (usuario y correo)
> solo lo ve el personal; el paciente recibe el estado y la fecha (#334).
>
> El consentimiento para la IA (#334) lo registran y lo revocan el Admin y el Nutricionista que atiende al paciente, es
> decir, el autorizado en al menos una de las dietas en las que está inscrito (#478; a otro nutricionista, 403); el
> paciente no lo gestiona por API. Queda registrado con fecha y el usuario del token, y la revocación surte efecto desde la siguiente petición.
>
> En `menus`, `consumos` y `valoraciones` de un paciente, el Nutricionista recibe solo los elementos de las dietas que
> atiende (RF-07, #476): si no está autorizado en ninguna, la lista está vacía (no es 403, porque cualquier
> nutricionista ve al paciente en `GET /api/pacientes`). El Admin y el propio paciente reciben todo sin filtrar; el
> paciente inexistente sigue dando 404. Esta regla se cumple en el caso de uso, con las dietas autorizadas del
> nutricionista (`AutorizacionPorDieta`), no con `AtencionDelPaciente` (la del «atiende», que rige el consentimiento de
> IA y la inscripción en una dieta, #478).

### Salas

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/salas` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/salas/{id}` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `POST /api/salas` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `PUT /api/salas/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/salas/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |

### Comunicados

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/comunicados` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/comunicados/todos` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/comunicados` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `PUT /api/comunicados/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/comunicados/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |

`GET /api/comunicados` devuelve solo los vigentes dirigidos al rol (#513): los de «Todos» y, además, los de «Personal»
al Nutricionista y al Admin, o los de «Pacientes» al Paciente. `?recientes=N` devuelve solo los `N` más recientes; `N`
tiene que ser mayor que cero, si no la API responde `422`. `DELETE` retira el comunicado sin borrarlo.

> **Respuestas:** `PUT` y `DELETE` responden `409` («El comunicado ya está retirado», sin código de error en el cuerpo) cuando el comunicado ya tiene fecha de retiro. No existe `GET /api/comunicados/{id}`; se lee mediante el listado filtrado.

### Nomencladores

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/nomencladores/tipos-preparacion` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/nomencladores/niveles-caloricos` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/nomencladores/resultados-nutricionales` | — | ✓ | ✓ | ✓ | Autenticado |
| `GET /api/nomencladores/grupos-nutricionales` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/nomencladores/grupos-nutricionales` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nomencladores/grupos-nutricionales/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/nomencladores/restricciones-alimentarias` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/nomencladores/restricciones-alimentarias` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nomencladores/restricciones-alimentarias/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/nomencladores/restricciones-alimentarias/{id}` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/nomencladores/restricciones-alimentarias/{id}/grupos-excluidos` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nomencladores/restricciones-alimentarias/{id}/grupos-excluidos/{grupoId}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/nomencladores/programas-atencion` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/nomencladores/programas-atencion` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nomencladores/programas-atencion/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/nomencladores/especialidades` | — | ✓ | ✓ | ✓ | Autenticado |
| `POST /api/nomencladores/especialidades` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nomencladores/especialidades/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |

### Nutricionistas

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/nutricionistas` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `GET /api/nutricionistas/{id}` | — | ✗ | · | ✓ | Autenticado |
| `PUT /api/nutricionistas/{id}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/nutricionistas/{id}/dietas` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nutricionistas/{id}/dietas/{dietaId}` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `POST /api/nutricionistas/{id}/rol-jefe` | — | ✗ | ✗ | ✓ | SoloAdmin |
| `DELETE /api/nutricionistas/{id}/rol-jefe` | — | ✗ | ✗ | ✓ | SoloAdmin |

> `GET /api/nutricionistas/{id}`: cualquier autenticado llega, pero el caso de uso devuelve 403 si no es
> Admin ni el propio nutricionista (`ObtenerNutricionistaHandler`).

### Valoraciones

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `POST /api/valoraciones` | — | ✗ | · | ✗ | SoloNutricionista |
| `GET /api/valoraciones/{id}` | — | · | ✓ | ✓ | Autenticado |
| `GET /api/valoraciones/{id}/explicacion` | — | · | ✓ | ✓ | Autenticado |
| `GET /api/dietas/{dietaId}/valoraciones` | — | ✗ | · | ✓ | NutricionistaOAdmin |
| `GET /api/pacientes/{id}/valoraciones` | — | · | ✓ | ✓ | PacientePropioOPersonal |

> El detalle (`GET /api/valoraciones/{id}`) es para el paciente valorado y el personal; la ruta lleva el id de
> la valoración y no el del paciente, así que lo comprueba `ObtenerValoracionHandler`. En la lista por paciente,
> el Paciente solo pasa si es el suyo (`PacientePropioOPersonal`, #285).
>
> La explicación determinista (`GET /api/valoraciones/{id}/explicacion`) usa la misma regla que el detalle:
> paciente valorado y personal. Nunca llama al modelo.

### IA

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `POST /api/ia/consultas` | — | ✗ | · | ✗ | SoloNutricionista |

> El nutricionista solicita tareas de IA (`ExplicarAnalisis`, `SugerirAcciones`, `GuionParaPaciente`).
> Paciente y Admin reciben 403. `ExplicarAnalisis` cae a determinista si la IA falla (200, `generadoPorIA=false`);
> las otras tareas dan 503 si la IA no está disponible.

### Revalorizaciones

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `POST /api/revalorizaciones` | — | ✓ | ✗ | ✗ | SoloPaciente |
| `GET /api/revalorizaciones/nutricionistas` | — | ✓ | ✗ | ✗ | SoloPaciente |
| `GET /api/revalorizaciones/{id}` | — | · | ✓ | ✓ | Autenticado |
| `POST /api/revalorizaciones/{id}/resultado` | — | ✗ | ✓ | ✗ | SoloNutricionista |
| `GET /api/nutricionistas/{nutricionistaId}/revalorizaciones/pendientes` | — | ✗ | · | ✗ | SoloNutricionista |

> `GET /api/revalorizaciones/{id}`: cualquier autenticado llega, pero el caso de uso devuelve 403 si es un
> paciente ajeno al de la valoración revisada (`ObtenerRevalorizacionHandler`, #267).
>
> `GET /api/revalorizaciones/nutricionistas` (#386): la lista entre la que el paciente elige al ejecutor de su
> revalorización. Son todos los nutricionistas, como dice el enunciado, pero solo con su id y su nombre: la ficha
> completa (`GET /api/nutricionistas`, con las dietas autorizadas y el cargo) sigue siendo del Admin.

### Reportes

| Endpoint | Anónimo | Paciente | Nutricionista | Admin | Política |
|---|---|---|---|---|---|
| `GET /api/reportes/menus-automaticos` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/alimentos-mas-usados` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/dictamenes` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/desempeno-menu` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/desempeno-menu/menus` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/comparacion-dietas` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |
| `GET /api/reportes/correlacion-nutricional` | — | ✗ | ✓ | ✓ | NutricionistaOAdmin |

> Los reportes son de solo lectura y no modifican estado; su acceso se restringe a roles con visión analítica (Nutricionista/Admin).
>
> RF-07 (#410) también se aplica a `menus-automaticos`, `alimentos-mas-usados`, `desempeno-menu`, `desempeno-menu/menus` y `comparacion-dietas`: un
> nutricionista solo consulta las dietas que atiende, la existencia del recurso se comprueba primero (404 antes que 403),
> y el Admin sigue viendo todo. `dictamenes` (C3, por revisor) y `correlacion-nutricional` (C6, transversal) no lo
> exigen: `dictamenes` se deja a decisión del revisor y `correlacion-nutricional` cruza todas las dietas por diseño.

## Reglas dependientes de datos

Algunas reglas de autorización dependen de los datos y viven en los casos de uso. **No todas responden 403:**
las que lanzan `AccesoDenegadoException` dan 403, y las que lanzan `ReglaDeNegocioException` dan 409. Cuando la
regla tiene código, va en el campo `regla` (RS-02, RS-03, RS-04, RS-05 y RS-20); `AsignarMenuHandler` rechaza la
dieta sin código. Las rutas por paciente no rechazan al nutricionista: filtran la lista.

Por lo general el 404 del recurso va antes que el rechazo. Las excepciones son `RegistrarServicioHandler` y
`ObtenerNutricionistaHandler`, que rechazan al actor antes de leer nada, y `AsignarMenuHandler`, que rechaza la
dieta antes de comprobar que el paciente exista.

> **Cambio de comportamiento (#475):** `Menu.Aprobar` y `Menu.Rechazar` lanzan ahora `ReglaDeNegocioException` con
> el código `RS-05`, así que el 409 del dictamen del propio creador trae `regla: RS-05`; antes llegaba sin ese campo.
> Lo fijan las pruebas de dominio de `Menu` y la de traducción de la respuesta en `ManejadorDeExcepcionesTests`.

| Regla | Caso de uso | Descripción | Respuesta |
|---|---|---|---|
| RS-02 | `ActualizarAlimentoHandler`, `ActualizarPlatoHandler`, `AgregarIngredienteHandler`, `QuitarIngredienteHandler` | Un nutricionista solo clasifica los ítems que él mismo describió. | 409 (`regla: RS-02`) |
| RS-03 | `GenerarMenuAutomaticamenteHandler`, `ValidarMenuHandler` | El nutricionista debe estar autorizado para la dieta; para validar, además, debe ser jefe. | 409 (`regla: RS-03`) |
| RS-03 | `PendientesDeNutricionista` | Los menús sin dictamen de las dietas autorizadas solo entran en la cola del inicio si `EsJefe` es verdadero (#512): el mismo permiso de revisión de RS-03, con la autorización por dieta como filtro de alcance. | 200 (la cola omite lo que no le corresponde; no rechaza) |
| RS-05 | `ValidarMenuHandler` (`Menu.Aprobar`/`Rechazar`) | Un nutricionista no valida un menú que él mismo creó. | 409 (`regla: RS-05`) |
| RS-09 | `SolicitarRevalorizacionHandler` | Un paciente solo solicita la revalorización de su propia valoración. | 403 |
| RS-20 | `SolicitarRevalorizacionHandler` | Una valoración solo puede tener una revalorización pendiente a la vez (#497). | 409 (`regla: RS-20`) |
| — | `ObtenerNutricionistaHandler` | Solo el Admin o el propio nutricionista. | 403 |
| — | `ObtenerRevalorizacionHandler` | Solo el personal o el paciente de la valoración revisada. | 403 |
| — | `ObtenerValoracionHandler` | Solo el paciente valorado o el personal. | 403 |
| RF-16 | `ListarRevalorizacionesPendientesHandler` | Un nutricionista solo ve las revalorizaciones pendientes que le pidieron a él (#392). | 403 |
| — | `ObtenerExplicacionHandler` | Solo el paciente valorado o el personal. | 403 |
| RF-07 | `ListarMenusHandler`, `ObtenerMenuHandler` | Un nutricionista solo ve los menús de las dietas en las que está autorizado. | 403 |
| RF-07 | `RegistrarValoracionHandler` | Un nutricionista solo registra valoraciones de las dietas en las que está autorizado: 404 del menú o de la asignación antes que 403. | 403 |
| RF-07 | `ListarValoracionesPorDietaHandler` | Un nutricionista solo lista valoraciones de las dietas en las que está autorizado: 404 de la dieta antes que 403. | 403 |
| RF-07 | `RegistrarReemplazoHandler` | Un nutricionista solo vincula reemplazos de las dietas en las que está autorizado: 404 de ambos menús antes que 403 de cualquiera de las dos dietas. | 403 |
| RF-07 | `ConsultarIAHandler` | Un nutricionista solo consulta IA de las dietas en las que está autorizado: 404 de la valoración y de su menú antes que 403 de la dieta. | 403 |
| RS-03 | `ConfeccionarMenuManualHandler` | El nutricionista debe estar autorizado para la dieta del menú que confecciona. | 409 (`regla: RS-03`) |
| — | `AsignarMenuHandler` | Un nutricionista solo asigna menús de dietas en las que está autorizado; la política `SoloNutricionista` ya rechaza con 403 a los demás roles. La autorización se comprueba antes del 404 del paciente. | 409 (sin código de regla) |
| RS-04 | `AsignarMenuHandler` | El paciente solo recibe menús de las dietas en las que está inscrito. | 409 (`regla: RS-04`) |
| — | `RegistrarServicioHandler` | Un paciente solo registra el consumo de sus propios servicios; el rechazo va antes de buscar el menú o el paciente. | 403 |
| RS-04 | `RegistrarServicioHandler` | Tras la baja de una dieta, ya no se registran servicios de los menús de esa dieta; se conservan las asignaciones y los servicios ya registrados. | 409 (`regla: RS-04`) |
| — | `RegistrarConsentimientoIAHandler`, `RevocarConsentimientoIAHandler` | Solo el Admin o un nutricionista autorizado en alguna dieta del paciente (#478): 404 del paciente antes que 403; un paciente sin dietas, solo el Admin. | 403 |
| — | `InscribirDietaHandler` | El Admin inscribe a cualquier paciente; un nutricionista, solo a los que ya atiende y en dietas en las que está autorizado (#478): 404 del paciente y de la dieta antes que 403, y la regla va antes de la idempotencia. | 403 |
| RF-07 | `ListarMenusAutomaticosHandler`, `ListarAlimentosMasUsadosHandler` | Un nutricionista solo consulta los reportes C1 y C2 de las dietas en las que está autorizado: 404 de la dieta antes que 403. | 403 |
| RF-07 | `ListarDesempenoMenuHandler` | Un nutricionista solo consulta el desempeño de los menús de las dietas en las que está autorizado: 404 del menú antes que 403. | 403 |
| RF-07 | `CompararDietasHandler` | Un nutricionista solo compara las dietas que atiende: 404 de cada dieta antes que 403. | 403 |
| RF-07 | `ListarMenusDePacienteHandler`, `ListarValoracionesPorPacienteHandler`, `ListarConsumosDePacienteHandler` | Un nutricionista ve solo los menús, valoraciones y consumos del paciente de las dietas que atiende: si no atiende ninguna, lista vacía (nunca 403). El paciente inexistente sigue dando 404. El Admin y el propio paciente ven todo sin filtrar. | 200 (lista filtrada) |

## Cobertura

`tests/Menus.Api.Tests/Seguridad/MatrizDeAutorizacionTests.cs` verifica:

- **Acceso negativo por rol:** cada endpoint con política de rol de `Esperado` recibe 403 con los roles que
  no la cumplen (96 casos con los tres roles actuales). Los casos se derivan de `Esperado` — la fuente única
  de verdad —, así que agregar un endpoint en `Esperado` con una política de rol produce sus casos
  automáticamente. Los roles se leen de `RolesUsuario`, así que un rol nuevo también se prueba sin tocar la
  matriz.
- **Sincronía:** un test verifica que toda entrada de `Esperado` con política de rol tiene casos negativos, o
  está entre las tres políticas ya cubiertas por `AutorizacionEnLaApiTests` (Anónimo, Autenticado,
  PacientePropioOPersonal). Si alguien agrega una política nueva sin mapearla, falla. Otro test comprueba que
  los roles alcanzados existen en el dominio y que cada política mapeada excluye al menos un rol.
- **Acceso positivo por rol:** un test resuelve cada política registrada y comprueba que sus requisitos de rol
  admiten exactamente los roles de `Alcanzan`. Así, si una política deja fuera a un rol permitido, falla sin
  necesidad de base de datos ni de peticiones HTTP.

> **Mantenimiento:** la tabla se deriva de `Esperado`; al cambiar un endpoint o una política, actualizar este
> documento y ejecutar `MatrizDeAutorizacionTests`. La cobertura negativa se genera sola, pero los cambios de
> política y de ruta deben reflejarse aquí.

Fuera de este archivo, ya cubierto por otros tests:

- **Sin token (401):** `AutorizacionEnLaApiTests.Sin_token_responde_401_con_ProblemDetails_y_WWW_Authenticate`.
- **Paciente ajeno (403):** `AutorizacionEnLaApiTests.Un_paciente_que_pide_los_menus_de_otro_recibe_403`,
  `..._el_historico_de_consumo_de_otro_recibe_403`, `..._las_valoraciones_de_otro_recibe_403` y
  `..._registra_el_servicio_de_otro_recibe_403` (#385).
- **Respuestas que dependen de los datos (403 en RS-09; 409 en RS-02, RS-03, RS-04, RS-05 y RS-20):** necesitan base de datos y viven en
  `Menus.Application.Tests` — por ejemplo `ManejadoresDeRevalorizacionesTests`,
  `ManejadoresDeNutricionistasTests` y `ManejadoresDeValoracionesTests`.
