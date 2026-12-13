using Menus.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Menus.Infrastructure.Persistence.Configurations;

/// <summary>Mapea <see cref="Comunicado"/> a la tabla <c>comunicados</c> (#513).</summary>
internal sealed class ComunicadoConfiguration : IEntityTypeConfiguration<Comunicado>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Comunicado> builder)
    {
        builder.ToTable("comunicados", t =>
        {
            t.HasCheckConstraint("ck_comunicados_titulo_no_vacio", "btrim(titulo) <> ''");
            t.HasCheckConstraint("ck_comunicados_texto_no_vacio", "btrim(texto) <> ''");
            t.HasCheckConstraint("ck_comunicados_destinatario_valido", "destinatario IN ('Todos', 'Personal', 'Pacientes')");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");

        builder.Property(c => c.Titulo)
            .HasColumnName("titulo")
            .HasMaxLength(Comunicado.TituloMaximo)
            .IsRequired();

        builder.Property(c => c.Texto)
            .HasColumnName("texto")
            .HasMaxLength(Comunicado.TextoMaximo)
            .IsRequired();

        builder.Property(c => c.Destinatario)
            .HasColumnName("destinatario")
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(c => c.PublicadoPor).HasColumnName("publicado_por");

        // Ordenar por fecha de publicación es la consulta habitual del inicio (3 más recientes): índice para soportarla.
        builder.HasIndex(c => c.FechaPublicacion).HasDatabaseName("IX_comunicados_fecha_publicacion");

        builder.Property(c => c.FechaPublicacion)
            .HasColumnName("fecha_publicacion")
            .HasColumnType("timestamp with time zone");

        builder.Property(c => c.FechaRetiro)
            .HasColumnName("fecha_retiro")
            .HasColumnType("timestamp with time zone");

        builder.Ignore(c => c.EstaVigente);

        // Quien publica es un usuario de la aplicación; no se puede borrar mientras tenga comunicados.
        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(c => c.PublicadoPor)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
