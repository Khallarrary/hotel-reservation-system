using FluentAssertions;
using HotelApp.Domain;

namespace HotelApp.Tests;

public class PrecoTarifaTests
{
    [Fact]
    public void Deve_Criar_Preco_Por_Categoria_E_Ocupacao()
    {
        var preco = new PrecoTarifa(1, 2, 3, 4, 350.75m);

        preco.HotelId.Should().Be(1);
        preco.TarifaId.Should().Be(2);
        preco.CategoriaQuartoId.Should().Be(3);
        preco.QuantidadeHospedes.Should().Be(4);
        preco.ValorDiaria.Should().Be(350.75m);
    }

    [Theory]
    [InlineData(0, 2, 3, "*hotel*")]
    [InlineData(-1, 2, 3, "*hotel*")]
    [InlineData(1, 0, 3, "*Tarifa*")]
    [InlineData(1, -1, 3, "*Tarifa*")]
    [InlineData(1, 2, 0, "*categoria*")]
    [InlineData(1, 2, -1, "*categoria*")]
    public void Nao_Deve_Criar_Preco_Com_Identificador_Invalido(
        int hotelId, int tarifaId, int categoriaId, string mensagem)
    {
        Action action = () => new PrecoTarifa(hotelId, tarifaId, categoriaId, 1, 300m);

        action.Should().Throw<ArgumentException>().WithMessage(mensagem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nao_Deve_Criar_Preco_Com_Ocupacao_Invalida(int quantidadeHospedes)
    {
        Action action = () => new PrecoTarifa(1, 2, 3, quantidadeHospedes, 300m);

        action.Should().Throw<ArgumentException>().WithMessage("*pelo menos um*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nao_Deve_Criar_Preco_Com_Diaria_Invalida(int valor)
    {
        Action action = () => new PrecoTarifa(1, 2, 3, 1, valor);

        action.Should().Throw<ArgumentException>().WithMessage("*maior que 0*");
    }

    [Fact]
    public void Deve_Aceitar_Diaria_De_Um_Centavo_Para_Um_Hospede()
    {
        var preco = new PrecoTarifa(1, 2, 3, 1, 0.01m);

        preco.ValorDiaria.Should().Be(0.01m);
        preco.QuantidadeHospedes.Should().Be(1);
    }

    [Fact]
    public void Deve_Atualizar_Apenas_O_Valor_Da_Diaria()
    {
        var preco = new PrecoTarifa(1, 2, 3, 4, 300m);

        preco.AtualizarValor(0.01m);

        preco.ValorDiaria.Should().Be(0.01m);
        preco.HotelId.Should().Be(1);
        preco.TarifaId.Should().Be(2);
        preco.CategoriaQuartoId.Should().Be(3);
        preco.QuantidadeHospedes.Should().Be(4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Deve_Preservar_Valor_Anterior_Quando_Atualizacao_For_Invalida(int valor)
    {
        var preco = new PrecoTarifa(1, 2, 3, 1, 350.75m);

        Action action = () => preco.AtualizarValor(valor);

        action.Should().Throw<ArgumentException>().WithMessage("*maior que 0*");
        preco.ValorDiaria.Should().Be(350.75m);
    }
}
