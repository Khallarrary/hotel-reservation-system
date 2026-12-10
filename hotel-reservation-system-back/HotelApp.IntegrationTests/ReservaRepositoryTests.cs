namespace HotelApp.IntegrationTests;

using HotelApp.Application.Exceptions;
using HotelApp.Domain;
using HotelApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static System.Runtime.InteropServices.JavaScript.JSType;
using System.Diagnostics;

public class ReservaRepositoryTests
{

    private static async Task<Hotel> CriarHotelAsync(AppDbContext contexto)
    {
        var documento = Random.Shared.NextInt64(10_000_000_000_000, 100_000_000_000_000).ToString();
        var hotel = new Hotel("Hotel de Integração", documento, "America/Sao_Paulo");

        contexto.Hoteis.Add(hotel);
        await contexto.SaveChangesAsync();

        return hotel;
    }

    private static async Task<Quarto> CriarQuartoAsync(AppDbContext contexto, int hotelId)
    {
        var categoriaQuarto = new CategoriaQuarto(hotelId, "Standard", null, 2, 2);

        contexto.CategoriaQuartos.Add(categoriaQuarto);
        await contexto.SaveChangesAsync();

        var quarto = new Quarto("101", categoriaQuarto.Id, hotelId);

        contexto.Quartos.Add(quarto);
        await contexto.SaveChangesAsync();

        return quarto;
    }

    private static async Task<DbContextOptions<AppDbContext>> PrepararBancoAsync()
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

