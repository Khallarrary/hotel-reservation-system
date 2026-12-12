using HotelApp.Application.DTOs;
using HotelApp.Application.Exceptions;
using HotelApp.Application.Interfaces;
using HotelApp.Domain;


namespace HotelApp.Application.Services
{
    public class QuartoService
    {
        private readonly IQuartoRepository _repo;
        private readonly IReservaRepository _reservaRepo;
        private readonly IHotelContexto _hotelContexto;
        private readonly ICategoriaQuartoRepository _categoriaRepo;
        private readonly IHospedeRepository _hospedeRepo;
        private readonly IHotelRepository _hotelRepo;
        private readonly IRelogioHotel _relogioHotel;

        public QuartoService(IQuartoRepository repo, IReservaRepository reservaRepo, IHotelContexto hotelContexto, ICategoriaQuartoRepository categoriaRepo, IHospedeRepository hospedeRepo, IHotelRepository hotelRepo, IRelogioHotel relogioRepo)
        {
            _repo = repo;
            _reservaRepo = reservaRepo;
            _hotelContexto = hotelContexto;
            _categoriaRepo = categoriaRepo;
            _hospedeRepo = hospedeRepo;
            _hotelRepo = hotelRepo;
            _relogioHotel = relogioRepo;
        }

        public async Task<List<QuartoDto>> ObterTodos()
        {
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            var quartos = await _repo.ObterTodosAsync(hotelId.Value);

            var resultado = new List<QuartoDto>();

            var categorias = await _categoriaRepo.ObterTodasAsync(hotelId.Value);

            var categoriasPorId = categorias.ToDictionary(c => c.Id);

            var reservas = await _reservaRepo.ListarReservasParaMapaAsync(hotelId.Value);

            var reservasPorQuarto = reservas.ToLookup(r => r.QuartoId);

            var titularIds = reservas
                .SelectMany(reserva => reserva.Hospedes)
                .Where(vinculo => vinculo.Titular)
                .Select(vinculo => vinculo.HospedeId)
                .Distinct()
                .ToList();

            var titulares = titularIds.Count == 0 ? [] : await _hospedeRepo.ObterPorIdsAsync(titularIds, hotelId.Value);

            var titularesPorId = titulares.ToDictionary(hospede => hospede.Id);

            foreach (var quarto in quartos)
            {
                var reservasDoQuarto = reservasPorQuarto[quarto.Id];

                var categoria = categoriasPorId[quarto.CategoriaQuartoId];

                resultado.Add(new QuartoDto
                {
                    numero = quarto.Numero,
                    tipo = categoria.Nome,
                    ReservaList = reservasDoQuarto.Select(r =>
                    {
                        var vinculoTitular = r.Hospedes.FirstOrDefault(v => v.Titular);
                        var nomeDoHospede = r.NomeDoHospede;

                        if (vinculoTitular is not null &&
                            titularesPorId.TryGetValue(vinculoTitular.HospedeId, out var titular))
                        {
                            nomeDoHospede = titular.Nome;
                        }

                        return new ReservaDto
                        {
                            Id = r.Id,
                            CheckIn = r.CheckIn,
                            CheckOut = r.CheckOut,
                            NomeDoHospede = nomeDoHospede,
                            QuartoId = r.QuartoId,
                            Status = r.Status.ToString(),
                        };
                    }).ToList()
                });
            }

            return resultado;
        }

        public async Task<List<QuartoGestaoDto>> ObterParaGestao()
        {
            var hotelId = _hotelContexto.ObterHotelId()
                ?? throw new ForbiddenException("Hotel não encontrado.");
            var quartos = await _repo.ObterTodosAsync(hotelId);

            return quartos.OrderBy(quarto => quarto.Numero)
                .Select(quarto => new QuartoGestaoDto(
                    quarto.Id, quarto.Numero, quarto.CategoriaQuartoId, quarto.Ativo))
                .ToList();
        }

        public async Task<Quarto?> ObterPorId(int id)
        {
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            return await _repo.ObterPorIdAsync(id, hotelId.Value);
        }

        public async Task Criar(string numero, int categoriaId)
        {            
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            var categoria = await _categoriaRepo.ObterPorIdAsync(categoriaId, hotelId.Value);

            if(categoria == null)
            {
                throw new ArgumentException("Quarto deve contem uma categoria.");
            }

            if (!categoria.Ativa)
                throw new ArgumentException("A categoria está inativa.");

            var quarto = new Quarto(numero, categoria.Id, hotelId.Value);
            
            var numeroJaExiste = await _repo.ExisteNumeroAsync(quarto.Numero, hotelId.Value);

            if (numeroJaExiste)
            {
                throw new ConflictException("Já existe um quarto com esse numero");
            }

            await _repo.AdicionarAsync(quarto);
        }

