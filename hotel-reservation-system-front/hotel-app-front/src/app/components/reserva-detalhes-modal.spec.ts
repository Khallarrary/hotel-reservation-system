import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { Hospede, HospedeService } from '../services/hospede';
import { ObservacaoReserva, Reserva, ReservaHospedeDetalhe, ReservaService } from '../services/reserva';
import { ReservaDetalhes } from './reserva-detalhes-modal';

describe('ReservaDetalhes', () => {
  let component: ReservaDetalhes;
  let respostaPut: Subject<Hospede>;
  let respostaObservacao: Subject<ObservacaoReserva>;
  let respostaDetalhe: Subject<Reserva>;

  const criarHospede = (id: number, nome: string): ReservaHospedeDetalhe => ({
    id,
    nome,
    tipoDocumento: 'CPF',
    documento: '12345678909',
    email: null,
    telefone: null,
    titular: id === 1,
  });

  beforeEach(() => {
    respostaPut = new Subject<Hospede>();
    respostaObservacao = new Subject<ObservacaoReserva>();
    respostaDetalhe = new Subject<Reserva>();
    const hospedeService: Pick<HospedeService, 'atualizar'> = {
      atualizar: () => respostaPut.asObservable(),
    };
    const reservaService: Pick<ReservaService, 'atualizarObservacao' | 'obterPorId'> = {
      atualizarObservacao: () => respostaObservacao.asObservable(),
      obterPorId: () => respostaDetalhe.asObservable(),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: HospedeService, useValue: hospedeService },
        { provide: ReservaService, useValue: reservaService },
      ],
    });
    component = new ReservaDetalhes(TestBed.inject(HospedeService), TestBed.inject(ReservaService));
  });

  const criarReserva = (status = 'Confirmada'): Reserva => ({
    id: 25,
    checkIn: '2030-04-02',
    checkOut: '2030-04-03',
    nomeDoHospede: 'Maria',
    numeroQuarto: '101',
    quartoId: 10,
    status,
    observacao: 'Nota anterior',
  });

  it('salva somente a observacao e mostra o texto devolvido pelo PATCH', () => {
    const reserva = criarReserva();
    component.reserva = reserva;
    const salvar = vi.spyOn(TestBed.inject(ReservaService), 'atualizarObservacao');
    component.iniciarEdicaoObservacao();
    expect(component.rascunhoObservacao).toBe('Nota anterior');

    component.rascunhoObservacao = '  Chega tarde.  ';
    component.salvarObservacao();
    component.cancelarEdicaoObservacao();
    component.salvarObservacao();

    expect(salvar).toHaveBeenCalledExactlyOnceWith(reserva.id, 'Nota anterior', '  Chega tarde.  ');
    expect(component.edicaoAtiva).toBe(true);
    respostaObservacao.next({ observacao: 'Chega tarde.' });
    respostaObservacao.complete();

    expect(reserva.observacao).toBe('Chega tarde.');
    expect(reserva.status).toBe('Confirmada');
    expect(component.edicaoAtiva).toBe(false);
  });

  it('preserva o rascunho da observacao se a API rejeitar o PATCH', () => {
    const reserva = criarReserva();
    component.reserva = reserva;
    component.iniciarEdicaoObservacao();
    component.rascunhoObservacao = 'Nova nota';
    component.salvarObservacao();

    respostaObservacao.error({ error: { message: 'Reserva encerrada' } });

    expect(component.salvandoObservacao()).toBe(false);
    expect(component.rascunhoObservacao).toBe('Nova nota');
    expect(component.erroObservacao).toBe('Reserva encerrada');
    expect(reserva.observacao).toBe('Nota anterior');
  });

  it('preserva o rascunho no conflito e exige revisar a versao atual antes de salvar', () => {
    const reserva = criarReserva();
    reserva.observacao = null;
    component.reserva = reserva;
    const service = TestBed.inject(ReservaService);
    const salvar = vi.spyOn(service, 'atualizarObservacao');
    const buscar = vi.spyOn(service, 'obterPorId');

    component.iniciarEdicaoObservacao();
    component.rascunhoObservacao = 'Meu texto';
    component.salvarObservacao();
    respostaObservacao.error({ status: 409, error: { message: 'Observacao alterada' } });

    component.salvarObservacao();
    expect(salvar).toHaveBeenCalledExactlyOnceWith(reserva.id, null, 'Meu texto');
    expect(component.conflitoObservacao).toBe(true);

    component.revisarObservacaoAtual();
    expect(buscar).toHaveBeenCalledExactlyOnceWith(reserva.id);
    respostaDetalhe.next({ ...reserva, observacao: 'Nota de outra pessoa' });
    respostaDetalhe.complete();
    expect(component.rascunhoObservacao).toBe('Meu texto');
    expect(component.observacaoRevisada).toBe(true);
    expect(reserva.observacao).toBe('Nota de outra pessoa');
    expect(salvar).toHaveBeenCalledTimes(1);

    respostaObservacao = new Subject<ObservacaoReserva>();
    component.salvarObservacao();
    expect(salvar).toHaveBeenLastCalledWith(reserva.id, 'Nota de outra pessoa', 'Meu texto');
    respostaObservacao.next({ observacao: 'Meu texto' });
    respostaObservacao.complete();
    expect(reserva.observacao).toBe('Meu texto');
  });

  it.each(['CheckOut', 'Cancelada'])('nao permite iniciar edicao da observacao em %s', status => {
    component.reserva = criarReserva(status);
    component.iniciarEdicaoObservacao();

    expect(component.podeEditarObservacao).toBe(false);
    expect(component.rascunhoObservacao).toBeNull();
  });

  it('mantem o rascunho ao tentar trocar de hospede ou fechar o modal', () => {
    const maria = criarHospede(1, 'Maria');
    const joao = criarHospede(2, 'Joao');
    const fechar = vi.fn();
    component.fechar.subscribe(fechar);

    component.alternarHospede(maria.id);
    component.iniciarEdicao(maria);
    component.dadosHospedeEmEdicao!.nome = 'Maria Ribeiro';

    component.alternarHospede(joao.id);
    component.iniciarEdicao(joao);
    component.aoFechar();

    expect(component.hospedeSelecionadoId).toBe(maria.id);
    expect(component.hospedeEmEdicaoId).toBe(maria.id);
    expect(component.dadosHospedeEmEdicao?.nome).toBe('Maria Ribeiro');
    expect(fechar).not.toHaveBeenCalled();

    component.cancelarEdicao();
    component.aoFechar();
    expect(fechar).toHaveBeenCalledOnce();
  });

  it('mantem a mesma edicao durante o PUT e preserva o rascunho se falhar', () => {
    const maria = criarHospede(1, 'Maria');
    const joao = criarHospede(2, 'Joao');
    const hospedeAtualizado = vi.fn();
    component.hospedeAtualizado.subscribe(hospedeAtualizado);

    component.iniciarEdicao(maria);
    component.dadosHospedeEmEdicao!.nome = 'Maria Ribeiro';
    component.salvarEdicao(maria);
    expect(component.salvandoHospede).toBe(true);

    component.iniciarEdicao(joao);
    respostaPut.error({ error: { message: 'Falha no salvamento' } });

    expect(component.salvandoHospede).toBe(false);
    expect(component.hospedeEmEdicaoId).toBe(maria.id);
    expect(component.dadosHospedeEmEdicao?.nome).toBe('Maria Ribeiro');
    expect(component.erroEdicaoHospede).toBe('Falha no salvamento');
    expect(hospedeAtualizado).not.toHaveBeenCalled();
  });
});
