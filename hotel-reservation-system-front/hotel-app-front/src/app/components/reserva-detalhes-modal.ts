
import { Component, EventEmitter, Input, Output, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Reserva, ReservaHospedeDetalhe, ReservaService } from '../services/reserva';
import { AtualizarHospede, HospedeService} from '../services/hospede';
import { finalize } from 'rxjs';


@Component({
  selector: 'reserva-detalhes-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './reserva-detalhes-modal.html',
  styleUrl: './reserva-detalhes-modal.css'
})

export class ReservaDetalhes {

    constructor(
        private hospedeService: HospedeService,
        private reservaService: ReservaService
    ) {}

    hospedeEmEdicaoId: number | null = null;
    dadosHospedeEmEdicao: AtualizarHospede | null = null;
    salvandoHospede = false;
    erroEdicaoHospede = '';

    private observacaoOriginal: string | null = null;
    rascunhoObservacao: string | null = null;
    readonly salvandoObservacao = signal(false);
    readonly recarregandoObservacao = signal(false);
    erroObservacao = '';
    conflitoObservacao = false;
    observacaoRevisada = false;

    @Input() reserva: Reserva | null = null
    @Output() fechar = new EventEmitter<void>();
    @Output() cancelar = new EventEmitter<void>();
    @Output() checkin = new EventEmitter<void>();
    @Output() caixa = new EventEmitter<void>();
    @Output() hospedeAtualizado = new EventEmitter<void>();

    mensagemAcaoPrincipal = '';
    hospedeSelecionadoId: number | null = null;


    get edicaoAtiva(): boolean {
        return this.hospedeEmEdicaoId !== null || this.salvandoHospede ||
            this.rascunhoObservacao !== null || this.salvandoObservacao();
    }

    get podeEditarObservacao(): boolean {
        return this.reserva?.status === 'Confirmada' || this.reserva?.status === 'CheckIn';
    }

    get observacaoEmRequisicao(): boolean {
        return this.salvandoObservacao() || this.recarregandoObservacao();
    }

    alternarHospede(hospedeId: number): void {
        if (this.edicaoAtiva) {
            return;
        }

        this.hospedeSelecionadoId = this.hospedeSelecionadoId === hospedeId
            ? null
            : hospedeId;
    }

    hospedeEstaAberto(hospedeId: number): boolean {
        return this.hospedeSelecionadoId === hospedeId;
    }

    formatarDocumento(hospede: ReservaHospedeDetalhe): string {
        if (hospede.tipoDocumento === 'CPF' && hospede.documento.length === 11) {
            return hospede.documento.replace(
                /^(\d{3})(\d{3})(\d{3})(\d{2})$/,
                '$1.$2.$3-$4');
        }

        return hospede.documento;
    }

    formatarTelefone(telefone: string | null): string {
        if (!telefone) {
            return 'Não informado';
        }

        if (telefone.length === 11) {
            return telefone.replace(/^(\d{2})(\d{5})(\d{4})$/, '($1) $2-$3');
        }

        return telefone;
    }

    aoFechar(): void{
        if (this.edicaoAtiva) {
            return;
        }

        this.hospedeSelecionadoId = null;
        this.cancelarEdicao();
        this.fechar.emit();

    }

    aoCaixa(): void{
        if (this.edicaoAtiva) {
            return;
        }

        this.caixa.emit();
    }
    
    aoCancelar(): void{
        if (this.edicaoAtiva) {
            return;
        }

        this.cancelar.emit();
    }

    aoCheckIn(): void{
        this.checkin.emit()
    }

    tentarCheckIn(): void {
        if (this.edicaoAtiva) {
            return;
        }

        if (this.podeRealizarCheckIn()) {
            this.mensagemAcaoPrincipal = '';
            this.aoCheckIn();
            return;
        }

        this.mensagemAcaoPrincipal = this.obterMensagemCheckInBloqueado();

        setTimeout(() => {
            this.mensagemAcaoPrincipal = '';
        }, 3000);
    }

    private obterDataApi(data: string): string {
        return data.substring(0, 10);
    }

    formatarDataApi(data: string): string {
        const [ano, mes, dia] = this.obterDataApi(data).split('-');

        return `${dia}/${mes}/${ano}`;
    }

    obterMensagemCheckInBloqueado(): string {
   if (this.reserva == null) {
            return 'Selecione uma reserva para realizar check-in.';
        }

        if (this.reserva.status !== 'Confirmada') {
            return 'Check-in disponivel apenas para reservas confirmadas.';
        }

        if (this.obterDataLocalHoje() < this.obterDataApi(this.reserva.checkIn)) {
            return 'Check-in disponivel apenas a partir da data da reserva.';
        }

        return 'Nao foi possivel realizar o check-in desta reserva.';
    }

