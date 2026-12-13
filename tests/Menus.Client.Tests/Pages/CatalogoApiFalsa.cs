using System.Net;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Falso de <see cref="INomencladoresApi"/> y demás contratos de recurso para las pruebas bUnit de las páginas del catálogo (issue #65): datos fijos
/// configurables y errores inyectables, sin levantar servidor.
/// </summary>
internal sealed class CatalogoApiFalsa : INomencladoresApi, IDietasApi, IRestriccionesApi, IAlimentosApi, IPlatosApi, IFichasNutricionalesApi
{
    public static readonly Guid Grupo = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid Tipo = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid Nivel = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid AlimentoId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid PlatoId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid DietaId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    public static readonly Guid Restriccion = Guid.Parse("77777777-7777-7777-7777-777777777777");
    public static readonly Guid Programa = Guid.Parse("88888888-8888-8888-8888-888888888888");
    public static readonly Guid Especialidad = Guid.Parse("99999999-9999-9999-9999-999999999999");

    /// <summary>Nutricionista que describió los ítems de este falso (RS-02).</summary>
    public static readonly Guid Descriptor = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

    public List<Nomenclador> Grupos { get; set; } = [new(Grupo, "Cereales")];
    public List<Nomenclador> Tipos { get; set; } = [new(Tipo, "Plato fuerte")];
    public List<Nomenclador> Niveles { get; set; } = [new(Nivel, "Medio")];
    public List<Nomenclador> Restricciones { get; set; } = [new(Restriccion, "Sin gluten")];
    public List<Nomenclador> Programas { get; set; } = [new(Programa, "Atención primaria")];
    public List<Nomenclador> Especialidades { get; set; } = [new(Especialidad, "Nutrición clínica")];
    public List<Alimento> Alimentos { get; set; } = [new(AlimentoId, "Avena", Grupo, Tipo, Nivel, Descriptor)];
    /// <summary>Si es verdadero, el listado de alimentos devuelve solo la página pedida, como la API.</summary>
    public bool PaginarAlimentos { get; set; }

    /// <summary>Si es verdadero, el listado de platos devuelve solo la página pedida, como la API.</summary>
    public bool PaginarPlatos { get; set; }

    /// <summary>Si es verdadero, eliminar quita el ítem del listado, como la API.</summary>
    public bool EliminarDelListado { get; set; }

    /// <summary>Totales que declaran los listados; por defecto coinciden con los datos devueltos.</summary>
    public int? TotalAlimentos { get; set; }
    public int? TotalPlatos { get; set; }
    public int? TotalDietas { get; set; }

    // Si se asignan, el listado espera a que se completen: sirven para comprobar que la tabla no desaparece (#519).
    public TaskCompletionSource? PausaAlListarAlimentos { get; set; }
    public TaskCompletionSource? PausaAlListarPlatos { get; set; }

    public List<Plato> Platos { get; set; } = [new(PlatoId, "Avena con leche", Grupo, Tipo, Nivel, Descriptor, 2)];
    public List<Dieta> Dietas { get; set; } = [new(DietaId, "Dieta basal", Programa, 1, 1)];
    public PlatoDetalle PlatoDetalle { get; set; } = new(PlatoId, "Avena con leche", Grupo, Tipo, Nivel, Descriptor, [new(AlimentoId, "Avena", 100m)]);
    public Alimento Alimento { get; set; } = new(AlimentoId, "Avena", Grupo, Tipo, Nivel, Descriptor);
    public DietaDetalle DietaDetalle { get; set; } = new(DietaId, "Dieta basal", Programa, [new(Grupo, TipoCobertura.Requerido)], [Restriccion]);
    public Guid IdCreado { get; set; } = Guid.NewGuid();

    // Admite también un fallo de conexión (HttpRequestException), no solo un error de la API.
    public Exception? ErrorAlCargarNomencladores { get; set; }
    public ApiException? ErrorAlCargarAlimento { get; set; }
    public ApiException? ErrorAlCargarPlato { get; set; }
    public ApiException? ErrorAlGuardar { get; set; }
    public ApiException? ErrorAlEliminar { get; set; }
    public ApiException? ErrorAlAgregarIngrediente { get; set; }
    public ApiException? ErrorAlQuitarIngrediente { get; set; }
    public Exception? ErrorAlCargarDieta { get; set; }
    public Exception? ErrorDeConexion { get; set; }
    public ApiException? ErrorAlGuardarDieta { get; set; }
    public ApiException? ErrorAlEliminarDieta { get; set; }

    public ClasificacionFormulario? UltimaClasificacionCreada { get; private set; }
    public (Guid Id, ClasificacionFormulario Formulario)? UltimaActualizacion { get; private set; }
    public Guid? UltimoEliminado { get; private set; }
    public int Eliminaciones { get; private set; }
    public TaskCompletionSource? PausaAlEliminar { get; set; }
    public IReadOnlyList<IngredienteFormulario>? UltimosIngredientesCreados { get; private set; }

    // Ficha nutricional (#394).
    public FichaNutricional? FichaAlimento { get; set; }
    public FichaNutricional? FichaPlato { get; set; }
    public ApiException? ErrorAlCargarFichaAlimento { get; set; }
    public ApiException? ErrorAlCargarFichaPlato { get; set; }
    public ApiException? ErrorAlGuardarFichaAlimento { get; set; }
    public ApiException? ErrorAlGuardarFichaPlato { get; set; }
    /// <summary>Si se indica, el guardado de la ficha de un alimento no termina hasta que se complete.</summary>
    public TaskCompletionSource? PausaAlGuardarFicha { get; set; }
    public int GuardadosDeFicha { get; private set; }
    public (Guid Id, FichaNutricional Ficha)? UltimaFichaAlimentoGuardada { get; private set; }
    public (Guid Id, FichaNutricional Ficha)? UltimaFichaPlatoGuardada { get; private set; }
    public Guid? UltimoIdDeFichaAlimentoCargada { get; private set; }
    public Guid? UltimoIdDeFichaPlatoCargada { get; private set; }

    // Guarda (AlimentoId, Cantidad) copiados, no la instancia de IngredienteFormulario: la página reutiliza y
    // reinicia ese mismo objeto después de llamar aquí, así que guardar la referencia vería el valor ya reseteado.
    public (Guid PlatoId, Guid AlimentoId, decimal Cantidad)? UltimoIngredienteAgregado { get; private set; }
    public (Guid PlatoId, Guid AlimentoId)? UltimoIngredienteQuitado { get; private set; }
    public (Guid? Grupo, Guid? Tipo, Guid? Nivel, int Page, int Size)? UltimaConsultaAlimentos { get; private set; }
    public (Guid? Grupo, Guid? Tipo, Guid? Nivel, int Page, int Size)? UltimaConsultaPlatos { get; private set; }
    public (Guid? Programa, int Page, int Size)? UltimaConsultaDietas { get; private set; }
    public List<int> TamanosDeConsultaDietas { get; } = [];

    // Si se asigna, el listado de dietas espera a que se complete: sirve para ver el estado de carga.
    public TaskCompletionSource? PausaAlListarDietas { get; set; }
    public (Guid DietaId, Guid GrupoId, TipoCobertura Tipo)? UltimoGrupoDeDietaAgregado { get; private set; }
    public (Guid DietaId, Guid GrupoId)? UltimoGrupoDeDietaQuitado { get; private set; }
    public (Guid DietaId, Guid RestriccionId)? UltimaRestriccionAgregada { get; private set; }
    public (Guid DietaId, Guid RestriccionId)? UltimaRestriccionQuitada { get; private set; }
    public (TipoDeNomenclador Tipo, string Nombre)? UltimoNomencladorCreado { get; private set; }
    public (TipoDeNomenclador Tipo, Guid Id)? UltimoNomencladorEliminado { get; private set; }

    // Alta, edición y baja de dietas, y grupos excluidos de las restricciones (#425).
    public Exception? ErrorAlCrearDieta { get; set; }
    public ApiException? ErrorAlDarDeBajaDieta { get; set; }
    public Exception? ErrorAlExcluir { get; set; }
    public TaskCompletionSource? PausaAlCrearDieta { get; set; }
    public TaskCompletionSource? PausaAlActualizarDieta { get; set; }
    public TaskCompletionSource? PausaAlDarDeBaja { get; set; }
    public int DietasCreadas { get; private set; }
    public int DietasActualizadas { get; private set; }
    public int DietasDadasDeBaja { get; private set; }
    public (string Nombre, Guid Programa, IReadOnlyList<(Guid Grupo, TipoCobertura Tipo)> Grupos, IReadOnlyList<Guid> Restricciones)? UltimaDietaCreada { get; private set; }
    public (Guid Id, string Nombre, Guid Programa)? UltimaDietaActualizada { get; private set; }
    public Guid? UltimaDietaDadaDeBaja { get; private set; }
    public Dictionary<Guid, List<Nomenclador>> Exclusiones { get; } = [];
    public (Guid Restriccion, Guid Grupo)? UltimaExclusion { get; private set; }
    public (Guid Restriccion, Guid Grupo)? UltimaExclusionQuitada { get; private set; }

    // Disponibilidad calórica de la dieta (R1, #395).
    public static readonly Guid NivelBajo = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid NivelMedio = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    public static readonly Guid NivelAlto = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");

    public DisponibilidadCalorica Disponibilidad { get; set; } = new(DietaId,
    [
        new(NivelBajo, "Bajo", 20, 6),
        new(NivelMedio, "Medio", 14, 3),
        new(NivelAlto, "Alto", 7, 1),
    ]);

    public Exception? ErrorAlCargarDisponibilidad { get; set; }
    public TaskCompletionSource? PausaAlCargarDisponibilidad { get; set; }
    public List<Guid> ConsultasDeDisponibilidad { get; } = [];
    public int DisponibilidadesEntregadas { get; private set; }

    public async Task<Guid> CrearDietaAsync(DietaFormulario dieta, CancellationToken ct = default)
    {
        DietasCreadas++;
        UltimaDietaCreada = (dieta.Nombre, dieta.ProgramaAtencionId,
            [.. dieta.Grupos.Select(g => (g.GrupoNutricionalId, g.Tipo))], [.. dieta.Restricciones]);
        if (PausaAlCrearDieta is not null)
        {
            await PausaAlCrearDieta.Task;
        }

        return await Resultado(ErrorAlCrearDieta, IdCreado);
    }

    public async Task ActualizarDietaAsync(Guid id, DatosDeDietaFormulario dieta, CancellationToken ct = default)
    {
        DietasActualizadas++;
        UltimaDietaActualizada = (id, dieta.Nombre, dieta.ProgramaAtencionId);
        if (PausaAlActualizarDieta is not null)
        {
            await PausaAlActualizarDieta.Task;
        }

        DietaDetalle = DietaDetalle with { Nombre = dieta.Nombre, ProgramaAtencionId = dieta.ProgramaAtencionId };
        await Resultado(ErrorAlGuardarDieta);
    }

    public async Task EliminarDietaAsync(Guid id, CancellationToken ct = default)
    {
        DietasDadasDeBaja++;
        UltimaDietaDadaDeBaja = id;
        if (PausaAlDarDeBaja is not null)
        {
            await PausaAlDarDeBaja.Task;
        }

        await Resultado(ErrorAlDarDeBajaDieta);
    }

    public Task<RestriccionAlimentariaDetalle> ObtenerRestriccionAsync(Guid id, CancellationToken ct = default)
        => Resultado(ErrorAlCargarNomencladores as ApiException, new RestriccionAlimentariaDetalle(
            id, Restricciones.First(r => r.Id == id).Nombre, [.. Exclusiones.GetValueOrDefault(id, [])]));

    public Task ExcluirGrupoAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
    {
        UltimaExclusion = (restriccionId, grupoId);
        if (ErrorAlExcluir is not null)
        {
            return Task.FromException(ErrorAlExcluir);
        }

        if (!Exclusiones.TryGetValue(restriccionId, out var lista))
        {
            Exclusiones[restriccionId] = lista = [];
        }

        lista.Add(Grupos.First(g => g.Id == grupoId));
        return Task.CompletedTask;
    }

    public Task QuitarExclusionAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
    {
        UltimaExclusionQuitada = (restriccionId, grupoId);
        Exclusiones.GetValueOrDefault(restriccionId)?.RemoveAll(g => g.Id == grupoId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Nomenclador>> ListarGruposAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Grupos]);

    public Task<IReadOnlyList<Nomenclador>> ListarRestriccionesAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Restricciones]);

    public Task<IReadOnlyList<Nomenclador>> ListarProgramasAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Programas]);

    public Task<IReadOnlyList<Nomenclador>> ListarEspecialidadesAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Especialidades]);

    public Task<IReadOnlyList<Nomenclador>> ListarTiposPreparacionAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Tipos]);

    public Task<IReadOnlyList<Nomenclador>> ListarNivelesCaloricosAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Nomenclador>>(ErrorAlCargarNomencladores, [.. Niveles]);

    public Task<Guid> CrearNomencladorAsync(TipoDeNomenclador tipo, NomencladorFormulario formulario, CancellationToken ct = default)
    {
        UltimoNomencladorCreado = (tipo, formulario.Nombre);
        return Resultado(ErrorAlGuardar, IdCreado);
    }

    public Task EliminarNomencladorAsync(TipoDeNomenclador tipo, Guid id, CancellationToken ct = default)
    {
        UltimoNomencladorEliminado = (tipo, id);
        return Resultado(ErrorAlEliminar);
    }

    public async Task<Pagina<Dieta>> ListarDietasAsync(Guid? programa, int page, int size, CancellationToken ct = default)
    {
        UltimaConsultaDietas = (programa, page, size);
        TamanosDeConsultaDietas.Add(size);
        if (PausaAlListarDietas is not null)
        {
            await PausaAlListarDietas.Task;
        }

        return await Resultado(ErrorAlCargarDieta, new Pagina<Dieta>([.. Dietas], TotalDietas ?? Dietas.Count, page, size));
    }

    public Task<IReadOnlyList<Dieta>> ListarTodasLasDietasAsync(CancellationToken ct = default)
        => ListarTodasLasDietasPausado();

    public TaskCompletionSource? PausaAlListarTodasLasDietas { get; set; }

    private async Task<IReadOnlyList<Dieta>> ListarTodasLasDietasPausado()
    {
        if (PausaAlListarTodasLasDietas is not null)
        {
            await PausaAlListarTodasLasDietas.Task;
        }

        return await Resultado<IReadOnlyList<Dieta>>(ErrorDeConexion ?? ErrorAlCargarDieta, [.. Dietas]);
    }

    public Task<DietaDetalle> ObtenerDietaAsync(Guid id, CancellationToken ct = default)
        => Resultado(ErrorAlCargarDieta, DietaDetalle);

    public async Task<DisponibilidadCalorica> ObtenerDisponibilidadCaloricaAsync(Guid dietaId, CancellationToken ct = default)
    {
        ConsultasDeDisponibilidad.Add(dietaId);
        if (PausaAlCargarDisponibilidad is not null)
        {
            await PausaAlCargarDisponibilidad.Task;
        }

        var disponibilidad = await Resultado(ErrorAlCargarDisponibilidad, Disponibilidad with { DietaId = dietaId });
        DisponibilidadesEntregadas++;
        return disponibilidad;
    }

    public Task AgregarGrupoDietaAsync(Guid dietaId, GrupoCubiertoFormulario grupo, CancellationToken ct = default)
    {
        UltimoGrupoDeDietaAgregado = (dietaId, grupo.GrupoNutricionalId, grupo.Tipo);
        return Resultado(ErrorAlGuardarDieta);
    }

    public Task QuitarGrupoDietaAsync(Guid dietaId, Guid grupoId, CancellationToken ct = default)
    {
        UltimoGrupoDeDietaQuitado = (dietaId, grupoId);
        return Resultado(ErrorAlEliminarDieta);
    }

    public Task AgregarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
    {
        UltimaRestriccionAgregada = (dietaId, restriccionId);
        return Resultado(ErrorAlGuardarDieta);
    }

    public Task QuitarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
    {
        UltimaRestriccionQuitada = (dietaId, restriccionId);
        return Resultado(ErrorAlEliminarDieta);
    }

    public async Task<Pagina<Alimento>> ListarAlimentosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
    {
        UltimaConsultaAlimentos = (grupo, tipo, nivel, page, size);
        if (PausaAlListarAlimentos is not null)
        {
            await PausaAlListarAlimentos.Task;
        }

        if (ErrorDeConexion is not null)
        {
            throw ErrorDeConexion;
        }

        return await Resultado(ErrorAlCargarAlimento, new Pagina<Alimento>(
            PaginarAlimentos ? [.. Alimentos.Skip((page - 1) * size).Take(size)] : [.. Alimentos],
            TotalAlimentos ?? Alimentos.Count, page, size));
    }

    public Task<IReadOnlyList<Alimento>> ListarTodosLosAlimentosAsync(CancellationToken ct = default)
        => Resultado<IReadOnlyList<Alimento>>(ErrorAlCargarAlimento, [.. Alimentos]);

    public Task<Alimento> ObtenerAlimentoAsync(Guid id, CancellationToken ct = default)
        => Resultado(ErrorAlCargarAlimento, Alimento);

    public Task<Guid> CrearAlimentoAsync(ClasificacionFormulario alimento, CancellationToken ct = default)
    {
        UltimaClasificacionCreada = alimento;
        return Resultado(ErrorAlGuardar, IdCreado);
    }

    public Task ActualizarAlimentoAsync(Guid id, ClasificacionFormulario alimento, CancellationToken ct = default)
    {
        UltimaActualizacion = (id, alimento);
        return Resultado(ErrorAlGuardar);
    }

    public async Task EliminarAlimentoAsync(Guid id, CancellationToken ct = default)
    {
        UltimoEliminado = id;
        Eliminaciones++;
        if (PausaAlEliminar is not null)
        {
            await PausaAlEliminar.Task;
        }

        await Resultado(ErrorAlEliminar);
        if (EliminarDelListado)
        {
            Alimentos.RemoveAll(a => a.Id == id);
        }
    }

    public async Task<Pagina<Plato>> ListarPlatosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
    {
        UltimaConsultaPlatos = (grupo, tipo, nivel, page, size);
        if (PausaAlListarPlatos is not null)
        {
            await PausaAlListarPlatos.Task;
        }

        IReadOnlyList<Plato> pagina = PaginarPlatos ? [.. Platos.Skip((page - 1) * size).Take(size)] : [.. Platos];
        return await Resultado(ErrorAlCargarPlato, new Pagina<Plato>(pagina, TotalPlatos ?? Platos.Count, page, size));
    }

    public Task<PlatoDetalle> ObtenerPlatoAsync(Guid id, CancellationToken ct = default)
        => Resultado(ErrorAlCargarPlato, PlatoDetalle);

    public Task<Guid> CrearPlatoAsync(ClasificacionFormulario plato, IReadOnlyList<IngredienteFormulario> ingredientes, CancellationToken ct = default)
    {
        UltimaClasificacionCreada = plato;
        UltimosIngredientesCreados = ingredientes;
        return Resultado(ErrorAlGuardar, IdCreado);
    }

    public Task ActualizarPlatoAsync(Guid id, ClasificacionFormulario plato, CancellationToken ct = default)
    {
        UltimaActualizacion = (id, plato);
        return Resultado(ErrorAlGuardar);
    }

    public async Task EliminarPlatoAsync(Guid id, CancellationToken ct = default)
    {
        UltimoEliminado = id;
        Eliminaciones++;
        if (PausaAlEliminar is not null)
        {
            await PausaAlEliminar.Task;
        }

        await Resultado(ErrorAlEliminar);
        if (EliminarDelListado)
        {
            Platos.RemoveAll(p => p.Id == id);
        }
    }

    public Task AgregarIngredienteAsync(Guid platoId, IngredienteFormulario ingrediente, CancellationToken ct = default)
    {
        UltimoIngredienteAgregado = (platoId, ingrediente.AlimentoId, ingrediente.Cantidad);
        return Resultado(ErrorAlAgregarIngrediente);
    }

    public Task QuitarIngredienteAsync(Guid platoId, Guid alimentoId, CancellationToken ct = default)
    {
        UltimoIngredienteQuitado = (platoId, alimentoId);
        return Resultado(ErrorAlQuitarIngrediente);
    }

    public Task<FichaNutricional?> ObtenerFichaAlimentoAsync(Guid id, CancellationToken ct = default)
    {
        UltimoIdDeFichaAlimentoCargada = id;
        if (ErrorAlCargarFichaAlimento is not null)
        {
            return Task.FromException<FichaNutricional?>(ErrorAlCargarFichaAlimento);
        }

        return Resultado(ErrorAlCargarFichaAlimento, FichaAlimento);
    }

    public Task<FichaNutricional?> ObtenerFichaPlatoAsync(Guid id, CancellationToken ct = default)
    {
        UltimoIdDeFichaPlatoCargada = id;
        if (ErrorAlCargarFichaPlato is not null)
        {
            return Task.FromException<FichaNutricional?>(ErrorAlCargarFichaPlato);
        }

        return Resultado(ErrorAlCargarFichaPlato, FichaPlato);
    }

    public Task<FichaNutricional> GuardarFichaAlimentoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
    {
        UltimaFichaAlimentoGuardada = (id, ficha);
        if (ErrorAlGuardarFichaAlimento is not null)
        {
            return Task.FromException<FichaNutricional>(ErrorAlGuardarFichaAlimento);
        }

        FichaAlimento = ficha;
        GuardadosDeFicha++;
        return PausaAlGuardarFicha is { } pausa ? TrasLaPausaAsync(pausa, ficha) : Resultado(ErrorAlGuardarFichaAlimento, ficha);
    }

    private static async Task<FichaNutricional> TrasLaPausaAsync(TaskCompletionSource pausa, FichaNutricional ficha)
    {
        await pausa.Task;
        return ficha;
    }

    public Task<FichaNutricional> GuardarFichaPlatoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
    {
        UltimaFichaPlatoGuardada = (id, ficha);
        if (ErrorAlGuardarFichaPlato is not null)
        {
            return Task.FromException<FichaNutricional>(ErrorAlGuardarFichaPlato);
        }

        FichaPlato = ficha;
        return Resultado(ErrorAlGuardarFichaPlato, ficha);
    }

    // Cede el hilo de verdad (en vez de Task.FromResult) para que las páginas pasen por su estado "cargando":
    // con una tarea ya completada, el await no suspende y ese renglón intermedio nunca se alcanza a renderizar.
    private static async Task<T> Resultado<T>(Exception? error, T valor)
    {
        await Task.Yield();
        if (error is not null)
        {
            throw error;
        }

        return valor;
    }

    private static async Task Resultado(Exception? error)
    {
        await Task.Yield();
        if (error is not null)
        {
            throw error;
        }
    }
}

/// <summary>Un <see cref="ApiException"/> cualquiera, para las pruebas que solo necesitan que algo falle.</summary>
internal static class ErrorDePrueba
{
    public static ApiException Conflicto(string mensaje) => new(HttpStatusCode.Conflict, mensaje);
}
