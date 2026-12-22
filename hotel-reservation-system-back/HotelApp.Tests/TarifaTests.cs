using FluentAssertions;
using HotelApp.Domain;

namespace HotelApp.Tests;

public class TarifaTests
{
    [Fact]
    public void Deve_Criar_Tarifa_Ativa_Com_Dados_Normalizados()
    {
        var tarifa = new Tarifa(7, "  Semana  ", "  Tarifa regular  ");

        tarifa.HotelId.Should().Be(7);
        tarifa.Nome.Should().Be("Semana");
        tarifa.Descricao.Should().Be("Tarifa regular");
        tarifa.Ativa.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nao_Deve_Criar_Tarifa_Com_Hotel_Invalido(int hotelId)
    {
        Action action = () => new Tarifa(hotelId, "Semana", null);

        action.Should().Throw<ArgumentException>().WithMessage("*hotel*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nao_Deve_Criar_Tarifa_Com_Nome_Vazio(string? nome)
    {
        Action action = () => new Tarifa(1, nome!, null);

        action.Should().Throw<ArgumentException>().WithMessage("*nome*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_Converter_Descricao_Vazia_Em_Null_Na_Criacao_E_Edicao(string? descricao)
    {
        var tarifa = new Tarifa(1, "Semana", descricao);
        tarifa.Descricao.Should().BeNull();

        tarifa.AtualizarDados("Semana", "Regular");
        tarifa.AtualizarDados("Semana", descricao);

        tarifa.Descricao.Should().BeNull();
    }

    [Fact]
    public void Deve_Aceitar_Tamanhos_Maximos_Apos_Remover_Espacos()
    {
        var nome = new string('A', 100);
        var descricao = new string('B', 500);

        var tarifa = new Tarifa(1, $" {nome} ", $" {descricao} ");

        tarifa.Nome.Should().Be(nome);
        tarifa.Descricao.Should().Be(descricao);
    }

    [Theory]
    [InlineData(101, 10, "*Nome*100*")]
    [InlineData(10, 501, "*Descrição*500*")]
    public void Nao_Deve_Criar_Tarifa_Acima_Dos_Limites(int tamanhoNome, int tamanhoDescricao, string mensagem)
    {
        var nome = new string('A', tamanhoNome);
        var descricao = new string('B', tamanhoDescricao);

        Action action = () => new Tarifa(1, nome, descricao);

        action.Should().Throw<ArgumentException>().WithMessage(mensagem);
    }

    [Fact]
    public void Deve_Atualizar_Dados_Sem_Mudar_Hotel_Nem_Reativar_Tarifa()
    {
        var tarifa = new Tarifa(7, "Semana", null);
        tarifa.Desativar();

        tarifa.AtualizarDados("  Feriado  ", "  Alta temporada  ");

        tarifa.Nome.Should().Be("Feriado");
        tarifa.Descricao.Should().Be("Alta temporada");
        tarifa.HotelId.Should().Be(7);
        tarifa.Ativa.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(101, 10)]
    [InlineData(10, 501)]
    public void Nao_Deve_Alterar_Dados_Quando_Edicao_For_Invalida(int tamanhoNome, int tamanhoDescricao)
    {
        var tarifa = new Tarifa(1, "Semana", "Regular");
        var nome = new string('A', tamanhoNome);
        var descricao = new string('B', tamanhoDescricao);

        Action action = () => tarifa.AtualizarDados(nome, descricao);

        action.Should().Throw<ArgumentException>();
        tarifa.Nome.Should().Be("Semana");
        tarifa.Descricao.Should().Be("Regular");
    }

    [Fact]
    public void Deve_Desativar_E_Reativar_Tarifa()
    {
        var tarifa = new Tarifa(1, "Semana", null);

        tarifa.Desativar();
        tarifa.Ativa.Should().BeFalse();

        tarifa.Ativar();
        tarifa.Ativa.Should().BeTrue();
    }
}
