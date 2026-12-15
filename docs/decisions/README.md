# Architecture Decision Records (ADRs)

Documentamos aquí las decisiones de arquitectura y diseño relevantes del proyecto.
Un ADR captura el **por qué** de una decisión: el contexto que la motivó, las
alternativas consideradas y las consecuencias que implica.

## Cuándo crear un ADR

- Al elegir una arquitectura, patrón o tecnología no trivial
- Al definir una abstracción base que otros componentes van a extender
- Al descartar una alternativa razonable en favor de otra
- Al establecer una convención que el equipo debe seguir

## Cuándo NO hace falta un ADR

- Decisiones locales de implementación (nombre de una variable, estructura de un método)
- Convenciones ya documentadas en el Glosario de Dominio o en el enunciado
- Cambios reversibles sin impacto en otras capas

## Estado posible de un ADR

| Estado | Significado |
|--------|-------------|
| Propuesto | En discusión, aún no aceptado |
| Aceptado | Decisión tomada y en vigor |
| Superado | Reemplazado por otro ADR (indicar cuál) |
| Rechazado | Se consideró y se descartó |

## Índice

| # | Título | Estado |
|---|--------|--------|
| [001](ADR-001-clean-architecture.md) | Clean Architecture como estructura de capas | Aceptado |
| [002](ADR-002-entity-aggregateroot-abstractions.md) | Abstracciones base `Entity<TId>` y `AggregateRoot<TId>` | Aceptado |
| [003](ADR-003-nomencladores-catalog-entities.md) | Nomencladores como catalog entities con seed data | Superado por 008 |
| [004](ADR-004-repository-unit-of-work.md) | Separación de `IRepository<T>` e `IUnitOfWork` | Aceptado |
| [005](ADR-005-postgresql-mongodb-redis.md) | Tres motores de persistencia: PostgreSQL, MongoDB y Redis | Aceptado |
| [006](ADR-006-resultado-nutricional-catalogo-cerrado.md) | `ResultadoNutricional` como entidad de catálogo cerrado | Aceptado |
| [007](ADR-007-rechazo-registrado-y-origina.md) | El rechazo del menú se registra, y el menú de reemplazo lo referencia (`Origina`) | Aceptado |
| [008](ADR-008-nomencladores-entidades-catalogos-cerrados.md) | Todos los nomencladores son entidades; los catálogos cerrados, con identificadores fijos | Aceptado |
| [009](ADR-009-mongodb-ficha-nutricional.md) | Ficha nutricional en MongoDB: conciliación RM-10, configuración restricción–alérgeno y mantenimiento de RM-06 | Aceptado |
| [010](ADR-010-capa-de-aplicacion.md) | Capa de aplicación: casos de uso, validación, errores y transacción | Aceptado |
| [011](ADR-011-autenticacion-jwt-bootstrap.md) | Autenticación — JWT, login, registro y bootstrap de Admin | Aceptado |
| [012](ADR-012-rs02-composicion-del-plato.md) | RS-02 también alcanza la composición del plato (y, desde el #283, la ficha nutricional) | Aceptado |
| [013](ADR-013-cliente-catalogo-actor-header-nginx.md) | Cliente Blazor del catálogo: contrato `ICatalogoApi`, cabecera `X-Actor-Id` provisional y proxy Nginx | Aceptado (decisión 1 superada por 020; decisión 2 superada por 016) |
| [014](ADR-014-strategy-generacion-automatica-menu.md) | Patrón Strategy para la selección de ítems en la generación automática de menús | Aceptado |
| [015](ADR-015-ia-generativa.md) | Integración de IA generativa opcional: proveedor OpenAI-compatible y separación por volumen de uso | Aceptado |
| [016](ADR-016-autenticacion-cliente-blazor.md) | Autenticación en el cliente Blazor: JWT en `localStorage`, cierre de sesión ante 401 y roles alineados con la API | Aceptado (decisión 2 enmendada por 019) |
| [017](ADR-017-reportes-graficos-y-pdf.md) | Reportes con gráficos SVG y exportación a PDF desde el navegador | Aceptado |
| [018](ADR-018-confeccion-manual-compatibilidad-advertida.md) | Confección manual de menús: la compatibilidad se advierte, no se bloquea | Aceptado |
| [019](ADR-019-despachador-como-mediador.md) | El despachador actúa como mediador, no como localizador de servicios | Propuesto |
| [020](ADR-020-clientes-catalogo-por-recurso.md) | Clientes HTTP del catálogo por recurso y base `ClienteDeCatalogo` | Aceptado |
| [021](ADR-021-cola-de-pendientes-y-vistos-en-el-cliente.md) | Cola de pendientes del inicio: consulta por rol y «vistos» solo en el cliente | Aceptado |
| [022](ADR-022-prensa-interna-comunicados.md) | Prensa interna: comunicados por destinatario, con retiro que no borra | Aceptado |
| [023](ADR-023-despliegue-a-produccion-con-tls.md) | Despliegue a producción con Caddy y TLS | Aceptado |
