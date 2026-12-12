using FluentAssertions;
using HotelApp.Application.DTOs;
using HotelApp.Application.Exceptions;
using HotelApp.Application.Interfaces;
using HotelApp.Application.Services;
using HotelApp.Domain;

public class QuartoServiceTests
{
    private const int HotelId = 1;
    private const int CategoriaId = 5;
    private static readonly DateOnly DataAtual = new(2030, 4, 1);

    [Fact]
    public async Task ObterTodos_Nao_Deve_Incluir_Reserva_Cancelada_No_Mapa()
    {
        var quarto = CriarQuarto(10, "101");

        var reservaAtiva = new Reserva(
            new DateTime(2030, 4, 10),
            new DateTime(2030, 4, 12),
            "Maria",
            10,
            1,
            DataAtual
        );

        var reservaCancelada = new Reserva(
            new DateTime(2030, 4, 15),
            new DateTime(2030, 4, 17),
            "Joao",
            10,
            1,
            DataAtual
        );
        reservaCancelada.Cancelar();

        var service = CriarService(
            new QuartoRepositoryFake(quarto),
            CriarCategoria(),
            [reservaAtiva, reservaCancelada]
        );

        var resultado = await service.ObterTodos();

        resultado.Should().ContainSingle();
        resultado[0].ReservaList.Should().ContainSingle();
        resultado[0].ReservaList![0].NomeDoHospede.Should().Be("Maria");
    }

    [Fact]
    public async Task ObterTodos_Deve_Mostrar_Nome_Atual_Do_Titular_E_Manter_Nome_Salvo_Sem_Vinculo()
    {
        var titular = new Hospede(HotelId, "Maria Ribeiro", TipoDocumento.CPF, "12345678909", null, null);
        typeof(Hospede).GetProperty(nameof(Hospede.Id))!.SetValue(titular, 1);

        var checkIn = new DateTime(2030, 4, 10);
        var checkOut = new DateTime(2030, 4, 12);
        var reservaComTitular = new Reserva(checkIn, checkOut, "Maria Silva", 10, HotelId, DataAtual);
        reservaComTitular.AdicionarHospede(titular, true);
        var reservaSemVinculo = new Reserva(checkIn, checkOut, "Joao", 20, HotelId, DataAtual);

        var service = CriarService(
            new QuartoRepositoryFake(CriarQuarto(10, "101"), CriarQuarto(20, "102")),
            CriarCategoria(),
            [reservaComTitular, reservaSemVinculo],
            [titular]);

        var resultado = await service.ObterTodos();

        var quarto101 = resultado.Should().ContainSingle(quarto => quarto.numero == "101").Which;
        quarto101.ReservaList.Should().ContainSingle().Which.NomeDoHospede.Should().Be("Maria Ribeiro");
        var quarto102 = resultado.Should().ContainSingle(quarto => quarto.numero == "102").Which;
        quarto102.ReservaList.Should().ContainSingle().Which.NomeDoHospede.Should().Be("Joao");
    }

    [Fact]
    public async Task ObterTodos_Deve_Exibir_Nome_Da_Categoria_Inativa_Do_Quarto()
    {
        var quarto = new Quarto("101", CategoriaId, HotelId);
        var categoria = CriarCategoria();
        categoria.Desativar();
        var service = CriarService(new QuartoRepositoryFake(quarto), categoria);

        var resultado = await service.ObterTodos();

        resultado.Should().ContainSingle().Which.tipo.Should().Be("Luxo");
    }

    [Fact]
    public async Task Criar_Deve_Salvar_Quarto_Com_Numero_Normalizado_E_Categoria()
    {
        var repository = new QuartoRepositoryFake();
        var service = CriarService(repository, CriarCategoria());

        await service.Criar(" 101 ", CategoriaId);

        var quarto = (await repository.ObterTodosAsync(HotelId))
            .Should().ContainSingle().Which;
        quarto.Numero.Should().Be("101");
        quarto.CategoriaQuartoId.Should().Be(CategoriaId);
        quarto.HotelId.Should().Be(HotelId);
    }

    [Fact]
    public async Task Criar_Com_Numero_Duplicado_Apos_Normalizar_Nao_Deve_Salvar()
    {
        var existente = new Quarto("101", CategoriaId, HotelId);
        var repository = new QuartoRepositoryFake(existente);
        var service = CriarService(repository, CriarCategoria());

        Func<Task> acao = () => service.Criar(" 101 ", CategoriaId);

        await acao.Should().ThrowAsync<ConflictException>();
        (await repository.ObterTodosAsync(HotelId))
            .Should().ContainSingle().Which.Should().BeSameAs(existente);
    }

