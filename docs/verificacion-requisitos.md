# Verificación de requisitos contra la aplicación (issue #538)

Tabla **requisito → pantalla → prueba** para RF-01 a RF-16 de [`informe.md`](informe.md) (sección 2.1), con el rol que
usa cada pantalla. Los estados se derivan de la lectura del código de `origin/main` y de los nombres de sus pruebas.

## Alcance y método

- **Qué se comprobó:** para cada requisito, que existe la pantalla que lo ofrece (y su `@page` y rol), el endpoint o
  manejador que lo aplica, y al menos una prueba automatizada que lo ejercita.
- **Qué no se comprobó:** el comportamiento en ejecución. Este equipo no tiene Docker, MongoDB ni Redis, que la
  aplicación necesita, así que no se pudo levantar la aplicación ni recorrerla con cada rol. El flujo de extremo a
  extremo: el CI tiene un flujo E2E (`Pruebas E2E (Playwright)`) que cubre RF-06, RF-10, RF-12, RF-14 y RF-16.
- **Consecuencia:** ninguna fila queda marcada como «verificada en la aplicación». Todas tienen pendiente esa
  comprobación. Ningún hueco se ha confirmado todavía; si aparece uno al ejecutar, se abre su issue.

### Leyenda

| Estado | Significado |
|---|---|
| **Cubierto por pruebas** | Pantalla, endpoint y prueba automatizada identificados. Falta la comprobación en ejecución. |
| **Cubierto por pruebas + E2E** | Como el anterior, y además hay un flujo de extremo a extremo en el CI. |

## Tabla de requisitos

