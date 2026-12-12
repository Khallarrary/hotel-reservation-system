import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { ReservaService, Reserva, ReservaPorNumero, CriarReservaPorId } from '../../services/reserva';
import { QuartoDisponivel, QuartoService } from '../../services/quarto';
import { CategoriaQuartoService, CategoriaQuarto } from '../../services/categoria-quarto'
import { ReservaDetalhes } from '../../components/reserva-detalhes-modal'
import { FormsModule } from '@angular/forms';
import { ChangeDetectorRef } from '@angular/core';
import { ReservaDetalhesBase } from '../../shared/reserva-detalhes-base';
import {
  calcularDuracaoNaTimeline,
  calcularOffsetNaTimeline,
  gerarDiasTimeline,
  reservaEstaNaTimeline
} from '../../shared/reserva-timeline';

import {
  BuscarHospede,
  CriarHospede,
  Hospede,
  HospedeService
} from '../../services/hospede';



@Component({
  selector: 'app-reservas',
  standalone: true,
  imports: [CommonModule, FormsModule, ReservaDetalhes],
  templateUrl: './reservas.html',
  styleUrl: './reservas.css'
})

export class ReservasComponent extends ReservaDetalhesBase implements OnInit
{
  quartos: any[] = [];
  dias: Date[] = []; 
  inicioTimeLine = new Date();
  

  constructor(reservaService: ReservaService, private quartoService: QuartoService,
  cdr: ChangeDetectorRef, router: Router, private hospedeService: HospedeService, private categoriaQuartoService: CategoriaQuartoService){
    super(reservaService, router, cdr);
  }

  protected recarregarDados(): void {
    this.carregarQuartos();
  }

  ngOnInit(): void {
    this.inicioTimeLine.setHours(0, 0, 0, 0);
    this.gerarDias();
    this.carregarQuartos();
  }


