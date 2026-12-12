using Menus.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Menus.Infrastructure.Persistence.Configurations;

/// <summary>Mapea <see cref="Sala"/> a la tabla <c>salas</c>.</summary>
internal sealed class SalaConfiguration : IEntityTypeConfiguration<Sala>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Sala> builder)
    {
        // RD-07: nombre no vacío
        builder.ToTable("salas", t =>
        {
            t.HasCheckConstraint("ck_salas_r6_15_nombre", "btrim(nombre) <> ''");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");

        builder.Property(s => s.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(100)
            .IsRequired();

        // #72: el nombre de la sala se comprueba como no duplicado en la aplicación (RegistrarSala y ActualizarSala:
        // trim + comparación sin distinguir mayúsculas). No hay `UNIQUE` en la base ni garantía transaccional entre
        // la comprobación y el guardado, así que bajo concurrencia podrían crearse dos salas con el mismo nombre;
        // la base solo exige nombre no vacío (ck_salas_r6_15_nombre) y, en nomencladores, RD-08 (#12, §6.1).
    }
}