    podeRealizarCheckIn(): boolean{

        if(this.reserva == null){
            return false
        }

        if(this.reserva.status !== "Confirmada"){
            return false
        }
        
        if(this.obterDataLocalHoje() < this.obterDataApi(this.reserva.checkIn)){
            return false
        }

        return true
    }

    private obterDataLocalHoje(): string {
        const hoje = new Date();
        const ano = hoje.getFullYear();
        const mes = String(hoje.getMonth() + 1).padStart(2, '0');
        const dia = String(hoje.getDate()).padStart(2, '0');

        return `${ano}-${mes}-${dia}`;
    }

    iniciarEdicao(hospede: ReservaHospedeDetalhe): void {
        if (this.edicaoAtiva) {
            return;
        }

        this.hospedeEmEdicaoId = hospede.id;

        this.dadosHospedeEmEdicao = {
            nome: hospede.nome,
            tipoDocumento: hospede.tipoDocumento,
            documento: hospede.documento,
            email: hospede.email,
            telefone: hospede.telefone
        };

        this.erroEdicaoHospede = '';
    }

    cancelarEdicao(): void {
    this.hospedeEmEdicaoId = null;
    this.dadosHospedeEmEdicao = null;
    this.erroEdicaoHospede = '';
    }

    iniciarEdicaoObservacao(): void {
        if (!this.podeEditarObservacao || this.edicaoAtiva) {
            return;
        }

        this.observacaoOriginal = this.reserva?.observacao ?? null;
        this.rascunhoObservacao = this.observacaoOriginal ?? '';
        this.erroObservacao = '';
        this.conflitoObservacao = false;
        this.observacaoRevisada = false;
    }

    cancelarEdicaoObservacao(): void {
        if (!this.observacaoEmRequisicao) {
            this.rascunhoObservacao = null;
            this.erroObservacao = '';
        }
    }

    revisarObservacaoAtual(): void {
        const reserva = this.reserva;
        if (!reserva || !this.conflitoObservacao || this.observacaoEmRequisicao) {
            return;
        }

        this.recarregandoObservacao.set(true);
        this.reservaService.obterPorId(reserva.id)
            .pipe(finalize(() => this.recarregandoObservacao.set(false)))
            .subscribe({
                next: detalhes => {
                    this.observacaoOriginal = detalhes.observacao ?? null;
                    reserva.observacao = this.observacaoOriginal;
                    reserva.status = detalhes.status;
                    this.conflitoObservacao = false;
                    this.observacaoRevisada = true;
                    this.erroObservacao = this.podeEditarObservacao
                        ? ''
                        : 'Esta reserva não permite mais editar a observação.';
                },
                error: () => {
                    this.erroObservacao = 'Não foi possível carregar a observação atual.';
                }
            });
    }

    salvarObservacao(): void {
        const reserva = this.reserva;
        const rascunho = this.rascunhoObservacao;

        if (!reserva || rascunho === null || !this.podeEditarObservacao ||
            this.conflitoObservacao || this.observacaoEmRequisicao) {
            return;
        }

        this.salvandoObservacao.set(true);
        this.erroObservacao = '';

        this.reservaService.atualizarObservacao(reserva.id, this.observacaoOriginal, rascunho)
            .pipe(finalize(() => this.salvandoObservacao.set(false)))
            .subscribe({
                next: ({ observacao }) => {
                    reserva.observacao = observacao;
                    this.rascunhoObservacao = null;
                },
                error: err => {
                    this.conflitoObservacao = err.status === 409;
                    this.observacaoRevisada = false;
                    this.erroObservacao = err.error?.message || 'Não foi possível salvar a observação.';
                }
            });
    }

    salvarEdicao(hospede: ReservaHospedeDetalhe): void {
        const dados = this.dadosHospedeEmEdicao;

        if(!dados || this.hospedeEmEdicaoId !== hospede.id){
            return;
        }

        if(!dados.nome.trim()) {
            this.erroEdicaoHospede = "Informe o nome do hóspede.";
            return;
        }

        if (!dados.documento.trim()) {
            this.erroEdicaoHospede = 'Informe o documento do hóspede.';
            return;
        }

        if (this.salvandoHospede) {
            return;
        }

        this.salvandoHospede = true;
        this.erroEdicaoHospede = '';

        this.hospedeService.atualizar(hospede.id, dados)
        .pipe(
            finalize(() => {
                this.salvandoHospede = false;
            })
        ).subscribe({
            next: hospedeAtualizado => {
                Object.assign(hospede, hospedeAtualizado);
                this.cancelarEdicao();
                this.hospedeAtualizado.emit();
            },
            error: err => {
                this.erroEdicaoHospede = err.error?.message || 'Não foi possivel atualizar o hospede';
            }
        })
    }
}
