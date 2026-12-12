import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of, Subject } from 'rxjs';
import { CategoriaQuarto, CategoriaQuartoService } from '../../services/categoria-quarto';
import { HospedeService } from '../../services/hospede';
import { QuartoService } from '../../services/quarto';
import { ReservaService } from '../../services/reserva';
import { ReservasComponent } from './reservas';

describe('ReservasComponent: recuperacao da disponibilidade', () => {
  const categoria: CategoriaQuarto = {
    id: 5, nome: 'Luxo', descricao: null, capacidadeFisica: 2, limiteComercial: 2, ativa: true,
  };
  const listarAtivas = vi.fn<CategoriaQuartoService['listarAtivas']>();
  const listarDisponiveis = vi.fn<QuartoService['listarDisponiveis']>();
  const criarPorId = vi.fn<ReservaService['criarPorId']>();
  let componente: ReservasComponent;

  beforeEach(() => {
    listarAtivas.mockReset();
    listarDisponiveis.mockReset();
    criarPorId.mockReset();
    TestBed.configureTestingModule({
      imports: [ReservasComponent],
      providers: [
        { provide: CategoriaQuartoService, useValue: { listarAtivas } },
        { provide: QuartoService, useValue: { listar: () => of([]), listarDisponiveis } },
        { provide: ReservaService, useValue: { criarPorId } },
        { provide: HospedeService, useValue: {} },
        { provide: Router, useValue: {} },
        { provide: ChangeDetectorRef, useValue: { detectChanges: vi.fn() } },
      ],
    });
    componente = new ReservasComponent(
      TestBed.inject(ReservaService),
      TestBed.inject(QuartoService),
      TestBed.inject(ChangeDetectorRef),
      TestBed.inject(Router),
      TestBed.inject(HospedeService),
      TestBed.inject(CategoriaQuartoService),
    );
    vi.spyOn(componente, 'mostrarErro').mockImplementation(texto => {
      componente.mensagemErro = texto;
    });
  });

  it('cria o componente de reservas', async () => {
    const fixture = TestBed.createComponent(ReservasComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.componentInstance).toBeTruthy();
  });

  it.each(['resposta', 'erro'])('ignora %s de categorias de uma abertura anterior', resultado => {
    const consultaAntiga = new Subject<CategoriaQuarto[]>();
    const consultaAtual = new Subject<CategoriaQuarto[]>();
    listarAtivas.mockReturnValueOnce(consultaAntiga).mockReturnValueOnce(consultaAtual);

    componente.alterarFormularioReserva();
    componente.alterarFormularioReserva();
    componente.alterarFormularioReserva();
    consultaAtual.next([categoria]);

    if (resultado === 'resposta') consultaAntiga.next([]);
    else consultaAntiga.error(new Error('Falha antiga'));

    expect(componente.categoriasAtivas).toEqual([categoria]);
    expect(componente.mensagemErro).toBe('');
  });

  it('explica a falha ao buscar categorias na abertura atual', () => {
    const consulta = new Subject<CategoriaQuarto[]>();
    listarAtivas.mockReturnValueOnce(consulta);
    componente.categoriasAtivas = [categoria];

    componente.alterarFormularioReserva();
    consulta.error(new Error('Falha na rede'));

    expect(componente.categoriasAtivas).toEqual([]);
    expect(componente.mensagemErro).toContain('carregar as categorias');
  });

  it.each([true, false])('atualiza os quartos somente em conflito de disponibilidade (%s)', indisponivel => {
    const resposta = new Subject<object>();
    criarPorId.mockReturnValueOnce(resposta);
    const quartoLivre = { id: 22, numero: '102' };
    listarDisponiveis.mockReturnValueOnce(of({ categoriaQuartoId: categoria.id, quantidadeDisponivel: 1, quartos: [quartoLivre] }));
    componente.mostrarFormReserva = true;
    componente.quartoSelecionadoId = 21;
    componente.quartosDisponiveis = [{ id: 21, numero: '101' }];
    componente.categoriaSelecionadaId = categoria.id;
    componente.novaReservaPorNumero.checkIn = '2030-04-02';
    componente.novaReservaPorNumero.checkOut = '2030-04-04';
    componente.titularId = 1;
    componente.hospedesSelecionados = [
      { id: 1, nome: 'Maria', tipoDocumento: 'CPF', documento: '12345678909', email: null, telefone: null },
    ];

    componente.salvarReserva();
    const mensagem = 'A chave de idempotencia ja foi utilizada.';
    resposta.error(new HttpErrorResponse({
      status: 409,
      error: indisponivel ? { code: 'quarto_indisponivel' } : { message: mensagem },
    }));

    expect(componente.salvando).toBe(false);
    expect(componente.hospedesSelecionados).toHaveLength(1);
    if (indisponivel) {
      expect(listarDisponiveis).toHaveBeenCalledWith(categoria.id, '2030-04-02', '2030-04-04');
      expect(componente.quartoSelecionadoId).toBeNull();
      expect(componente.quartosDisponiveis).toEqual([quartoLivre]);
    } else {
      expect(listarDisponiveis).not.toHaveBeenCalled();
      expect(componente.quartoSelecionadoId).toBe(21);
      expect(componente.mensagemErro).toBe(mensagem);
    }
  });
});
