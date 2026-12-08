using System.Text.Json.Serialization;

namespace HotelApp.Application.DTOs;

public record AtualizarObservacaoReservaDto(
    [property: JsonRequired] string? ObservacaoOriginal,
    [property: JsonRequired] string? Observacao);