| RF | Requisito | Pantalla (ruta, rol) | Endpoint / manejador | Pruebas automatizadas | Estado |
|---|---|---|---|---|---|
| RF-01 | Registrar alimentos con nombre único, grupo, tipo de preparación, nivel calórico y nutricionista descriptor | `FormularioAlimento` (`/catalogo/alimentos/nuevo`, Nutricionista) | `POST api/alimentos` (`AlimentosController`) | `FormularioAlimentoTests`, `AlimentosControllerTests`, `ValidadoresDeAlimentosTests`, `AlimentoTests` | Cubierto por pruebas |
| RF-02 | Impedir ítems con nombre duplicado normalizado, alimentos o platos | `FormularioAlimento`, `FormularioPlato` (muestran el error de la API) | Validación del manejador de alimentos y platos | `ManejadoresDeAlimentosTests` (RC-01), `ManejadoresDePlatosTests` (RC-01), `IndicesUnicosAlimentoPlatoTests` | Cubierto por pruebas |
| RF-03 | Platos como composiciones de alimentos con cantidades, con la misma clasificación | `FormularioPlato` (Nutricionista), `DetallePlato` (Personal) | `POST api/platos`, `POST api/platos/{id}/ingredientes` (`PlatosController`) | `ComposicionDePlatosTests`, `PlatoIngredienteTests`, `PlatosControllerTests`, `ManejadoresDePlatosTests` | Cubierto por pruebas |
| RF-04 | Ficha nutricional ampliada por alimento y plato (macronutrientes, micronutrientes, alérgenos, modo de preparación), con campos que varían de un elemento a otro (MongoDB), consultable y modificable de forma independiente del resto de sus datos | `FichaNutricional` (componente en `DetalleAlimento`, `DetallePlato`, `FormularioAlimento`) | `GET` y `PUT api/alimentos/{id}/ficha` y `api/platos/{id}/ficha` | `FichaNutricionalTests`, `FichaNutricionalAjustesTests`, `FichasNutricionalesEnMongoTests`, `ManejadoresDeFichasTests`, `ValidadorDeFichaTests`, `FichaEnLaApiTests` | Cubierto por pruebas |
| RF-05 | Nutricionistas con especialidad; pacientes con sala de hospitalización asignada | `FormularioNutricionista`, `EditarNutricionista`, `FormularioPaciente`, `EditarPaciente`, `Salas` (Admin) | Alta: `POST api/auth/registro/nutricionista` y `POST api/auth/registro/paciente` (`AuthController`); edición y especialidad en `NutricionistasController` (`api/nutricionistas`); sala en `PacientesController` (`api/pacientes`); salas en `SalasController` (`api/salas`) | `NutricionistaTests`, `ManejadoresDeNutricionistasTests`, `PacienteTests`, `ManejadoresDeSalasTests`, `SalaTests` | Cubierto por pruebas |
| RF-06 | Solo nutricionistas autorizados para la dieta crean menús; validar exige ser jefe de nutrición autorizado para esa dieta | `GeneracionDeMenus` (Nutricionista), `RevisionMenu` (Nutricionista, con `EsJefe`) | `POST api/dietas/{dietaId}/menus/generacion-automatica` (409 si no autorizado); dictamen `POST api/menus/{id}/validar`; jefatura `POST api/nutricionistas/{id}/rol-jefe` | `ManejadoresDeValidacionTests`, `GenerarMenuAutomaticamenteHandlerTests`, `ValidacionDeMenusTests` (RS03: la base rechaza el dictamen de quien no es jefe); E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Cubierto por pruebas + E2E |
| RF-07 | Un nutricionista consulta los menús de las dietas en las que está autorizado, sea quien sea su creador | `ReportesMenusAutomaticos`, `ReportesAlimentosMasUsados`, `ReportesComparacionDietas`, `ReportesDesempenoMenu` (Personal, filtrados por `AutorizacionPorDieta`) | `AutorizacionPorDieta` aplicado en `ReportesHandlers`, `ListarMenusHandler`, `ObtenerMenuHandler`, `ListarValoracionesPorDietaHandler` | `ConsultasDeMenusTests`, `ServiciosYConsumosTests`, `ManejadoresDeValoracionesTests`, `ManejadoresDeReportesTests` (C1 a C5 con nutricionista no autorizado), `ReportesPagesTests`, `AuthEndpointsTests` (integración con token real) | Cubierto por pruebas |
| RF-08 | Registrar la inscripción de pacientes en dietas | `DetallePaciente`, `FormularioPaciente` (Personal / Admin) | `POST api/pacientes/{id}/dietas` (inscribir); `DELETE api/pacientes/{id}/dietas/{dietaId}` (desinscribir) | `PacienteTests`, `PacientesControllerTests`, `ManejadoresDePacientesTests`, `DetallePacienteTests` | Cubierto por pruebas |
| RF-09 | Dietas con programa de atención, grupos nutricionales a cubrir y restricciones alimentarias | `FormularioDieta` (`/catalogo/dietas/nueva`, Admin), `DetalleDieta` (Personal) | `POST api/dietas`; `POST …/restricciones-alimentarias/{id}/grupos-excluidos` (`DietasController`, `NomencladoresController`) | `FormularioDietaTests`, `DietasControllerTests`, `ExclusionesDeRestriccionesTests`, `ManejadoresDeDietasTests`, `ValidadoresDeDietasTests` | Cubierto por pruebas |
| RF-10 | Generación automática de menús con parámetros inmutables (proporción por tipo, cobertura de grupos, cantidad total) | `GeneracionDeMenus` (Nutricionista) | `POST api/dietas/{dietaId}/menus/generacion-automatica` → `GenerarMenuAutomaticamenteHandler` | `GenerarMenuAutomaticamenteHandlerTests`, `EstrategiaGeneracionAleatoriaTests`, `CompatibilidadConLaDietaTests`, `ValidadorDeGenerarMenuAutomaticamenteTests`, `CantidadTotalAlimentosTests`; inmutabilidad en `TriggersMenuTests` (`Trg_r7_27`); E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Cubierto por pruebas + E2E |
| RF-11 | Confección manual de menús bajo criterios del jefe de nutrición; un menú nuevo tras un rechazo queda vinculado al dictamen que lo originó | `ConfeccionarMenuManual`, `RevisionMenu` (Nutricionista) | Confeccionar `POST api/dietas/{dietaId}/menus`; reemplazo `POST api/menus/{id}/reemplazo` | `ConfeccionarMenuManualTests`, `ConfeccionarMenuManualIntegrationTests`, `RevisionMenuTests`, `ManejadoresDeValidacionTests` | Cubierto por pruebas |
| RF-12 | Registrar la validación con fecha, dictamen y observaciones; el validador no puede ser el creador | `RevisionMenu` (Nutricionista jefe) | `POST api/menus/{id}/validar` → manejador de validación | `ValidacionDeMenusTests`, `ManejadoresDeValidacionTests` (RS05: quien creó el menú no lo dictamina), `ValidacionTests`; E2E `GenerarMenuYQueJefaLoApruebeHastaEstadoFinal` | Cubierto por pruebas + E2E |
| RF-13 | Asignar menús finales a pacientes inscritos en la dieta, sin asignación doble | `MenusDelPaciente` (Nutricionista) | `POST api/menus/{id}/asignaciones` (`AsignarMenuHandler`) | `AsignacionDeMenusTests` (incluye «Asignar dos veces al mismo paciente… RC13» y «paciente no inscrito… RS04»), `TriggersServicioAsignacionTests`, `ListarMenusDePacienteTests` | Cubierto por pruebas |
| RF-14 | Registrar cada día en que un menú asignado se sirve y, en cada servicio, si el paciente aceptó o rechazó cada ítem (alimento o plato) | `MenusDelPaciente` (Nutricionista), `PanelPaciente` (Paciente) | `POST api/menus/{id}/asignaciones/{pacienteId}/servicios` | `ServiciosYConsumosTests`, `ConsumoTests`, `ConsumoYValoracionDePuntaAPuntaTests`, `MenusDelPacienteTests`, `PanelPacienteTests`; E2E `RegistrarConsumoDePacienteEnServicioDelMenu` | Cubierto por pruebas + E2E |
| RF-15 | Valoraciones nutricionales con fecha, resultado del nomenclador y nutricionista emisor | `ValoracionesDelPaciente` (Nutricionista), `ExplicacionDeLaValoracion` | `POST api/valoraciones`, `GET api/valoraciones/{id}/explicacion`; resultados `GET api/nomencladores/resultados-nutricionales` | `ValoracionNutricionalTests`, `GestionDeValoracionesTests`, `ManejadoresDeValoracionesTests`, `ValoracionesDelPacienteTests`, `ValidadorDeRegistrarValoracionTests` | Cubierto por pruebas |
| RF-16 | Solicitudes virtuales de revalorización; se identifica al nutricionista ejecutante y la valoración revisada, y se vincula la nueva valoración cuando se completa | `PanelPaciente` (Paciente solicita), `RevalorizacionesPendientes` (Nutricionista) | `POST api/revalorizaciones` (solicitud); `POST api/revalorizaciones/{id}/resultado` (ejecución, `RevalorizacionesController`) | `ManejadoresDeRevalorizacionesTests`, `RevalorizacionTests`, `RevalorizacionesPendientesTests`; E2E `SolicitarYEjecutarRevalorizacion` | Cubierto por pruebas + E2E |

