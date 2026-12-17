using KHelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Chamado> Chamados => Set<Chamado>();
    public DbSet<InteracaoChamado> InteracoesChamados => Set<InteracaoChamado>();
    public DbSet<ConversaDireta> ConversasDiretas => Set<ConversaDireta>();
    public DbSet<MensagemDireta> MensagensDiretas => Set<MensagemDireta>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Usuario>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Chamado>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Solicitante).WithMany().HasForeignKey(x => x.SolicitanteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TecnicoResponsavel).WithMany().HasForeignKey(x => x.TecnicoResponsavelId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InteracaoChamado>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<Chamado>()
             .WithMany(c => c.Interacoes)
             .HasForeignKey(x => x.ChamadoId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Autor).WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConversaDireta>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Usuario1).WithMany().HasForeignKey(x => x.Usuario1Id).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Usuario2).WithMany().HasForeignKey(x => x.Usuario2Id).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MensagemDireta>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<ConversaDireta>()
             .WithMany(c => c.Mensagens)
             .HasForeignKey(x => x.ConversaId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Remetente).WithMany().HasForeignKey(x => x.RemetenteId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}