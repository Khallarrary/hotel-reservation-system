using System;
using System.Collections.Generic;
using System.Text;

namespace HotelApp.Domain
{
    public class PrecoTarifa
    {
        public int Id { get; private set; } 
        public int HotelId { get; private set; }
        public int TarifaId { get; private set; }
        public int CategoriaQuartoId { get; private set; }
        public int QuantidadeHospedes { get; private set; }
        public decimal ValorDiaria { get; private set; }
        

        private PrecoTarifa() { }

        public PrecoTarifa(int hotelId, int tarifaId, int categoriaQuartoId, int quantidadeHospedes, decimal valorDiaria)
        {
            if (hotelId < 1)
            {
                throw new ArgumentException("Deve conter um hotel");
            }

            if (tarifaId < 1)
            {
                throw new ArgumentException("Tarifa inválida.");
            }

            if (categoriaQuartoId < 1)
            {
                throw new ArgumentException("Deve conter uma categoria");
            }

            if(quantidadeHospedes < 1)
            {
                throw new ArgumentException("Deve conter pelo menos um hospede");
            }

            ValidarValor(valorDiaria);

            HotelId = hotelId;
            TarifaId = tarifaId;
            CategoriaQuartoId = categoriaQuartoId;
            QuantidadeHospedes = quantidadeHospedes;
            ValorDiaria = valorDiaria;
        }

        public void AtualizarValor(decimal valorDiaria)
        {
            ValidarValor(valorDiaria);

            ValorDiaria = valorDiaria;
        }

        private static void ValidarValor(decimal valorDiaria) 
        {
            if (valorDiaria <= 0)
            {
                throw new ArgumentException("Valor deve ser maior que 0");
            
            }
        }

    }
}
