using Menus.Domain.Entidades;
using Menus.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Menus.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapea <see cref="Revalorizacion"/> a la tabla <c>revalorizaciones</c>: la valoración que se
/// revisa, el nutricionista que la ejecuta y la valoración que genera.
/// </summary>
internal sealed class RevalorizacionConfiguration : IEntityTypeConfiguration<Revalorizacion>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Revalorizacion> builder)
    {
        // Sin el paciente solicitante: se deduce de la valoración revisada (RS-09), y guardarlo dejaba la tabla
        // fuera de la 3FN por una dependencia transitiva (#12, §2.3; revisión del 19/10).
        builder.ToTable("revalorizaciones", t =>
        {
            t.HasCheckConstraint(
                "ck_revalorizaciones_generada_distinta_de_revisada",
                "valoracion_generada_id IS NULL OR valoracion_generada_id <> valoracion_revisada_id");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id");

        builder.Property(r => r.FechaSolicitud)
            .HasColumnName("fecha_solicitud")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(r => r.NutricionistaId).HasColumnName("nutricionista_id");
        builder.Property(r => r.ValoracionRevisadaId).HasColumnName("valoracion_revisada_id");
        builder.Property(r => r.ValoracionGeneradaId).HasColumnName("valoracion_generada_id");

        builder.HasOne<Nutricionista>()
            .WithMany()
            .HasForeignKey(r => r.NutricionistaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Revalora: una valoración puede revisarse varias veces
        builder.HasOne<ValoracionNutricional>()
            .WithMany()
            .HasForeignKey(r => r.ValoracionRevisadaId)
            .OnDelete(DeleteBehavior.Restrict);

        // El índice de la FK, explícito: el parcial de abajo es de la misma columna y EF lo daría por cubierto, pero no
        // incluye las atendidas.
        builder.HasIndex(r => r.ValoracionRevisadaId, "IX_revalorizaciones_valoracion_revisada_id");

        // ...pero de a una: a lo sumo una pendiente por valoración (RS-20, #497). El índice es parcial, solo para las
        // pendientes, así que una vez atendida se puede pedir otra. Cubre dos solicitudes simultáneas, que pasan la
        // comprobación del caso de uso antes de guardar; el manejador de errores reconoce su nombre.
        builder.HasIndex(r => r.ValoracionRevisadaId, RevalorizacionRepository.IndicePendienteUnica)
            .IsUnique()
            .HasFilter("valoracion_generada_id IS NULL");

        // Genera: (0,1) en los dos lados, así que la FK es única y admite nulos (RK-11)
        builder.HasOne<ValoracionNutricional>()
            .WithOne()
            .HasForeignKey<Revalorizacion>(r => r.ValoracionGeneradaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
