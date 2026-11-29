namespace Menus.Application.IA.Proveedores;

/// <summary>
/// La regla de privacidad de la dieta del caso (§5.2), para todos los proveedores que la necesitan: <c>valoracion</c>
/// (#325) y <c>dieta</c> (#382).
/// </summary>
/// <remarks>
/// <para>
/// La dieta es un dato clínico del paciente, así que pasa por el <see cref="TransformadorDePaciente"/>. Si el paciente
/// no dio su consentimiento y menos de <see cref="IAOptions.KMinimo"/> pacientes de su rango de edad están en esa
/// dieta, se generaliza y se avisa. Estar en un solo lugar garantiza que los dos proveedores decidan igual: si
/// <c>valoracion</c> oculta la dieta, <c>dieta</c> no la puede delatar con su definición.
/// </para>
/// <para>
/// El conteo se pide en dos pasos, porque el transformador es una función pura que recibe una función de conteo
/// sincrónica. Una primera llamada averigua el rango de edad que va a usar, se cuenta en la base con
/// <see cref="IConteoDePacientesPorDieta"/>, y una segunda llamada transforma con el conteo real.
/// </para>
/// </remarks>
internal static class PrivacidadDeDieta
{
    /// <summary>El paciente de la valoración entre los pacientes del caso.</summary>
    /// <param name="caso">El caso.</param>
    /// <param name="pacienteId">El paciente de la valoración.</param>
    /// <returns>Su snapshot.</returns>
    /// <exception cref="InvalidOperationException">
    /// Si no está entre los pacientes del caso: sin su ficha no se puede aplicar la regla de privacidad, y es un error de
    /// quien arma el caso (#330).
    /// </exception>
    public static PacienteSnapshot PacienteDelCaso(ContextoDeCaso caso, Guid pacienteId)
        => caso.Pacientes.FirstOrDefault(p => p.Id == pacienteId)
            ?? throw new InvalidOperationException("El paciente de la valoración no está entre los pacientes del caso.");

    /// <summary>
    /// La dieta tal como puede entrar en el prompt: su nombre, o el marcador de privacidad si es una combinación rara
    /// sin consentimiento.
    /// </summary>
    /// <param name="paciente">El paciente del caso.</param>
    /// <param name="caso">El caso.</param>
    /// <param name="nombreDieta">El nombre de la dieta.</param>
    /// <param name="kMinimo"><see cref="IAOptions.KMinimo"/>.</param>
    /// <param name="conteo">Conteo de pacientes por rango de edad y dieta.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>
    /// El texto que puede entrar, si se generalizó, y las advertencias del transformador (vacías si no se
    /// generalizó).
    /// </returns>
    public static async Task<(string Texto, bool Generalizada, IReadOnlyList<string> Advertencias)> TransformarAsync(
        PacienteSnapshot paciente,
        ContextoDeCaso caso,
        string nombreDieta,
        int kMinimo,
        IConteoDePacientesPorDieta conteo,
        CancellationToken ct)
    {
        // Solo la dieta del menú valorado; su tipo clínico, si quien arma el caso lo informó.
        var tipo = paciente.Dietas.TryGetValue(nombreDieta, out var tipoInformado) ? tipoInformado : "dieta";
        var soloLaDieta = paciente with { Dietas = new Dictionary<string, string> { [nombreDieta] = tipo } };

        // Primer paso: averiguar el rango de edad que usa el transformador, sin contar todavía.
        string? rango = null;
        TransformadorDePaciente.Transformar(soloLaDieta, caso, kMinimo, (r, _, _) =>
        {
            rango = r;
            return kMinimo;
        });

        var (minima, maxima) = RangoDeEdad.Limites(rango!);
        var pacientes = await conteo.ContarAsync(nombreDieta, minima, maxima, ct);

        // Segundo paso: transformar con el conteo real.
        var transformado = TransformadorDePaciente.Transformar(soloLaDieta, caso, kMinimo, (_, _, _) => pacientes);
        var generalizada = transformado.Advertencias.Count > 0;
        return (generalizada ? transformado.Dietas.Single().ValorFinal : nombreDieta, generalizada, transformado.Advertencias);
    }
}
