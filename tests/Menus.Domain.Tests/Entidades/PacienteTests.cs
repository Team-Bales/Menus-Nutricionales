using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Tests.Entidades;

public sealed class PacienteTests
{
    private readonly Guid _salaId = Guid.NewGuid();

    [Fact]
    public void Constructor_ValidArgs_SetsProperties()
    {
        var id = Guid.NewGuid();

        var paciente = new Paciente(id, "Juan Pérez", 30, _salaId);

        Assert.Equal(id, paciente.Id);
        Assert.Equal("Juan Pérez", paciente.Nombre);
        Assert.Equal(30, paciente.Edad);
        Assert.Equal(_salaId, paciente.SalaId);
        Assert.Empty(paciente.Dietas);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_NombreVacio_LanzaDatoInvalidoException(string nombre)
    {
        Assert.Throws<DatoInvalidoException>(() =>
            new Paciente(Guid.NewGuid(), nombre, 25, _salaId));
    }

    [Fact]
    public void Constructor_EdadCero_SeAcepta()
    {
        // RD-06: la edad es mayor o igual que cero (un recién nacido tiene 0 años).
        var paciente = new Paciente(Guid.NewGuid(), "Recién nacido", 0, _salaId);

        Assert.Equal(0, paciente.Edad);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Constructor_EdadNegativa_LanzaDatoInvalidoException(int edad)
    {
        Assert.Throws<DatoInvalidoException>(() =>
            new Paciente(Guid.NewGuid(), "Maria López", edad, _salaId));
    }

    [Fact]
    public void InscribirDieta_DietaNueva_AgregaInscripcion()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana García", 45, _salaId);
        var dietaId = Guid.NewGuid();

        var inscripcion = paciente.InscribirDieta(dietaId);

        Assert.Single(paciente.Dietas);
        Assert.Equal(paciente.Id, inscripcion.PacienteId);
        Assert.Equal(dietaId, inscripcion.DietaId);
    }

    [Fact]
    public void InscribirDieta_DietaDuplicada_LanzaReglaDeNegocioException()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Carlos Ruiz", 60, _salaId);
        var dietaId = Guid.NewGuid();
        paciente.InscribirDieta(dietaId);

        Assert.Throws<ReglaDeNegocioException>(() =>
            paciente.InscribirDieta(dietaId));
    }

    [Fact]
    public void InscribirDieta_VariasDietasDistintas_AgregaTodasSinDuplicados()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Luis Martínez", 35, _salaId);
        var dieta1 = Guid.NewGuid();
        var dieta2 = Guid.NewGuid();

        paciente.InscribirDieta(dieta1);
        paciente.InscribirDieta(dieta2);

