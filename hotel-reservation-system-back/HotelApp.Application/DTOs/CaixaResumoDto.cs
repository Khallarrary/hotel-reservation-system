using System;
using System.Collections.Generic;
using System.Text;

namespace HotelApp.Application.DTOs
{
    public class CaixaResumoDto
    {
        public int ReservaId { get; set; }
        public DateTime CheckIn { get; set; }
        public DateTime CheckOut { get; set; }
        public int ContaReservaId { get; set; }
        public string StatusConta { get; set; }
        public decimal TotalDebitos { get; set; }
        public decimal TotalCreditos { get; set; }
        public decimal Saldo { get; set; }
        public List<LancamentoContaDto> Lancamentos { get; set; }
        public string StatusReserva { get; set; }
        public string? ObservacaoReserva { get; set; }
    }
}
