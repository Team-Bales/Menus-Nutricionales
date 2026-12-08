using Menus.Domain.Abstractions;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Entidades;

/// <summary>A quién va dirigido un comunicado.</summary>
public enum DestinatarioDeComunicado
{
    /// <summary>Cualquier usuario con sesión.</summary>
    Todos = 1,

    /// <summary>Nutricionistas y administradores.</summary>
    Personal = 2,

    /// <summary>Pacientes.</summary>
    Pacientes = 3,
}

/// <summary>
/// Comunicado de la prensa interna (#513). Lo publica un administrador; retirarlo no lo borra, para que quede
/// constancia de lo que se dijo y desde cuándo dejó de mostrarse.
/// </summary>
public sealed class Comunicado : Entity<Guid>
{
    /// <summary>Longitud máxima del título.</summary>
    public const int TituloMaximo = 120;

    /// <summary>Longitud máxima del texto.</summary>
    public const int TextoMaximo = 2000;

    /// <param name="id">Identificador del comunicado.</param>
    /// <param name="titulo">Título, obligatorio.</param>
    /// <param name="texto">Cuerpo, obligatorio.</param>
    /// <param name="destinatario">A quién va dirigido.</param>
    /// <param name="publicadoPor">Usuario que lo publica.</param>
    /// <param name="fechaPublicacion">Momento de la publicación, en UTC.</param>
    /// <exception cref="DatoInvalidoException">Si algún dato no es válido.</exception>
    public Comunicado(
        Guid id,
        string titulo,
        string texto,
        DestinatarioDeComunicado destinatario,
        Guid publicadoPor,
        DateTime fechaPublicacion) : base(id)
    {
        if (fechaPublicacion.Kind != DateTimeKind.Utc)
        {
            throw new DatoInvalidoException(nameof(fechaPublicacion), "La fecha de publicación tiene que ser UTC.");
        }

        PublicadoPor = publicadoPor;
        FechaPublicacion = fechaPublicacion;
        Asignar(titulo, texto, destinatario);
    }

    /// <summary>Título.</summary>
    public string Titulo { get; private set; } = string.Empty;

    /// <summary>Cuerpo del comunicado.</summary>
    public string Texto { get; private set; } = string.Empty;

    /// <summary>A quién va dirigido.</summary>
    public DestinatarioDeComunicado Destinatario { get; private set; }

    /// <summary>Usuario que lo publicó.</summary>
    public Guid PublicadoPor { get; }

    /// <summary>Momento de la publicación (UTC).</summary>
    public DateTime FechaPublicacion { get; }

    /// <summary>Momento en que se retiró (UTC), o nulo si sigue vigente.</summary>
    public DateTime? FechaRetiro { get; private set; }

    /// <summary>Si todavía se muestra.</summary>
    public bool EstaVigente => FechaRetiro is null;

    /// <summary>Qué destinatarios ve un rol; ninguno si el rol no se conoce.</summary>
    /// <param name="rol">Rol del usuario.</param>
    public static IReadOnlyList<DestinatarioDeComunicado> DestinatariosDe(string rol) => rol switch
    {
        RolesUsuario.Admin or RolesUsuario.Nutricionista => [DestinatarioDeComunicado.Todos, DestinatarioDeComunicado.Personal],
        RolesUsuario.Paciente => [DestinatarioDeComunicado.Todos, DestinatarioDeComunicado.Pacientes],
        _ => [],
    };

    /// <summary>Cambia el contenido de un comunicado vigente.</summary>
    /// <param name="titulo">Título nuevo.</param>
    /// <param name="texto">Texto nuevo.</param>
    /// <param name="destinatario">Destinatario nuevo.</param>
    /// <exception cref="ReglaDeNegocioException">Si ya está retirado.</exception>
    /// <exception cref="DatoInvalidoException">Si algún dato no es válido.</exception>
    public void Editar(string titulo, string texto, DestinatarioDeComunicado destinatario)
    {
        ExigirVigente();
        Asignar(titulo, texto, destinatario);
    }

    /// <summary>Deja de mostrar el comunicado.</summary>
    /// <param name="fecha">Momento del retiro (UTC).</param>
    /// <exception cref="ReglaDeNegocioException">Si ya está retirado.</exception>
    /// <exception cref="DatoInvalidoException">Si la fecha no es UTC.</exception>
    public void Retirar(DateTime fecha)
    {
        ExigirVigente();
        if (fecha.Kind != DateTimeKind.Utc)
        {
            throw new DatoInvalidoException(nameof(fecha), "La fecha de retiro tiene que ser UTC.");
        }

        FechaRetiro = fecha;
    }

    private static string Recortado(string valor, int maximo, string campo, string nombre)
    {
        DatoInvalidoException.SiVacio(valor, campo);
        var recortado = valor.Trim();
        return recortado.Length <= maximo
            ? recortado
            : throw new DatoInvalidoException(campo, $"El {nombre} no puede exceder {maximo} caracteres.");
    }

    private void Asignar(string titulo, string texto, DestinatarioDeComunicado destinatario)
    {
        if (!Enum.IsDefined(destinatario))
        {
            throw new DatoInvalidoException(nameof(destinatario), "El destinatario no es válido.");
        }

        var tituloNuevo = Recortado(titulo, TituloMaximo, nameof(titulo), "título");
        var textoNuevo = Recortado(texto, TextoMaximo, nameof(texto), "texto");
        Titulo = tituloNuevo;
        Texto = textoNuevo;
        Destinatario = destinatario;
    }

    private void ExigirVigente()
    {
        if (!EstaVigente)
        {
            throw new ReglaDeNegocioException("El comunicado ya está retirado.");
        }
    }
}
