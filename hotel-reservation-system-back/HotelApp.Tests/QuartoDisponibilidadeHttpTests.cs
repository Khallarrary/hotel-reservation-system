using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HotelApp.Api.Contextos;
using HotelApp.Api.Controllers;
using HotelApp.Application.DTOs;
using HotelApp.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static QuartoServiceTests;

public class QuartoDisponibilidadeHttpTests
{
    private const int HotelId = 7;
    private const string Rota = "/api/Quarto/disponiveis";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deve_Retornar_200_Com_A_Quantidade_E_Os_Quartos_Disponiveis(bool temQuarto)
    {
        var categoria = CriarCategoria(HotelId);
        var quarto = CriarQuarto(42, "101", HotelId, categoria.Id);
        var repositorio = new QuartoRepositoryFake(temQuarto ? [quarto] : []);
        await using var app = await IniciarApiAsync(repositorio);
        using var cliente = app.GetTestClient();

        using var resposta = await cliente.GetAsync(
            $"{Rota}?categoriaQuartoId={categoria.Id}&checkIn=2030-04-02&checkOut=2030-04-04");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var disponibilidade = await resposta.Content.ReadFromJsonAsync<DisponibilidadeCategoriaDto>();
        Assert.NotNull(disponibilidade);
        Assert.Equal(categoria.Id, disponibilidade.CategoriaQuartoId);
        Assert.Equal(temQuarto ? 1 : 0, disponibilidade.QuantidadeDisponivel);
        Assert.Equal(disponibilidade.QuantidadeDisponivel, disponibilidade.Quartos.Count);

        if (temQuarto)
        {
            var disponivel = Assert.Single(disponibilidade.Quartos);
            Assert.Equal(quarto.Id, disponivel.Id);
            Assert.Equal(quarto.Numero, disponivel.Numero);
        }

        Assert.NotNull(repositorio.ConsultaDisponibilidade);
        var consulta = repositorio.ConsultaDisponibilidade.Value;
        Assert.Equal(HotelId, consulta.HotelId);
        Assert.Equal(categoria.Id, consulta.CategoriaId);
        Assert.Equal(new DateTime(2030, 4, 2), consulta.CheckIn);
        Assert.Equal(new DateTime(2030, 4, 4), consulta.CheckOut);
        Assert.Equal(DateTimeKind.Utc, consulta.CheckIn.Kind);
        Assert.Equal(DateTimeKind.Utc, consulta.CheckOut.Kind);
    }

    [Theory]
    [InlineData("categoriaQuartoId")]
    [InlineData("checkIn")]
    [InlineData("checkOut")]
    public async Task Deve_Retornar_400_Sem_Consultar_Quartos_Se_Faltar_Filtro(string filtroAusente)
    {
        var categoria = CriarCategoria(HotelId);
        var repositorio = new QuartoRepositoryFake();
        await using var app = await IniciarApiAsync(repositorio);
        using var cliente = app.GetTestClient();
        var filtros = new Dictionary<string, string?>
        {
            ["categoriaQuartoId"] = categoria.Id.ToString(CultureInfo.InvariantCulture),
            ["checkIn"] = "2030-04-02",
            ["checkOut"] = "2030-04-04"
        };
        filtros.Remove(filtroAusente);

        using var resposta = await cliente.GetAsync($"{Rota}{QueryString.Create(filtros)}");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problema);
        Assert.Contains(filtroAusente, problema.Errors.Keys);
        Assert.Null(repositorio.ConsultaDisponibilidade);
    }

    private static async Task<WebApplication> IniciarApiAsync(QuartoRepositoryFake repositorio)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(QuartoController).Assembly);
        builder.Services.AddAuthentication("Teste")
            .AddScheme<AuthenticationSchemeOptions, AutenticacaoTeste>("Teste", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IHotelContexto, HotelContexto>();
        builder.Services.AddScoped(services => CriarService(
            repositorio, CriarCategoria(HotelId), hotelContexto: services.GetRequiredService<IHotelContexto>()));

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class AutenticacaoTeste(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identidade = new ClaimsIdentity(
                [new Claim("hotelId", HotelId.ToString(CultureInfo.InvariantCulture))], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }
}