    [Theory]
    [InlineData(HotelId, false)]
    [InlineData(2, true)]
    public async Task Criar_Com_Categoria_Inativa_Ou_De_Outro_Hotel_Nao_Deve_Salvar(
        int hotelDaCategoria,
        bool ativa)
    {
        var categoria = CriarCategoria(hotelDaCategoria);
        if (!ativa)
        {
            categoria.Desativar();
        }

        var repository = new QuartoRepositoryFake();
        var service = CriarService(repository, categoria);

        Func<Task> acao = () => service.Criar("101", CategoriaId);

        await acao.Should().ThrowAsync<ArgumentException>();
        (await repository.ObterTodosAsync(HotelId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ObterParaGestao_Deve_Listar_Dados_Dos_Quartos_Do_Hotel()
    {
        var repository = new QuartoRepositoryFake(
            CriarQuarto(10, "101"), CriarQuarto(20, "201", hotelId: 2));
        var service = CriarService(repository, CriarCategoria());

        var resultado = await service.ObterParaGestao();

        resultado.Should().ContainSingle().Which.Should()
            .Be(new QuartoGestaoDto(10, "101", CategoriaId, true));
    }

    [Fact]
    public async Task Atualizar_Deve_Salvar_Numero_Normalizado_E_Nova_Categoria()
    {
        var quarto = CriarQuarto(10, "101", categoriaId: 9);
        var repository = new QuartoRepositoryFake(quarto);
        var service = CriarService(repository, CriarCategoria());

        await service.Atualizar(10, " 102 ", CategoriaId);

        quarto.Numero.Should().Be("102");
        quarto.CategoriaQuartoId.Should().Be(CategoriaId);
        repository.AlteracoesSalvas.Should().Be(1);
    }

    [Fact]
    public async Task Atualizar_Deve_Permitir_Manter_A_Categoria_Inativa_E_O_Proprio_Numero()
    {
        var quarto = CriarQuarto(10, "101");
        var categoria = CriarCategoria();
        categoria.Desativar();
        var repository = new QuartoRepositoryFake(quarto);
        var service = CriarService(repository, categoria);

        await service.Atualizar(10, " 101 ", CategoriaId);

        quarto.CategoriaQuartoId.Should().Be(CategoriaId);
        repository.AlteracoesSalvas.Should().Be(1);
    }

    [Fact]
    public async Task Atualizar_Com_Numero_Duplicado_Nao_Deve_Alterar_O_Quarto()
    {
        var quarto = CriarQuarto(10, "101");
        var repository = new QuartoRepositoryFake(quarto, CriarQuarto(20, "102"));
        var service = CriarService(repository, CriarCategoria());

        Func<Task> acao = () => service.Atualizar(10, " 102 ", CategoriaId);

        await acao.Should().ThrowAsync<ConflictException>();
        quarto.Numero.Should().Be("101");
        repository.AlteracoesSalvas.Should().Be(0);
    }

    [Theory]
    [InlineData(HotelId, false)]
    [InlineData(2, true)]
    public async Task Atualizar_Nao_Deve_Trocar_Para_Categoria_Inativa_Ou_De_Outro_Hotel(
        int hotelDaCategoria,
        bool ativa)
    {
        var quarto = CriarQuarto(10, "101", categoriaId: 9);
        var categoria = CriarCategoria(hotelDaCategoria);
        if (!ativa)
        {
            categoria.Desativar();
        }

        var repository = new QuartoRepositoryFake(quarto);
        var service = CriarService(repository, categoria);

        Func<Task> acao = () => service.Atualizar(10, "102", CategoriaId);

        await acao.Should().ThrowAsync<ArgumentException>();
        quarto.Numero.Should().Be("101");
        quarto.CategoriaQuartoId.Should().Be(9);
        repository.AlteracoesSalvas.Should().Be(0);
    }

    [Fact]
    public async Task Atualizar_Quarto_De_Outro_Hotel_Deve_Lancar_NotFound()
    {
        var quarto = CriarQuarto(10, "101", hotelId: 2);
        var repository = new QuartoRepositoryFake(quarto);
        var service = CriarService(repository, CriarCategoria());

        Func<Task> acao = () => service.Atualizar(10, "102", CategoriaId);

        await acao.Should().ThrowAsync<NotFoundException>();
        quarto.Numero.Should().Be("101");
        repository.AlteracoesSalvas.Should().Be(0);
    }

    internal static Quarto CriarQuarto(int id, string numero, int hotelId = HotelId, int categoriaId = CategoriaId)
    {
        var quarto = new Quarto(numero, categoriaId, hotelId);
        typeof(Quarto).GetProperty(nameof(Quarto.Id))!.SetValue(quarto, id);
        return quarto;
    }

    internal static QuartoService CriarService(
        QuartoRepositoryFake repository,
        CategoriaQuarto categoria,
        List<Reserva>? reservas = null,
        List<Hospede>? hospedes = null,
        IHotelContexto? hotelContexto = null) =>
        new(
            repository,
            new ReservaRepositoryFake(reservas ?? []),
            hotelContexto ?? new HotelContextoFake(HotelId),
            new CategoriaQuartoRepositoryFake(categoria),
            new HospedeRepositoryFake(hospedes ?? []),
            new ReservaServiceTests.HotelRepositoryFake(categoria.HotelId),
            new ReservaServiceTests.RelogioHotelFake(DataAtual));

    internal static CategoriaQuarto CriarCategoria(int hotelId = HotelId)
    {
        var categoria = new CategoriaQuarto(hotelId, "Luxo", null, 2, 2);
        typeof(CategoriaQuarto)
            .GetProperty(nameof(CategoriaQuarto.Id))!
            .SetValue(categoria, CategoriaId);
        return categoria;
    }

    private sealed class HotelContextoFake : IHotelContexto
    {
        private readonly int? _hotelId;

        public HotelContextoFake(int? hotelId)
        {
            _hotelId = hotelId;
        }

        public int? ObterHotelId() => _hotelId;
    }

    internal sealed class QuartoRepositoryFake : IQuartoRepository
    {
        private readonly List<Quarto> _quartos;
        public int AlteracoesSalvas { get; private set; }
        public (int HotelId, int CategoriaId, DateTime CheckIn, DateTime CheckOut)? ConsultaDisponibilidade { get; private set; }

        public QuartoRepositoryFake(params Quarto[] quartos)
        {
            _quartos = quartos.ToList();
        }

        public Task<List<Quarto>> ObterTodosAsync(int hotelId) =>
            Task.FromResult(_quartos.Where(q => q.HotelId == hotelId).ToList());

        public Task<Quarto?> ObterPorIdAsync(int quartoId, int hotelId) =>
            Task.FromResult(_quartos.FirstOrDefault(q => q.Id == quartoId && q.HotelId == hotelId));

        public Task<Quarto?> ObterPorIdComBloqueioAsync(int quartoId, int hotelId) =>
            ObterPorIdAsync(quartoId, hotelId);

        public Task<Quarto?> ObterPorNumeroAsync(string numero, int hotelId) =>
            Task.FromResult(_quartos.FirstOrDefault(q => q.Numero == numero && q.HotelId == hotelId));

        public Task<List<Quarto>> ObterPorIdsAsync(List<int> ids, int hotelId) =>
            Task.FromResult(_quartos.Where(q => ids.Contains(q.Id) && q.HotelId == hotelId).ToList());

        public Task<List<Quarto>> ListarDisponiveisAsync(int hotelId, int categoriaQuartoId, DateTime checkin, DateTime checkout)
        {
            ConsultaDisponibilidade = (hotelId, categoriaQuartoId, checkin, checkout);
            return Task.FromResult(_quartos
                .Where(q => q.HotelId == hotelId && q.CategoriaQuartoId == categoriaQuartoId && q.Ativo)
                .ToList());
        }

        public Task<bool> ExisteNumeroAsync(string numero, int hotelId) =>
            Task.FromResult(_quartos.Any(q => q.Numero == numero && q.HotelId == hotelId));

        public Task AdicionarAsync(Quarto quarto)
        {
            _quartos.Add(quarto);
            return Task.CompletedTask;
        }

        public Task RemoverAsync(int quartoId, int hotelId) => Task.CompletedTask;

        public Task SalvarAlteracoesAsync()
        {
            AlteracoesSalvas++;
            return Task.CompletedTask;
        }
    }

    private sealed class CategoriaQuartoRepositoryFake(CategoriaQuarto categoria)
        : ICategoriaQuartoRepository
    {
        public Task<CategoriaQuarto?> ObterPorIdAsync(int categoriaId, int hotelId) =>
            Task.FromResult<CategoriaQuarto?>(
                categoria.Id == categoriaId && categoria.HotelId == hotelId ? categoria : null);

        public Task<CategoriaQuarto?> ObterPorIdComBloqueioAsync(int idCategoria, int hotelId) =>
            ObterPorIdAsync(idCategoria, hotelId);

        public Task<List<CategoriaQuarto>> ObterTodasAsync(int hotelId) =>
            Task.FromResult<List<CategoriaQuarto>>(categoria.HotelId == hotelId ? [categoria] : []);

        public Task<List<CategoriaQuarto>> ObterAtivasAsync(int hotelId) =>
            Task.FromResult<List<CategoriaQuarto>>(
                categoria.HotelId == hotelId && categoria.Ativa ? [categoria] : []);

        public Task AdicionarAsync(CategoriaQuarto item) => throw new NotSupportedException();

        public Task AtualizarAsync(CategoriaQuarto item) => throw new NotSupportedException();

        public Task<bool> ExisteNomeAsync(string nome, int hotelId, int? categoriaIdIgnorada = null) =>
            throw new NotSupportedException();
    }

    private sealed class HospedeRepositoryFake(List<Hospede> hospedes) : IHospedeRepository
    {
        public Task<List<Hospede>> ObterPorIdsAsync(IReadOnlyCollection<int> hospedeIds, int hotelId) =>
            Task.FromResult(hospedes.Where(h => h.HotelId == hotelId && hospedeIds.Contains(h.Id)).ToList());

        public Task AdicionarAsync(Hospede hospede) => throw new NotSupportedException();

        public Task<Hospede?> ObterPorIdAsync(int id, int hotelId) => throw new NotSupportedException();

        public Task<Hospede?> ObterPorDocumentoAsync(TipoDocumento tipoDocumento, string documentoNormalizado, int hotelId) =>
            throw new NotSupportedException();

        public Task AtualizarAsync(Hospede hospede) => throw new NotSupportedException();
    }

    private sealed class ReservaRepositoryFake : IReservaRepository
    {
        private readonly List<Reserva> _reservas;

        public Task BloquearChaveIdempotenciaAsync(int hotelId, Guid chaveIdempotencia) =>
            Task.CompletedTask;

        public ReservaRepositoryFake(List<Reserva> reservas)
        {
            _reservas = reservas;
        }

        public Task<List<Reserva>> ObterReservasPorQuartoAsync(int quartoId, int hotelId) =>
            Task.FromResult(_reservas);

        public Task<List<Reserva>> ListarReservasParaMapaAsync(int hotelId) =>
            Task.FromResult(_reservas
                .Where(r => r.HotelId == hotelId &&
                    (r.Status == ReservaStatus.Confirmada || r.Status == ReservaStatus.CheckIn))
                .ToList());

        public Task AdicionarReservaAsync(Reserva reserva) => Task.CompletedTask;

        public Task<List<Reserva>> ListarReservasAsync(int hotelId) =>
            Task.FromResult(_reservas);

        public Task DeletarReservaAsync(Reserva reserva) => Task.CompletedTask;

        public Task<Reserva?> ObterReservaPorIdAsync(int id, int hotelId) =>
            Task.FromResult<Reserva?>(null);

        public Task<Reserva?> ObterPorChaveIdempotenciaAsync(
            Guid chaveIdempotencia,
            int hotelId) =>
            Task.FromResult<Reserva?>(_reservas.FirstOrDefault(r =>
                r.ChaveIdempotencia == chaveIdempotencia &&
                r.HotelId == hotelId));

        public Task AtualizarReservaAsync(Reserva reserva) => Task.CompletedTask;

        public Task<int> AtualizarObservacaoAsync(int id, int hotelId, string? observacaoOriginal, string? observacao) =>
            throw new NotSupportedException();

        public Task<int> ContarReservasAsync(ReservaConsultaDto consulta, int hotelId) =>
            Task.FromResult(_reservas.Count);

        public Task<List<Reserva>> ListarReservasPaginadasAsync(
            ReservaConsultaDto consulta,
            int hotelId) => Task.FromResult(_reservas);
    }
}
