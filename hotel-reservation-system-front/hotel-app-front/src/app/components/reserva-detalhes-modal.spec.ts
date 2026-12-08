import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { Hospede, HospedeService } from '../services/hospede';
import { ReservaHospedeDetalhe } from '../services/reserva';
import { ReservaDetalhes } from './reserva-detalhes-modal';

describe('ReservaDetalhes', () => {
  let component: ReservaDetalhes;
  let respostaPut: Subject<Hospede>;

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
    const hospedeService: Pick<HospedeService, 'atualizar'> = {
      atualizar: () => respostaPut.asObservable(),
    };
    TestBed.configureTestingModule({
      providers: [{ provide: HospedeService, useValue: hospedeService }],
    });
    component = new ReservaDetalhes(TestBed.inject(HospedeService));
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
