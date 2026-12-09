# ADR-019: Cola de pendientes del inicio: consulta por rol y «vistos» solo en el cliente

**Estado:** Aceptado
**Fecha:** 2026-12-08 (#512, correcciones de la PR #520)

## Contexto

El issue #512 pide una cola de pendientes en el inicio, calculada de lo que ya existe y sin tabla nueva. Cada rol
recibe solo lo que puede atender: el nutricionista, las revalorizaciones que le pidieron y las valoraciones nuevas
de sus dietas autorizadas (RF-07); el paciente, las suyas; el Admin, nada. El issue añade dos decisiones que
tienen impacto entre capas: «lo visto se guarda solo en el cliente» y una consulta nueva, `GET /api/inicio/pendientes`.
La campana de la barra superior muestra el número sin ver y el panel ofrece «Ver todas» y «Marcar todo como visto».

Además, la revisión de la PR señaló dos dudas que conviene fijar por escrito: si el «permiso de revisión» del issue
es un permiso nuevo o el `EsJefe` que ya define el modelo, y si los contratos duplicados entre Application y Client
son deliberados.

## Decisión

1. **El estado «visto» vive solo en `localStorage`, y se particiona por usuario.** `AlmacenDeVistos` guarda las
   claves `tipo:id` bajo una clave que incluye el `sub` del token; cambiar de usuario en el mismo navegador no
   comparte vistos. No hay tabla, migración ni endpoint para marcar vistos: el servidor no sabe ni necesita saber
   qué ha mirado cada persona. Al limpiar los datos del navegador o cambiar de dispositivo, la cola vuelve a estar
   sin ver; es el coste asumido de la decisión del issue.
2. **La cola se calcula en la API, por rol, en `GET /api/inicio/pendientes`.** La política es `Autenticado` y el
   caso de uso (`ObtenerPendientesDeInicioHandler`) reparte por rol; un rol desconocido recibe 403. La respuesta
   trae `Total` y una lista ordenada de más reciente a más antiguo, recortada a 50 elementos. La insignia cuenta
   solo los elementos recuperados que no estén vistos: lo que no vino en la lista no se pudo marcar y, si contase,
   la cuenta nunca podría llegar a cero. El panel lo explica con «Ver todas (n de total)».
3. **El «permiso de revisión» del issue #512 es `Nutricionista.EsJefe = verdadero`, junto con la autorización
   para la dieta; no es un permiso nuevo.** Lo definen el informe §2.1 (RD-18: `EsJefe` booleano obligatorio,
   falso por defecto; RS-03: solo el jefe autorizado dictamina), `docs/consultas/consulta-3-menu-validado-por-revisor.md`
   (decisión B: revisor exclusivamente jefe, con autorización para la dieta) y `ADR-012` («`EsJefe` solo habilita
   a dictaminar menús (RS-03)»). En código, `ValidarMenuHandler` exige `revisor is { EsJefe: true }` y, después,
   `DietasAutorizadas` para la dieta del menú. Por tanto, la condición de `PendientesDeNutricionista` es la
   correcta: incluir menús sin dictamen solo si el nutricionista es jefe **y** está autorizado en esa dieta. Un
   nutricionista autorizado que no es jefe puede generar menús, pero no revisarlos, así que no los ve pendientes.
   La matriz RBAC lo recoge en la regla RS-03 y en la nota del endpoint de inicio.
4. **Los contratos de pendientes se duplican deliberadamente entre Application y Client.**
   `PendientesDeInicioDto`/`PendienteDto` y `PendientesDeInicio`/`Pendiente` son estructuralmente iguales, pero
   pertenecen a ensamblados distintos: el cliente no referencia `Menus.Application` (ADR-001, ADR-010 y ADR-013)
   y maneja su propio record, con la lógica de presentación (`Clave`, `Ruta`). Se acepta el riesgo de divergencia
   a cambio de no acoplar las capas; las pruebas del endpoint y del cliente fijan ambos contratos.
5. **El N+1 de `PendientesDeNutricionista` queda como deuda técnica conocida.** No existen hoy métodos batch para
   valoraciones por ids ni para menús pendientes de varias dietas: ampliar `IValoracionRepository` y
   `IMenuRepository` y sus implementaciones cambiaría contratos del dominio y de infraestructura fuera del alcance
   de #512. `NombresDeValoraciones` ya agrupa el nombrado, y `IDietaRepository.GetByIdsAsync` evita una consulta
   por dieta al nombrarlas; el resto se revisará cuando esos repositorios ofrezcan lectura por lote.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| Guardar los vistos en PostgreSQL y marcarlos desde la API | El issue pide explícitamente que sea solo en el cliente; además añadiría una tabla de datos personales sin necesidad clínica |
| `sessionStorage` | No sobrevive a pestañas ni a nuevas sesiones; la cola perdería el estado al recargar |
| Cookie enviada al servidor | Mezcla el estado de presentación con la autenticación y lo expone en cada petición |
| Crear un permiso nuevo «revisor» distinto de `EsJefe` | Duplicaría la regla RS-03 y obligaría a migrar el modelo y el trigger `trg_rs_03`; el revisor ya está definido por `EsJefe` y la autorización por dieta |
| Compartir un único DTO entre Application y Client | El cliente pasaría a depender de la capa de aplicación, rompiendo la separación de ADR-001/010/013 |
| Corregir el N+1 en esta PR | No hay métodos batch en los repositorios de valoraciones y menús; inventarlos va más allá del cambio de bajo riesgo |

## Consecuencias

- ✅ La decisión de almacenamiento del issue queda cumplida sin modelo de datos nuevo.
- ✅ Cualquier lector de la PR puede comprobar que `EsJefe` es el permiso de revisión definido en el informe, sin inventar uno nuevo.
- ✅ La separación de contratos entre capas queda explícita y justificada.
- ⚠️ Los vistos no se sincronizan entre dispositivos ni sobreviven a la limpieza del navegador.
- ⚠️ La cola puede hacer varias rondas al repositorio cuando hay muchas dietas o revalorizaciones; queda registrado como deuda técnica.