        public async Task Atualizar(int id, string numero, int categoriaId)
        {
            var hotelId = _hotelContexto.ObterHotelId()
                ?? throw new ForbiddenException("Hotel não encontrado.");
            var quarto = await _repo.ObterPorIdAsync(id, hotelId)
                ?? throw new NotFoundException("Quarto não encontrado.");

            if (string.IsNullOrWhiteSpace(numero))
                throw new ArgumentException("Informe o número do quarto.");

            var numeroNormalizado = numero.Trim();
            if (numeroNormalizado != quarto.Numero &&
                await _repo.ExisteNumeroAsync(numeroNormalizado, hotelId))
            {
                throw new ConflictException("Já existe um quarto com esse número.");
            }

            if (categoriaId != quarto.CategoriaQuartoId)
            {
                var categoria = await _categoriaRepo.ObterPorIdAsync(categoriaId, hotelId);
                if (categoria is null || !categoria.Ativa)
                    throw new ArgumentException("Selecione uma categoria ativa do hotel.");
            }

            quarto.Atualizar(numeroNormalizado, categoriaId);
            await _repo.SalvarAlteracoesAsync();
        }

        public async Task RemoverPorId(int id) {

            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }


            var quarto = await _repo.ObterPorIdAsync(id, hotelId.Value);

            if (quarto == null)
                throw new NotFoundException("Quarto não encontrado");

            var reservasQuarto = await _reservaRepo.ObterReservasPorQuartoAsync(id, hotelId.Value);

            if (reservasQuarto.Any())
            {
                throw new ConflictException("Quarto possui reserva. Não pode ser removido.");
            }

            await _repo.RemoverAsync(id, hotelId.Value);
        }

        public async Task<Quarto?> ObterPorNumero(string numero)
        {
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            return await _repo.ObterPorNumeroAsync(numero, hotelId.Value);
        }

        public async Task RemoverPorNumero(string numero)
        {
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            var quarto = await _repo.ObterPorNumeroAsync(numero, hotelId.Value);

            if (quarto == null)
            {
                throw new NotFoundException("Quarto não encontrado");
            }

         
            await RemoverPorId(quarto.Id);


        }

        public async Task<DisponibilidadeCategoriaDto> ListarDisponiveis(int categoriaQuartoId, DateTime checkin, DateTime checkout)
        {

            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
            {
                throw new ForbiddenException("Hotel não encontrado");
            }

            if(checkout <= checkin)
            {
                throw new ArgumentException("Data de check-in deve ser menor que data de check-out.");
            }

            var hotel = await _hotelRepo.ObterPorIdAsync(hotelId.Value)
                ?? throw new ForbiddenException("Hotel não encontrado.");

            var hojeNoHotel = _relogioHotel.ObterDataAtual(hotel.FusoHorario);

            if (DateOnly.FromDateTime(checkin) < hojeNoHotel)
            {
                throw new ArgumentException("A data de check-in não pode estar no passado.");
            }

            if ((checkout.Date - checkin.Date).TotalDays > 30)
            {
                throw new ArgumentException("Reserva não pode ultrapassar 30 dias.");
            }

            var categoria = await _categoriaRepo.ObterPorIdAsync(categoriaQuartoId, hotelId.Value);

            if(categoria == null)
            {
                throw new NotFoundException("Categoria não encontrada");
            }

            if (!categoria.Ativa)
            {
                throw new ArgumentException("Categoria inativa");
            }

            checkin = DateTime.SpecifyKind(checkin, DateTimeKind.Utc);
            checkout = DateTime.SpecifyKind(checkout, DateTimeKind.Utc);

            var lista = await _repo.ListarDisponiveisAsync(hotelId.Value, categoria.Id, checkin, checkout);

            var quartosDisponiveis = lista.Select(q => new QuartoDisponivelDto
            {
                Id = q.Id,
                Numero = q.Numero

            }).ToList();

            return new DisponibilidadeCategoriaDto { CategoriaQuartoId = categoria.Id, Quartos = quartosDisponiveis, QuantidadeDisponivel = quartosDisponiveis.Count }; 
        }
    }
}
