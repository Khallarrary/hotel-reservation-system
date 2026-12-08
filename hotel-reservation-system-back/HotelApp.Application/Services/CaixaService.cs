using HotelApp.Application.DTOs;
using HotelApp.Application.Exceptions;
using HotelApp.Application.Interfaces;
using HotelApp.Domain;
using System;
using System.Collections.Generic;
using System.Text;

namespace HotelApp.Application.Services
{
    public class CaixaService
    {
        private readonly ILancamentoContaRepository _lancamentoRepo;
        private readonly IContaReservaRepository _contaRepo;
        private readonly IHotelContexto _hotelContexto;
        private readonly IReservaRepository _reservaRepo;


        public CaixaService(ILancamentoContaRepository repo, IContaReservaRepository contaRepo, IHotelContexto hotelContexto, IReservaRepository reservaRepo    )
        {
            _lancamentoRepo = repo;
            _contaRepo = contaRepo;
            _hotelContexto = hotelContexto;
            _reservaRepo = reservaRepo;
        }

        private async Task<(ContaReserva conta, Reserva reserva)> ObterContaSegura(int reservaId)
        {
            var hotelId = _hotelContexto.ObterHotelId();

            if (!hotelId.HasValue)
                throw new ForbiddenException("Hotel não encontrado");

            var reserva = await _reservaRepo.ObterReservaPorIdAsync(reservaId, hotelId.Value);

            if (reserva == null)
                throw new NotFoundException("Reserva não encontrada");

            var conta = await _contaRepo.ObterPorReservaIdAsync(reservaId);

            if (conta == null)
                throw new NotFoundException("Conta não encontrada");

            return (conta, reserva);

        }

        private async Task<ContaReserva> ObterContaParaLancamento(int reservaId)
        {
            var (conta, reserva) = await ObterContaSegura(reservaId);

            if (reserva.Status == ReservaStatus.Cancelada)
            {
                throw new ConflictException("Não é possível realizar lançamentos em uma reserva cancelada.");
            }

            if (conta.Status == ContaStatus.Encerrada)
            {
                throw new ConflictException("Não é possível realizar lançamentos em uma conta encerrada.");
            }

            return conta;

        }

        private static void ValidarMesmaSolicitacao(LancamentoConta lancamentoExistente, LancamentoTipo tipo, decimal valor, string descricao, FormaPagamento? formaDePagamento)
        {
            var mesmaSolicitacao =
                lancamentoExistente.Tipo == tipo &&
                lancamentoExistente.Valor == valor &&
                lancamentoExistente.Descricao == descricao.Trim() &&
                lancamentoExistente.FormaPagamento == formaDePagamento;

            if (!mesmaSolicitacao)
            {
                throw new ConflictException(
                    "A chave de idempotência já foi utilizada em outra solicitação.");
            }
        }

        public async Task LancarCredito(int reservaId, decimal valor, FormaPagamento formaPagamento, string descricao, Guid chaveIdempotencia)
        {
            if (chaveIdempotencia == Guid.Empty)
            {
                throw new ArgumentException("Chave de idempotência inválida.");
            }

            var conta = await ObterContaParaLancamento(reservaId);

            var lancamentoExistente = await _lancamentoRepo.ObterPorChaveIdempotenciaAsync(chaveIdempotencia, conta.Id);

            if (lancamentoExistente != null)
            {
                ValidarMesmaSolicitacao(
                    lancamentoExistente,
                    LancamentoTipo.Credito,
                    valor,
                    descricao,
                    formaPagamento);
                return;
            }

            var lancamento = new LancamentoConta(
            conta.Id,
            LancamentoTipo.Credito,
            descricao,
            valor,
            formaPagamento,
            chaveIdempotencia
            );

            try
            {
                await _lancamentoRepo.AdicionarAsync(lancamento);
            }
            catch (ChaveIdempotenciaDuplicadaException)
            {
                var lancamentoProcessado =
                    await _lancamentoRepo.ObterPorChaveIdempotenciaAsync(
                        chaveIdempotencia,
                        conta.Id);

                if (lancamentoProcessado == null)
                {
                    throw;
                }

                ValidarMesmaSolicitacao(
                    lancamentoProcessado,
                    LancamentoTipo.Credito,
                    valor,
                    descricao,
                    formaPagamento);
            }
        }


