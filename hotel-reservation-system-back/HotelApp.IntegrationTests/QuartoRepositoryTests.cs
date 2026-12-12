using HotelApp.Domain;
using HotelApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static HotelApp.IntegrationTests.BancoIntegracao;

namespace HotelApp.IntegrationTests;

[Collection(Colecao)]
public class QuartoRepositoryTests
{
    private static readonly DateTime CheckIn = new(2030, 4, 10, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime CheckOut = CheckIn.AddDays(2);
    private static readonly DateOnly DataAtual = new(2030, 4, 1);

    [Theory]
    [InlineData(ReservaStatus.Confirmada, false)]
    [InlineData(ReservaStatus.CheckIn, false)]
    [InlineData(ReservaStatus.Cancelada, true)]
    [InlineData(ReservaStatus.CheckOut, true)]
    public async Task ListarDisponiveisAsync_Deve_Considerar_Status_De_Reserva_Sobreposta(
        ReservaStatus status, bool quartoDisponivel)
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);
        var hotel = await CriarHotelAsync(contexto);
        var categoria = await CriarCategoriaAsync(contexto, hotel.Id, "Standard");
        var quartoLivre = new Quarto("101", categoria.Id, hotel.Id);
        var quartoComReserva = new Quarto("102", categoria.Id, hotel.Id);
        contexto.Quartos.AddRange(quartoLivre, quartoComReserva);
        await contexto.SaveChangesAsync();

        var reserva = CriarReserva(quartoComReserva, CheckIn.AddDays(-1), CheckIn.AddDays(1));
        if (status == ReservaStatus.Cancelada)
        {
            reserva.Cancelar();
        }
        else if (status is ReservaStatus.CheckIn or ReservaStatus.CheckOut)
        {
            reserva.RealizarCheckIn(DateOnly.FromDateTime(reserva.CheckIn));
            if (status == ReservaStatus.CheckOut)
            {
                reserva.RealizarCheckOut(DateOnly.FromDateTime(reserva.CheckOut), false);
            }
        }

        await new ReservaRepository(contexto).AdicionarReservaAsync(reserva);

        var disponiveis = await new QuartoRepository(contexto)
            .ListarDisponiveisAsync(hotel.Id, categoria.Id, CheckIn, CheckOut);

        int[] esperados = quartoDisponivel ? [quartoLivre.Id, quartoComReserva.Id] : [quartoLivre.Id];
        Assert.Equal(esperados.OrderBy(id => id), disponiveis.Select(q => q.Id).OrderBy(id => id));
    }

    [Theory]
    [InlineData(-2, 0)]
    [InlineData(2, 4)]
    public async Task ListarDisponiveisAsync_Nao_Deve_Bloquear_Periodos_Contiguos(
        int inicioReserva, int fimReserva)
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);
        var hotel = await CriarHotelAsync(contexto);
        var categoria = await CriarCategoriaAsync(contexto, hotel.Id, "Standard");
        var quarto = new Quarto("101", categoria.Id, hotel.Id);
        contexto.Quartos.Add(quarto);
        await contexto.SaveChangesAsync();
        var reserva = CriarReserva(quarto, CheckIn.AddDays(inicioReserva), CheckIn.AddDays(fimReserva));
        await new ReservaRepository(contexto).AdicionarReservaAsync(reserva);

        var disponiveis = await new QuartoRepository(contexto)
            .ListarDisponiveisAsync(hotel.Id, categoria.Id, CheckIn, CheckOut);

        Assert.Equal(quarto.Id, Assert.Single(disponiveis).Id);
    }

    [Fact]
    public async Task ListarDisponiveisAsync_Deve_Restringir_A_Quartos_Ativos_Do_Hotel_E_Da_Categoria()
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);
        var hotel = await CriarHotelAsync(contexto);
        var outroHotel = await CriarHotelAsync(contexto);
        var categoria = await CriarCategoriaAsync(contexto, hotel.Id, "Standard");
        var outraCategoria = await CriarCategoriaAsync(contexto, hotel.Id, "Luxo");
        var categoriaOutroHotel = await CriarCategoriaAsync(contexto, outroHotel.Id, "Standard");
        var quartoLivre = new Quarto("101", categoria.Id, hotel.Id);
        var quartoInativo = new Quarto("102", categoria.Id, hotel.Id);
        quartoInativo.Desativar();
        contexto.Quartos.AddRange(
            quartoLivre,
            quartoInativo,
            new Quarto("201", outraCategoria.Id, hotel.Id),
            new Quarto("101", categoriaOutroHotel.Id, outroHotel.Id));
        await contexto.SaveChangesAsync();
        var repositorio = new QuartoRepository(contexto);

        var disponiveis = await repositorio.ListarDisponiveisAsync(hotel.Id, categoria.Id, CheckIn, CheckOut);
        var deOutroHotel = await repositorio.ListarDisponiveisAsync(
            hotel.Id, categoriaOutroHotel.Id, CheckIn, CheckOut);

        Assert.Equal(quartoLivre.Id, Assert.Single(disponiveis).Id);
        Assert.Empty(deOutroHotel);
    }

    private static Reserva CriarReserva(Quarto quarto, DateTime inicio, DateTime fim) =>
        new(inicio, fim, "Hospede de teste", quarto.Id, quarto.HotelId, DataAtual, Guid.NewGuid());
}
