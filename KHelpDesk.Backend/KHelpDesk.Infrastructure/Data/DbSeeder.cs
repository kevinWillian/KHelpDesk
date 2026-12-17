using KHelpDesk.Domain.Entities;
using KHelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace KHelpDesk.Infrastructure.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        await context.Database.MigrateAsync();

        if (await context.Usuarios.AnyAsync()) return;

        var hashPadrao = BCrypt.Net.BCrypt.HashPassword("123456", 11);

        var admin = new Usuario("Carlos Admin", "admin@khelpdesk.com", hashPadrao, "Infraestrutura TI", PerfilUsuario.Admin, "1001");
        var tecnico = new Usuario("Mariana Suporte", "tecnico@khelpdesk.com", hashPadrao, "Service Desk", PerfilUsuario.Tecnico, "1002");
        var cliente = new Usuario("João Silva", "cliente@khelpdesk.com", hashPadrao, "Financeiro", PerfilUsuario.Cliente, "2010");

        context.Usuarios.AddRange(admin, tecnico, cliente);
        await context.SaveChangesAsync();
    }
}