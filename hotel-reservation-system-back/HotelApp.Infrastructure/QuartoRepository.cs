using HotelApp.Application.Interfaces;
using HotelApp.Domain;
using Microsoft.EntityFrameworkCore;


namespace HotelApp.Infrastructure
{
    public class QuartoRepository : IQuartoRepository
    {
        private readonly AppDbContext _context;

        public QuartoRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Quarto?> ObterPorIdAsync(int quartoId, int hotelId)
        {

            return await _context.Quartos
                .FirstOrDefaultAsync(q => q.Id == quartoId && q.HotelId == hotelId);

        }

        public Task<Quarto?> ObterPorIdComBloqueioAsync(int quartoId, int hotelId)
        {
            if (_context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("O bloqueio do quarto exige uma transacao ativa.");

            return _context.Quartos
                .FromSqlInterpolated($"""
                    SELECT *
                    FROM "Quartos"
                    WHERE "Id" = {quartoId} AND "HotelId" = {hotelId}
                    FOR SHARE
                    """)
                .AsNoTracking()
                .SingleOrDefaultAsync();
        }

        public async Task<List<Quarto>> ObterTodosAsync(int hotelId)
        {
            return await _context.Quartos.Where(q => q.HotelId == hotelId).ToListAsync();
        }

        public async Task AdicionarAsync(Quarto quarto)
        {
            await _context.Quartos.AddAsync(quarto);
            await _context.SaveChangesAsync();
        }

        public Task SalvarAlteracoesAsync() => _context.SaveChangesAsync();

        public async Task RemoverAsync(int quartoId, int hotelId)
        {
            var quarto = await _context.Quartos.FirstOrDefaultAsync(q => q.Id == quartoId && q.HotelId == hotelId);

            if (quarto == null)
            {
                return;
            }

            _context.Quartos.Remove(quarto);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> ExisteNumeroAsync(string numero, int hotelId)
        {
            return await _context.Quartos.AnyAsync(q => q.Numero == numero && q.HotelId == hotelId);
        }

        public async Task<Quarto?> ObterPorNumeroAsync(string numero, int hotelId)
        {
            return await _context.Quartos
                .FirstOrDefaultAsync(q => q.Numero == numero && q.HotelId == hotelId);
        }

        public async Task<List<Quarto>> ObterPorIdsAsync(List<int> ids, int hotelId)
        {
            return await _context.Quartos
                .Where(q => ids.Contains(q.Id) && q.HotelId == hotelId)
                .ToListAsync();
        }

        public async Task<List<Quarto>> ListarDisponiveisAsync(int hotelId, int categoriaQuartoId, DateTime checkin, DateTime checkout)
        {
            return await _context.Quartos.AsNoTracking().Where(q => q.HotelId == hotelId && q.CategoriaQuartoId == categoriaQuartoId && q.Ativo)
                .Where(q => !_context.Reservas.Any(r => r.HotelId == hotelId && r.QuartoId == q.Id && (r.Status == ReservaStatus.Confirmada || r.Status == ReservaStatus.CheckIn) && r.CheckIn < checkout && r.CheckOut > checkin)).ToListAsync();

        }

    }
}
