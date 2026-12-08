using System.Text.Json.Serialization;

namespace HotelApp.Application.DTOs;

public record ObservacaoReservaDto([property: JsonRequired] string? Observacao);
