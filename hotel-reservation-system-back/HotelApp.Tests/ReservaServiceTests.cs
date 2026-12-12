using FluentAssertions;
using HotelApp.Application.DTOs;
using HotelApp.Application.Exceptions;
using HotelApp.Application.Interfaces;
using HotelApp.Application.Services;
using HotelApp.Domain;
using HotelApp.Infrastructure;

public class ReservaServiceTests
{
    private const int CategoriaQuartoId = 4;
    private static readonly DateOnly DataAtual = new(2030, 4, 1);

    [Fact]
    public async Task Deve_Criar_Reserva_E_Conta_Dentro_Da_Transacao_No_Limite_Comercial()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        const int reservaIdGerado = 25;

        var reservaRepo = new ReservaRepositoryFake(reservaIdGerado);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var titular = CriarHospede(1, hotelId);
        var acompanhante = CriarHospede(2, hotelId, "Acompanhante Teste", "98765432100");
        var service = new ReservaService(
            reservaRepo,
            new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, hotelId), quartoId),
            contaRepo,
            new HotelContextoFake(hotelId),
            transacao,
            new ConsultaSaldoContaFake(0m),
            new RelogioHotelFake(DataAtual),
            new HotelRepositoryFake(hotelId),
            new HospedeRepositoryFake(titular, acompanhante),
            new CategoriaQuartoRepositoryFake(hotelId));

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [
                new CriarReservaHospedeDto { HospedeId = 1, Titular = true },
                new CriarReservaHospedeDto { HospedeId = 2, Titular = false }
            ],
            quartoId,
            Guid.NewGuid());

        transacao.QuantidadeExecucoes.Should().Be(1);
        reservaRepo.ReservaAdicionada.Should().NotBeNull();
        reservaRepo.ReservaAdicionada!.NomeDoHospede.Should().Be(titular.Nome);
        reservaRepo.ReservaAdicionada.Hospedes.Should().HaveCount(2);
        reservaRepo.ReservaAdicionada.Hospedes.Should().ContainSingle(item => item.Titular);
        reservaRepo.ReservaAdicionada.Hospedes.Select(item => item.HospedeId)
            .Should().BeEquivalentTo([1, 2]);
        contaRepo.ContaAdicionada.Should().NotBeNull();
        contaRepo.ContaAdicionada!.ReservaId.Should().Be(reservaIdGerado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nao_Deve_Gravar_Reserva_Nem_Conta_Acima_Do_Limite_Comercial(bool porNumero)
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var hospedeRepo = new HospedeRepositoryFake(
            CriarHospede(1, hotelId),
            CriarHospede(2, hotelId, documento: "98765432100"),
            CriarHospede(3, hotelId, documento: "11144477735"));
        var service = CriarServiceParaCriacao(
            reservaRepo, contaRepo, transacao, hotelId, quartoId, hospedeRepo);
        var checkIn = new DateTime(2030, 4, 2);
        var checkOut = new DateTime(2030, 4, 3);
        var hospedes = CriarHospedesSolicitados(2, 3);
        var chave = Guid.NewGuid();

        Func<Task> acao = porNumero
            ? () => service.CriarReservaPorNumero(checkIn, checkOut, hospedes, "101", chave)
            : () => service.CriarReserva(checkIn, checkOut, hospedes, quartoId, chave);

        await acao.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*solicitada: 3*permitida: 2*");
        reservaRepo.ReservaAdicionada.Should().BeNull();
        contaRepo.QuantidadeAdicoes.Should().Be(0);
        transacao.QuantidadeExecucoes.Should().Be(1);
    }

    [Fact]
    public async Task Deve_Validar_Lotacao_Da_Categoria_Do_Quarto_Relido_Com_Bloqueio()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        const int novaCategoriaId = 5;
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var service = CriarServiceParaCriacao(
            reservaRepo, contaRepo, new TransacaoFake(), hotelId, quartoId,
            new HospedeRepositoryFake(
                CriarHospede(1, hotelId),
                CriarHospede(2, hotelId, documento: "98765432100")),
            new CategoriaQuartoRepositoryFake(hotelId, (novaCategoriaId, 1)),
            new QuartoRepositoryFake(
                new Quarto("101", CategoriaQuartoId, hotelId),
                quartoId,
                new Quarto("101", novaCategoriaId, hotelId)));

        Func<Task> acao = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(2),
            quartoId,
            Guid.NewGuid());

        await acao.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*solicitada: 2*permitida: 1*");
        reservaRepo.ReservaAdicionada.Should().BeNull();
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Usar_Limite_Atual_Da_Categoria_Lida_Com_Bloqueio()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var categoriaRepo = new CategoriaQuartoRepositoryFake(hotelId)
        {
            LimiteNaLeituraComBloqueio = 1
        };
        var service = CriarServiceParaCriacao(
            reservaRepo, contaRepo, new TransacaoFake(), hotelId, quartoId,
            new HospedeRepositoryFake(
                CriarHospede(1, hotelId),
                CriarHospede(2, hotelId, documento: "98765432100")),
            categoriaRepo);

        Func<Task> acao = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(2),
            quartoId,
            Guid.NewGuid());

        await acao.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*solicitada: 2*permitida: 1*");
        reservaRepo.ReservaAdicionada.Should().BeNull();
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Criar_Reserva_Sem_Hospedes()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            new ReservaRepositoryFake(25),
            new ContaReservaRepositoryFake(),
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [],
            quartoId,
            Guid.NewGuid());

        await action.Should().ThrowAsync<ArgumentException>();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Criar_Reserva_Com_Hospede_Duplicado()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            new ReservaRepositoryFake(25),
            new ContaReservaRepositoryFake(),
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [
                new CriarReservaHospedeDto { HospedeId = 1, Titular = true },
                new CriarReservaHospedeDto { HospedeId = 1, Titular = false }
            ],
            quartoId,
            Guid.NewGuid());

        await action.Should().ThrowAsync<ArgumentException>();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Criar_Reserva_Sem_Exatamente_Um_Titular()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            new ReservaRepositoryFake(25),
            new ContaReservaRepositoryFake(),
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [new CriarReservaHospedeDto { HospedeId = 1, Titular = false }],
            quartoId,
            Guid.NewGuid());

        await action.Should().ThrowAsync<ArgumentException>();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Criar_Reserva_Com_Hospede_De_Outro_Hotel()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var transacao = new TransacaoFake();
        var hospedeOutroHotel = CriarHospede(2, hotelId: 2);
        var service = CriarServiceParaCriacao(
            new ReservaRepositoryFake(25),
            new ContaReservaRepositoryFake(),
            transacao,
            hotelId,
            quartoId,
            new HospedeRepositoryFake(hospedeOutroHotel));

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [new CriarReservaHospedeDto { HospedeId = 2, Titular = true }],
            quartoId,
            Guid.NewGuid());

        await action.Should().ThrowAsync<NotFoundException>();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Aceitar_Repeticao_Idempotente_Mesmo_Apos_Reducao_Do_Limite()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var chaveIdempotencia = Guid.NewGuid();
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var categoriaRepo = new CategoriaQuartoRepositoryFake(hotelId);
        var hospedeRepo = new HospedeRepositoryFake(
            CriarHospede(1, hotelId),
            CriarHospede(2, hotelId, documento: "98765432100"));
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId,
            hospedeRepo,
            categoriaRepo);

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(2),
            quartoId,
            chaveIdempotencia);

        categoriaRepo.AlterarLimiteComercial(1);

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(2),
            quartoId,
            chaveIdempotencia);

        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(1);
    }

    [Fact]
    public async Task Nao_Deve_Reutilizar_Mesma_Chave_Com_Dados_Diferentes()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var chaveIdempotencia = Guid.NewGuid();
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId);

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            chaveIdempotencia);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 4),
            CriarHospedesSolicitados(),
            quartoId,
            chaveIdempotencia);

        await action.Should().ThrowAsync<ConflictException>();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(1);
    }

    [Fact]
    public async Task Nao_Deve_Reutilizar_Mesma_Chave_Com_Hospedes_Diferentes()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var chaveIdempotencia = Guid.NewGuid();
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var hospedeRepo = new HospedeRepositoryFake(
            CriarHospede(1, hotelId),
            CriarHospede(2, hotelId, "Acompanhante Teste", "98765432100"));
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId,
            hospedeRepo);

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            chaveIdempotencia);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [
                new CriarReservaHospedeDto { HospedeId = 1, Titular = true },
                new CriarReservaHospedeDto { HospedeId = 2, Titular = false }
            ],
            quartoId,
            chaveIdempotencia);

        await action.Should().ThrowAsync<ConflictException>();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(1);
    }

    [Fact]
    public async Task Nao_Deve_Reutilizar_Mesma_Chave_Com_Titular_Diferente()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var chaveIdempotencia = Guid.NewGuid();
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var hospedeRepo = new HospedeRepositoryFake(
            CriarHospede(1, hotelId),
            CriarHospede(2, hotelId, "Acompanhante Teste", "98765432100"));
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId,
            hospedeRepo);

        await service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [
                new CriarReservaHospedeDto { HospedeId = 1, Titular = true },
                new CriarReservaHospedeDto { HospedeId = 2, Titular = false }
            ],
            quartoId,
            chaveIdempotencia);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            [
                new CriarReservaHospedeDto { HospedeId = 1, Titular = false },
                new CriarReservaHospedeDto { HospedeId = 2, Titular = true }
            ],
            quartoId,
            chaveIdempotencia);

        await action.Should().ThrowAsync<ConflictException>();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(1);
    }

    [Fact]
    public async Task Nao_Deve_Criar_Reserva_Com_Chave_Idempotencia_Vazia()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25);
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            Guid.Empty);

        await action.Should().ThrowAsync<ArgumentException>();
        transacao.QuantidadeExecucoes.Should().Be(0);
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Tratar_Disputa_Concorrente_Da_Mesma_Chave_Como_Sucesso()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25)
        {
            SimularChaveIdempotenciaDuplicada = true
        };
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            Guid.NewGuid());

        await action.Should().NotThrowAsync();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Lancar_Conflito_Quando_Periodo_For_Reservado_Por_Outra_Solicitacao()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25)
        {
            SimularConflitoPeriodo = true
        };
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            Guid.NewGuid());

        await action.Should().ThrowAsync<ConflictException>();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Tratar_Conflito_Periodo_Da_Mesma_Chave_Como_Sucesso_Idempotente()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var reservaRepo = new ReservaRepositoryFake(25)
        {
            SimularConflitoPeriodo = true,
            RegistrarReservaAntesDoConflitoPeriodo = true
        };
        var contaRepo = new ContaReservaRepositoryFake();
        var transacao = new TransacaoFake();
        var service = CriarServiceParaCriacao(
            reservaRepo,
            contaRepo,
            transacao,
            hotelId,
            quartoId);

        Func<Task> action = () => service.CriarReserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            CriarHospedesSolicitados(),
            quartoId,
            Guid.NewGuid());

        await action.Should().NotThrowAsync();
        transacao.QuantidadeExecucoes.Should().Be(1);
        contaRepo.QuantidadeAdicoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Obter_Detalhes_Da_Reserva_Com_Hospedes()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        const int quartoId = 10;
        var titular = CriarHospede(
            1,
            hotelId,
            "Maria Titular",
            "12345678909",
            "maria@email.com",
            "11999999999");
        var acompanhante = CriarHospede(
            2,
            hotelId,
            "Ana Acompanhante",
            "98765432100");
        var reserva = CriarReserva(reservaId, hotelId);
        reserva.AdicionarHospede(titular, true);
        reserva.AdicionarHospede(acompanhante, false);

        var service = new ReservaService(
            new ReservaRepositoryFake(reservaId, reserva),
            new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, hotelId), quartoId),
            new ContaReservaRepositoryFake(),
            new HotelContextoFake(hotelId),
            new TransacaoFake(),
            new ConsultaSaldoContaFake(0m),
            new RelogioHotelFake(DataAtual),
            new HotelRepositoryFake(hotelId),
            new HospedeRepositoryFake(titular, acompanhante),
            new CategoriaQuartoRepositoryFake(hotelId));

        var resultado = await service.ObterReservaPorId(reservaId);

        resultado.NomeDoHospede.Should().Be("Maria Titular");
        resultado.NumeroQuarto.Should().Be("101");
        resultado.Hospedes.Should().HaveCount(2);
        resultado.Hospedes[0].Titular.Should().BeTrue();
        resultado.Hospedes[0].Nome.Should().Be("Maria Titular");
        resultado.Hospedes[0].Email.Should().Be("maria@email.com");
        resultado.Hospedes[0].Telefone.Should().Be("11999999999");
        resultado.Hospedes[1].Nome.Should().Be("Ana Acompanhante");
    }

    [Fact]
    public async Task Deve_Salvar_Observacao_Devolver_No_Detalhe_E_Permitir_Limpar()
    {
        var reserva = CriarReserva(25, 1);
        var service = CriarServiceParaObservacao(reserva);

        var observacao = await service.AtualizarObservacaoAsync(reserva.Id, null, "  Chega tarde.\nPreparar berco.  ");
        var detalhe = await service.ObterReservaPorId(reserva.Id);

        observacao.Should().Be("Chega tarde.\nPreparar berco.");
        detalhe.Observacao.Should().Be(observacao);
        reserva.Status.Should().Be(ReservaStatus.Confirmada);

        (await service.AtualizarObservacaoAsync(reserva.Id, observacao, " \t ")).Should().BeNull();
        (await service.ObterReservaPorId(reserva.Id)).Observacao.Should().BeNull();
    }

    [Theory]
    [InlineData(ReservaStatus.CheckIn)]
    [InlineData(ReservaStatus.CheckOut)]
    [InlineData(ReservaStatus.Cancelada)]
    public async Task Deve_Permitir_Editar_Observacao_Somente_Em_Reserva_Ativa(ReservaStatus status)
    {
        var reserva = CriarReserva(25, 1);
        var service = CriarServiceParaObservacao(reserva);
        await service.AtualizarObservacaoAsync(reserva.Id, null, "Nota original");

        if (status == ReservaStatus.Cancelada)
        {
            reserva.Cancelar();
        }
        else
        {
            reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));
            if (status == ReservaStatus.CheckOut)
            {
                reserva.RealizarCheckOut(new DateOnly(2030, 4, 3), false);
            }
        }

        if (status == ReservaStatus.CheckIn)
        {
            (await service.AtualizarObservacaoAsync(reserva.Id, "Nota original", "Nova nota")).Should().Be("Nova nota");
        }
        else
        {
            Func<Task> acao = () => service.AtualizarObservacaoAsync(reserva.Id, "Nota original", "Nova nota");
            await acao.Should().ThrowAsync<ConflictException>();
            reserva.Observacao.Should().Be("Nota original");
        }
    }

    [Fact]
    public async Task Nao_Deve_Editar_Observacao_De_Reserva_De_Outro_Hotel()
    {
        var reserva = CriarReserva(25, 2);
        var service = CriarServiceParaObservacao(reserva);
        Func<Task> acao = () => service.AtualizarObservacaoAsync(reserva.Id, null, "Nova nota");

        await acao.Should().ThrowAsync<NotFoundException>();
        reserva.Observacao.Should().BeNull();
    }

    [Fact]
    public async Task Nao_Deve_Salvar_Observacao_Acima_Do_Limite()
    {
        var reserva = CriarReserva(25, 1);
        var service = CriarServiceParaObservacao(reserva);
        var texto = new string('x', Reserva.TamanhoMaximoObservacao + 1);
        Func<Task> acao = () => service.AtualizarObservacaoAsync(reserva.Id, null, texto);

        await acao.Should().ThrowAsync<ArgumentException>();
        reserva.Observacao.Should().BeNull();
    }

    [Fact]
    public async Task Nao_Deve_Sobrescrever_Observacao_Quando_Texto_Original_Ficou_Desatualizado()
    {
        var reserva = CriarReserva(25, 1);
        var service = CriarServiceParaObservacao(reserva);
        var original = (await service.ObterReservaPorId(reserva.Id)).Observacao;
        await service.AtualizarObservacaoAsync(reserva.Id, original, "Primeira alteracao");

        Func<Task> acao = () => service.AtualizarObservacaoAsync(reserva.Id, original, "Segunda alteracao");

        await acao.Should().ThrowAsync<ConflictException>()
            .WithMessage("A observação foi alterada em outra sessão.");
        reserva.Observacao.Should().Be("Primeira alteracao");
    }

    [Fact]
    public async Task Deve_Listar_Nome_Atual_Do_Titular_E_Manter_Nome_Salvo_Sem_Vinculo()
    {
        const int hotelId = 1;
        const int quartoId = 10;
        var titular = CriarHospede(1, hotelId, "Maria Titular", "12345678909");
        var reservaComTitular = CriarReserva(25, hotelId);
        reservaComTitular.AdicionarHospede(titular, true);
        var reservaSemTitular = CriarReserva(26, hotelId);
        var reservaRepo = new ReservaRepositoryFake(27)
        {
            ReservasDaPagina = [reservaComTitular, reservaSemTitular]
        };
        var service = new ReservaService(
            reservaRepo,
            new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, hotelId), quartoId),
            new ContaReservaRepositoryFake(),
            new HotelContextoFake(hotelId),
            new TransacaoFake(),
            new ConsultaSaldoContaFake(0m),
            new RelogioHotelFake(DataAtual),
            new HotelRepositoryFake(hotelId),
            new HospedeRepositoryFake(titular),
            new CategoriaQuartoRepositoryFake(hotelId));

        var resultado = await service.ListarReservasPaginadas(new ReservaConsultaDto());

        resultado.Itens.Should().SatisfyRespectively(
            item => item.NomeDoHospede.Should().Be("Maria Titular"),
            item => item.NomeDoHospede.Should().Be(reservaSemTitular.NomeDoHospede));
    }

    [Fact]
    public async Task Deve_Cancelar_Reserva_E_Encerrar_Conta_Quando_Saldo_Estiver_Zerado()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(0m),
            contaRepo,
            transacao);

        await service.CancelarReserva(reservaId);

        reserva.Status.Should().Be(ReservaStatus.Cancelada);
        conta.Status.Should().Be(ContaStatus.Encerrada);
        reservaRepo.ReservaAtualizada.Should().BeSameAs(reserva);
        contaRepo.ContaAtualizada.Should().BeSameAs(conta);
        transacao.QuantidadeExecucoes.Should().Be(1);
    }

    [Fact]
    public async Task Nao_Deve_Cancelar_Reserva_Quando_Saldo_For_Diferente_De_Zero()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(50m),
            contaRepo,
            transacao);

        Func<Task> action = () => service.CancelarReserva(reservaId);

        await action.Should().ThrowAsync<ConflictException>();
        reserva.Status.Should().Be(ReservaStatus.Confirmada);
        conta.Status.Should().Be(ContaStatus.Aberta);
        reservaRepo.ReservaAtualizada.Should().BeNull();
        contaRepo.ContaAtualizada.Should().BeNull();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Cancelar_Reserva_Quando_Conta_Nao_Existir()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var consultaSaldo = new ConsultaSaldoContaFake(0m);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            consultaSaldo,
            new ContaReservaRepositoryFake(),
            transacao);

        Func<Task> action = () => service.CancelarReserva(reservaId);

        await action.Should().ThrowAsync<NotFoundException>();
        reserva.Status.Should().Be(ReservaStatus.Confirmada);
        consultaSaldo.QuantidadeConsultas.Should().Be(0);
        reservaRepo.ReservaAtualizada.Should().BeNull();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Nao_Deve_Cancelar_Reserva_De_Outro_Hotel()
    {
        const int hotelIdAutenticado = 1;
        const int reservaId = 25;
        var reservaOutroHotel = CriarReserva(reservaId, hotelId: 2);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reservaOutroHotel);
        var consultaSaldo = new ConsultaSaldoContaFake(0m);
        var service = CriarService(reservaRepo, hotelIdAutenticado, consultaSaldo);

        Func<Task> action = () => service.CancelarReserva(reservaId);

        await action.Should().ThrowAsync<NotFoundException>();
        consultaSaldo.QuantidadeConsultas.Should().Be(0);
        reservaRepo.ReservaAtualizada.Should().BeNull();
    }

    private static ReservaService CriarService(
        ReservaRepositoryFake reservaRepo,
        int hotelId,
        IConsultaSaldoConta consultaSaldo,
        ContaReservaRepositoryFake? contaRepo = null,
        TransacaoFake? transacao = null,
        DateOnly? dataAtual = null)
    {
        return new ReservaService(
            reservaRepo,
            new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, hotelId), 10),
            contaRepo ?? new ContaReservaRepositoryFake(),
            new HotelContextoFake(hotelId),
            transacao ?? new TransacaoFake(),
            consultaSaldo,
            new RelogioHotelFake(dataAtual ?? DataAtual),
            new HotelRepositoryFake(hotelId),
            new HospedeRepositoryFake(),
            new CategoriaQuartoRepositoryFake(hotelId));
    }

    private static ReservaService CriarServiceParaCriacao(
        ReservaRepositoryFake reservaRepo,
        ContaReservaRepositoryFake contaRepo,
        TransacaoFake transacao,
        int hotelId,
        int quartoId,
        HospedeRepositoryFake? hospedeRepo = null,
        CategoriaQuartoRepositoryFake? categoriaRepo = null,
        QuartoRepositoryFake? quartoRepo = null)
    {
        return new ReservaService(
            reservaRepo,
            quartoRepo ?? new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, hotelId), quartoId),
            contaRepo,
            new HotelContextoFake(hotelId),
            transacao,
            new ConsultaSaldoContaFake(0m),
            new RelogioHotelFake(DataAtual),
            new HotelRepositoryFake(hotelId),
            hospedeRepo ?? new HospedeRepositoryFake(CriarHospede(1, hotelId)),
            categoriaRepo ?? new CategoriaQuartoRepositoryFake(hotelId));
    }

    private static IReadOnlyCollection<CriarReservaHospedeDto> CriarHospedesSolicitados(params int[] acompanhantes) =>
    [
        new CriarReservaHospedeDto
        {
            HospedeId = 1,
            Titular = true
        },
        .. acompanhantes.Select(id => new CriarReservaHospedeDto { HospedeId = id })
    ];

    private static Hospede CriarHospede(
        int hospedeId,
        int hotelId,
        string nome = "Hospede Teste",
        string documento = "12345678909",
        string? email = null,
        string? telefone = null)
    {
        var hospede = new Hospede(
            hotelId,
            nome,
            TipoDocumento.CPF,
            documento,
            email,
            telefone);

        typeof(Hospede)
            .GetProperty(nameof(Hospede.Id))!
            .SetValue(hospede, hospedeId);

        return hospede;
    }

    private static ReservaService CriarServiceParaObservacao(Reserva reserva) =>
        new(
            new ReservaRepositoryFake(reserva.Id, reserva),
            new QuartoRepositoryFake(new Quarto("101", CategoriaQuartoId, 1), reserva.QuartoId),
            new ContaReservaRepositoryFake(),
            new HotelContextoFake(1),
            new TransacaoFake(),
            new ConsultaSaldoContaFake(0m),
            new RelogioHotelFake(DataAtual),
            new HotelRepositoryFake(1),
            new HospedeRepositoryFake(),
            new CategoriaQuartoRepositoryFake(1));

    private static Reserva CriarReserva(int reservaId, int hotelId)
    {
        var reserva = new Reserva(
            new DateTime(2030, 4, 2),
            new DateTime(2030, 4, 3),
            "Hospede Teste",
            10,
            hotelId,
            DataAtual);

        typeof(Reserva)
            .GetProperty(nameof(Reserva.Id))!
            .SetValue(reserva, reservaId);

        return reserva;
    }

    private class TransacaoFake : ITransacao
    {
        public int QuantidadeExecucoes { get; private set; }

        public async Task ExecutarAsync(Func<Task> operacao)
        {
            QuantidadeExecucoes++;
            await operacao();
        }
    }

    private class HotelContextoFake : IHotelContexto
    {
        private readonly int _hotelId;

        public HotelContextoFake(int hotelId)
        {
            _hotelId = hotelId;
        }

        public int? ObterHotelId() => _hotelId;
    }

    internal class RelogioHotelFake : IRelogioHotel
    {
        private readonly DateOnly _dataAtual;

        public RelogioHotelFake(DateOnly dataAtual)
        {
            _dataAtual = dataAtual;
        }

        public DateOnly ObterDataAtual(string fusoHorario) => _dataAtual;
    }

    internal class HotelRepositoryFake : IHotelRepository
    {
        private readonly int _hotelId;
        private readonly Hotel _hotel = new(
            "Hotel Teste",
            "12.345.678/0001-90",
            "America/Sao_Paulo");

        public HotelRepositoryFake(int hotelId)
        {
            _hotelId = hotelId;
        }

        public Task<Hotel?> ObterPorIdAsync(int id) =>
            Task.FromResult<Hotel?>(id == _hotelId ? _hotel : null);

        public Task AdicionarAsync(Hotel hotel) => Task.CompletedTask;

        public Task<Hotel?> ObterPorDocumentoAsync(string documento) =>
            Task.FromResult<Hotel?>(null);

        public Task<List<Hotel>> ListarAsync() =>
            Task.FromResult(new List<Hotel>());

        public Task AtualizarAsync(Hotel hotel) => Task.CompletedTask;
    }

    private class HospedeRepositoryFake : IHospedeRepository
    {
        private readonly List<Hospede> _hospedes;

        public HospedeRepositoryFake(params Hospede[] hospedes)
        {
            _hospedes = hospedes.ToList();
        }

        public Task AdicionarAsync(Hospede hospede) => Task.CompletedTask;

        public Task<Hospede?> ObterPorIdAsync(int id, int hotelId) =>
            Task.FromResult(
                _hospedes.FirstOrDefault(hospede =>
                    hospede.Id == id &&
                    hospede.HotelId == hotelId));

        public Task<Hospede?> ObterPorDocumentoAsync(
            TipoDocumento tipoDocumento,
            string documentoNormalizado,
            int hotelId) =>
            Task.FromResult(
                _hospedes.FirstOrDefault(hospede =>
                    hospede.TipoDocumento == tipoDocumento &&
                    hospede.Documento == documentoNormalizado &&
                    hospede.HotelId == hotelId));

        public Task AtualizarAsync(Hospede hospede) => Task.CompletedTask;

        public Task<List<Hospede>> ObterPorIdsAsync(
            IReadOnlyCollection<int> hospedeIds,
            int hotelId) =>
            Task.FromResult(
                _hospedes
                    .Where(hospede =>
                        hospede.HotelId == hotelId &&
                        hospedeIds.Contains(hospede.Id))
                    .ToList());
    }

    private class ConsultaSaldoContaFake : IConsultaSaldoConta
    {
        private readonly decimal _saldo;

        public int QuantidadeConsultas { get; private set; }

        public ConsultaSaldoContaFake(decimal saldo)
        {
            _saldo = saldo;
        }

        public Task<decimal> ObterSaldoAsync(int reservaId)
        {
            QuantidadeConsultas++;
            return Task.FromResult(_saldo);
        }
    }

    private class ReservaRepositoryFake : IReservaRepository
    {
        private readonly int _reservaIdGerado;

        private Reserva? _reservaExistente;

        public Reserva? ReservaAdicionada { get; private set; }
        public Reserva? ReservaAtualizada { get; private set; }
        public List<Reserva> ReservasDaPagina { get; init; } = [];
        public bool SimularChaveIdempotenciaDuplicada { get; set; }
        public bool SimularConflitoPeriodo { get; set; }
        public bool RegistrarReservaAntesDoConflitoPeriodo { get; set; }

        public ReservaRepositoryFake(int reservaIdGerado, Reserva? reservaExistente = null)
        {
            _reservaIdGerado = reservaIdGerado;
            _reservaExistente = reservaExistente;
        }

        public Task AdicionarReservaAsync(Reserva reserva)
        {
            typeof(Reserva)
                .GetProperty(nameof(Reserva.Id))!
                .SetValue(reserva, _reservaIdGerado);

            if (SimularChaveIdempotenciaDuplicada)
            {
                SimularChaveIdempotenciaDuplicada = false;
                _reservaExistente = reserva;

                throw new ChaveIdempotenciaDuplicadaException(
                    "A tentativa de criação da reserva já foi processada.",
                    new InvalidOperationException());
            }

            if (SimularConflitoPeriodo)
            {
                if (RegistrarReservaAntesDoConflitoPeriodo)
                {
                    _reservaExistente = reserva;
                }

                throw new ConflitoPeriodoReservaException(
                    "O quarto já possui uma reserva no período informado.",
                    new InvalidOperationException());
            }

            ReservaAdicionada = reserva;
            _reservaExistente = reserva;
            return Task.CompletedTask;
        }

        public Task<List<Reserva>> ObterReservasPorQuartoAsync(int quartoId, int hotelId) =>
            Task.FromResult(new List<Reserva>());

        public Task<List<Reserva>> ListarReservasParaMapaAsync(int hotelId) =>
            Task.FromResult(new List<Reserva>());

        public Task<List<Reserva>> ListarReservasAsync(int hotelId) =>
            Task.FromResult(new List<Reserva>());

        public Task DeletarReservaAsync(Reserva reserva) => Task.CompletedTask;

        public Task<Reserva?> ObterReservaPorIdAsync(int id, int hotelId) =>
            Task.FromResult<Reserva?>(
                _reservaExistente?.Id == id && _reservaExistente.HotelId == hotelId
                    ? _reservaExistente
                    : null);

        public Task<Reserva?> ObterPorChaveIdempotenciaAsync(
            Guid chaveIdempotencia,
            int hotelId) =>
            Task.FromResult<Reserva?>(
                _reservaExistente?.ChaveIdempotencia == chaveIdempotencia &&
                _reservaExistente.HotelId == hotelId
                    ? _reservaExistente
                    : null);

        public Task BloquearChaveIdempotenciaAsync(int hotelId, Guid chaveIdempotencia) =>
            Task.CompletedTask;

        public Task AtualizarReservaAsync(Reserva reserva)
        {
            ReservaAtualizada = reserva;
            return Task.CompletedTask;
        }

        public async Task<int> AtualizarObservacaoAsync(
            int id, int hotelId, string? observacaoOriginal, string? observacao)
        {
            var reserva = await ObterReservaPorIdAsync(id, hotelId);
            if (reserva?.Status is not (ReservaStatus.Confirmada or ReservaStatus.CheckIn) ||
                reserva.Observacao != observacaoOriginal)
            {
                return 0;
            }

            typeof(Reserva).GetProperty(nameof(Reserva.Observacao))!.SetValue(reserva, observacao);
            return 1;
        }

        public Task<int> ContarReservasAsync(ReservaConsultaDto consulta, int hotelId) =>
            Task.FromResult(ReservasDaPagina.Count);

        public Task<List<Reserva>> ListarReservasPaginadasAsync(
            ReservaConsultaDto consulta,
            int hotelId) => Task.FromResult(ReservasDaPagina);
    }

    private class QuartoRepositoryFake : IQuartoRepository
    {
        private readonly Quarto _quarto;
        private readonly Quarto _quartoRelido;

        public QuartoRepositoryFake(Quarto quarto, int quartoId, Quarto? quartoRelido = null)
        {
            _quarto = quarto;
            _quartoRelido = quartoRelido ?? quarto;

            var propriedadeId = typeof(Quarto).GetProperty(nameof(Quarto.Id))!;
            propriedadeId.SetValue(_quarto, quartoId);

            if (quartoRelido is not null)
                propriedadeId.SetValue(_quartoRelido, quartoId);
        }

        public Task<Quarto?> ObterPorIdAsync(int quartoId, int hotelId) =>
            Task.FromResult<Quarto?>(
                _quarto.Id == quartoId && _quarto.HotelId == hotelId ? _quarto : null);

        public Task<Quarto?> ObterPorIdComBloqueioAsync(int quartoId, int hotelId) =>
            Task.FromResult<Quarto?>(
                _quartoRelido.Id == quartoId && _quartoRelido.HotelId == hotelId ? _quartoRelido : null);

        public Task<List<Quarto>> ObterTodosAsync(int hotelId) =>
            Task.FromResult(new List<Quarto>());

        public Task RemoverAsync(int quartoId, int hotelId) => Task.CompletedTask;

        public Task AdicionarAsync(Quarto quarto) => Task.CompletedTask;

        public Task SalvarAlteracoesAsync() => Task.CompletedTask;

        public Task<bool> ExisteNumeroAsync(string numero, int hotelId) =>
            Task.FromResult(false);

        public Task<Quarto?> ObterPorNumeroAsync(string numero, int hotelId) =>
            Task.FromResult<Quarto?>(
                _quarto.Numero == numero && _quarto.HotelId == hotelId ? _quarto : null);

        public Task<List<Quarto>> ObterPorIdsAsync(List<int> ids, int hotelId) =>
            Task.FromResult(new List<Quarto>());

        public Task<List<Quarto>> ListarDisponiveisAsync(int hotelId, int categoriaQuartoId, DateTime checkin, DateTime checkout) =>
            throw new NotSupportedException();
    }

    private sealed class CategoriaQuartoRepositoryFake : ICategoriaQuartoRepository
    {
        private readonly CategoriaQuarto _categoria;
        private readonly List<CategoriaQuarto> _categorias;

        public int? LimiteNaLeituraComBloqueio { get; init; }

        public CategoriaQuartoRepositoryFake(int hotelId, params (int Id, int LimiteComercial)[] outrasCategorias)
        {
            _categoria = CriarCategoria(hotelId, CategoriaQuartoId, 2);
            _categorias = [
                _categoria,
                .. outrasCategorias.Select(item => CriarCategoria(hotelId, item.Id, item.LimiteComercial))
            ];
        }

        private static CategoriaQuarto CriarCategoria(int hotelId, int categoriaId, int limiteComercial)
        {
            var categoria = new CategoriaQuarto(hotelId, "Luxo", null, capacidadeFisica: 3, limiteComercial);
            typeof(CategoriaQuarto).GetProperty(nameof(CategoriaQuarto.Id))!
                .SetValue(categoria, categoriaId);
            return categoria;
        }

        public void AlterarLimiteComercial(int limiteComercial) =>
            _categoria.AtualizarDados(_categoria.Nome, _categoria.Descricao, _categoria.CapacidadeFisica, limiteComercial);

        public Task<CategoriaQuarto?> ObterPorIdAsync(int categoriaId, int hotelId) =>
            Task.FromResult(_categorias.SingleOrDefault(c => c.Id == categoriaId && c.HotelId == hotelId));

        public async Task<CategoriaQuarto?> ObterPorIdComBloqueioAsync(int idCategoria, int hotelId)
        {
            var categoria = await ObterPorIdAsync(idCategoria, hotelId);
            if (categoria is null || LimiteNaLeituraComBloqueio is not int limite)
                return categoria;

            return CriarCategoria(hotelId, idCategoria, limite);
        }

        public Task AdicionarAsync(CategoriaQuarto categoria) => throw new NotSupportedException();

        public Task<List<CategoriaQuarto>> ObterTodasAsync(int hotelId) => throw new NotSupportedException();

        public Task<List<CategoriaQuarto>> ObterAtivasAsync(int hotelId) => throw new NotSupportedException();

        public Task<bool> ExisteNomeAsync(string nome, int hotelId, int? categoriaIdIgnorada = null) =>
            throw new NotSupportedException();

        public Task AtualizarAsync(CategoriaQuarto categoria) => throw new NotSupportedException();
    }

    private class ContaReservaRepositoryFake : IContaReservaRepository
    {
        private readonly ContaReserva? _contaExistente;

        public ContaReserva? ContaAdicionada { get; private set; }
        public ContaReserva? ContaAtualizada { get; private set; }
        public int QuantidadeAdicoes { get; private set; }

        public ContaReservaRepositoryFake(ContaReserva? contaExistente = null)
        {
            _contaExistente = contaExistente;
        }

        public Task AdicionarAsync(ContaReserva conta)
        {
            QuantidadeAdicoes++;
            ContaAdicionada = conta;
            return Task.CompletedTask;
        }

        public Task<ContaReserva?> ObterPorReservaIdAsync(int reservaId) =>
            Task.FromResult<ContaReserva?>(
                _contaExistente?.ReservaId == reservaId ? _contaExistente : null);

        public Task<ContaReserva?> ObterPorIdAsync(int id) =>
            Task.FromResult<ContaReserva?>(null);

        public Task AtualizarAsync(ContaReserva conta)
        {
            ContaAtualizada = conta;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Deve_Realizar_CheckOut_E_Encerrar_Conta_Quando_Saldo_For_Zero()
    {
        const int hotelId = 1;
        const int reservaId = 25;

        var reserva = CriarReserva(reservaId, hotelId);
        reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));

        var conta = new ContaReserva(reservaId);


        var consultaSaldo = new ConsultaSaldoContaFake(0m);

        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();

        var service = CriarService(
        reservaRepo,
        hotelId,
        consultaSaldo,
        contaRepo,
        transacao,
        dataAtual: new DateOnly(2030, 4, 3));
        

        var dto = new RealizarCheckOutDto
        {
            ConfirmarCheckOutAntecipado = false,
            ConfirmarSaldoAberto = false
        };



        await service.RealizarCheckOut(reservaId, dto);

        reserva.Status.Should().Be(ReservaStatus.CheckOut);
        conta.Status.Should().Be(ContaStatus.Encerrada);
        conta.DataEncerramento.Should().NotBeNull();

        reservaRepo.ReservaAtualizada.Should().BeSameAs(reserva);
        contaRepo.ContaAtualizada.Should().BeSameAs(conta);
        transacao.QuantidadeExecucoes.Should().Be(1);

    }

    [Fact]
    public async Task Deve_Bloquear_CheckOut_Com_Saldo_Aberto_Sem_Confirmacao()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(150m),
            contaRepo,
            transacao,
            dataAtual: new DateOnly(2030, 4, 3));
        var dto = new RealizarCheckOutDto
        {
            ConfirmarCheckOutAntecipado = false,
            ConfirmarSaldoAberto = false
        };

        Func<Task> action = () => service.RealizarCheckOut(reservaId, dto);

        await action.Should().ThrowAsync<ConflictException>();
        reserva.Status.Should().Be(ReservaStatus.CheckIn);
        conta.Status.Should().Be(ContaStatus.Aberta);
        reservaRepo.ReservaAtualizada.Should().BeNull();
        contaRepo.ContaAtualizada.Should().BeNull();
        transacao.QuantidadeExecucoes.Should().Be(0);
    }

    [Fact]
    public async Task Deve_Realizar_CheckOut_E_Marcar_Conta_Pendente_Quando_Saldo_Aberto_For_Confirmado()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(150m),
            contaRepo,
            transacao,
            dataAtual: new DateOnly(2030, 4, 3));
        var dto = new RealizarCheckOutDto
        {
            ConfirmarCheckOutAntecipado = false,
            ConfirmarSaldoAberto = true
        };

        await service.RealizarCheckOut(reservaId, dto);

        reserva.Status.Should().Be(ReservaStatus.CheckOut);
        conta.Status.Should().Be(ContaStatus.Pendente);
        conta.DataEncerramento.Should().BeNull();
        reservaRepo.ReservaAtualizada.Should().BeSameAs(reserva);
        contaRepo.ContaAtualizada.Should().BeSameAs(conta);
        transacao.QuantidadeExecucoes.Should().Be(1);
    }

    [Fact]
    public async Task Deve_Bloquear_CheckOut_Antecipado_Sem_Confirmacao_No_Service()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(0m),
            contaRepo,
            transacao,
            dataAtual: new DateOnly(2030, 4, 2));
        var dto = new RealizarCheckOutDto
        {
            ConfirmarCheckOutAntecipado = false,
            ConfirmarSaldoAberto = false
        };

        Func<Task> action = () => service.RealizarCheckOut(reservaId, dto);

        await action.Should().ThrowAsync<ArgumentException>();
        reserva.Status.Should().Be(ReservaStatus.CheckIn);
        conta.Status.Should().Be(ContaStatus.Aberta);
        reservaRepo.ReservaAtualizada.Should().BeNull();
        contaRepo.ContaAtualizada.Should().BeNull();
        transacao.QuantidadeExecucoes.Should().Be(1);
    }

    [Fact]
    public async Task Deve_Realizar_CheckOut_Antecipado_E_Encerrar_Conta_Quando_Confirmado_E_Saldo_For_Zero()
    {
        const int hotelId = 1;
        const int reservaId = 25;
        var reserva = CriarReserva(reservaId, hotelId);
        reserva.RealizarCheckIn(new DateOnly(2030, 4, 2));
        var conta = new ContaReserva(reservaId);
        var reservaRepo = new ReservaRepositoryFake(reservaId, reserva);
        var contaRepo = new ContaReservaRepositoryFake(conta);
        var transacao = new TransacaoFake();
        var service = CriarService(
            reservaRepo,
            hotelId,
            new ConsultaSaldoContaFake(0m),
            contaRepo,
            transacao,
            dataAtual: new DateOnly(2030, 4, 2));
        var dto = new RealizarCheckOutDto
        {
            ConfirmarCheckOutAntecipado = true,
            ConfirmarSaldoAberto = false
        };

        await service.RealizarCheckOut(reservaId, dto);

        reserva.Status.Should().Be(ReservaStatus.CheckOut);
        conta.Status.Should().Be(ContaStatus.Encerrada);
        conta.DataEncerramento.Should().NotBeNull();
        reservaRepo.ReservaAtualizada.Should().BeSameAs(reserva);
        contaRepo.ContaAtualizada.Should().BeSameAs(conta);
        transacao.QuantidadeExecucoes.Should().Be(1);
    }
}
