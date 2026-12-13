# ADR-022: Prensa interna: comunicados por destinatario, con retiro que no borra

**Estado:** Aceptado
**Fecha:** 2026-12-09 (#513, PR #527)

## Contexto

La prensa interna necesita publicar avisos dentro de la aplicación sin correo externo. Hay que decidir a quién van dirigidos, cómo se retiran, qué límites tienen y cómo se muestra quién los publicó. El issue #513 pide esas reglas; este ADR las fija y deja constancia de dos decisiones de implementación que la revisión encontró sin registrar.

## Decisiones

1. **Destinatarios cerrados: «Todos», «Personal» o «Pacientes».** La lectura exige sesión y filtra por el rol de quien entra (`Comunicado.DestinatariosDe`): un paciente solo ve los suyos y los generales; el personal, los generales y los del personal. Solo el Admin publica, edita y retira (política `SoloAdmin`).
2. **Retirar no borra.** `Comunicado.Retirar` fija la fecha de retiro y deja de estar vigente, pero la fila queda para la lista de administración (`GET /api/comunicados/todos`). Las fechas de publicación y retiro deben ser UTC (`DateTimeKind.Utc`); otra clase se rechaza.
3. **Límites en el dominio:** título ≤ 120 y texto ≤ 2000 caracteres (`Comunicado.TituloMaximo`/`TextoMaximo`), validados en la aplicación (422) y reflejados en el modelo de datos. El formulario del cliente repite esos literales a propósito y sin referencia al dominio: el cliente no referencia `Menus.Domain` por el patrón documentado en `RolesDeUsuario.cs`, así que cambiar un límite exige tocar también el cliente.
4. **El correo del autor solo llega en la lista de administración.** `ListarTodosLosComunicadosHandler` resuelve los correos de los autores con una sola consulta batch (`IUsuarioRepository.GetByIdsAsync`) sobre los autores distintos, en vez de una consulta por autor.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| Borrar el comunicado al retirarlo | Se pierde el rastro de lo publicado; la lista de administración necesita el histórico |
| Destinatario libre o por usuario concreto | El #513 pide tres audiencias cerradas; por usuario exigiría otra tabla de entregas |
| Mostrar el correo del autor a todo el que lee | Solo administración lo necesita para rendición de cuentas; el resto recibe el comunicado sin autor |

## Consecuencias

- Cambiar los límites de título/texto obliga a tocar dominio, validadores y formulario del cliente.
- La lista de administración trae vigentes y retirados sin paginar; si el número de comunicados crece mucho, habrá que acotarla.

## Limitaciones conocidas

- **Edición sin control de concurrencia.** `EditarComunicado` no usa ningún token de concurrencia (la tabla `comunicados` no tiene columna de versión): si dos administradores editan el mismo comunicado al mismo tiempo, se aplica la última escritura y no se devuelve un `409` de conflicto. Queda como seguimiento; el `409` de retirar un comunicado ya retirado está anotado en `docs/seguridad/matriz-rbac.md` (relacionado con #504).