        public async Task LancarDebito(int reservaId, decimal valor, string descricao, Guid chaveIdempotencia)
        {
            if (chaveIdempotencia == Guid.Empty)
            {
                throw new ArgumentException("Chave de idempotência inválida.");
            }


            var conta = await ObterContaParaLancamento(reservaId);


           
            var lancamentoExistente = await _lancamentoRepo.ObterPorChaveIdempotenciaAsync(chaveIdempotencia, conta.Id);

            if(lancamentoExistente != null)
            {
                ValidarMesmaSolicitacao(
                    lancamentoExistente, 
                    LancamentoTipo.Debito, 
                    valor, 
                    descricao, 
                    null);
                return;
            }

            var lancamento = new LancamentoConta(
            conta.Id,
            LancamentoTipo.Debito,
            descricao,
            valor,
            null,
            chaveIdempotencia
            );

            try
            {
                await _lancamentoRepo.AdicionarAsync(lancamento);
            }
            catch (ChaveIdempotenciaDuplicadaException)
            {
                var lancamentoProcessado =
                    await _lancamentoRepo.ObterPorChaveIdempotenciaAsync(
                        chaveIdempotencia,
                        conta.Id);

                if (lancamentoProcessado == null)
                {
                    throw;
                }

                ValidarMesmaSolicitacao(
                    lancamentoProcessado,
                    LancamentoTipo.Debito,
                    valor,
                    descricao,
                    null);
            }
        }

        public async Task<List<LancamentoContaDto>> ListarLancamentosPorReserva(int reservaId)
        {
            var (conta, _) = await ObterContaSegura(reservaId);

            var lancamentos = await _lancamentoRepo.ListarPorContaReservaIdAsync(conta.Id);

           

            return lancamentos.Select(l => new LancamentoContaDto
            {
                Id = l.Id,
                Tipo = l.Tipo.ToString(),
                Descricao = l.Descricao,
                Valor = l.Valor,
                FormaPagamento = l.FormaPagamento?.ToString(),
                DataLancamento = l.DataLancamento
            }).ToList();
        }

        public async Task<CaixaResumoDto> ResumoCaixa(int reservaId) 
        {
            var (conta, reserva) = await ObterContaSegura(reservaId);

            var lancamentos = await ListarLancamentosPorReserva(reservaId);

            var totalDebitos = lancamentos
                .Where(l => l.Tipo == "Debito")
                .Sum(l => l.Valor);

            var totalCreditos = lancamentos
                .Where(l => l.Tipo == "Credito")
                .Sum(l => l.Valor);

            return new CaixaResumoDto
            {
                ReservaId = reservaId,
                CheckIn = reserva.CheckIn,
                CheckOut = reserva.CheckOut,
                ContaReservaId = conta.Id,
                StatusConta = conta.Status.ToString(),
                TotalDebitos = totalDebitos,
                TotalCreditos = totalCreditos,
                Saldo = totalDebitos - totalCreditos,
                Lancamentos = lancamentos,
                StatusReserva = reserva.Status.ToString(),
                ObservacaoReserva = reserva.Observacao
            };
        }

        public async Task EncerrarConta(int reservaId)
        {
            var (conta, reserva) = await ObterContaSegura(reservaId);

            if (reserva.Status != ReservaStatus.CheckOut)
            {
                throw new ConflictException("Reserva deve estar em check-out");
            }

            if (conta.Status != ContaStatus.Pendente)
            {
                throw new ConflictException("Conta deve estar em pendente");
            }

            var resumo = await ResumoCaixa(reservaId);

            var saldo = resumo.Saldo;

            if(saldo != 0m)
            {
                throw new ConflictException("Conta com saldo diferente de zero não pode ser encerrada");
            }

            conta.Encerrar();

            await _contaRepo.AtualizarAsync(conta);
        }
    }
}
