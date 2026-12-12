namespace HotelApp.Application.Services;

using HotelApp.Application.DTOs;
using HotelApp.Application.Interfaces;
using HotelApp.Application.Exceptions;
using HotelApp.Domain;
using System.Runtime.InteropServices.Marshalling;
using System.Globalization;


public class ReservaService
{
    private readonly IReservaRepository _repo;
    private readonly IQuartoRepository _quartoRepo;
    private readonly IContaReservaRepository _contaRepo;
    private readonly IHotelContexto _hotelContexto;
    private readonly ITransacao _transacao;
    private readonly IConsultaSaldoConta _consultaSaldo;
    private readonly IHotelRepository _hotelRepositoy;
    private readonly IRelogioHotel _relogioHotel;
    private readonly IHospedeRepository _hospedeRepo;

    private readonly ICategoriaQuartoRepository _categoriaRepo;



    public ReservaService(IReservaRepository repo, IQuartoRepository quartoRepo, IContaReservaRepository contaRepo, IHotelContexto hotelContexto, ITransacao transacao, IConsultaSaldoConta consultaSaldo, IRelogioHotel relogioHotel, IHotelRepository hotelRepo, IHospedeRepository hospedeRepo, ICategoriaQuartoRepository categoriaRepo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _quartoRepo = quartoRepo ?? throw new ArgumentNullException(nameof(quartoRepo));
        _contaRepo = contaRepo ?? throw new ArgumentNullException(nameof(contaRepo));
        _hotelContexto = hotelContexto;
        _transacao = transacao;
        _consultaSaldo = consultaSaldo;
        _relogioHotel = relogioHotel;
        _hotelRepositoy = hotelRepo;
        _hospedeRepo = hospedeRepo ?? throw new ArgumentNullException(nameof(hospedeRepo));
        _categoriaRepo = categoriaRepo;
    }


    public async Task<List<ReservaDto>> ListarReservas()
    {
        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var reserva = await _repo.ListarReservasAsync(hotelId.Value) ?? new List<Reserva>();

        return reserva.Select(reserva => new ReservaDto
        {
            Id = reserva.Id,
            CheckIn = reserva.CheckIn,
            CheckOut = reserva.CheckOut,
            NomeDoHospede = reserva.NomeDoHospede,
            QuartoId = reserva.QuartoId,
            Status = reserva.Status.ToString(),
        }).ToList();
    }

