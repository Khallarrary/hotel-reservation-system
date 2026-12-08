using System;
using System.Collections.Generic;
using System.Text;
using HotelApp.Domain;
using HotelApp.Application.DTOs;

namespace HotelApp.Application.Interfaces
{
    public interface IReservaRepository
    {
        Task<List<Reserva>> ObterReservasPorQuartoAsync(int quartoId, int hotelId);
        Task AdicionarReservaAsync(Reserva reserva);
        Task<List<Reserva>> ListarReservasAsync(int hotelId);
        Task DeletarReservaAsync(Reserva reserva);
        Task<Reserva?> ObterReservaPorIdAsync(int id, int hotelId);
        Task AtualizarReservaAsync(Reserva reserva);
        Task<int> AtualizarObservacaoAsync(int id, int hotelId, string? observacaoOriginal, string? observacao);
        Task<int> ContarReservasAsync(ReservaConsultaDto consulta, int hotelId);
        Task<List<Reserva>> ListarReservasPaginadasAsync(ReservaConsultaDto consulta, int hotelId);
        Task<Reserva?> ObterPorChaveIdempotenciaAsync(Guid chaveIdempotencia, int hotelId);
        Task BloquearChaveIdempotenciaAsync(int hotelId, Guid chaveIdempotencia);
        Task<List<Reserva>> ListarReservasParaMapaAsync(int hotelId);

    } 
}
