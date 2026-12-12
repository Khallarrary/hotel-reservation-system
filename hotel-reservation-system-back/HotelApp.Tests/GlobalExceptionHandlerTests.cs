using System.Text.Json;
using HotelApp.Api.Handlers;
using HotelApp.Application.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

public class GlobalExceptionHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deve_Identificar_Apenas_Conflito_De_Disponibilidade(bool quartoIndisponivel)
    {
        const string mensagem = "Conflito de reserva.";
        ConflictException exception = quartoIndisponivel
            ? new QuartoIndisponivelException(mensagem)
            : new ConflictException(mensagem);
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        var contexto = new DefaultHttpContext();
        await using var corpo = new MemoryStream();
        contexto.Response.Body = corpo;

        Assert.True(await handler.TryHandleAsync(contexto, exception, CancellationToken.None));

        Assert.Equal(StatusCodes.Status409Conflict, contexto.Response.StatusCode);
        corpo.Position = 0;
        using var resposta = await JsonDocument.ParseAsync(corpo);
        Assert.Equal(mensagem, resposta.RootElement.GetProperty("message").GetString());
        Assert.Equal(quartoIndisponivel, resposta.RootElement.TryGetProperty("code", out var codigo));
        if (quartoIndisponivel)
        {
            Assert.Equal("quarto_indisponivel", codigo.GetString());
        }
    }
}
