using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace HotelApp.Application.DTOs
{
    public class ReservaDto
    {
        public int Id { get; set; }
        public DateTime CheckIn { get; set; }
        public DateTime CheckOut { get; set; }
        public string NomeDoHospede { get; set; }
        public int QuartoId { get; set; }
        public string NumeroQuarto { get; set; } = string.Empty;
        public string Status { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Observacao { get; set; }
        public List<ReservaHospedeDto> Hospedes { get; set; } = [];
    }
}
