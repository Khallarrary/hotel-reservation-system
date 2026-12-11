using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace HotelApp.Application.DTOs
{
    public class QuartoDisponivelDto
    {
        public int Id { get; set; }
        public string Numero { get; set; } = string.Empty;
    }
}
