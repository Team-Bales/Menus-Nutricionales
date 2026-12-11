using System;

// Reloj de prueba para controlar el instante "ahora" que ven PanelPaciente y MenusDelPaciente
// a través de TimeProvider, sin tocar DateTime.UtcNow ni depender de la zona horaria del entorno.
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _ahora;

    public FakeTimeProvider(DateTimeOffset ahora) => _ahora = ahora;

    public override DateTimeOffset GetUtcNow() => _ahora;

    /// <summary>Mueve el reloj al instante dado.</summary>
    public void Set(DateTimeOffset ahora) => _ahora = ahora;
}
