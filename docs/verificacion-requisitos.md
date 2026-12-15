# Verificación de requisitos contra la aplicación (issue #538)

Tabla **requisito → pantalla → prueba** para RF-01 a RF-16 de [`informe.md`](informe.md) (sección 2.1), con el rol que
usa cada pantalla. Cada fila se comprobó el 08/12/2026 con la aplicación levantada (`main`, `95b3976`) con PostgreSQL, MongoDB y Redis,
sobre una copia de los datos de ejemplo.

**Revisión del 12/12/2026 (`main`, `89a5039`).** Se comprobó que las clases de prueba, las páginas y las rutas de la
tabla siguen existiendo en `main`, y se actualizó RF-02 porque su hueco (#544) se cerró en #555. No se volvió a
ejecutar el recorrido manual en la aplicación: el resto de filas conserva el resultado del 08/12.

## Alcance y método

- **Existencia:** para cada requisito, la pantalla que lo ofrece (con su `@page` y rol), el endpoint o manejador que lo
  aplica y al menos una prueba automatizada.
- **Comportamiento:** el caso correcto y los que deben rechazarse, ejecutados contra la API con Admin, nutricionista,
  nutricionista jefe, un nutricionista ajeno a la dieta y pacientes.
- **Pantallas:** se abrieron con el rol de su columna y se comprobó que cargan sin errores y ofrecen sus acciones. No se
  rellenaron todos los formularios desde la interfaz.
- **Rendimiento (RNF-01):** no se midió.

### Leyenda

| Estado | Significado |
|---|---|
| **Verificado** | Los casos probados en la aplicación se comportan como pide el requisito. |
| **Verificado con hueco** | El requisito funciona, pero hay un caso que no cubre; ver «Huecos». |

## Tabla de requisitos

| RF | Requisito | Pantalla (ruta, rol) | Endpoint / manejador | Pruebas automatizadas | Estado |
|---|---|---|---|---|---|
| RF-01 | Registrar alimentos con nombre único, grupo, tipo de preparación, nivel calórico y nutricionista descriptor | `FormularioAlimento` (`/catalogo/alimentos/nuevo`, Nutricionista) | `POST api/alimentos` (`AlimentosController`) | `FormularioAlimentoTests`, `AlimentosControllerTests`, `ValidadoresDeAlimentosTests`, `AlimentoTests` | Verificado |
| RF-02 | Impedir ítems con nombre duplicado normalizado, alimentos o platos | `FormularioAlimento`, `FormularioPlato` (muestran el error de la API) | Validación del manejador de alimentos y platos | `ManejadoresDeAlimentosTests` (RC-01), `ManejadoresDePlatosTests` (RC-01), `IndicesUnicosAlimentoPlatoTests`, `ChecksAlimentoPlatoTests`, `ItemAlimentarioRepositoryTests`, `AlimentoTests`, `PlatoTests` | Verificado |
| RF-03 | Platos como composiciones de alimentos con cantidades, con la misma clasificación | `FormularioPlato` (Nutricionista), `DetallePlato` (Personal) | `POST api/platos`, `POST api/platos/{id}/ingredientes` (`PlatosController`) | `ComposicionDePlatosTests`, `PlatoIngredienteTests`, `PlatosControllerTests`, `ManejadoresDePlatosTests` | Verificado |
| RF-04 | Ficha nutricional ampliada por alimento y plato (macronutrientes, micronutrientes, alérgenos, modo de preparación), con campos que varían de un elemento a otro (MongoDB), consultable y modificable de forma independiente del resto de sus datos | `FichaNutricional` (componente en `DetalleAlimento`, `DetallePlato`, `FormularioAlimento`) | `GET` y `PUT api/alimentos/{id}/ficha` y `api/platos/{id}/ficha` | `FichaNutricionalTests`, `FichaNutricionalAjustesTests`, `FichasNutricionalesEnMongoTests`, `ManejadoresDeFichasTests`, `ValidadorDeFichaTests`, `FichaEnLaApiTests` | Verificado |
| RF-05 | Nutricionistas con especialidad; pacientes con sala de hospitalización asignada | `FormularioNutricionista`, `EditarNutricionista`, `FormularioPaciente`, `EditarPaciente`, `Salas` (Admin) | Alta: `POST api/auth/registro/nutricionista` y `POST api/auth/registro/paciente` (`AuthController`); edición y especialidad en `NutricionistasController` (`api/nutricionistas`); sala en `PacientesController` (`api/pacientes`); salas en `SalasController` (`api/salas`) | `NutricionistaTests`, `ManejadoresDeNutricionistasTests`, `PacienteTests`, `ManejadoresDeSalasTests`, `SalaTests` | Verificado |
| RF-06 | Solo nutricionistas autorizados para la dieta crean menús; validar exige ser jefe de nutrición autorizado para esa dieta | `GeneracionDeMenus` (Nutricionista), `RevisionMenu` (Nutricionista, con `EsJefe`) | `POST api/dietas/{dietaId}/menus/generacion-automatica` (409 si no autorizado); dictamen `POST api/menus/{id}/validar`; jefatura `POST api/nutricionistas/{id}/rol-jefe` | `ManejadoresDeValidacionTests`, `GenerarMenuAutomaticamenteHandlerTests`, `ValidacionDeMenusTests` (RS03: la base rechaza el dictamen de quien no es jefe); E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Verificado (+ E2E) |
| RF-07 | Un nutricionista consulta los menús de las dietas en las que está autorizado, sea quien sea su creador | `ReportesMenusAutomaticos`, `ReportesAlimentosMasUsados`, `ReportesComparacionDietas`, `ReportesDesempenoMenu` (Personal, filtrados por `AutorizacionPorDieta`) | `AutorizacionPorDieta` aplicado en `ReportesHandlers`, `ListarMenusHandler`, `ObtenerMenuHandler`, `ListarValoracionesPorDietaHandler` | `ConsultasDeMenusTests`, `ServiciosYConsumosTests`, `ManejadoresDeValoracionesTests`, `ManejadoresDeReportesTests` (C1 a C5 con nutricionista no autorizado), `ReportesPagesTests`, `AuthEndpointsTests` (integración con token real) | Verificado |
| RF-08 | Registrar la inscripción de pacientes en dietas | `DetallePaciente`, `FormularioPaciente` (Personal / Admin) | `POST api/pacientes/{id}/dietas` (inscribir); `DELETE api/pacientes/{id}/dietas/{dietaId}` (desinscribir) | `PacienteTests`, `PacientesControllerTests`, `ManejadoresDePacientesTests`, `DetallePacienteTests` | Verificado |
| RF-09 | Dietas con programa de atención, grupos nutricionales a cubrir y restricciones alimentarias | `FormularioDieta` (`/catalogo/dietas/nueva`, Admin), `DetalleDieta` (Personal) | `POST api/dietas`; `POST …/restricciones-alimentarias/{id}/grupos-excluidos` (`DietasController`, `NomencladoresController`) | `FormularioDietaTests`, `DietasControllerTests`, `ExclusionesDeRestriccionesTests`, `ManejadoresDeDietasTests`, `ValidadoresDeDietasTests` | Verificado |
| RF-10 | Generación automática de menús con parámetros inmutables (proporción por tipo, cobertura de grupos, cantidad total) | `GeneracionDeMenus` (Nutricionista) | `POST api/dietas/{dietaId}/menus/generacion-automatica` → `GenerarMenuAutomaticamenteHandler` | `GenerarMenuAutomaticamenteHandlerTests`, `EstrategiaGeneracionAleatoriaTests`, `CompatibilidadConLaDietaTests`, `ValidadorDeGenerarMenuAutomaticamenteTests`, `CantidadTotalAlimentosTests`; inmutabilidad en `TriggersMenuTests` (`Trg_r7_27`); E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Verificado (+ E2E) |
| RF-11 | Confección manual de menús bajo criterios del jefe de nutrición; un menú nuevo tras un rechazo queda vinculado al dictamen que lo originó | `ConfeccionarMenuManual`, `RevisionMenu` (Nutricionista) | Confeccionar `POST api/dietas/{dietaId}/menus`; reemplazo `POST api/menus/{id}/reemplazo` | `ConfeccionarMenuManualTests`, `ConfeccionarMenuManualIntegrationTests`, `RevisionMenuTests`, `ManejadoresDeValidacionTests` | Verificado |
| RF-12 | Registrar la validación con fecha, dictamen y observaciones; el validador no puede ser el creador | `RevisionMenu` (Nutricionista jefe) | `POST api/menus/{id}/validar` → manejador de validación | `ValidacionDeMenusTests`, `ManejadoresDeValidacionTests` (RS05: quien creó el menú no lo dictamina), `ValidacionTests`; E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Verificado (+ E2E) |
| RF-13 | Asignar menús finales a pacientes inscritos en la dieta, sin asignación doble | `MenusDelPaciente` (Nutricionista) | `POST api/menus/{id}/asignaciones` (`AsignarMenuHandler`) | `AsignacionDeMenusTests` (incluye «Asignar dos veces al mismo paciente… RC13» y «paciente no inscrito… RS04»), `TriggersServicioAsignacionTests`, `ListarMenusDePacienteTests` | Verificado |
| RF-14 | Registrar cada día en que un menú asignado se sirve y, en cada servicio, si el paciente aceptó o rechazó cada ítem (alimento o plato) | `MenusDelPaciente` (Nutricionista), `PanelPaciente` (Paciente) | `POST api/menus/{id}/asignaciones/{pacienteId}/servicios` | `ServiciosYConsumosTests`, `ConsumoTests`, `ConsumoYValoracionDePuntaAPuntaTests`, `MenusDelPacienteTests`, `PanelPacienteTests`; E2E `RegistrarConsumoDePacienteEnServicioDelMenu` | Verificado (+ E2E) |
| RF-15 | Valoraciones nutricionales con fecha, resultado del nomenclador y nutricionista emisor | `ValoracionesDelPaciente` (Nutricionista), `ExplicacionDeLaValoracion` | `POST api/valoraciones`, `GET api/valoraciones/{id}/explicacion`; resultados `GET api/nomencladores/resultados-nutricionales` | `ValoracionNutricionalTests`, `GestionDeValoracionesTests`, `ManejadoresDeValoracionesTests`, `ValoracionesDelPacienteTests`, `ValidadorDeRegistrarValoracionTests` | Verificado |
| RF-16 | Solicitudes virtuales de revalorización; se identifica al nutricionista ejecutante y la valoración revisada, y se vincula la nueva valoración cuando se completa | `PanelPaciente` (Paciente solicita), `RevalorizacionesPendientes` (Nutricionista) | `POST api/revalorizaciones` (solicitud); `POST api/revalorizaciones/{id}/resultado` (ejecución, `RevalorizacionesController`) | `ManejadoresDeRevalorizacionesTests`, `RevalorizacionTests`, `RevalorizacionesPendientesTests`; E2E `SolicitarYEjecutarRevalorizacion` | Verificado (+ E2E) |

## Consultas informacionales (C1 a C6)

> **Alcance:** esta tabla de consultas C1 a C6 es adicional y está fuera del enunciado original del issue #538, que
> solo encarga la verificación de RF-01 a RF-16. Se incluye porque las consultas ya se comprobaron con el mismo método,
> pero no forma parte del alcance solicitado.

Cada consulta tiene su página de reportes con rol Personal, documentada en `docs/consultas/`. Además, las consultas
tienen pruebas de integración contra la base en `tests/Menus.Infrastructure.IntegrationTests/Consultas/ConsultasInformacionalesTests.cs`.

| Consulta | Página | Pruebas | Estado |
|---|---|---|---|
| C1 Menús generados automáticamente por dieta | `ReportesMenusAutomaticos` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` | Verificado |
| C2 Alimentos más utilizados por dieta | `ReportesAlimentosMasUsados` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` | Verificado |
| C3 Menús validados por un revisor | `ReportesDictamenes` | `ManejadoresDeReportesTests`, `ReportesPagesTests` | Verificado |
| C4 Desempeño nutricional ante un menú | `ReportesDesempenoMenu` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` | Verificado |
| C5 Comparación de menús entre dietas | `ReportesComparacionDietas` | `ManejadoresDeReportesTests`, `ReportesHandlersIntegrationTests`, `ConsultasInformacionalesTests` | Verificado |
| C6 Correlación nivel calórico – resultado | `ReportesCorrelacionNutricional` | `ManejadoresDeReportesTests`, `ReportesHandlersIntegrationTests`, `ConsultasInformacionalesTests` | Verificado |

## Casos probados en la aplicación

| Requisito | Casos |
|---|---|
| RF-01 | Se registra con grupo, tipo, nivel y descriptor; el Admin no puede (no es descriptor) |
| RF-02 | Rechaza el mismo nombre con otras mayúsculas o espacios en los extremos, y un plato llamado como un alimento. Desde #555 también con espacios repetidos dentro del nombre (cubierto por pruebas, ver «Huecos») |
| RF-03 | Plato con ingredientes y cantidades; sin ingredientes se rechaza |
| RF-04 | Fichas de alimento y plato con campos distintos; modificarla no cambia el alimento; quien no lo describió no puede |
| RF-05 | Sala, nutricionistas con especialidad y pacientes con sala; sin sala válida se rechaza |
| RF-06 | Sin autorización no se generan menús; quien no es jefe no dictamina |
| RF-07 | Otro nutricionista de la dieta ve los menús; el ajeno no puede listarlos ni abrirlos |
| RF-08 | El Admin inscribe y queda registrado; el paciente no se inscribe solo |
| RF-09 | Dieta con programa, grupos y restricciones; un nutricionista no la crea |
| RF-10 | Cantidad, proporción y cobertura (contando ingredientes); 25 generaciones sin un plato con ingrediente prohibido; parámetros imposibles se rechazan |
| RF-11 | Menú manual vinculado al rechazo; sin autorización no se puede; un ingrediente prohibido se advierte |
| RF-12 | Aprobar y rechazar con observaciones; quedan fecha y revisor; ni el creador ni un menú ya dictaminado |
| RF-13 | Asigna un menú final; rechaza repetir, un paciente no inscrito y un menú pendiente |
| RF-14 | Servicio con aceptación por ítem e historial; rechaza el día repetido, un día futuro y a otro paciente |
| RF-15 | Fecha, resultado y emisor; rechaza al ajeno a la dieta y un resultado inexistente |
| RF-16 | Solicitud, pendientes del ejecutante y nueva valoración vinculada; rechaza a otro paciente y una segunda pendiente |
| C1 | Lista los automáticos y no el manual; el ajeno no la consulta |
| C2 | Cuenta los alimentos del menú final de la dieta |
| C3 | Muestra el aprobado y el rechazado del revisor |
| C4 | Aceptaciones y rechazos coinciden con el consumo registrado |
| C5 | Compara dos dietas con menús finales |
| C6 | Muestra el ítem rechazado y la revalorización; el coeficiente de correlación no se comprobó (faltan datos); el paciente no la consulta |

## Huecos

Ninguno abierto.

### Huecos cerrados

- **RF-02, espacios repetidos dentro del nombre (#544): resuelto en #555.** El hueco del 08/12 era que el sistema
  aceptaba «Arroz  blanco» (dos espacios) junto a «Arroz blanco», porque el índice único comparaba
  `lower(btrim(nombre))` sin reducir los espacios interiores. Desde #555 el nombre se guarda recortado y con un solo
  espacio entre palabras, el alta de alimentos y platos lo normaliza antes de comprobar duplicados, la base exige el
  nombre canónico con un `CHECK`, y la migración `NormalizarNombresDeItems` normaliza los existentes y renombra los
  duplicados con sufijo `(2)`, `(3)`… Está cubierto por las pruebas de dominio, aplicación e integración de ese PR;
  no se repitió a mano en la aplicación.

## Observaciones

No son huecos de un requisito:

- La disponibilidad calórica (R1) cuenta cada plato por su grupo propio, así que incluye platos con un ingrediente
  prohibido que la generación sí descarta. Es el comportamiento documentado.
- `docs/decisions/ADR-014` todavía dice que la generación no revisa los ingredientes de los platos; ya los revisa.
