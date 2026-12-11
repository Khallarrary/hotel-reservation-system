using System;
using System.Collections.Generic;
using System.Text;

namespace HotelApp.Application.DTOs
{
    public class DisponibilidadeCategoriaDto
    {
        public int CategoriaQuartoId { get; set; }
        public int QuantidadeDisponivel { get; set; }
        public List<QuartoDisponivelDto> Quartos { get; init; } = [];
    }
}