## Consultas informacionales (C1 a C6)

Cada consulta tiene su página de reportes con rol Personal, documentada en `docs/consultas/`. Además, las consultas
tienen pruebas de integración contra la base en `tests/Menus.Infrastructure.IntegrationTests/Consultas/ConsultasInformacionalesTests.cs`.

| Consulta | Página | Pruebas |
|---|---|---|
| C1 Menús generados automáticamente por dieta | `ReportesMenusAutomaticos` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` |
| C2 Alimentos más utilizados por dieta | `ReportesAlimentosMasUsados` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` |
| C3 Menús validados por un revisor | `ReportesDictamenes` | `ManejadoresDeReportesTests`, `ReportesPagesTests` |
| C4 Desempeño nutricional ante un menú | `ReportesDesempenoMenu` | `ManejadoresDeReportesTests`, `ConsultasInformacionalesTests` |
| C5 Comparación de menús entre dietas | `ReportesComparacionDietas` | `ManejadoresDeReportesTests`, `ReportesHandlersIntegrationTests`, `ConsultasInformacionalesTests` |
| C6 Correlación nivel calórico – resultado | `ReportesCorrelacionNutricional` | `ManejadoresDeReportesTests`, `ReportesHandlersIntegrationTests`, `ConsultasInformacionalesTests` |

## Huecos

- **Confirmados por análisis estático:** ninguno. Todas las filas tienen pantalla, endpoint o manejador y prueba.
- **Pendientes de confirmar en ejecución:** los 16 requisitos y las 6 consultas. Un fallo en ejecución que contradiga una
  fila abrirá su propio issue.

## Cómo completar la comprobación

Levantar la aplicación con sus servicios (PostgreSQL, MongoDB y Redis, por ejemplo con `docker compose`) y recorrer cada
fila con el rol de su columna. El CI tiene flujos E2E para RF-06, RF-10, RF-12, RF-14 y RF-16.
