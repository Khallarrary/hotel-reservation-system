using System;
using System.Collections.Generic;
using System.Text;


namespace HotelApp.Domain
{
    public class Tarifa
    {
        public int Id { get; private set; }
        public int HotelId { get; private set; }
        public string Nome { get; private set; } = null!;
        public string? Descricao { get; private set; }
        public bool Ativa { get; private set; }

        public const int TamanhoMaximoNome = 100;
        public const int TamanhoMaximoDescricao = 500;

        private Tarifa() { }
        public Tarifa(int hotelId, string nome, string? descricao)
        {
            if (hotelId < 1)
            {
                throw new ArgumentException("A tarifa deve conter um hotel");
            }

            ValidarDados(nome, descricao);

            HotelId = hotelId;
            Ativa = true;
            Nome = nome.Trim();
            Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        }

        public void AtualizarDados(string nome, string? descricao)
        {
            ValidarDados(nome, descricao);

            Nome = nome.Trim();
            Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        }

       public void Ativar()
        {
            Ativa = true;
        }

        public void Desativar()
        {
            Ativa = false;
        }

        private static void ValidarDados(string nome, string? descricao) 
        {

            if (string.IsNullOrWhiteSpace(nome))
            {
                throw new ArgumentException("A tarifa deve conter um nome");
            }

            if (nome.Trim().Length > TamanhoMaximoNome)
            {
                throw new ArgumentException($"Nome deve possuir no máximo {TamanhoMaximoNome} caracteres.");
            }

            if (descricao is not null && descricao.Trim().Length > TamanhoMaximoDescricao)
            {
                throw new ArgumentException($"Descrição deve possuir no máximo {TamanhoMaximoDescricao} caracteres.");
            }

        }

    }
}
