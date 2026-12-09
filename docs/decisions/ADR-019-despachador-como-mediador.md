# ADR-019: El despachador actúa como mediador, no como localizador de servicios

**Estado:** Propuesto  
**Fecha:** 2026-12-08 (issue #528)

## Contexto

Una clase recibe `IServiceProvider` y le pide lo que necesita en vez de declararlo en su constructor: es el patrón *service locator*. Ese patrón oculta las dependencias, dificulta las pruebas y permite resolver cualquier servicio desde cualquier sitio.

En el código había tres usos del contenedor, y no todos son iguales:

- `AutorizacionHandler` (`Menus.Client`) recibía `IServiceProvider` para resolver `ISesionAutenticada` y `NavigationManager` en el momento de usarlos.
- `ConciliacionHostedService` (`Menus.Infrastructure`) recibía `IServiceProvider` para crear el ámbito de cada ejecución.
- `Despachador` (`Menus.Application`) recibe el proveedor del ámbito para buscar el manejador y los validadores de la solicitud.

El tercero no se puede eliminar sin deshacer el patrón *Mediator* que ya fijó el ADR-010, §1: el despachador recibe una solicitud cuyo tipo solo se conoce en tiempo de ejecución y debe encontrar su manejador en el contenedor. Esa búsqueda es precisamente su función, no un atajo para evitar declarar dependencias.

`AuthBootstrapService` (`Menus.Api`) ya usaba `IServiceScopeFactory`, que es la forma correcta.

## Decisión

### 1. El despachador es la única pieza que resuelve servicios por tipo en tiempo de ejecución

`Despachador` sigue recibiendo `IServiceProvider` (el del ámbito de la petición), pero su uso queda acotado a las dos abstracciones con las que trabaja:

- `IValidator<TSolicitud>`, para validar antes de ejecutar;
- `IHandler<TSolicitud, TResultado>`, para ejecutar el caso de uso.

No resuelve ningún otro servicio ni los expone a los manejadores. Es un **mediador**: su contrato es «dame esta solicitud y yo busco quién la atiende», y el tipo del manejador no puede declararse en el constructor porque depende de cada solicitud.

Esta excepción se acepta explícitamente: la alternativa —que cada controlador inyecte el manejador concreto de cada acción— repartiría la validación previa por todos los endpoints y obligaría a tocar cada controlador al añadir un caso de uso.

### 2. El resto de las clases declara sus dependencias en el constructor

- `AutorizacionHandler` recibe `IAlmacenDeSesion`, `ISesionAutenticada` y `NavigationManager` en el constructor. El proveedor de estado solo depende de `IAlmacenDeSesion`, así que no hay dependencia circular con el `HttpClient`; el comentario que justificaba la resolución diferida ya no aplica. Esto cambia la decisión 2 del ADR-016, que resolvía esas dependencias en el momento de usarlas.
- `ConciliacionHostedService` recibe `IServiceScopeFactory`, que es el contrato pensado para crear ámbitos y no permite resolver servicios sueltos.

## Alternativas consideradas

- **Mantener `IServiceProvider` en `AutorizacionHandler` y `ConciliacionHostedService`.** Es lo que había; no aporta nada: ambos conocen sus dependencias en tiempo de compilación.
- **Quitar el `IServiceProvider` también del despachador.** Obligaría a resolver el manejador con reflexión sobre los tipos o a que cada controlador inyecte el manejador concreto. La primera opción duplica lo que ya hace el contenedor; la segunda elimina el despachador y con él la validación centralizada del ADR-010.
- **Registrar el despachador como *factory* genérica.** No cambia el fondo: alguien tiene que resolver el manejador a partir del tipo de la solicitud.

## Consecuencias

- El comportamiento observable no cambia: solo cambia de dónde salen las dependencias.
- Las dependencias de las clases afectadas se ven en su constructor y las pruebas las pasan explícitamente.
- El despachador conserva una dependencia del contenedor, documentada y limitada a `IHandler` e `IValidator`; una revisión futura puede comprobarlo leyendo esta decisión.
- Si aparece otra clase que pida `IServiceProvider` para resolver servicios concretos, es un caso del patrón que este ADR rechaza y debe corregirse igual.