  gerarDias() {
  this.dias = gerarDiasTimeline(this.inicioTimeLine, 10);
}

reservaEstaVisivel(reserva: any): boolean{
  return reservaEstaNaTimeline(reserva, this.dias);
}

avancarData(){
  const novaData = new Date(this.inicioTimeLine);
  novaData.setDate(this.inicioTimeLine.getDate() + 5);

  this.inicioTimeLine = novaData;
  
  this.gerarDias()
}

voltarData(){
  const novaData = new Date(this.inicioTimeLine);
  novaData.setDate(this.inicioTimeLine.getDate() - 5);

  const hoje = new Date()
  hoje.setHours(0,0,0,0);

  if(novaData < hoje){
    this.inicioTimeLine = hoje
  }
  else{
    this.inicioTimeLine = novaData;
  }
  this.gerarDias()
}

carregarQuartos(){
  console.log('CARREGANDO...');
  this.quartoService.listar().subscribe({
    next: (data) => {
      console.log('CHEGOU:', data);
      this.quartos = data;

      this.cdr.detectChanges(); // Fix nao carregar no refresh
    }
  });
}

getReservaNoDia(quarto: any, dia: Date) {
    return quarto.reservaList?.find((r: any) => {
      const checkIn = new Date(r.checkIn);
      const checkOut = new Date(r.checkOut);

      return dia >= checkIn && dia < checkOut;
 });
}

novaReserva: Reserva = {
  id: 0,
  checkIn: '',
  checkOut: '',
  nomeDoHospede: '',
  quartoId: 0,
  numeroQuarto: '',
  status: ''
};

salvando: boolean = false;

private chaveIdempotenciaReserva: string | null = null;
private chaveIdempotenciaReservaPorNumero: string | null = null;

criarReserva() {

  this.chaveIdempotenciaReserva ??= crypto.randomUUID();

  this.reservaService.criar(this.novaReserva, this.chaveIdempotenciaReserva).subscribe({
    next: () => {
      
      alert('Reserva criada com sucesso!');
      this.carregarQuartos();

      // reset do form
      this.novaReserva = {
        id: 0, 
        checkIn: '',
        checkOut: '',
        nomeDoHospede: '',
        quartoId: 0,
        numeroQuarto: '',
        status: ''
      };

      this.cdr.detectChanges();
      this.chaveIdempotenciaReserva = null;
    },
    error: (err) => {
      console.log(err);
      alert(err.error?.message || 'Erro ao criar reserva');
      this.salvando = false;
      this.cdr.detectChanges();
    }
  });
}

novaReservaPorNumero: ReservaPorNumero = {
  checkIn: '',
  checkOut: '',
  hospedes: [],
  numeroDoQuarto: ''
};




salvarReserva() {

  this.chaveIdempotenciaReservaPorNumero ??= crypto.randomUUID();

  this.limparMensagens()

  if (this.hospedesSelecionados.length === 0) {
    this.mostrarErro('Adicione ao menos um hóspede.');
    return;
  }

  if (this.titularId === null) {
    this.mostrarErro('Defina o hóspede titular.');
    return;
  }

  const hospedes = this.hospedesSelecionados.map(hospede => ({
    hospedeId: hospede.id,
    titular: hospede.id === this.titularId,
  }));


  if(!this.novaReservaPorNumero.checkIn.trim()){
    this.mostrarErro("Dia do check-in é obrigatório")
    return
  }

  if(!this.novaReservaPorNumero.checkOut.trim()){
    this.mostrarErro("Dia do check-out é obrigatório")
    return
  }

  const quartoId = this.quartoSelecionadoId;

  if (quartoId === null || !this.quartosDisponiveis.some(quarto => quarto.id === quartoId)) {
    this.mostrarErro('Selecione um quarto disponível.');
    return;
  }

  const { checkIn, checkOut } = this.novaReservaPorNumero;

    const payload: CriarReservaPorId = {
      checkIn,
      checkOut,
      quartoId,
      hospedes,
    };

  if(this.salvando){
        return
      }

  this.salvando = true;

  this.reservaService.criarPorId(payload, this.chaveIdempotenciaReservaPorNumero).subscribe({
    next: () => {

      this.mostrarSucesso("Reserva criada com sucesso")

      this.carregarQuartos();

      // reset do form
      this.novaReservaPorNumero = {
        checkIn: '',
        checkOut: '',
        hospedes: [],
        numeroDoQuarto: ''
      };

      this.categoriaSelecionadaId = null;
      this.quartoSelecionadoId = null;
      this.quartosDisponiveis = [];
      this.limparHospedesReserva();
      this.salvando = false;
      this.cdr.detectChanges();
      this.chaveIdempotenciaReservaPorNumero = null;
    },
    error: (err: HttpErrorResponse) => {
      this.salvando = false;

      if (err.status === 409 && err.error?.code === 'quarto_indisponivel') {
        this.mostrarErro('O quarto não está mais disponível. Selecione outro quarto.');
        this.consultarQuartosDisponiveis();
      } else {
        this.mostrarErro(err.error?.message || 'Erro ao criar reserva');
      }

      this.cdr.detectChanges();
    }
  });
}


getDuracao(reserva: any): number {
  return calcularDuracaoNaTimeline(reserva, this.dias);
}

getOffset(reserva: any): number {
  return calcularOffsetNaTimeline(reserva, this.dias);
}

mostrarFormReserva: boolean = false;

categoriasAtivas: CategoriaQuarto[] = []
categoriaSelecionadaId: number | null = null
private ultimaConsultaCategoriasId = 0;

alterarFormularioReserva() {
  if (this.salvando) return;
  const consultaCategoriasId = ++this.ultimaConsultaCategoriasId;
  this.mostrarFormReserva = !this.mostrarFormReserva;

  if (!this.mostrarFormReserva) {
    this.chaveIdempotenciaReservaPorNumero = null;
    this.categoriaSelecionadaId = null;
    this.quartoSelecionadoId = null;
    this.ultimaConsultaId++;
    this.quartosDisponiveis = [];

    this.novaReservaPorNumero = {
      checkIn: '',
      checkOut: '',
      hospedes: [],
      numeroDoQuarto: ''        
    };
    
    this.limparHospedesReserva();
  } else {
    this.categoriasAtivas = [];
    this.categoriaQuartoService.listarAtivas().subscribe({
      next: (resposta) => {
        if (consultaCategoriasId !== this.ultimaConsultaCategoriasId) return;

        this.categoriasAtivas = resposta;
        this.cdr.detectChanges();
      },
      error: () => {
        if (consultaCategoriasId !== this.ultimaConsultaCategoriasId) return;

        this.mostrarErro('Não foi possível carregar as categorias. Feche e reabra o formulário para tentar novamente.');
        this.cdr.detectChanges();
      },
    });
  }
}

buscarHospede(){
  this.limparMensagens();

  if(!this.buscaHospede.documento.trim()){
     this.mostrarErro('Informe o documento do hóspede.');
    return;
  }

  this.buscandoHospede = true;
  this.hospedeEncontrado = null;
  this.mostrarCadastroHospede = false

  this.hospedeService.obterPorDocumento(this.buscaHospede).subscribe({
    next: (hospede) => {
      this.hospedeEncontrado = hospede;
      this.buscandoHospede = false;
      this.cdr.detectChanges();
    },
    error: (err) => {
      this.buscandoHospede = false

      if(err.status === 404){
        this.novoHospede = {
          nome: '',
          tipoDocumento: this.buscaHospede.tipoDocumento,
          documento: this.buscaHospede.documento,
          email: null,
          telefone: null
        };
        
        this.mostrarCadastroHospede = true;
        this.cdr.detectChanges();
        return
      }
      this.mostrarErro(err.error?.message || 'Erro ao buscar hóspede.')
    }
  })

}

adicionarHospede(hospede: Hospede) {
  if (this.hospedesSelecionados.some(item => item.id === hospede.id)) {
    this.mostrarErro('Este hóspede já foi adicionado à reserva.');
    return;
  }

  this.hospedesSelecionados = [...this.hospedesSelecionados, hospede];
  this.titularId ??= hospede.id;
  this.hospedeEncontrado = null;
  this.buscaHospede.documento = '';
  this.limparMensagens();
}

removerHospede(hospedeId: number) {
  this.hospedesSelecionados = this.hospedesSelecionados
    .filter(hospede => hospede.id !== hospedeId);

  if (this.titularId === hospedeId) {
    this.titularId = this.hospedesSelecionados[0]?.id ?? null;
  }
}

criarHospede() {
  this.limparMensagens();

  if (!this.novoHospede.nome.trim()) {
    this.mostrarErro('Informe o nome do hóspede.');
    return;
  }

  if (this.salvandoHospede) {
    return;
  }

  this.salvandoHospede = true;

  this.hospedeService.criar(this.novoHospede).subscribe({
    next: (hospede) => {
      this.salvandoHospede = false;
      this.mostrarCadastroHospede = false;
      this.adicionarHospede(hospede);
    },
    error: (err) => {
      this.salvandoHospede = false;
      this.mostrarErro(err.error?.message || 'Erro ao cadastrar hóspede.');
    }
  });
}


consultarQuartosDisponiveis(): void {
    const consultaId = ++this.ultimaConsultaId;
    const { checkIn, checkOut } = this.novaReservaPorNumero;
    const categoriaId = this.categoriaSelecionadaId;

    this.quartoSelecionadoId = null;
    this.quartosDisponiveis = [];
    

    if (categoriaId === null || !checkIn || !checkOut || checkOut <= checkIn) { return; }

    this.quartoService.listarDisponiveis(categoriaId, checkIn, checkOut).subscribe ({
      next: resposta => {
        if(consultaId !== this.ultimaConsultaId) return;

        this.quartosDisponiveis = resposta.quartos;
        
        this.cdr.detectChanges();
        
       
      }, 
        error: () => {
          if(consultaId !== this.ultimaConsultaId) return;

          this.mostrarErro('Não foi possível consultar os quartos disponiveis.')
        }
    })

}

private ultimaConsultaId = 0;

quartosDisponiveis: QuartoDisponivel[] = []

quartoSelecionadoId: number | null = null

cancelarCadastroHospede() {
  this.mostrarCadastroHospede = false;
  this.novoHospede = {
    nome: '',
    tipoDocumento: 'CPF',
    documento: '',
    email: null,
    telefone: null
  };
}

private limparHospedesReserva() {
  this.buscaHospede = {
    tipoDocumento: 'CPF',
    documento: ''
  };
  this.novoHospede = {
    nome: '',
    tipoDocumento: 'CPF',
    documento: '',
    email: null,
    telefone: null
  };
  this.hospedeEncontrado = null;
  this.hospedesSelecionados = [];
  this.titularId = null;
  this.mostrarCadastroHospede = false;
  this.buscandoHospede = false;
  this.salvandoHospede = false;
}

buscaHospede: BuscarHospede = {
  tipoDocumento: 'CPF',
  documento: ''
};

novoHospede: CriarHospede = {
  nome: '',
  tipoDocumento: 'CPF',
  documento: '',
  email: null,
  telefone: null
};

hospedeEncontrado: Hospede | null = null;
hospedesSelecionados: Hospede[] = [];
titularId: number | null = null;

buscandoHospede = false;
mostrarCadastroHospede = false;
salvandoHospede = false;

};
