using Menus.Client;
using Menus.Client.Inicio;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

// Punto de entrada del cliente Blazor WebAssembly: registra los componentes raíz, los servicios y el reloj
// del sistema (TimeProvider.System, usado por Hoy en los paneles del paciente), y apunta el HttpClient a la API.
// Los porcentajes y decimales en es-ES (#473) se forman con FormatoEsEs (NumberFormatInfo manual), sin
// depender de datos ICU ni del arranque del navegador (ver FormatoEsEs.cs).
var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Dirección de la API: Api:BaseUrl de wwwroot/appsettings.json si es una URL absoluta; si no, el mismo origen
// desde el que se sirve el cliente.
var configuredApiBaseUrl = builder.Configuration["Api:BaseUrl"];
var apiBaseUrl = Uri.TryCreate(configuredApiBaseUrl, UriKind.Absolute, out var configuredApiUri)
    && (configuredApiUri.Scheme == Uri.UriSchemeHttp || configuredApiUri.Scheme == Uri.UriSchemeHttps)
    ? configuredApiUri.AbsoluteUri
    : builder.HostEnvironment.BaseAddress;

// Tiempo máximo de espera de cada petición a la API: Api:TiempoMaximoSegundos de wwwroot/appsettings.json (30 s si
// falta o no es válido). Una consulta a la IA con un modelo local lento puede necesitar más; en ese caso hay que
// subir también proxy_read_timeout de nginx.
var tiempoMaximoDeLaApi = ClienteHttpDeApi.LeerTiempoMaximo(builder.Configuration["Api:TiempoMaximoSegundos"]);

// Sesión: el token se guarda en localStorage, y el mismo proveedor publica el estado de autenticación para
// [Authorize] y AuthorizeView, y la sesión para iniciarla y cerrarla.
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<IAlmacenDeSesion, AlmacenDeSesion>();
builder.Services.AddScoped<ProveedorDeEstadoDeAutenticacion>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<ProveedorDeEstadoDeAutenticacion>());
builder.Services.AddScoped<ISesionAutenticada>(sp => sp.GetRequiredService<ProveedorDeEstadoDeAutenticacion>());
// HttpClient hacia la API: AutorizacionHandler le agrega el token a cada pedido y ConexionHandler convierte la
// falta de conexión o de respuesta a tiempo (Api:TiempoMaximoSegundos, 30 s por defecto) en un ApiException con el mensaje de conexión, que todas las
// páginas ya muestran (#388).
builder.Services.AddScoped<AutorizacionHandler>();
// Reloj del cliente: usa el del sistema para que el código use siempre UTC (como la API) y pueda
// reemplazarse por un FakeTimeProvider en las pruebas (ver TimeProviderFalso).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped(sp => ClienteHttpDeApi.Crear(
    sp.GetRequiredService<AutorizacionHandler>(),
    new HttpClientHandler(),
    new Uri(apiBaseUrl, UriKind.Absolute),
    tiempoMaximoDeLaApi));
// Clientes tipados de la API que usan las páginas.
builder.Services.AddScoped<INomencladoresApi, NomencladoresApi>();
builder.Services.AddScoped<IDietasApi, DietasApi>();
builder.Services.AddScoped<IRestriccionesApi, RestriccionesApi>();
builder.Services.AddScoped<IAlimentosApi, AlimentosApi>();
builder.Services.AddScoped<IPlatosApi, PlatosApi>();
builder.Services.AddScoped<IFichasNutricionalesApi, FichasNutricionalesApi>();
builder.Services.AddScoped<IAdministracionApi, AdministracionApi>();
builder.Services.AddScoped<IAutenticacionApi, AutenticacionApi>();
builder.Services.AddScoped<IReportesApi, ReportesApi>();
builder.Services.AddScoped<IPanelPacienteApi, PanelPacienteApi>();
builder.Services.AddScoped<IInicioApi, InicioApi>();
builder.Services.AddScoped<IPendientesApi, PendientesApi>();
builder.Services.AddScoped<IAlmacenDeVistos, AlmacenDeVistos>();
builder.Services.AddScoped<ColaDePendientes>();
builder.Services.AddScoped<IComunicadosApi, ComunicadosApi>();
builder.Services.AddScoped<IMenusApi, MenusApi>();
builder.Services.AddScoped<IAsistenteIAApi, AsistenteIAApi>();
builder.Services.AddScoped<IValoracionesApi, ValoracionesApi>();
builder.Services.AddScoped<IRevalorizacionesApi, RevalorizacionesApi>();

await builder.Build().RunAsync();
