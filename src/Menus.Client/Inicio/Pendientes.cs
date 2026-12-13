namespace Menus.Client.Inicio;

/// <summary>La cola de pendientes del inicio (#512).</summary>
/// <param name="Total">Cuántos pendientes hay en total, aunque la lista venga recortada.</param>
/// <param name="Elementos">Los más recientes primero.</param>
public sealed record PendientesDeInicio(int Total, IReadOnlyList<Pendiente> Elementos);

/// <summary>Algo que espera la atención de quien entra.</summary>
/// <param name="Tipo">Qué es; decide a qué pantalla lleva.</param>
/// <param name="Id">Identificador de lo pendiente.</param>
/// <param name="ReferenciaId">Identificador relacionado para armar el enlace (el paciente), si hace falta.</param>
/// <param name="Titulo">Frase que se muestra.</param>
/// <param name="Detalle">Dato adicional, si lo hay.</param>
/// <param name="Fecha">Cuándo ocurrió (UTC).</param>
public sealed record Pendiente(string Tipo, Guid Id, Guid? ReferenciaId, string Titulo, string? Detalle, DateTime Fecha)
{
    /// <summary>Identifica al pendiente para recordar que ya se vio; no cambia entre cargas.</summary>
    public string Clave => $"{Tipo}:{Id}";

    /// <summary>Pantalla a la que lleva, relativa a la base de la aplicación; vacía (el inicio) si no conoce el tipo.</summary>
    public string Ruta => Tipo switch
    {
        "revalorizacion" => "revalorizaciones",
        "menu-por-dictaminar" => $"menus/{Id}/revision",
        "valoracion-de-paciente" => $"admin/pacientes/{ReferenciaId}",
        "valoracion-propia" => "mi-atencion",
        "paciente-sin-dieta" => $"admin/pacientes/{Id}",
        "nutricionista-sin-dietas" => $"admin/nutricionistas/{Id}",
        "dieta-sin-menus" => $"catalogo/dietas/{Id}",
        _ => string.Empty,
    };

    /// <summary>La acción directa que ofrece el pendiente, si tiene una; hoy solo inscribir al paciente sin dieta.</summary>
    public string? Accion => Tipo == "paciente-sin-dieta" ? "Inscribir" : null;

    /// <summary>Si <see cref="Fecha"/> es de verdad la del suceso; los pendientes del Admin se fechan al calcularlos y no la muestran.</summary>
    public bool TieneFecha => Tipo is not ("paciente-sin-dieta" or "nutricionista-sin-dietas" or "dieta-sin-menus");
}
