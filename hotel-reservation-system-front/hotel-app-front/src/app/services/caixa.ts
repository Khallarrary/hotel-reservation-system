import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';



export interface LancamentoConta {
  id: number;
  tipo: string;
  descricao: string;
  valor: number;
  formaPagamento?: string | null;
  dataLancamento: string;
}

export interface CaixaResumo {
  reservaId: number;
  checkIn: string;
  checkOut: string;
  contaReservaId: number;
  statusConta: string;
  totalDebitos: number;
  totalCreditos: number;
  saldo: number;
  lancamentos: LancamentoConta[];
  statusReserva: string;
  observacaoReserva?: string | null;
}

export interface LancarCredito {
  valor: number;
  descricao: string;
  formaPagamento: number;
}

export interface LancarDebito {
  valor: number;
  descricao: string;
  
}


@Injectable({
  providedIn: 'root',
})

export class CaixaService
{
  private apiUrl = `${environment.apiUrl}/reserva`;

  constructor(private http: HttpClient) {}


  obterResumo(reservaId: number): Observable<CaixaResumo> {
    return this.http.get<CaixaResumo>(`${this.apiUrl}/${reservaId}/caixa`);
  }

  lancarCredito(reservaId: number, credito: LancarCredito, chaveIdempotencia: string) {
    return this.http.post(`${this.apiUrl}/${reservaId}/credito`, credito, {
      headers: {
        'Idempotency-key': chaveIdempotencia
      }
    });
  }

  lancarDebito(reservaId: number, debito: LancarDebito, chaveIdempotencia: string) {
    return this.http.post(`${this.apiUrl}/${reservaId}/debito`, debito, {
      headers: {
        'Idempotency-key': chaveIdempotencia
      }
    });
  }

  encerrarConta(reservaId: number){
    return this.http.patch(`${this.apiUrl}/${reservaId}/caixa/encerrar`, null);
  }
}
