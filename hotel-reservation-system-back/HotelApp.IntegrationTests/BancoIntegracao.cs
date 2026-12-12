using HotelApp.Domain;
using HotelApp.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelApp.IntegrationTests;

internal static class BancoIntegracao
{
    public const string Colecao = "PostgreSQL";

    public static async Task<DbContextOptions<AppDbContext>> PrepararBancoAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("HOTELAPP_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Configure HOTELAPP_TEST_CONNECTION");

        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(conexao)
            .Options;

        await using var contexto = new AppDbContext(opcoes);
        await contexto.Database.MigrateAsync();

        Assert.NotEmpty(await contexto.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await contexto.Database.GetPendingMigrationsAsync());

        return opcoes;
    }

    public static async Task<Hotel> CriarHotelAsync(AppDbContext contexto)
    {
        var documento = Random.Shared.NextInt64(10_000_000_000_000, 100_000_000_000_000).ToString();
        var hotel = new Hotel("Hotel de Integração", documento, "America/Sao_Paulo");

        contexto.Hoteis.Add(hotel);
        await contexto.SaveChangesAsync();

        return hotel;
    }

    public static async Task<CategoriaQuarto> CriarCategoriaAsync(AppDbContext contexto, int hotelId, string nome)
    {
        var categoria = new CategoriaQuarto(hotelId, nome, null, 2, 2);
        contexto.CategoriaQuartos.Add(categoria);
        await contexto.SaveChangesAsync();

        return categoria;
    }
}
