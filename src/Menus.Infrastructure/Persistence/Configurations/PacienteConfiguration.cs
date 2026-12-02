using Menus.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Menus.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapea <see cref="Paciente"/> a la tabla <c>pacientes</c>, con su sala y las dietas en las que está
/// inscripto.
/// </summary>
internal sealed class PacienteConfiguration : IEntityTypeConfiguration<Paciente>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Paciente> builder)
    {
        // RD-07: nombre no vacío; RD-06: edad mayor o igual que cero
        builder.ToTable("pacientes", t =>
        {
            t.HasCheckConstraint("ck_pacientes_r6_15_nombre", "btrim(nombre) <> ''");
            t.HasCheckConstraint("ck_pacientes_r6_14_edad", "edad >= 0");

            // #334: el consentimiento se registra completo (fecha y usuario) o no se registra; por defecto es «no».
            t.HasCheckConstraint(
                "ck_pacientes_consentimiento_ia_coherente",
                "(fecha_consentimiento_ia IS NULL AND registrado_por_usuario_id IS NULL AND consentimiento_ia = false)"
                + " OR (fecha_consentimiento_ia IS NOT NULL AND registrado_por_usuario_id IS NOT NULL)");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");

        builder.Property(p => p.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(p => p.Edad)
            .HasColumnName("edad")
            .IsRequired();

        builder.Property(p => p.SalaId).HasColumnName("sala_id");

        builder.Property(p => p.ConsentimientoIA)
            .HasColumnName("consentimiento_ia")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(p => p.FechaConsentimientoIA)
            .HasColumnName("fecha_consentimiento_ia");

        builder.Property(p => p.RegistradoPorUsuarioId)
            .HasColumnName("registrado_por_usuario_id");

        builder.HasOne<Sala>()
            .WithMany()
            .HasForeignKey(p => p.SalaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(p => p.RegistradoPorUsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        // Inscribe: Paciente → PacienteDieta (Restrict: no se elimina un paciente con inscripciones, RX-02)
        builder.HasMany(p => p.Dietas)
            .WithOne()
            .HasForeignKey(pd => pd.PacienteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
