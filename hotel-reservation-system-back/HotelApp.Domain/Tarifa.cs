using System;
using System.Collections.Generic;
using System.Text;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace HotelApp.Domain
{
    public class Tarifa
    {
        public int Id { get; private set; }
        public int HotelId { get; private set; }
        public string Nome { get; private set; } = null!;
        public string? Descricao { get; private set; }
        public bool Ativa { get; private set; }

        private Tarifa() { }
        public Tarifa(int hotelId, string nome, string? descricao)
        {
            if (hotelId < 1)
            {
                throw new ArgumentException("A tarifa deve conter um hotel");
            }

            if (string.IsNullOrWhiteSpace(nome))
            {
                throw new ArgumentException("A tarifa deve conter um nome");
            }

            var nomeNormalizado = nome.Trim();

            var descricaoNormalizada = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();

            HotelId = hotelId;
            Ativa = true;
            Nome = nomeNormalizado;
            Descricao = descricaoNormalizada;
        }

        public void AtualizarDados(string nome, string? descricao)
        {
            if (string.IsNullOrWhiteSpace(nome))
            {
                throw new ArgumentException("A tarifa deve conter um nome");
            }

            var nomeNormalizado = nome.Trim();

            Nome = nomeNormalizado;
            Descricao = descricao;
        }

       public void Ativar()
        {
            Ativa = true;
        }

        public void Desativar()
        {
            Ativa = false;
        }
    }
}
