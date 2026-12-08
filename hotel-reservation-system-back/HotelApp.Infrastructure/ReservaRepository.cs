using System;
using System.Collections.Generic;
using System.Text;
using HotelApp.Domain;
using Microsoft.EntityFrameworkCore;
using HotelApp.Application.Interfaces;
using HotelApp.Application.DTOs;
using HotelApp.Application.Exceptions;
using Npgsql;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using System.Data;


namespace HotelApp.Infrastructure
{
    public class ReservaRepository : IReservaRepository
    {
        private readonly AppDbContext _context;

        public ReservaRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<Reserva>> ObterReservasPorQuartoAsync(int quartoId , int hotelId)
        {

            return await _context.Reservas
                .Where(r => r.QuartoId == quartoId && r.HotelId == hotelId)
                .ToListAsync();
        }

        public async Task AdicionarReservaAsync(Reserva reserva)
        {
            try
                {
                    await _context.Reservas.AddAsync(reserva);
                    await _context.SaveChangesAsync();
                }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException postgresException && postgresException.SqlState == PostgresErrorCodes.UniqueViolation && postgresException.ConstraintName == "IX_Reservas_HotelId_ChaveIdempotencia")
                {
                    throw new ChaveIdempotenciaDuplicadaException("A tentativa de criação de reserva ja foi processada.", ex);
                } 
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException postgresException && postgresException.SqlState == PostgresErrorCodes.ExclusionViolation && postgresException.ConstraintName == "ImpedirConcorrencia")
                {
                throw new ConflitoPeriodoReservaException("Nao foi possivel adicionar a reserva devido a uma concorrencia.", ex);
                }
            
               
        }

        public async Task<List<Reserva>> ListarReservasAsync(int hotelId)
        {
            return await _context.Reservas.Where(r => r.HotelId == hotelId).ToListAsync();
        }

        public async Task DeletarReservaAsync(Reserva reserva)
        {
            _context.Reservas.Remove(reserva);
            await _context.SaveChangesAsync();

        }

        public async Task<Reserva?> ObterReservaPorIdAsync(int id, int hotelId)
        {
            return await _context.Reservas
                .Include(reserva => reserva.Hospedes)
                .FirstOrDefaultAsync(r => r.Id == id && r.HotelId == hotelId);
        }

        public async Task AtualizarReservaAsync(Reserva reserva)
        {
            if (_context.Entry(reserva).State == EntityState.Detached)
            {
                throw new InvalidOperationException("A reserva deve estar rastreada para ser atualizada.");
            }

            await _context.SaveChangesAsync();
        }

        public Task<int> AtualizarObservacaoAsync(int id, int hotelId, string? observacaoOriginal, string? observacao) =>
            _context.Reservas
                .Where(r => r.Id == id && r.HotelId == hotelId && r.Observacao == observacaoOriginal &&
                    (r.Status == ReservaStatus.Confirmada || r.Status == ReservaStatus.CheckIn))
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.Observacao, observacao));

        public async Task<int> ContarReservasAsync(ReservaConsultaDto consulta, int hotelId)
        {
            var query = MontarQuery(consulta, hotelId);

            return await query.CountAsync();
        }

        public async Task<List<Reserva>> ListarReservasPaginadasAsync(ReservaConsultaDto consulta, int hotelId)
        {
            var query = MontarQuery(consulta, hotelId);

            return await query
                .AsNoTracking()
                .Include(r => r.Hospedes.Where(v => v.Titular && v.HotelId == hotelId))
                .OrderBy(r => r.Id)
                .Skip((consulta.Pagina - 1) * consulta.TamanhoPagina)
                .Take(consulta.TamanhoPagina)                
                .ToListAsync();

        }

        public async Task<List<Reserva>> ListarReservasParaMapaAsync(int hotelId)
        {
            return await _context.Reservas.Where(r => r.HotelId == hotelId && (r.Status == ReservaStatus.Confirmada || r.Status == ReservaStatus.CheckIn))
                .AsNoTracking()
                .Include(r => r.Hospedes.Where(v => v.Titular && v.HotelId == hotelId))
                .ToListAsync();
        }

        private IQueryable<Reserva> MontarQuery(ReservaConsultaDto consulta, int hotelId)
        {
            var query = _context.Reservas
                .Where(r => r.HotelId == hotelId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(consulta.NomeHospede))
            {
                var nomesAtuais =
                    from vinculo in _context.ReservaHospedes
                    join hospede in _context.Hospedes
                    on new { Id = vinculo.HospedeId, vinculo.HotelId }
                    equals new { hospede.Id, hospede.HotelId }
                    where vinculo.Titular && vinculo.HotelId == hotelId
                    select new { vinculo.ReservaId, hospede.Nome };

                query = query.Where(r => (nomesAtuais
                    .Where(item => item.ReservaId == r.Id)
                    .Select(item => item.Nome)
                    .FirstOrDefault()
                    ?? r.NomeDoHospede).Contains(consulta.NomeHospede));
            }

            if (consulta.ReservaId.HasValue)
            {
                query = query.Where(r => r.Id == consulta.ReservaId.Value);
            }

            if (!string.IsNullOrWhiteSpace(consulta.Status))
            {
                if (Enum.TryParse<ReservaStatus>(consulta.Status, true, out var status))
                {
                    query = query.Where(r => r.Status == status);
                }
            }

            if (!string.IsNullOrWhiteSpace(consulta.NumeroQuarto))
            {
                query =
                    from reserva in query
                    join quarto in _context.Quartos
                        on reserva.QuartoId equals quarto.Id
                    where quarto.Numero == consulta.NumeroQuarto
                    && quarto.HotelId == hotelId
                    select reserva;
            }

            return query;
        }

        public async Task<Reserva?> ObterPorChaveIdempotenciaAsync(Guid chaveIdempotencia, int hotelId)
        {
            return await _context.Reservas.AsNoTracking().Include(reserva => reserva.Hospedes)
                .FirstOrDefaultAsync(reserva => reserva.ChaveIdempotencia == chaveIdempotencia && reserva.HotelId == hotelId);
        }

        public async Task BloquearChaveIdempotenciaAsync(int hotelId, Guid chaveIdempotencia)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({hotelId}, hashtext({chaveIdempotencia.ToString("D")}))");
        }



    }
   
}