    [Fact]
    public async Task Deve_Salvar_E_Reler_Reserva_No_PostgreSql()
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);

        var hotel = await CriarHotelAsync(contexto);

        Assert.True(hotel.Id > 0);

        var quarto = await CriarQuartoAsync(contexto, hotel.Id);

        var checkIn = new DateTime(2030, 4, 2, 0, 0, 0, DateTimeKind.Utc);
        var checkOut = checkIn.AddDays(2);
        var dataAtual = new DateOnly(2030, 4, 1);
        var chaveIdempotencia = Guid.NewGuid();

        var reserva = new Reserva(checkIn, checkOut, "Joao", quarto.Id, hotel.Id, dataAtual, chaveIdempotencia);

        var repositorio = new ReservaRepository(contexto);
        await repositorio.AdicionarReservaAsync(reserva);


        await using var contextoLeitura = new AppDbContext(opcoes);
        var repositorioLeitura = new ReservaRepository(contextoLeitura);

        var reservaLida = await repositorioLeitura.ObterReservaPorIdAsync(reserva.Id, hotel.Id);
        Assert.NotNull(reservaLida);

        Assert.Equal(quarto.Id, reservaLida.QuartoId);
        Assert.Equal(reserva.CheckIn, reservaLida.CheckIn);
        Assert.Equal(reserva.CheckOut, reservaLida.CheckOut);
        Assert.Equal(reserva.ChaveIdempotencia, reservaLida.ChaveIdempotencia);
    }

    [Fact]
    public async Task Nao_Deve_Encontrar_Reserva_De_Outro_Hotel()
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);

        var hotelA = await CriarHotelAsync(contexto);

        Assert.True(hotelA.Id > 0);

        var hotelB = await CriarHotelAsync(contexto);

        Assert.True(hotelB.Id > 0);

        var quarto = await CriarQuartoAsync(contexto, hotelA.Id);

        var checkIn = new DateTime(2030, 4, 2, 0, 0, 0, DateTimeKind.Utc);
        var checkOut = checkIn.AddDays(2);
        var dataAtual = new DateOnly(2030, 4, 1);
        var chaveIdempotencia = Guid.NewGuid();

        var reserva = new Reserva(checkIn, checkOut, "Joao", quarto.Id, hotelA.Id, dataAtual, chaveIdempotencia);

        var repositorio = new ReservaRepository(contexto);
        await repositorio.AdicionarReservaAsync(reserva);

        await using var contextoLeitura = new AppDbContext(opcoes);
        var repositorioLeitura = new ReservaRepository(contextoLeitura);

        var consultaHotelA = await repositorioLeitura.ObterReservaPorIdAsync(reserva.Id, hotelA.Id);
        Assert.NotNull(consultaHotelA);

        var consultaHotelB = await repositorioLeitura.ObterReservaPorIdAsync(reserva.Id, hotelB.Id);
        Assert.Null(consultaHotelB);
    }

    [Fact]
    public async Task Deve_Rejeitar_Reserva_Sobreposta_Em_Gravacao_Concorrente()
    {
        var opcoes = await PrepararBancoAsync();
        await using var contexto = new AppDbContext(opcoes);

        var hotelA = await CriarHotelAsync(contexto);

        Assert.True(hotelA.Id > 0);

        var quarto = await CriarQuartoAsync(contexto, hotelA.Id);

        var checkInA = new DateTime(2030, 4, 2, 0, 0, 0, DateTimeKind.Utc);
        var checkOutA = checkInA.AddDays(2);
        var dataAtualA = new DateOnly(2030, 4, 1);
        var chaveIdempotenciaA = Guid.NewGuid();

        var reservaA = new Reserva(checkInA, checkOutA, "Joao", quarto.Id, hotelA.Id, dataAtualA, chaveIdempotenciaA);

        var checkInB = new DateTime(2030, 4, 3, 0, 0, 0, DateTimeKind.Utc);
        var checkOutB = checkInB.AddDays(2);
        var dataAtualB = new DateOnly(2030, 4, 1);
        var chaveIdempotenciaB = Guid.NewGuid();

        var reservaB = new Reserva(checkInB, checkOutB, "Joao", quarto.Id, hotelA.Id, dataAtualB, chaveIdempotenciaB);

        await using var contextoA = new AppDbContext(opcoes);
        await using var transacaoA = await contextoA.Database.BeginTransactionAsync();

        var repositorioA = new ReservaRepository(contextoA);
        await repositorioA.AdicionarReservaAsync(reservaA);

        await using var contextoB = new AppDbContext(opcoes);
        contextoB.Database.SetCommandTimeout(35);
        await contextoB.Database.OpenConnectionAsync();

        var conexaoB = (NpgsqlConnection)contextoB.Database.GetDbConnection();
        var pidB = conexaoB.ProcessID;

        var repositorioB = new ReservaRepository(contextoB);
        var gravacaoB = repositorioB.AdicionarReservaAsync(reservaB);

        var pidA = ((NpgsqlConnection)contextoA.Database.GetDbConnection()).ProcessID;

        await using var contextoObservador = new AppDbContext(opcoes);
        var bEstaEsperandoA = false;
        var cronometro = Stopwatch.StartNew();

        while (cronometro.Elapsed < TimeSpan.FromSeconds(20) && !gravacaoB.IsCompleted)
        {
            bEstaEsperandoA = await contextoObservador.Database
                .SqlQuery<bool>($"SELECT {pidA} = ANY(pg_blocking_pids({pidB})) AS \"Value\"")
                .SingleAsync();

            if (bEstaEsperandoA)
                break;

            await Task.Delay(50);
        }

        await transacaoA.CommitAsync();

        await Assert.ThrowsAsync<ConflitoPeriodoReservaException>(() => gravacaoB);
        Assert.True(bEstaEsperandoA, "O PostgreSQL não mostrou B esperando pela transação A.");

        await using var contextoLeitura = new AppDbContext(opcoes);

        var reservasGravadas = await contextoLeitura.Reservas
            .Where(r => r.HotelId == hotelA.Id && r.QuartoId == quarto.Id)
            .ToListAsync();

        var reservaGravada = Assert.Single(reservasGravadas);
        Assert.Equal(reservaA.Id, reservaGravada.Id);
    }
}