        Assert.Equal(2, paciente.Dietas.Count);
        Assert.Contains(paciente.Dietas, d => d.DietaId == dieta1);
        Assert.Contains(paciente.Dietas, d => d.DietaId == dieta2);
    }

    [Fact]
    public void Dietas_ReturnsReadOnlyCollection_NoPermiteModificacionExterna()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Rosa Díaz", 28, _salaId);

        var collection = paciente.Dietas;

        Assert.IsAssignableFrom<IReadOnlyCollection<PacienteDieta>>(collection);
        Assert.NotSame(paciente.Dietas, collection);
    }

    [Fact]
    public void TrasladarASala_SalaDistinta_ActualizaSalaId()
    {
        // §4.5 del informe: el traslado actualiza la fila del paciente, sin historial.
        var paciente = new Paciente(Guid.NewGuid(), "Pedro Gómez", 50, _salaId);
        var nuevaSalaId = Guid.NewGuid();

        paciente.TrasladarASala(nuevaSalaId);

        Assert.Equal(nuevaSalaId, paciente.SalaId);
    }

    [Fact]
    public void TrasladarASala_NoAfectaElRestoDelEstado()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Lucía Fernández", 40, _salaId);
        paciente.InscribirDieta(Guid.NewGuid());
        var nuevaSalaId = Guid.NewGuid();

        paciente.TrasladarASala(nuevaSalaId);

        Assert.Equal("Lucía Fernández", paciente.Nombre);
        Assert.Equal(40, paciente.Edad);
        Assert.Single(paciente.Dietas);
    }

    [Fact]
    public void TrasladarASala_MismaSala_NoLanzaYMantieneSalaId()
    {
        // No se exige que la sala cambie: el traslado es idempotente, no hay historial que proteger.
        var paciente = new Paciente(Guid.NewGuid(), "Jorge Ibáñez", 33, _salaId);

        paciente.TrasladarASala(_salaId);

        Assert.Equal(_salaId, paciente.SalaId);
    }

    [Fact]
    public void DesinscribirDieta_Inscrito_QuitaLaInscripcionYConservaLasDemas()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        var dieta1 = Guid.NewGuid();
        var dieta2 = Guid.NewGuid();
        paciente.InscribirDieta(dieta1);
        paciente.InscribirDieta(dieta2);

        paciente.DesinscribirDieta(dieta1);

        var restante = Assert.Single(paciente.Dietas);
        Assert.Equal(dieta2, restante.DietaId);
    }

    [Fact]
    public void DesinscribirDieta_NoInscrito_LanzaReglaDeNegocioException()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        paciente.InscribirDieta(Guid.NewGuid());

        Assert.Throws<ReglaDeNegocioException>(() => paciente.DesinscribirDieta(Guid.NewGuid()));
        Assert.Single(paciente.Dietas);
    }

    [Fact]
    public void DesinscribirDieta_DespuesDeDesinscribirlo_SePuedeVolverAInscribir()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        var dieta = Guid.NewGuid();
        paciente.InscribirDieta(dieta);
        paciente.DesinscribirDieta(dieta);

        paciente.InscribirDieta(dieta);

        Assert.Single(paciente.Dietas);
    }

    [Fact]
    public void ActualizarDatos_ValidArgs_CambiaNombreYEdadSinTocarLoDemas()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        var dieta = Guid.NewGuid();
        paciente.InscribirDieta(dieta);

        paciente.ActualizarDatos("Ana María López", 26);

        Assert.Equal("Ana María López", paciente.Nombre);
        Assert.Equal(26, paciente.Edad);
        Assert.Equal(_salaId, paciente.SalaId);
        Assert.Equal([dieta], paciente.Dietas.Select(d => d.DietaId));
    }

    [Fact]
    public void ActualizarDatos_EdadCero_SeAcepta()
    {
        // RD-06: la edad es mayor o igual que cero.
        var paciente = new Paciente(Guid.NewGuid(), "Recién nacido", 1, _salaId);

        paciente.ActualizarDatos("Recién nacido", 0);

        Assert.Equal(0, paciente.Edad);
    }

    [Theory]
    [InlineData("", 25)]
    [InlineData("   ", 25)]
    [InlineData("Ana López", -1)]
    public void ActualizarDatos_DatoInvalido_LanzaYNoCambiaNada(string nombre, int edad)
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);

        Assert.Throws<DatoInvalidoException>(() => paciente.ActualizarDatos(nombre, edad));

        Assert.Equal("Ana López", paciente.Nombre);
        Assert.Equal(25, paciente.Edad);
    }

    [Fact]
    public void PacienteNuevo_NoTieneConsentimientoRegistrado()
    {
        // #334: el defecto es «no», y la fecha nula significa «no registrado».
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);

        Assert.False(paciente.ConsentimientoIA);
        Assert.Null(paciente.FechaConsentimientoIA);
        Assert.Null(paciente.RegistradoPorUsuarioId);
    }

    [Fact]
    public void RegistrarConsentimientoIA_GuardaFechaYUsuario()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        var fecha = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var usuario = Guid.NewGuid();

        paciente.RegistrarConsentimientoIA(fecha, usuario);

        Assert.True(paciente.ConsentimientoIA);
        Assert.Equal(fecha, paciente.FechaConsentimientoIA);
        Assert.Equal(usuario, paciente.RegistradoPorUsuarioId);
    }

    [Fact]
    public void RevocarConsentimientoIA_DejaElConsentimientoEnFalsoYRegistraLaRevocacion()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        paciente.RegistrarConsentimientoIA(new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc), Guid.NewGuid());
        var fechaRevocacion = new DateTime(2026, 4, 5, 6, 7, 8, DateTimeKind.Utc);
        var usuarioQueRevoca = Guid.NewGuid();

        paciente.RevocarConsentimientoIA(fechaRevocacion, usuarioQueRevoca);

        Assert.False(paciente.ConsentimientoIA);
        Assert.Equal(fechaRevocacion, paciente.FechaConsentimientoIA);
        Assert.Equal(usuarioQueRevoca, paciente.RegistradoPorUsuarioId);
    }

    [Fact]
    public void RegistrarConsentimientoIA_SePuedeVolverARegistrar()
    {
        // Es idempotente: actualiza la fecha y el usuario.
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        paciente.RegistrarConsentimientoIA(new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Utc), Guid.NewGuid());
        var fechaNueva = new DateTime(2026, 5, 6, 0, 0, 0, DateTimeKind.Utc);
        var usuarioNuevo = Guid.NewGuid();

        paciente.RegistrarConsentimientoIA(fechaNueva, usuarioNuevo);

        Assert.True(paciente.ConsentimientoIA);
        Assert.Equal(fechaNueva, paciente.FechaConsentimientoIA);
        Assert.Equal(usuarioNuevo, paciente.RegistradoPorUsuarioId);
    }

    [Fact]
    public void RegistrarConsentimientoIA_SinFecha_LanzaYNoCambiaNada()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);

        Assert.Throws<DatoInvalidoException>(() => paciente.RegistrarConsentimientoIA(default, Guid.NewGuid()));

        Assert.False(paciente.ConsentimientoIA);
        Assert.Null(paciente.FechaConsentimientoIA);
    }

    [Fact]
    public void RegistrarConsentimientoIA_SinUsuario_LanzaYNoCambiaNada()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);

        Assert.Throws<DatoInvalidoException>(() => paciente.RegistrarConsentimientoIA(DateTime.UtcNow, Guid.Empty));

        Assert.False(paciente.ConsentimientoIA);
        Assert.Null(paciente.FechaConsentimientoIA);
    }

    [Fact]
    public void RevocarConsentimientoIA_SinFecha_LanzaYNoCambiaNada()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana López", 25, _salaId);
        var usuario = Guid.NewGuid();
        paciente.RegistrarConsentimientoIA(new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Utc), usuario);

        Assert.Throws<DatoInvalidoException>(() => paciente.RevocarConsentimientoIA(default, Guid.NewGuid()));

        Assert.True(paciente.ConsentimientoIA);
        Assert.Equal(usuario, paciente.RegistradoPorUsuarioId);
    }
}