    public async Task<ReservaDto> ObterReservaPorId(int id)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Id da reserva inválido.");
        }

        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId.Value);

        if (reserva is null)
        {
            throw new NotFoundException("Reserva não encontrada.");
        }

        var hospedeIds = reserva.Hospedes
            .Select(item => item.HospedeId)
            .ToList();

        var hospedes = hospedeIds.Count == 0
            ? []
            : await _hospedeRepo.ObterPorIdsAsync(hospedeIds, hotelId.Value);

        var hospedesPorId = hospedes.ToDictionary(hospede => hospede.Id);

        var quarto = await _quartoRepo.ObterPorIdAsync(reserva.QuartoId, hotelId.Value);

        var vinculoTitular = reserva.Hospedes.FirstOrDefault(item => item.Titular);

        var nomeDoTitular = reserva.NomeDoHospede;

        if (vinculoTitular is not null && hospedesPorId.TryGetValue(vinculoTitular.HospedeId, out var hospedeTitular))
        {
            nomeDoTitular = hospedeTitular.Nome;
        }

        return new ReservaDto
        {
            Id = reserva.Id,
            CheckIn = reserva.CheckIn,
            CheckOut = reserva.CheckOut,
            NomeDoHospede = nomeDoTitular,
            QuartoId = reserva.QuartoId,
            NumeroQuarto = quarto?.Numero ?? string.Empty,
            Status = reserva.Status.ToString(),
            Observacao = reserva.Observacao,
            Hospedes = reserva.Hospedes
                .Where(item => hospedesPorId.ContainsKey(item.HospedeId))
                .Select(item =>
                {
                    var hospede = hospedesPorId[item.HospedeId];

                    
                    return new ReservaHospedeDto
                    {
                        Id = hospede.Id,
                        Nome = hospede.Nome,
                        TipoDocumento = hospede.TipoDocumento.ToString(),
                        Documento = hospede.Documento,
                        Email = hospede.Email,
                        Telefone = hospede.Telefone,
                        Titular = item.Titular
                    };
                })
                .OrderByDescending(hospede => hospede.Titular)
                .ThenBy(hospede => hospede.Nome)
                .ToList()
        };
    }

    private static void ValidarMesmaSolicitacao(Reserva reservaExistente, DateTime checkIn, DateTime checkOut, IReadOnlyCollection<CriarReservaHospedeDto> hospedesSolicitados, int quartoId)
    {

        var hospedesExistentes = reservaExistente.Hospedes
            .Select(item => (item.HospedeId, item.Titular))
            .OrderBy(item => item.HospedeId)
            .ToList();

        var hospedesRecebidos = hospedesSolicitados
            .Select(item => (item.HospedeId, item.Titular))
            .OrderBy(item => item.HospedeId)
            .ToList();

        var mesmosHospedes = hospedesExistentes.SequenceEqual(hospedesRecebidos);

        var mesmaSolicitacao =
            reservaExistente.CheckIn == checkIn &&
            reservaExistente.CheckOut == checkOut &&
            reservaExistente.QuartoId == quartoId &&
            mesmosHospedes;

        if (!mesmaSolicitacao)
        {
            throw new ConflictException(
                "A chave de idempotência já foi utilizada em outra solicitação.");
        }
    }

    public async Task CriarReserva(DateTime checkIn, DateTime checkOut, IReadOnlyCollection<CriarReservaHospedeDto>? hospedesSolicitados, int quartoId, Guid chaveIdempotencia)
    {
        checkIn = DateTime.SpecifyKind(checkIn, DateTimeKind.Utc);
        checkOut = DateTime.SpecifyKind(checkOut, DateTimeKind.Utc);

        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        if (quartoId <= 0)
        {
            throw new ArgumentException("Quarto inválido.");
        }

        if (chaveIdempotencia == Guid.Empty)
        {
            throw new ArgumentException("Chave de idempotência inválida.");
        }

        var quarto = await _quartoRepo.ObterPorIdAsync(quartoId, hotelId.Value);

        if (quarto == null)
        {
            throw new NotFoundException("Quarto nao existe");

        }

        var solicitacoesHospedes = hospedesSolicitados?.ToList() ?? [];

        var hospedesEncontrados = await ObterHospedesValidos(solicitacoesHospedes, hotelId.Value);

        var titularId = solicitacoesHospedes.Single(item => item.Titular).HospedeId;

        var hospedesPorId = hospedesEncontrados.ToDictionary(hospede => hospede.Id);

        var titular = hospedesPorId[titularId];

        var reservaExistente =
        await _repo.ObterPorChaveIdempotenciaAsync(
            chaveIdempotencia,
            hotelId.Value);

        if (reservaExistente != null)
        {
            ValidarMesmaSolicitacao(
                reservaExistente,
                checkIn,
                checkOut,
                solicitacoesHospedes,
                quartoId);

            return;
        }

        var dataAtual = await ObterDataAtualHotel(hotelId.Value);

        var nova = new Reserva(checkIn, checkOut, titular.Nome, quartoId, hotelId.Value, dataAtual, chaveIdempotencia);

        var reservas = await _repo.ObterReservasPorQuartoAsync(quartoId, hotelId.Value) ?? new List<Reserva>();

        nova.AdicionarHospede(titular, true);

        foreach (var solicitacao in solicitacoesHospedes
            .Where(item => !item.Titular))
        {
            var acompanhante =
                hospedesPorId[solicitacao.HospedeId];

            nova.AdicionarHospede(acompanhante, false);
        }

        foreach (var reserva in reservas)
        {
            if (reserva == null)
            {
                continue;
            }

            if (reserva.ChaveIdempotencia == chaveIdempotencia)
            {
                var reservaComHospedes =
                    await _repo.ObterPorChaveIdempotenciaAsync(
                        chaveIdempotencia,
                        hotelId.Value);

                if (reservaComHospedes is null)
                {
                    throw new ConflictException(
                        "Não foi possível validar a solicitação já processada.");
                }

                ValidarMesmaSolicitacao(
                    reservaComHospedes,
                    checkIn,
                    checkOut,
                    solicitacoesHospedes,
                    quartoId);

                return;
            }

            if (nova.ConflitaCom(reserva))
            {
                throw new QuartoIndisponivelException("Quarto já ocupado nesse período.");
            }


        }

        // As verificações antecipam conflitos; as restrições do banco resolvem corridas entre requisições.
        try
        {
            await _transacao.ExecutarAsync(async () =>
            {
                await _repo.BloquearChaveIdempotenciaAsync(hotelId.Value, chaveIdempotencia);


                var reservaComHospedes =
                    await _repo.ObterPorChaveIdempotenciaAsync(
                        chaveIdempotencia,
                        hotelId.Value);

                if (reservaComHospedes is not null)
                {
                    ValidarMesmaSolicitacao(
                    reservaComHospedes,
                    checkIn,
                    checkOut,
                    solicitacoesHospedes,
                    quartoId);

                    return;

                }

                var quartoAtual = await _quartoRepo.ObterPorIdComBloqueioAsync(quartoId, hotelId.Value)
                    ?? throw new NotFoundException("Quarto não existe.");

                var categoria = await _categoriaRepo.ObterPorIdComBloqueioAsync(quartoAtual.CategoriaQuartoId, hotelId.Value)
                    ?? throw new NotFoundException("Categoria não existe.");

                if (!quarto.Ativo)
                {
                    throw new ArgumentException("Qaurto inativo.");
                }

                if (categoria == null)
                {
                    throw new ArgumentException("Categoria invalida.");
                }

                if (!categoria.Ativa)
                {
                    throw new ArgumentException("Categoria inativa.");
                }

                if (solicitacoesHospedes.Count > categoria.LimiteComercial)
                {
                    throw new ArgumentException($"Quarto não comporta essa quantidade de hóspedes. Quantidade solicitada: {solicitacoesHospedes.Count}. Quantidade permitida: {categoria.LimiteComercial}");
                }

                await _repo.AdicionarReservaAsync(nova);

                var conta = new ContaReserva(nova.Id);
                await _contaRepo.AdicionarAsync(conta);
            });
        }
        catch (ChaveIdempotenciaDuplicadaException)
        {
            var reservaProcessada =
                await _repo.ObterPorChaveIdempotenciaAsync(
                    chaveIdempotencia,
                    hotelId.Value);

            if (reservaProcessada == null)
            {
                throw;
            }

            ValidarMesmaSolicitacao(
                reservaProcessada,
                checkIn,
                checkOut,
                solicitacoesHospedes,
                quartoId);
        }
        catch (ConflitoPeriodoReservaException)
        {
            var reservaProcessada =
                await _repo.ObterPorChaveIdempotenciaAsync(
                    chaveIdempotencia,
                    hotelId.Value);

            if (reservaProcessada == null)
            {
                throw new QuartoIndisponivelException("Conflito de reservas sobrepostas no mesmo período.");
            }

            ValidarMesmaSolicitacao(
                reservaProcessada,
                checkIn,
                checkOut,
                solicitacoesHospedes,
                quartoId);


        }
    }

    public async Task CriarReservaPorNumero(DateTime checkIn, DateTime checkOut, IReadOnlyCollection<CriarReservaHospedeDto>? hospedesSolicitados, string numeroDoQuarto, Guid chaveIdempotencia)
    {

        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }


        var quarto = await _quartoRepo.ObterPorNumeroAsync(numeroDoQuarto, hotelId.Value);

        if (quarto == null)
        {
            throw new NotFoundException("Quarto nao existe");
        }

        await CriarReserva(checkIn, checkOut, hospedesSolicitados, quarto.Id, chaveIdempotencia);
    }

    public async Task DeletarReserva(int id)
    {
        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId.Value);

        if (reserva == null)
        {
            throw new NotFoundException("Reserva nao encontrada");
        }

        await _repo.DeletarReservaAsync(reserva);
    }

    public async Task<string?> AtualizarObservacaoAsync(int id, string? observacaoOriginal, string? observacao)
    {
        var hotelId = _hotelContexto.ObterHotelId()
            ?? throw new ForbiddenException("Hotel não encontrado.");

        var texto = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        if (texto?.Length > Reserva.TamanhoMaximoObservacao)
        {
            throw new ArgumentException($"A observação deve ter no máximo {Reserva.TamanhoMaximoObservacao} caracteres.");
        }

        if (await _repo.AtualizarObservacaoAsync(id, hotelId, observacaoOriginal, texto) > 0)
        {
            return texto;
        }

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId)
            ?? throw new NotFoundException("Reserva não encontrada.");

        if (reserva.Status is not (ReservaStatus.Confirmada or ReservaStatus.CheckIn))
        {
            throw new ConflictException("Não é possível editar observações de uma reserva encerrada ou cancelada.");
        }

        throw new ConflictException("A observação foi alterada em outra sessão.");
    }

    public async Task RealizarCheckIn(int id)
    {
        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var dataAtual = await ObterDataAtualHotel(hotelId.Value);

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId.Value);

        if (reserva == null)
        {
            throw new NotFoundException("Reserva nao encontrada");
        }

        reserva.RealizarCheckIn(dataAtual);

        await _repo.AtualizarReservaAsync(reserva);
    }

    public async Task RealizarCheckOut(int id, RealizarCheckOutDto dto)
    {
        var hotelId = _hotelContexto.ObterHotelId();

        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto), "Confirmacao não encontrada");
        }

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var dataAtual = await ObterDataAtualHotel(hotelId.Value);

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId.Value);

        if (reserva == null)
        {
            throw new NotFoundException("Reserva nao encontrada");
        }

        var contaReserva = await _contaRepo.ObterPorReservaIdAsync(id);

        if (contaReserva == null)
        {
            throw new NotFoundException("Conta nao encontrada");
        }

        var saldo = await _consultaSaldo.ObterSaldoAsync(id);

        if (saldo != 0m && dto.ConfirmarSaldoAberto == false)
        {
            throw new ConflictException("A conta possui saldo em aberto. Confirme para continuar o check-out.");
        }


        await _transacao.ExecutarAsync(async () =>
         {
             reserva.RealizarCheckOut(dataAtual, dto.ConfirmarCheckOutAntecipado);

             if (saldo == 0m)
             {
                 contaReserva.Encerrar();
             }
             else
             {

                 contaReserva.MarcarComoPendente();
             }

             await _repo.AtualizarReservaAsync(reserva);

             await _contaRepo.AtualizarAsync(contaReserva);
         });
    }

    public async Task<ReservasPaginadasDto> ListarReservasPaginadas(ReservaConsultaDto consulta)
    {

        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }


        if (consulta.Pagina <= 0)
        {
            consulta.Pagina = 1;
        }

        if (consulta.TamanhoPagina <= 0)
        {
            consulta.TamanhoPagina = 10;
        }

        if (consulta.TamanhoPagina > 50)
        {
            consulta.TamanhoPagina = 50;
        }


        var totalItens = await _repo.ContarReservasAsync(consulta, hotelId.Value);

        var totalDePaginas = (int)Math.Ceiling((decimal)totalItens / consulta.TamanhoPagina);

        var reservasPagina = await _repo.ListarReservasPaginadasAsync(consulta, hotelId.Value);

        var titularIds = reservasPagina
            .SelectMany(reserva => reserva.Hospedes)
            .Where(vinculo => vinculo.Titular)
            .Select(vinculo => vinculo.HospedeId)
            .Distinct()
            .ToList();

        var titulares = titularIds.Count == 0
            ? []
            : await _hospedeRepo.ObterPorIdsAsync(titularIds, hotelId.Value);

        var titularesPorId = titulares.ToDictionary(hospede => hospede.Id);

        var quartoIds = reservasPagina.Select(r => r.QuartoId).Distinct().ToList();

        var quartos = await _quartoRepo.ObterPorIdsAsync(quartoIds, hotelId.Value);

        var quartosPorId = quartos.ToDictionary(q => q.Id, q => q.Numero);

        var itens = reservasPagina.Select(reserva =>
        {
            var vinculoTitular = reserva.Hospedes.FirstOrDefault(vinculo => vinculo.Titular);
            var nomeDoTitular = vinculoTitular is not null &&
                titularesPorId.TryGetValue(vinculoTitular.HospedeId, out var titular)
                    ? titular.Nome
                    : reserva.NomeDoHospede;

            return new ReservaDto
            {
                Id = reserva.Id,
                CheckIn = reserva.CheckIn,
                CheckOut = reserva.CheckOut,
                NomeDoHospede = nomeDoTitular,
                QuartoId = reserva.QuartoId,
                NumeroQuarto = quartosPorId.ContainsKey(reserva.QuartoId) ? quartosPorId[reserva.QuartoId] : "",
                Status = reserva.Status.ToString(),
            };
        }).ToList();

        return new ReservasPaginadasDto
        {
            Itens = itens,
            Pagina = consulta.Pagina,
            TamanhoPagina = consulta.TamanhoPagina,
            TotalItens = totalItens,
            TotalPaginas = totalDePaginas

        };


    }

    public async Task CancelarReserva(int id)
    {
        var hotelId = _hotelContexto.ObterHotelId();

        if (!hotelId.HasValue)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var reserva = await _repo.ObterReservaPorIdAsync(id, hotelId.Value);

        if (reserva == null)
        {
            throw new NotFoundException("Reserva nao encontrada");
        }

        var conta = await _contaRepo.ObterPorReservaIdAsync(id);

        if (conta == null)
        {
            throw new NotFoundException("Conta nao encontrada");
        }

        var saldo = await _consultaSaldo.ObterSaldoAsync(id);

        if (saldo != 0m)
        {
            throw new ConflictException(
                "A reserva não pode ser cancelada enquanto a conta possuir saldo.");
        }

        await _transacao.ExecutarAsync(async () =>
        {
            conta.Encerrar();

            reserva.Cancelar();

            await _contaRepo.AtualizarAsync(conta);

            await _repo.AtualizarReservaAsync(reserva);

        });


    }

    private async Task<DateOnly> ObterDataAtualHotel(int hotelId)
    {
        var hotel = await _hotelRepositoy.ObterPorIdAsync(hotelId);

        if (hotel == null)
        {
            throw new ForbiddenException("Hotel não encontrado");
        }

        var dataAtual = _relogioHotel.ObterDataAtual(hotel.FusoHorario);

        return dataAtual;
    }

    private async Task<List<Hospede>> ObterHospedesValidos(IReadOnlyCollection<CriarReservaHospedeDto>? hospedesSolicitados, int hotelId)
    {
        if (hospedesSolicitados is null || hospedesSolicitados.Count == 0)
        {
            throw new ArgumentException("Informe ao menos um hóspede.");
        }

        if (hospedesSolicitados.Any(item => item is null || item.HospedeId <= 0))
        {
            throw new ArgumentException("Id de hóspede inválido.");
        }

        var hospedeIds = hospedesSolicitados.Select(item => item.HospedeId).ToList();

        var possuiDuplicidade = hospedeIds.Distinct().Count() != hospedeIds.Count;

        if (possuiDuplicidade)
        {
            throw new ArgumentException("Não é permitido repetir o mesmo hóspede na reserva.");
        }

        var quantidadeTitularesInvalida = hospedesSolicitados.Count(item => item.Titular) != 1;

        if (quantidadeTitularesInvalida)
        {
            throw new ArgumentException("A reserva deve possuir exatamente um hóspede titular.");
        }

        var hospedesEncontrados = await _hospedeRepo.ObterPorIdsAsync(hospedeIds, hotelId);

        if (hospedesEncontrados.Count != hospedeIds.Count)
        {
            throw new NotFoundException("Um ou mais hóspedes não foram encontrados.");
        }

        return hospedesEncontrados;
    }
}

