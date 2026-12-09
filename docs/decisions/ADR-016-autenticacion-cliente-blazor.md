# ADR-016: Autenticación en el cliente Blazor — JWT en `localStorage`, cierre de sesión ante 401 y roles alineados con la API

**Estado:** Aceptado
**Fecha:** 2026-11-20 (#75, PR #280)

## Contexto

El #74 protegió la API con JWT y políticas por rol (`SoloAdmin`, `SoloNutricionista`, `NutricionistaOAdmin`, `PacientePropioOPersonal`; ver ADR-011). El cliente Blazor WebAssembly todavía mandaba un actor fijo en `X-Actor-Id` (decisión 2 del ADR-013), así que no podía iniciar sesión ni distinguir roles. El #75 agrega login, perfil y cierre de sesión. Eso obliga a decidir dónde vive el token en el navegador, qué pasa cuando la API deja de aceptarlo y cómo se reflejan en la UI las reglas de autorización de la API.

## Decisiones

1. **El JWT se guarda en `localStorage` y se mantiene en memoria.** `AlmacenDeSesion` lo lee de `localStorage` la primera vez y después lo sirve desde un campo, así que las peticiones no pasan por la interop de JavaScript.
   - *Por qué `localStorage`:* la sesión sobrevive a recargar la página y a abrir otra pestaña, que es lo que espera el personal del centro.
   - *Riesgo aceptado:* si la aplicación tuviera un XSS, un script podría leer el token. El cliente no inserta HTML sin escapar (Blazor escapa por defecto y no se usa `MarkupString` con datos de usuario), y el token caduca. La alternativa robusta es una cookie `HttpOnly` emitida por la API, pero cambia el contrato de autenticación del ADR-011 y añade CSRF. Queda como trabajo futuro.

2. **`AutorizacionHandler` reemplaza a `ActorHeaderHandler`** (supera la decisión 2 del ADR-013). Es un `DelegatingHandler` que:
   - agrega `Authorization: Bearer` solo si el token sigue vigente;
   - si el token guardado **caducó o está mal formado**, lo borra, **no hace la petición**, cierra la sesión y lleva a `/login?returnUrl=…&sesion=caducada`. A la página que llamó le devuelve un 401 cuyo `detail` explica la caducidad (#424). Solo deja pasar el propio login (`api/auth/login`), que no necesita token;
   - si la API responde **401 a una petición que llevaba token**, también cierra la sesión y lleva a `/login?returnUrl=…&sesion=caducada`. Un 401 sin token (credenciales incorrectas en el login) no cierra nada: lo muestra la pantalla de login;
   - el login avisa «Tu sesión caducó. Vuelve a iniciar sesión para continuar.» cuando trae `sesion=caducada`;
   - si ya está en el login, cierra la sesión pero no vuelve a navegar: con varias peticiones en paralelo, la primera ya llevó allí con el `returnUrl`, y las siguientes lo pisarían;
   - resuelve `ISesionAutenticada` y `NavigationManager` en el momento de usarlos, no en el constructor, para no crear una dependencia circular `HttpClient` → handler → proveedor de estado.

   > **Enmendada por el [ADR-019](ADR-019-despachador-como-mediador.md) (propuesto).** `AutorizacionHandler` recibe ahora esas dependencias en el constructor.

   **La caducidad también se detecta sin llamar a la API (#483).** Algunas pantallas leen la sesión (`GetAuthenticationStateAsync`) antes de su primera llamada, por ejemplo para sacar el paciente o el nutricionista del token. El enrutador solo cambia el usuario que tiene guardado cuando alguien publica un estado nuevo. Por eso:
   - el proveedor de estado, si encuentra el token **caducado o mal formado**, cierra la sesión **por caducidad**: lo borra, publica el estado anónimo y recuerda el aviso. El handler cierra igual, por caducidad, tanto ante un token caducado como ante un 401 con token;
   - `App.razor` lee la sesión antes de cada navegación (`Router.OnNavigateAsync`). Si caducó, va al login sin llegar a mostrar la página pedida, aunque esta no lea la sesión ni llame a la API;
   - `RedirigirALogin` añade `sesion=caducada` si el proveedor recuerda el aviso (`TomarAvisoDeCaducidad`). El aviso se olvida al usarlo, al iniciar sesión y al cerrarla a mano, así que un cierre normal no lo muestra. Como lo recuerda el proveedor, el login también avisa al recargar o al volver a abrir la app con un token caducado guardado.

3. **Las páginas exigen los mismos roles que la API** (`RolesDeUsuario`):

   | Pantalla | Rol en el cliente | Política de la API que refleja |
   |---|---|---|
   | `/login` y `/not-found` | Sin sesión (sin atributo) | `[AllowAnonymous]` solo en el login |
   | `/` (inicio), `/perfil` y `/valoraciones/{id}/explicacion` | Cualquier usuario autenticado | Autenticado (la explicación, solo para el paciente valorado y el personal: lo comprueba el caso de uso) |
   | Alimentos, platos y dietas (listado y detalle, en `/catalogo/...`) | `Admin` o `Nutricionista` | Lectura: cualquier usuario autenticado |
   | `/catalogo/alimentos/nuevo` y `/catalogo/platos/nuevo`; botones para crear, editar o borrar alimentos y platos, y formularios | `Nutricionista` | `SoloNutricionista` |
   | `/catalogo/dietas/nueva`; botones para editar grupos y restricciones de una dieta | `Admin` | `SoloAdmin` |
   | `/admin/nomencladores` | `Admin` | `SoloAdmin` |
   | `/admin/nutricionistas` (listado, alta, detalle y edición) | `Admin` | `SoloAdmin` |
   | `/admin/pacientes` y `/admin/pacientes/{id}` | `Admin` o `Nutricionista` | `NutricionistaOAdmin` (listado) y `PacientePropioOPersonal` (detalle) |
   | `/admin/pacientes/nuevo` y `/admin/pacientes/{id}/editar` | `Admin` | `SoloAdmin` |
   | `/admin/salas` | `Admin` | `SoloAdmin` (la lectura de salas es `NutricionistaOAdmin`, pero la pantalla es de gestión) |
   | `/menus` y `/menus/{id}/revision` | `Nutricionista` | `SoloNutricionista` (generar, confeccionar, validar y asignar) |
   | `/revalorizaciones` | `Nutricionista` | `SoloNutricionista` |
   | `/asistente-ia` | `Nutricionista` | `SoloNutricionista` |
   | `/reportes` y `/reportes/...` | `Admin` o `Nutricionista` | `NutricionistaOAdmin` |
   | `/mi-atencion` y `/mi-perfil` | `Paciente` | `PacientePropioOPersonal` (lo suyo) y `SoloPaciente` (solicitar revalorizaciones) |

   La tabla recoge todas las rutas con `@page` del cliente. Se verificó contra las **39 rutas `@page`** de
   `src/Menus.Client/Pages/*.razor` en `main` (2026-12-08), como exige el criterio de la issue #475 («La tabla de
   pantallas de ADR-016 está al día»). Al agregar una pantalla, o cambiar su rol, hay que actualizarla (#475).

   Los botones de escritura se ocultan con `AuthorizeView Roles=…`. La API sigue siendo la que protege: esto solo evita botones que siempre darían 403.

4. **Sin sesión → login; con sesión pero sin rol → «Sin permisos».** `App.razor` distingue los dos casos en `NotAuthorized`, así un usuario conectado no termina en el login por entrar a una página que no le corresponde. El login vuelve a la página pedida (`returnUrl`), y solo acepta rutas locales para evitar redirecciones abiertas.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| `sessionStorage` | Menos expuesto en el tiempo, pero cierra la sesión al cerrar la pestaña y no se comparte entre pestañas; el XSS lo puede leer igual |
| Cookie `HttpOnly` emitida por la API | La más segura frente a XSS, pero exige cambiar el login del ADR-011, configurar CSRF y `SameSite`, y no hay tiempo antes de la entrega |
| Solo `[Authorize]` en las páginas, sin roles | Es lo que había: el usuario veía botones que la API rechaza con 403, y un paciente podía abrir `/admin/nomencladores` |
| Comprobar la caducidad solo al cargar la app | Si el token caducaba con la pestaña abierta, la UI seguía mostrando la sesión y cada llamada fallaba con 401 sin llevar al login |

## Consecuencias

- ✅ La sesión caducada se detecta en la primera llamada después de que caduque el token, en la primera que la API rechaza, en la primera navegación o cuando una pantalla lee la sesión (#424, #483). El usuario vuelve al login con un aviso que explica por qué, y sin perder la página en la que estaba. También se avisa al recargar con un token caducado.
- ⚠️ Sin peticiones ni navegación no se detecta: una página abierta sin hacer nada sigue mostrando la sesión hasta la siguiente acción. Cerrarla justo al vencer exigiría un temporizador en el proveedor de estado, y quedó fuera de alcance (#424).
- ✅ Los roles de la UI se cambian en un solo sitio (`RolesDeUsuario`), cuyo comentario remite a `Politicas` de la API.
- ⚠️ `RolesDeUsuario` duplica los valores de `Menus.Domain.RolesUsuario`, porque el cliente no referencia el dominio. Si se agrega un rol o cambia una política, hay que tocar los dos.
- ⚠️ El token en `localStorage` sigue siendo legible ante un XSS (decisión 1).
