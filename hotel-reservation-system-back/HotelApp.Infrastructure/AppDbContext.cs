namespace HotelApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using HotelApp.Domain;

public class AppDbContext : DbContext
{
    public DbSet <Reserva> Reservas { get; set; }
    public DbSet <Quarto> Quartos { get; set; }
    public DbSet <ContaReserva> ContaReserva { get; set; }
    public DbSet <LancamentoConta> LancamentoConta { get; set; }
    public DbSet <Usuario> Usuario { get; set; }
    public DbSet <Hotel> Hoteis { get; set; }
    public DbSet<Hospede> Hospedes { get; set; }
    public DbSet<ReservaHospede> ReservaHospedes { get; set; }
    public DbSet<CategoriaQuarto> CategoriaQuartos { get; set; }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quarto>()
            .HasIndex(q => new { q.HotelId, q.Numero})
            .IsUnique();

        modelBuilder.Entity<Usuario>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<Hotel>()
            .HasIndex(h => h.Documento)
            .IsUnique();

        modelBuilder.Entity<Usuario>()
            .HasOne<Hotel>()
            .WithMany() 
            .HasForeignKey(u => u.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Quarto>()
            .HasOne<CategoriaQuarto>()
            .WithMany()
            .HasForeignKey(q => new 
            { 
                q.HotelId, 
                q.CategoriaQuartoId 
            })
            .HasPrincipalKey(c => new 
            { 
                c.HotelId,
                c.Id
                
            })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Quarto>()
            .HasOne<Hotel>()
            .WithMany()
            .HasForeignKey(q => q.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reserva>()
            .HasOne<Hotel>()
            .WithMany()
            .HasForeignKey(r => r.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reserva>()
            .Property(r => r.Observacao)
            .HasMaxLength(Reserva.TamanhoMaximoObservacao);

        modelBuilder.Entity<Reserva>()
            .HasIndex(r => new
            {
                r.HotelId,
                r.ChaveIdempotencia
            })
            .IsUnique()
            .HasFilter("\"ChaveIdempotencia\" IS NOT NULL");

        modelBuilder.Entity<LancamentoConta>()
            .HasIndex(r => new
            {
                r.ContaReservaId,
                r.ChaveIdempotencia
            })
            .IsUnique()
            .HasFilter("\"ChaveIdempotencia\" IS NOT NULL");

        modelBuilder.Entity<Hospede>(entity =>
        {
            entity.Property(hospede => hospede.Nome)
            .HasMaxLength(150)
            .IsRequired();

            entity.Property(hospede => hospede.Documento)
            .HasMaxLength(30)
            .IsRequired();

            entity.Property(hospede => hospede.Email)
            .HasMaxLength(254);

            entity.Property(hospede => hospede.Telefone)
            .HasMaxLength(20);

            entity.HasIndex(hospede => new
            {
                hospede.HotelId,
                hospede.TipoDocumento,
                hospede.Documento
            }).IsUnique();

            entity.HasOne<Hotel>()
            .WithMany()
            .HasForeignKey(hospede => hospede.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        });

        modelBuilder.Entity<ReservaHospede>(entity =>
        {
            entity.HasKey(reservaHospede => new {reservaHospede.ReservaId, reservaHospede.HospedeId});

            entity.HasOne<Reserva>()
            .WithMany(reserva => reserva.Hospedes)
            .HasForeignKey(reservaHospede => reservaHospede.ReservaId)
            .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<Hospede>()
            .WithMany()
            .HasForeignKey(reservaHospede => reservaHospede.HospedeId)
            .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Hotel>()
            .WithMany()
            .HasForeignKey(reservaHospede => reservaHospede.HotelId)
            .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reserva>()
        .Navigation(reserva => reserva.Hospedes)
        .UsePropertyAccessMode(PropertyAccessMode.Field);

        modelBuilder.Entity<CategoriaQuarto>(entity =>
        {
            entity.Property(categoria => categoria.Nome)
            .HasMaxLength(CategoriaQuarto.TamanhoMaximoNome)
            .IsRequired();

            entity.Property(categoria => categoria.Descricao)
            .HasMaxLength(CategoriaQuarto.TamanhoMaximoDescricao);

            entity.HasIndex(categoria => new
            {
                categoria.HotelId, categoria.Nome
            }).IsUnique();

            entity.HasOne<Hotel>().WithMany()
            .HasForeignKey(categoria => categoria.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable("CategoriaQuartos", tabela =>
            {
                tabela.HasCheckConstraint("CK_CategoriaQuartos_CapacidadeFisica", "\"CapacidadeFisica\" > 0");

                tabela.HasCheckConstraint("CK_CategoriaQuartos_LimiteComercial",
                "\"LimiteComercial\" > 0 AND \"LimiteComercial\" <= \"CapacidadeFisica\"");
            });
        });
    }

}
